using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace KnightTogether;
public partial class CoopPlugin
{
    bool down,otherDown,wiping,benchDirty,oldPause,oldImmune,oldBox,oldDraw,oldSim;
    int round;
    float reviveAt,otherAt,wipeTime;
    string LifeText=>wiping?"Возвращаемся к контрольной точке":otherDown?"Оба рыцаря пали":
        Now>=reviveAt?"Ожидание напарника…":"Возрождение рядом с другом через "+Mathf.CeilToInt(reviveAt-Now)+" с";
    static void Benched(){if(self!=null && self.live && !self.wiping)self.benchDirty=true;}
    void WriteBench(BinaryWriter w)
    {
        w.Write(Data.respawnScene??"");w.Write(Data.respawnMarkerName??"");
        w.Write(Data.respawnType);w.Write(Data.respawnFacingRight);
    }
    void ReadBench(BinaryReader r,bool force=false)
    {
        string room=Name(r),marker=Name(r);int type=r.ReadInt32();bool right=r.ReadBoolean();
        if(!RoomName(room) || marker=="" || type<0 || type>10)return;
        if(host && !force && (room!=Scene || wiping || otherDown))return;
        Data.respawnScene=room;Data.respawnMarkerName=marker;Data.respawnType=type;Data.respawnFacingRight=right;
        if(host)benchDirty=true;
    }
    static IEnumerator Empty(){yield break;}
    static bool FullDeath(HeroController __instance,ref IEnumerator __result)
    {
        if(self==null || !self.live || Hero!=__instance || Data.permadeathMode!=0 || BossSequenceController.IsInSequence)return true;
        string zone=GM.GetCurrentMapZone();
        if(zone=="DREAM_WORLD" || zone=="GODS_GLORY")return true;
        __result=Empty();
        if(!self.down && !self.wiping)self.Fall();
        return false;
    }
    void Fall()
    {
        ProgressTick(true);
        var body=Hero.GetComponent<Rigidbody2D>();
        var render=Hero.GetComponent<MeshRenderer>();
        oldImmune=Data.isInvincible;oldPause=Data.disablePause;oldBox=HeroBox.inactive;oldSim=body.simulated;oldDraw=true;
        down=true;reviveAt=Now+30;
        Hero.RelinquishControl();Hero.StopAnimationControl();Hero.AffectedByGravity(false);
        Hero.cState.dead=true;HeroBox.inactive=true;Data.disablePause=true;Data.isInvincible=true;
        body.linearVelocity=Vector2.zero;body.simulated=false;render.enabled=false;
        Say(Msg.Down,w=>w.Write(round));
        Modding.Logger.Log("Full death. Waiting for partner");
    }
    void ReleaseBody(bool heal)
    {
        if(Hero==null)return;
        down=false;
        Hero.GetComponent<Rigidbody2D>().simulated=oldSim;
        Hero.GetComponent<MeshRenderer>().enabled=oldDraw;
        Hero.ResetState();Hero.cState.dead=false;HeroBox.inactive=oldBox;
        Data.disablePause=oldPause;Data.isInvincible=oldImmune;
        if(heal)Hero.MaxHealth();
        Hero.AffectedByGravity(true);Hero.StartAnimationControl();Hero.RegainControl();Hero.AcceptInput();
    }
    void ReadDown(BinaryReader r)
    {
        if(r.ReadInt32()!=round || wiping || otherDown)return;
        otherDown=true;otherAt=Now+30;
    }
    void Revive(Vector3 p)
    {
        Warp(p);ReleaseBody(true);Warp(p);
        Modding.ReflectionHelper.CallMethod<HeroController>(Hero,"StartInvulnerable",Hero.INVUL_TIME);
        Notice("Вы снова в строю");Modding.Logger.Log("Revived at partner "+p);
    }
    void ReadRevive(BinaryReader r)
    {
        if(r.ReadInt32()!=round)return;
        bool fallenHost=r.ReadBoolean();string s=Name(r),door=Name(r);Vector3 p=Point(r);
        if(fallenHost){otherDown=false;return;}
        if(!down)return;
        if(s==Scene && Settled)Revive(p);
        else{
            ReleaseBody(true);
            target=s;gate=door;alignFrom=Now;place=true;destination=p;direct=false;
        }
    }
    void ReadWipe(BinaryReader r)
    {
        int next=r.ReadInt32();if(next!=round+1)return;
        ReadBench(r,true);Wipe();
    }
    void Wipe()
    {
        wiping=true;round++;wipeTime=Now;otherDown=false;otherReady=false;
        if(down)ReleaseBody(true);
        target="";place=travelling=direct=benchDirty=false;
        ClearCombat();resident="";
        Modding.Logger.Log("Respawn at "+Data.respawnScene+"/"+Data.respawnMarkerName);
        GM.ResetSemiPersistentItems();GM.ReadyForRespawn(false);
        Notice("Оба рыцаря пали    •    Возвращаемся к контрольной точке");
    }
    void LifeTick()
    {
        if(wiping){
            if(Now-wipeTime>1 && Settled){wiping=false;sendRoom=host;retryRoom=Now+.25f;}
            return;
        }
        if(!host || Hero==null)return;
        if(down && otherDown){
            Say(Msg.Wipe,w=>{w.Write(round+1);WriteBench(w);});
            Wipe();return;
        }
        if(down && Now>=reviveAt && otherReady && Now-otherTime<1 && RoomName(otherScene)){
            Say(Msg.Revive,w=>{w.Write(round);w.Write(true);w.Write(otherScene);w.Write("");Point(w,otherPos);});
            if(otherScene==Scene)Revive(otherPos);
            else{
                ReleaseBody(true);target=otherScene;gate=otherGate;alignFrom=Now;place=true;destination=otherPos;
                retryRoom=Now+2;Follow();
            }
        }
        if(otherDown && Now>=otherAt && Settled && Data.health>0){
            Say(Msg.Revive,w=>{w.Write(round);w.Write(false);w.Write(Scene);w.Write(GM.entryGateName??"");Point(w,Here);});
            otherDown=false;
        }
    }
    void ResetLife()
    {
        down=otherDown=wiping=benchDirty=false;round=0;reviveAt=otherAt=wipeTime=0;
    }
}
