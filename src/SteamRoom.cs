using System;
using System.IO;
using System.Globalization;

namespace KnightTogether;

// The native adapter owns pending Steam calls. No Steam client or account is
// required for the isolated tests of membership, invitation and frame handling.
public interface ISteamPort
{
    ulong Self { get; }
    void Open(ulong lobby, Action<ulong,string> result);
    void Leave(ulong lobby);
    bool Publish(ulong lobby, string version);
    string Version(ulong lobby);
    ulong Owner(ulong lobby);
    int Count(ulong lobby);
    ulong Member(ulong lobby,int index);
    bool Friend(ulong id);
    void CheckPeer(ulong id);
    void Close(ulong id);
    void Send(ulong to,byte[] data);
    bool Read(out ulong from,out byte[] data);
}

internal sealed class SteamRoom : IDisposable
{
    internal const string Version = "1.0.3";
    internal const int MaxFrame = 1208;
    private readonly ISteamPort port;
    private readonly ulong requested;
    private readonly float started;
    private bool closed, published;
    private float nextCheck;
    private string failure;
    internal bool Host => requested==0;
    internal bool Published => published;
    internal ulong Lobby {get;private set;}
    internal ulong Peer {get;private set;}

    internal static ulong ParseLaunch(string[] args)
    {
        char[] quotes={'"'};
        for(int i=1;i<args.Length;i++)
            if(string.Equals(args[i-1].Trim(quotes),"+connect_lobby",StringComparison.OrdinalIgnoreCase) &&
               ulong.TryParse(args[i].Trim(quotes),NumberStyles.None,CultureInfo.InvariantCulture,out ulong value) && value!=0)
                return value;
        return 0;
    }

    internal SteamRoom(ISteamPort port,ulong requested,float now)
    {
        this.port=port;
        this.requested=requested;
        started=now;
        port.Open(requested,Opened);
    }

    private void Opened(ulong id,string error)
    {
        if(closed)
        {
            if(id!=0) port.Leave(id);
            return;
        }
        Lobby=id;
        if(!string.IsNullOrEmpty(error)) failure=error;
        else if(id==0 || (!Host && requested!=id)) failure="Не удалось войти в лобби";
    }

    internal void Poll(float now)
    {
        if(closed) return;
        if(failure!=null) throw new IOException(failure);
        if(Lobby==0)
        {
            if(now-started>25) throw new TimeoutException("Steam не ответил на запрос лобби");
            return;
        }
        if(now<nextCheck) { if(Peer!=0) port.CheckPeer(Peer);return; }
        nextCheck=now+.2f;
        ulong me=port.Self;
        if(me==0) throw new IOException("Steam потерял соединение");
        ulong owner=port.Owner(Lobby);
        if(owner==0 || (Host ? owner!=me : owner==me) || (!Host && Peer!=0 && Peer!=owner))
            throw new IOException("Хост покинул лобби");
        if(Host && !published)
        {
            if(!port.Publish(Lobby,Version)) throw new IOException("Не удалось настроить лобби");
            published=true;
        }
        if(!Host)
        {
            string tag=port.Version(Lobby);
            if(string.IsNullOrEmpty(tag) && Peer==0 && now-started<8) return;
            if(tag!=Version) throw new IOException("Лобби другой версии. Нужна "+Version);
        }
        int count=port.Count(Lobby);
        if(count<1 || count>2) throw new IOException("Нужно лобби на двоих");
        bool local=false;
        ulong other=0;
        for(int i=0;i<count;i++)
        {
            ulong id=port.Member(Lobby,i);
            if(id==me) local=true;
            else other=id;
        }
        if(!local || (!Host && other!=owner) || (Peer!=0 && other!=Peer))
            throw new IOException("Напарник вышел из лобби");
        if(other==0) return;
        if(!port.Friend(other)) throw new IOException("Добавьте друг друга в друзья Steam");
        Peer=other;
        port.CheckPeer(Peer);
    }

    // Bind datagrams to the selected lobby as well as Steam's sender ID.
    internal void Send(byte[] packet)
    {
        if(closed || Peer==0 || packet.Length<13 || packet.Length>1200) return;
        byte[] frame=new byte[packet.Length+8];
        Buffer.BlockCopy(BitConverter.GetBytes(Lobby),0,frame,0,8);
        Buffer.BlockCopy(packet,0,frame,8,packet.Length);
        port.Send(Peer,frame);
    }

    internal bool Read(out byte[] packet)
    {
        packet=null;
        if(closed || Peer==0 || !port.Read(out ulong from,out var data)) return false;
        if(from==Peer && data!=null && data.Length>=21 && data.Length<=MaxFrame && BitConverter.ToUInt64(data,0)==Lobby)
        {
            packet=new byte[data.Length-8];
            Buffer.BlockCopy(data,8,packet,0,packet.Length);
        }
        return true;
    }

    public void Dispose()
    {
        if(closed) return;
        closed=true;
        try { if(Peer!=0) port.Close(Peer); }
        finally { if(Lobby!=0) port.Leave(Lobby); }
    }
}
