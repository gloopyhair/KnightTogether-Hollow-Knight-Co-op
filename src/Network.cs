using System;
using System.IO;
using UnityEngine;
namespace KnightTogether;
public partial class CoopPlugin
{
    enum Msg:byte { Join=1,Seed,Change,Sync,Route,Room,Bench,Down,Revive,Wipe,Strike,Foe,End,Travel,Coin,Level,Movie,Video,Stag,Cue,Impact,MoveChoice,Anchor,KnightPhase,Pause,Scenery,Gift,RewardCoin,Taken }
    Link link;
    long hello;
    int sentMove,receivedMove;
    float linkedAt,lastPacket,sentHello,nextMove;
    static long Nonce()=>BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0);
    static void Check(bool ok){if(!ok)throw new InvalidDataException("Проверьте, что у обоих одна версия Knight Together");}
    static string Name(BinaryReader r){string s=r.ReadString();Check(s.Length<=256);return s;}
    static void Point(BinaryWriter w,Vector3 p){w.Write(p.x);w.Write(p.y);}
    static Vector3 Point(BinaryReader r){float x=r.ReadSingle(),y=r.ReadSingle();Check(Mathf.Abs(x)<100000 && Mathf.Abs(y)<100000);return new Vector3(x,y,0);}
    void Say(Msg what,Action<BinaryWriter> payload=null)
    {
        if(link==null)return;
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        w.Write((byte)what);payload?.Invoke(w);link.Enqueue(buffer.ToArray());
    }
    void Pump()
    {
        float t=Now;
        if(!host && link==null && t>=sentHello){
            sentHello=t+.38f;_lab.Send(Link.Packet(Link.Kind.Hello,hello));
        }
        for(int i=0;i<256 && _lab.Read(out var bytes);i++){
            using var r=new BinaryReader(new MemoryStream(bytes));
            Check(r.ReadInt32()==Link.Signature);
            var kind=(Link.Kind)r.ReadByte();
            long token=r.ReadInt64();
            if(host && kind==Link.Kind.Hello && (link==null || link.Token==token)){
                link??=new Link(token,_lab.Send,ReadMessage);
                lastPacket=t;
                _lab.Send(Link.Packet(Link.Kind.Welcome,token));continue;
            }
            if(!host && link==null && kind==Link.Kind.Welcome && token==hello){
                link=new Link(token,_lab.Send,ReadMessage);
                lastPacket=t;
                Say(Msg.Join,WriteSkills);continue;
            }
            if(link==null || link.Token!=token)continue;
            lastPacket=t;
            if(kind==Link.Kind.Bye)throw new IOException("Друг отключился. Гостю нужно перезагрузить сохранение");
            if(kind==Link.Kind.Move){if(live)ReadMove(r);continue;}
            if(kind==Link.Kind.Fragment || kind==Link.Kind.Ack)link.Receive(kind,r,t);
        }
        if(link==null){
            if(host)lastPacket=t;
            else if(t-lastPacket>24)throw new IOException("Нет ответа от хоста");
            return;
        }
        if(t-lastPacket>25)throw new IOException("Потеряно соединение с другом");
        if(t>=nextMove){
            nextMove=t+(Play && !paused?.032f:.19f);
            _lab.Send(Link.Packet(live?Link.Kind.Move:Link.Kind.Ping,link.Token,live?WriteMove:null));
        }
        link.Tick(t);
    }
    void ReadMessage(byte[] bytes)
    {
        using var r=new BinaryReader(new MemoryStream(bytes));
        var op=(Msg)r.ReadByte();
        if(!live){
            if(!Available)throw new IOException("Для входа в кооп загрузите обычное сохранение");
            if(host && op==Msg.Join){
                MergeSkills(r);StartProgress();
                GM.SaveLevelState();live=true;
                Say(Msg.Seed,w=>{WriteProgress(w);WriteBench(w);WriteLevel(w,"");});
                SendRoom();Notice("Друг подключён    •    Мир сохраняет хост");
            }else if(!host && op==Msg.Seed){
                guestSave=true;ReadProgress(r,true);ReadBench(r);ReadLevel(r,true);live=true;
                Notice("В мире друга    •    Ваш слот не перезаписывается",7);
            }else Check(false);
            Modding.Logger.Log("Co-op connected as "+(host?"host":"guest"));
            return;
        }
        switch(op){
            case Msg.Pause:otherPaused=r.ReadBoolean();break;
            case Msg.Scenery:ReadScenery(r);break;
            case Msg.Gift:ReadGift(r);break;
            case Msg.Taken:ReadTaken(r);break;
            case Msg.RewardCoin:ReadRewardCoin(r);break;
            case Msg.KnightPhase:if(!host)ReadKnightPhase(r);break;
            case Msg.Anchor:ReadAnchor(r);break;
            case Msg.MoveChoice:if(!host)ReadMoveChoice(r);break;
            case Msg.Cue:ReadCue(r);break;
            case Msg.Impact:if(!host)ReadImpact(r);break;
            case Msg.Video:ReadVideo(r);break;
            case Msg.Stag:if(host)ReadStag(r);break;
            case Msg.Movie:if(!host)ReadMovie(r);break;
            case Msg.Level:if(!host)ReadLevel(r,false);break;
            case Msg.Change:if(host)ReadChange(r);break;
            case Msg.Sync:if(!host)ReadProgress(r,false);break;
            case Msg.Bench:ReadBench(r);break;
            case Msg.Route:if(!host)ReadRoute(r);break;
            case Msg.Room:if(!host)ReadRoom(r);break;
            case Msg.Travel:if(host)ReadTravel(r);break;
            case Msg.Down:ReadDown(r);break;
            case Msg.Revive:if(!host)ReadRevive(r);break;
            case Msg.Wipe:if(!host)ReadWipe(r);break;
            case Msg.Strike:if(host)ReadStrike(r);break;
            case Msg.Foe:if(!host)ReadFoe(r,false);break;
            case Msg.End:if(!host)ReadFoe(r,true);break;
            case Msg.Coin:ReadCoin(r);break;
        }
    }
}
