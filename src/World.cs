using System;
using System.IO;
using UnityEngine;
using Scenes=UnityEngine.SceneManagement.SceneManager;
using Zone=UnityEngine.SceneManagement.Scene;
namespace KnightTogether;
public partial class CoopPlugin
{
    GameObject avatar;
    tk2dSprite mirror;
    Vector3 otherPos;
    string otherGate="",otherScene="",target="",gate="",resident="",entry="";
    float otherScale=1,otherTime,retryRoom,travelAfter,alignFrom;
    int otherSprite,roomId,otherRoom;
    float echoTime,transit=.025f;
    bool otherReady,wasMovie,sendRoom,place,travelling,direct,applyingRoute;
    Vector3 destination;
    static Vector3 Here=>Hero.transform.position;
    static bool Good(Vector3 p)=>Mathf.Abs(p.x)<10000 && Mathf.Abs(p.y)<10000;
    static bool RoomName(string s)=>!string.IsNullOrEmpty(s) && !s.Contains("/") && !s.Contains("\\") &&
        !s.StartsWith("Menu") && s!="Pre_Menu_Intro" && s!="Quit_To_Menu" && Application.CanStreamedLevelBeLoaded(s);
    static bool Settled=>Play && !Movie && !Hero.cState.transitioning && !Hero.cState.hazardDeath && Good(Here);
    bool Beside=>otherReady && otherScene==Scene && otherRoom==roomId && Now-otherTime<2 && !otherDown;
    void WriteMove(BinaryWriter w)
    {
        w.Write(++sentMove);w.Write(Now);
        // Echo the sender's clock and subtract the turnaround time here.
        // No wall-clock synchronization is needed for the round-trip sample.
        w.Write(echoTime>0?echoTime+Mathf.Max(0,Now-otherTime):0f);
        w.Write(Scene??"");w.Write(roomId);
        bool show=(Settled || (LocalMenu && Hero && resident==Scene && !Movie)) && !down && !travelling;
        w.Write(show);
        if(!show)return;
        var sprite=Hero.GetComponent<tk2dSprite>();
        w.Write(GM.entryGateName??"");Point(w,Here);w.Write(sprite==null?0:sprite.spriteId);
        w.Write(Hero.transform.localScale.x<0);
        WriteSpirits(w);
        if(host)WritePositions(w);
    }
    void ReadMove(BinaryReader r)
    {
        int seq=r.ReadInt32();if(seq<=receivedMove)return;
        float sent=r.ReadSingle(),echo=r.ReadSingle(),oneWay=(Now-echo)*.5f;
        echoTime=sent>0 && sent<float.MaxValue?sent:0;
        if(echo>0 && oneWay>=0 && oneWay<.5f)transit=Mathf.Lerp(transit,Mathf.Min(.1f,oneWay),.13f);
        receivedMove=seq;otherScene=Name(r);otherRoom=r.ReadInt32();otherReady=r.ReadBoolean();otherTime=Now;
        if(!otherReady){if(specters.Count>0)ClearSpecters();return;}
        otherGate=Name(r);otherPos=Point(r);otherSprite=r.ReadInt32();otherScale=r.ReadBoolean()?-1:1;
        if(!Beside || (!Play && !LocalMenu))return;
        ReadSpirits(r,seq);
        if(!host && Play)ReadPositions(r);
    }
    void DrawFriend()
    {
        if(!Beside || (!Play && !LocalMenu) || Movie || travelling){
            if(specters.Count>0)ClearSpecters();
            if(avatar!=null && avatar.activeSelf)avatar.SetActive(false);
            return;
        }
        var src=Hero.GetComponent<tk2dSprite>();
        if(!src || src.Collection==null)return;
        int id=otherSprite;
        if(id<0 || id>=src.Collection.spriteDefinitions.Length || src.Collection.spriteDefinitions[id]==null)id=src.spriteId;
        if(!avatar){
            avatar=new GameObject("Knight Together - partner");
            avatar.layer=Hero.gameObject.layer;
            avatar.AddComponent<MeshFilter>();
            var renderer=avatar.AddComponent<MeshRenderer>();
            var local=Hero.GetComponent<MeshRenderer>();
            renderer.sortingLayerID=local.sortingLayerID;renderer.sortingOrder=local.sortingOrder+1;
            mirror=avatar.AddComponent<tk2dSprite>();
            mirror.SetSprite(src.Collection,id);
            avatar.transform.position=otherPos;
        }
        if(!avatar.activeSelf)avatar.SetActive(true);
        if(mirror.spriteId!=id || mirror.Collection!=src.Collection)mirror.SetSprite(src.Collection,id);
        mirror.color=new Color(.44f,.92f,1,.93f);
        var scale=Hero.transform.localScale;
        scale.x=Mathf.Abs(scale.x)*otherScale;avatar.transform.localScale=scale;
        Vector3 p=otherPos;p.z=Here.z-.015f;
        avatar.transform.position=Vector3.Distance(p,avatar.transform.position)>5?p:Vector3.Lerp(avatar.transform.position,p,1-Mathf.Exp(-Time.unscaledDeltaTime*23));
    }
    static void Warp(Vector3 p)
    {
        if(!Good(p) || Hero==null)return;
        p.z=Here.z;
        var body=Hero.GetComponent<Rigidbody2D>();
        body.linearVelocity=Vector2.zero;body.position=p;Hero.transform.position=p;
    }
    static void Leaving(GameManager.SceneLoadInfo __0)
    {
        if(self==null || !self.live || self.applyingRoute || self.wiping || __0==null)return;
        self.Route(__0.SceneName,__0.EntryGateName??"",false);
    }
    static bool FilmScene(string s)=>s.StartsWith("Cinematic_") || s.Contains("Cutscene") || s=="Opening_Sequence";
    static void DirectLoad(string __0)
    {
        if(self==null || !self.live || self.applyingRoute || self.wiping)return;
        if(self.host)self.Route(__0,GM.entryGateName??"",true);
        else if(__0=="Cinematic_Stag_travel" && !self.travelling && !self.down && !self.otherDown && RoomName(Data.nextScene))
            self.Say(Msg.Stag,w=>{w.Write(self.roomId);w.Write(Data.nextScene);w.Write(Data.stagPosition);});
    }
    void Route(string to,string door,bool immediate)
    {
        if(!RoomName(to) || down)return;
        // The game preloads a station at the beginning of StagTravel. Forwarding
        // that request would cause the other client to skip its own video.
        if(Movie && !FilmScene(to))return;
        if(!host){
            if(!travelling && !place && !Movie && Scene==resident)
                Say(Msg.Travel,w=>{w.Write(roomId);w.Write(to);w.Write(door);});
            travelAfter=Now+1;
            return;
        }
        Say(Msg.Route,w=>{w.Write(to);w.Write(door);w.Write(immediate);w.Write(Data.nextScene??"");w.Write(Data.stagPosition);});
        sendRoom=true;retryRoom=Now+.5f;
    }
    void ReadStag(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !Settled || otherDown || down || wiping || sendRoom)return;
        string to=Name(r);int stop=r.ReadInt32();
        if(!RoomName(to) || stop< -1 || stop>20)return;
        Data.nextScene=to;Data.stagPosition=stop;
        GM.ChangeToScene("Cinematic_Stag_travel","",0);
    }
    void ReadTravel(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !Settled || down || wiping || sendRoom)return;
        string to=Name(r),door=Name(r);
        foreach(var t in TransitionPoint.TransitionPoints){
            if(t && SameLevel(t) && t.targetScene==to && t.entryPoint==door && RoomName(to)){
                GM.BeginSceneTransition(new GameManager.SceneLoadInfo{SceneName=to,EntryGateName=door,EntryDelay=t.entryDelay,Visualization=t.sceneLoadVisualization});
                return;
            }
        }
        SendRoom();
    }
    void ReadRoute(BinaryReader r)
    {
        string to=Name(r),door=Name(r);bool fast=r.ReadBoolean();string then=Name(r);int stop=r.ReadInt32();
        if(!RoomName(to) || wiping || Movie || (FilmScene(target) && !FilmScene(to)))return;
        if(to==Scene)return;
        if(to=="Cinematic_Stag_travel"){
            if(!RoomName(then) || stop< -1 || stop>20)return;
            Data.nextScene=then;Data.stagPosition=stop;
        }
        Modding.Logger.Log("Follow "+to+" via "+door);
        target=to;gate=door;direct=fast;place=false;travelAfter=0;
    }
    void SendRoom()
    {
        if(!Settled || down || wiping){sendRoom=true;return;}
        if(resident!=Scene){resident=Scene;roomId++;ClearCombat();}
        entry=GM.entryGateName??"";
        Say(Msg.Room,w=>{w.Write(roomId);w.Write(Scene);w.Write(entry);Point(w,Here);});
        sendRoom=false;retryRoom=Now+3;
    }
    void ReadRoom(BinaryReader r)
    {
        int id=r.ReadInt32();string s=Name(r),door=Name(r);var p=Point(r);
        if(!RoomName(s) || id<roomId)return;
        if(id!=roomId)ClearCombat();
        roomId=id;resident=s;entry=door;
        if(wiping)return;
        alignFrom=Now;
        destination=p;place=true;target=s;gate=door;direct=false;
    }
    void SceneChanged(Zone from,Zone to)
    {
        if(!live)return;
        ClearScenery();
        Modding.Logger.Log("Scene "+from.name+" -> "+to.name);
        if(target==to.name && FilmScene(target)){target="";direct=place=false;}
        ClearCues();
        if(host || to.name!=resident)ClearCombat();
        otherReady=false;alignFrom=Now;
        if(host){resident="";sendRoom=true;retryRoom=Now+.15f;}
        travelling=false;travelAfter=Now+.22f;
    }
    void Follow()
    {
        if(target=="" || travelling || wiping || down || Now<travelAfter || Movie || !Play)return;
        if(target!=Scene){
            if(!RoomName(target))return;
            travelling=applyingRoute=true;travelAfter=Now+2;
            try{
                if(direct){
                    if(target=="Cinematic_Stag_travel" || (gate!="" && !target.StartsWith("Cinematic_") && !target.Contains("Cutscene")))GM.ChangeToScene(target,gate,0);
                    else GM.LoadScene(target);
                }
                else GM.BeginSceneTransition(new GameManager.SceneLoadInfo{SceneName=target,EntryGateName=string.IsNullOrEmpty(gate)?"left1":gate});
            }finally{applyingRoute=false;}
        }else if(Settled){
            if(place && (InEncounter() || Movie))return;
            if(place && (!Hero.CanInput() || Hero.controlReqlinquished) && Now-alignFrom<1.6f)return;
            if(place)Warp(destination);
            place=false;target="";direct=false;
        }
    }
    void WorldTick()
    {
        if(GM==null)return;
        bool movie=Movie;
        if(!wasMovie && movie && host && !OwnMovie && !InEncounter() && !FilmScene(Scene) && Hero!=null && Good(Here)){
            Say(Msg.Movie,w=>{w.Write(roomId);Point(w,Here);});
        }
        if(wasMovie && !movie && host && !OwnMovie && !InEncounter()){sendRoom=true;alignFrom=Now;retryRoom=Now+.2f;}
        wasMovie=movie;
        if(host && Settled && !wiping && !down && !travelling && !place && Now>=retryRoom){
            if((Hero.CanInput() || Now-alignFrom>1.6f) && (sendRoom || resident!=Scene || (otherReady && otherScene!=Scene && Now-otherTime<1)))SendRoom();
        }
        if(!host || place)Follow();
        if(benchDirty && !wiping && !down && Settled){Say(Msg.Bench,WriteBench);benchDirty=false;}
        DrawFriend();
    }
    bool replayingVideo;
    static void VideoStarted(CinematicPlayer __instance)
    {
        if(OwnMovie || self==null || !self.live || self.replayingVideo || self.wiping || self.down || !Play)return;
        if(__instance.videoType!=CinematicPlayer.VideoType.InGameVideo || __instance.playTrigger!=CinematicPlayer.MovieTrigger.MANUAL_TRIGGER)return;
        self.Say(Msg.Video,w=>{w.Write(self.roomId);w.Write(MobKey(__instance.transform));});
    }
    void ReadVideo(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !Settled || down || wiping || resident!=Scene)return;
        string key=Name(r);
        foreach(var player in UnityEngine.Object.FindObjectsByType<CinematicPlayer>(FindObjectsSortMode.None)){
            if(!SameLevel(player) || player.videoType!=CinematicPlayer.VideoType.InGameVideo || player.playTrigger!=CinematicPlayer.MovieTrigger.MANUAL_TRIGGER || MobKey(player.transform)!=key)continue;
            replayingVideo=true;
            try{player.TriggerStartVideo();}finally{replayingVideo=false;}
            return;
        }
    }
    void ReadMovie(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !Settled || down || wiping || travelling || Scene!=resident)return;
        var pos=Point(r);
        if(Good(pos) && pos.y>-100 && Vector2.Distance(pos,Here)>1)Warp(pos);
    }
    void ClearWorld()
    {
        ClearScenery();ClearCues();
        if(avatar)Destroy(avatar);
        avatar=null;mirror=null;roomId=otherRoom=0;otherTime=retryRoom=travelAfter=0;
        echoTime=0;transit=.025f;
        wasMovie=otherReady=sendRoom=place=travelling=direct=applyingRoute=false;
        otherScene=target=gate=resident=entry="";
    }
}
