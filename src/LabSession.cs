using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;


namespace KnightTogether;

// The standalone lab handles Steam callbacks, the Unity main thread handles
// game state. No listening sockets or session credentials are needed here.
internal sealed class LabSession: IDisposable
{
    // Keep the storage bounded and portable across Mono and .NET Framework.
    sealed class Ring<T>
    {
        readonly T[] buffer;
        int first;
        internal int Count{get;private set;}
        internal Ring(int n)=>buffer=new T[n];
        internal void Enqueue(T item)
        {
            if(Count==buffer.Length)throw new IOException("Очередь заполнена");
            buffer[(first+Count)%buffer.Length]=item;
            Count++;
        }
        internal T Dequeue()
        {
            if(Count==0)throw new InvalidOperationException();
            var value=buffer[first];
            buffer[first]=default;
            first=(first+1)%buffer.Length;
            Count--;
            return value;
        }
    }
    readonly Process process;
    readonly Ring<string> incoming=new(4096), outgoing=new(2048);
    readonly Ring<byte[]> frames=new(2048);
    volatile bool stopped,ended;
    bool started;
    float when;
    internal bool Pending {get;private set;}
    internal float OfferUntil {get;private set;}
    internal void Host(float now)
    {
        if(Pending || Linked)throw new IOException("Уже принято приглашение");
        OfferUntil=0;when=now;Ready=false;Inside=true;Status="Создаём лобби Steam…";Put("host");
    }
    internal void Join(float now)
    {
        if(!Pending || Linked)throw new IOException("Сначала примите приглашение в Steam");
        when=now;Pending=false;Status="Вход в лобби друга…";Put("join");
    }
    internal bool Linked {get;private set;}
    internal string Status {get;private set;}="Запуск теста Steam…";
    internal bool Overlay {get;private set;}
    internal bool Ready {get;private set;}
    internal LabSession(string directory,bool host,float now)
    {
        when=now;
        var file=Path.Combine(directory,"KnightOverlay.exe");
        if(!File.Exists(file) || !File.Exists(Path.Combine(directory,"steam_appid.txt")))
            throw new IOException("Сначала установите тестовое приложение");
        var launch=new ProcessStartInfo(file,host?"host":"guest"){
            WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        process=Process.Start(launch);
        if(process==null)throw new IOException("Не удалось запустить тест");
        Run(ReadMessages);
        Run(()=>{try{while(process.StandardError.ReadLine()!=null){} }catch{}});
        Run(WriteMessages);
    }
    static void Run(ThreadStart act)=>new Thread(act){IsBackground=true}.Start();
    void ReadMessages()
    {
        try{
            for(;;){
                string line=process.StandardOutput.ReadLine();
                if(line==null)break;
                if(stopped || line.Length>1750 || !line.StartsWith("HKCO1 ",StringComparison.Ordinal))continue;
                lock(incoming){
                    if(incoming.Count>=4096)break;
                    incoming.Enqueue(line.Substring(6));
                }
            }
        }catch(Exception){}finally{ended=true;}
    }
    void WriteMessages()
    {
        try{
            using var input=process.StandardInput;
            input.AutoFlush=true;
            while(true){
                string line;
                lock(outgoing){
                    while(!stopped && outgoing.Count==0 && !ended)Monitor.Wait(outgoing,500);
                    if(ended)break;
                    line=outgoing.Count>0?outgoing.Dequeue():"quit";
                }
                input.WriteLine(line);
                if(line=="quit")break;
            }
        }catch(Exception){}finally{
            ended=true;
            try{process.WaitForExit(6000);process.Dispose();}catch(Exception){}
        }
    }
    void Put(string line)
    {
        lock(outgoing)
        {
            if(stopped || ended)return;
            if(outgoing.Count>=2048)throw new IOException("Нет ответа от тестового окна");
            outgoing.Enqueue(line);
            Monitor.Pulse(outgoing);
        }
    }
    internal bool Inside {get;private set;}
    internal bool ViewError {get;private set;}
    internal bool Embedded {get;private set;}
    internal bool FirstFrame {get;private set;}
    internal bool HasFocus {get;private set;}
    internal void Bind(IntPtr owner,int pid,Guid channel,bool host)
    {
        Inside=host;
        Put("bind "+owner.ToInt64()+" "+pid+" "+channel.ToString("N"));
    }
    internal void Hide()=>Put("hide");
    internal void Show()
    {
        if(Inside)return;
        Inside=true;ViewError=false;FirstFrame=false;HasFocus=false;
        Put("show");
    }
    internal void Send(byte[] packet)
    {
        if(Linked && packet!=null && packet.Length>=13 && packet.Length<=1200)Put("D "+Convert.ToBase64String(packet));
    }
    internal bool Read(out byte[] data)
    {
        data=frames.Count!=0?frames.Dequeue():null;
        return data!=null;
    }
    internal void Tick(float now)
    {
        for(int i=0;i<512;i++){
            string line;
            lock(incoming){if(incoming.Count==0)break;line=incoming.Dequeue();}
            switch(line){
                case "online":started=true;Status="Подключились к Steam";break;
                case "created":Ready=true;Status="Лобби готово. Выберите друга";break;
                case "waiting":Ready=true;Status="Примите приглашение в Steam";break;
                case "offer":OfferUntil=now+120;break;
                case "accepted":OfferUntil=0;Pending=true;Status="Приглашение принято";break;
                case "joining":Status="Вход в лобби друга…";break;
                case "dialog":Status="Открываем окно Steam…";break;
                case "embedded":Embedded=true;break;
                case "frame":FirstFrame=true;break;
                case "focused":HasFocus=true;break;
                case "overlay":Inside=true;Overlay=true;Status="Оверлей Steam открыт";break;
                case "back":Inside=false;Overlay=false;Status="Ожидание напарника";break;
                case "noframe":Inside=false;Overlay=false;ViewError=true;Status="Выберите оконный режим или без рамки";break;
                case "nooverlay":Inside=false;Overlay=false;ViewError=true;Status="Включите оверлей в настройках Steam";break;
                case "peer":Linked=true;Status="Подключение через Steam…";break;
                default:
                    if(line.StartsWith("error ",StringComparison.Ordinal))
                        throw new IOException(Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(6))));
                    if(Linked && line.StartsWith("D ",StringComparison.Ordinal)){
                        byte[] packet=Convert.FromBase64String(line.Substring(2));
                        if(packet.Length>=13 && packet.Length<=1200 && frames.Count<2048)frames.Enqueue(packet);
                    }
                    break;
            }
        }
        if(ended)throw new IOException("Тестовое окно Steam закрыто");
        if(!started && now-when>20 || !Ready && now-when>40)throw new IOException("Steam не ответил. Повторите запуск");
    }
    public void Dispose()
    {
        lock(outgoing){
            stopped=true;
            Monitor.PulseAll(outgoing);
        }
    }
}
