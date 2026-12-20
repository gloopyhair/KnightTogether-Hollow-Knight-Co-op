using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace KnightTogether;
public partial class CoopPlugin
{
    // Commands are identifiers of known events, never PlayMaker state names
    // or events supplied by the peer. Each game plays its original sequence.
    enum Beat:byte { None,FalseKnight,Hornet,Mantis,Soul,Floor,Spell,Dreamers,Fountain,Unchain,Absorb }
    sealed class Cue
    {
        public PlayMakerFSM machine;
        public bool started,requested,finished,remoteEnd,placed;
        public float received,attempt,startedAt;
        public Vector3 start,end;
        public string state=>machine && machine.isActiveAndEnabled?machine.ActiveStateName:"";
    }
    readonly Dictionary<Beat,Cue> cues=new();
    readonly List<PlayMakerFSM> treasures=new();
    string cueRoom="";
    float discoverAt,cleanAt;
    bool InEncounter()
    {
        foreach(var kv in cues){
            var v=kv.Value;
            if((v.requested && !v.started || v.started && !v.finished) && kv.Key!=Beat.FalseKnight)return true;
        }
        return false;
    }
    static bool OwnMovie=>Scene=="Ruins1_27";
    static bool Compatible(Beat key)=>Scene switch{
        CoreRoom=>key==Beat.Unchain || key==Beat.Absorb,
        "Crossroads_10"=>key==Beat.FalseKnight,
        "Fungus1_04"=>key==Beat.Hornet || key==Beat.Dreamers,
        "Ruins1_27"=>key==Beat.Fountain,
        "Fungus2_15"=>key==Beat.Mantis,
        "Ruins1_24"=>key==Beat.Soul || key==Beat.Floor || key==Beat.Spell,
        _=>false
    };
    static Beat Identify(PlayMakerFSM f)
    {
        return (f.name,f.FsmName) switch{
            ("Boss Control","Battle Start")=>Beat.Unchain,
            ("Boss Corpse","Corpse")=>Beat.Absorb,
            ("Battle Scene","Battle Control")=>Beat.FalseKnight,
            ("Hornet Infected Knight Encounter","Encounter")=>Beat.Hornet,
            ("Challenge Prompt","Challenge Start")=>Beat.Mantis,
            ("Mage Lord","Mage Lord")=>Beat.Soul,
            ("Quake Fake","Quake Fake")=>Beat.Floor,
            ("Quake Item","Quake")=>Beat.Spell,
            ("Dreamer Scene 1","Control")=>Beat.Dreamers,
            ("Hornet Fountain Encounter","Control")=>Beat.Fountain,
            _=>Beat.None
        };
    }
    static bool Begun(Beat key,string s)
    {
        if(string.IsNullOrEmpty(s))return false;
        return key switch{
            Beat.Unchain=>s=="Free Pause" || s=="Struggle" || s=="Break Antic" || s=="Break" || s=="Fall" || s=="Revisit",
            Beat.Absorb=>Absorbing(s),
            Beat.FalseKnight=>s=="Start" || s=="Pause" || s=="Activate" || s=="Kill Zombies",
            Beat.Hornet=>s=="Point" || s=="Box Up" || s=="Dialogue" || s=="Attacked" || s=="Leap Antic",
            Beat.Mantis=>s=="Take Control" || s=="Challenge Audio" || s=="Send Challenge" || s=="Set Facing" || s=="Challenge",
            Beat.Soul=>s!="Init" && s!="Sleep" && s!="Inert" && s!="Destroy",
            Beat.Floor or Beat.Spell=>s=="Get" || s=="Check Superdashing",
            Beat.Dreamers or Beat.Fountain=>s=="Take Control" || s=="Blast" || s=="Fade Out" || s=="Cinematic" || s=="Position" || s=="Hero Fall" || s=="Land" || s=="Box Up" || s=="Convo 1" || s=="Scene Blanker",
            _=>false
        };
    }
    void ClearCues()
    {
        ClearChains();cues.Clear();treasures.Clear();cueRoom="";discoverAt=cleanAt=0;
    }
    void Discover()
    {
        if(cueRoom!=Scene){
            ClearCues();cueRoom=Scene;
            for(var k=Beat.FalseKnight;k<=Beat.Absorb;k++)if(Compatible(k))cues.Add(k,new Cue());
        }
        if(Now<discoverAt || cues.Count==0)return;
        discoverAt=Now+.75f;
        treasures.Clear();
        foreach(var f in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
            if(!f || !SameLevel(f))continue;
            if(cueRoom==CoreRoom && f.FsmName=="Phase Control" && f.name=="Hollow Knight Boss")phaseControl=f;
            if(cueRoom==CoreRoom && f.FsmName=="Control"){
                int id=AnchorId(f.name);
                if(id>=0)chains[id].anchor=f;
            }
            if(f.FsmName=="Shiny Control" && f.isActiveAndEnabled)treasures.Add(f);
            if(cues.TryGetValue(Identify(f),out var cue) && (!cue.machine || !cue.machine.isActiveAndEnabled))cue.machine=f;
        }
    }
    void ReadCue(BinaryReader r)
    {
        int room=r.ReadInt32();Beat id=(Beat)r.ReadByte();bool end=r.ReadBoolean();Vector3 pos=Point(r);
        if(room!=roomId || wiping || resident!=Scene || !Compatible(id) || !Good(pos) || pos.y< -100)return;
        Discover();
        if(!cues.TryGetValue(id,out var cue))return;
        if(end){
            if(id==Beat.Absorb){CancelAbsorb(cue);return;}
            if(!host){cue.remoteEnd=true;cue.end=pos;}
            return;
        }
        if(cue.requested || cue.started)return;
        cue.requested=true;cue.received=Now;cue.start=pos;
    }
    void SendCue(Beat id,bool end)
    {
        Say(Msg.Cue,w=>{w.Write(roomId);w.Write((byte)id);w.Write(end);Point(w,Here);});
    }
    void Activate(Beat k,Cue v,string state)
    {
        if(v.attempt>0 || !Settled || !Hero.CanInput() || Hero.controlReqlinquished)return;
        bool ready=k switch{
            Beat.FalseKnight=>state=="Detect",
            Beat.Soul=>state=="Sleep",
            Beat.Absorb=>state=="Idle" || state=="Away",
            Beat.Mantis=>state=="Idle 2" || state=="In Range" || state=="Can Talk Bool?",
            _=>state=="Idle"
        };
        if(!ready)return;
        v.attempt=Now;
        var point=v.start;
        if(k==Beat.Absorb && Mathf.Abs(point.x-v.machine.transform.position.x)>1.5f)
            point.x=v.machine.transform.position.x+.3f;
        Warp(point);
        // Give the native trigger a physics step before using its fallback.
    }
    static void NativeTrigger(Beat k,Cue v,string state)
    {
        if(!v.machine || !v.machine.isActiveAndEnabled)return;
        if(k==Beat.Absorb && state=="Away"){
            v.machine.SendEvent("CLOSE");v.attempt=Now;return;
        }
        string evt=(k,state) switch{
            (Beat.Absorb,"Idle")=>"DREAM FOCUS START",
            (Beat.FalseKnight,"Detect")=>"START",
            (Beat.Hornet,"Idle")=>"START",
            (Beat.Soul,"Sleep")=>"WAKE",
            (Beat.Mantis,"In Range")=>"UP PRESSED",
            (Beat.Floor or Beat.Spell,"Idle")=>"GOT",
            (Beat.Dreamers or Beat.Fountain,"Idle")=>"ENTER",
            _=>null
        };
        if(evt!=null){v.machine.SendEvent(evt);v.attempt=float.PositiveInfinity;}
    }
    void StoryTick()
    {
        if(GM==null || Hero==null || wiping || down || Scene!=resident || roomId==0 || travelling)return;
        Discover();
        if(cues.Count==0)return;
        if(Scene==CoreRoom){PlayChains();PlayPhase();}
        foreach(var pair in cues){
            var key=pair.Key;var v=pair.Value;string s=v.state;
            if(!v.started){
                if(Begun(key,s) && Good(Here) && Here.y> -100){
                    v.started=true;v.startedAt=Now;
                    if(!v.requested)SendCue(key,false);
                    Modding.Logger.Log("Encounter "+key+" started at "+Here);
                }else if(v.requested){
                    if(Now-v.received>50){v.requested=false;continue;}
                    Activate(key,v,s);
                    if(v.attempt>0 && Now-v.attempt>.13f)NativeTrigger(key,v,s);
                }
                continue;
            }
            if(key==Beat.Absorb && (s=="Collapse" || s=="Idle" || s=="Away")){
                if(!v.requested)SendCue(key,true);
                CancelAbsorb(v);continue;
            }
            if(!v.finished){
                if(!Settled || Now-v.startedAt<.6f || Hero.controlReqlinquished || !Hero.CanInput())continue;
                bool done=key switch{
                    Beat.Unchain=>s=="Fight Start" || s=="",
                    Beat.Absorb=>s=="To Ending A" || s=="To Ending B",
                    Beat.FalseKnight=>true,
                    Beat.Soul=>Now-v.startedAt>1 && s!="Sleep" && !s.StartsWith("Silhouette") && !s.StartsWith("Roar") && !(v.machine && v.machine.GetComponent<HealthManager>()?.IsInvincible==true),
                    Beat.Hornet=>s=="" || s=="Start Fight" || s=="End" || s=="Destroy" || Data.hornet1Defeated,
                    Beat.Mantis=>Now-v.startedAt>=2 && (s=="" || s=="Send Challenge" || Data.defeatedMantisLords),
                    Beat.Floor=>Hero.cState.onGround && Here.y<20 && Now-v.startedAt>1,
                    Beat.Spell=>Data.quakeLevel>0 && Now-v.startedAt>1,
                    Beat.Dreamers=>Data.dreamerScene1 && (s=="" || s=="End" || s=="Remove Dreamers"),
                    Beat.Fountain=>Data.hornetFountainEncounter && (s=="" || s=="End"),
                    _=>false
                };
                if(!done && Now-v.startedAt<180)continue;
                v.finished=true;
                Modding.Logger.Log("Encounter "+key+" ended at "+Here);
                if(host && (key==Beat.Dreamers || key==Beat.Fountain || key==Beat.Floor || key==Beat.Spell))SendCue(key,true);
            }
            if(!host && v.remoteEnd && !v.placed && Settled && Hero.CanInput()){
                if(Now-v.startedAt<190)Warp(v.end);
                v.placed=true;
            }
        }
        if(Now<cleanAt)return;
        cleanAt=Now+.22f;
        // Already awarded by the other player. Leave an ongoing presentation
        // alone so the game's own control-restoration sequence can finish.
        foreach(var t in treasures){
            if(!t || !t.isActiveAndEnabled || t.ActiveStateName!="Idle")continue;
            string field=t.FsmVariables.FindFsmString("PD Bool Name")?.Value;
            if((field=="hasCityKey" && Data.hasCityKey) || (field=="hasDash" && Data.hasDash))t.gameObject.SetActive(false);
        }
    }
}
