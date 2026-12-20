using System;
using System.IO;
using HutongGames.PlayMaker;
using UnityEngine;
namespace KnightTogether;
public partial class CoopPlugin
{
    const string CoreRoom="Room_Final_Boss_Core";
    static bool IsKnight(HealthManager f)=>f && f.name=="Hollow Knight Boss" && Scene==CoreRoom;
    // The Hollow Knight uses the same HealthManager through the false death
    // and the extra health pool. ZERO HP alone does not advance Phase Control.
    static void CheckPhase(HealthManager f)
    {
        foreach(var machine in f.GetComponents<PlayMakerFSM>()){
            if(machine.isActiveAndEnabled && machine.FsmName=="Phase Control"){
                machine.SendEvent("TOOK DAMAGE");
                return;
            }
        }
    }

    // A health update can reach a client in the same frame as the hit,
    // before PlayMaker has finished its delayed threshold check. Let only
    // the host decide these transitions. Execute the local game's states.
    static readonly string[] steps={"","Set Phase 2","Set Phase 3","HK DECLINE 2","HK DECLINE 3","Set Phase 4","Waiting for Hornet Scene","Die"};
    PlayMakerFSM phaseControl;
    struct PhaseStep { public int step,hp; public Vector3 pos; }
    readonly System.Collections.Generic.Queue<PhaseStep> phaseSteps=new();
    int lastStep;
    bool PhaseTransition(Fsm f,string next)
    {
        if(f.GameObjectName!="Hollow Knight Boss" || Scene!=CoreRoom || resident!=Scene || !SameLevel(f.FsmComponent))return true;
        if(!host)return !(next.StartsWith("Pause ",StringComparison.Ordinal) && (f.ActiveStateName.StartsWith("Idle ",StringComparison.Ordinal) || f.ActiveStateName.StartsWith("Music Idle ",StringComparison.Ordinal)));
        int n=Array.IndexOf(steps,next);
        var actor=f.FsmComponent.GetComponent<HealthManager>();
        if(n>0 && actor){
            Say(Msg.KnightPhase,w=>{w.Write(roomId);w.Write((byte)n);w.Write(actor.hp);Point(w,actor.transform.position);});
            Modding.Logger.Log("Knight phase "+next+" at "+actor.hp);
        }
        return true;
    }
    void ReadKnightPhase(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=CoreRoom || Scene!=resident)return;
        int n=r.ReadByte(),hp=r.ReadInt32();var pos=Point(r);
        if(n<=0 || n>=steps.Length || hp < -50 || hp>2000 || !Good(pos) || phaseSteps.Count>=12)return;
        Discover();
        phaseSteps.Enqueue(new PhaseStep{step=n,hp=hp,pos=pos});
    }
    void PlayPhase()
    {
        if(host || phaseSteps.Count==0 || !phaseControl || !phaseControl.isActiveAndEnabled || phaseControl.Fsm.IsSwitchingState)return;
        var q=phaseSteps.Dequeue();
        if(q.step==lastStep || lastStep==7)return;
        var actor=phaseControl.GetComponent<HealthManager>();
        if(!actor || actor.isDead)return;
        lastStep=q.step;
        if(q.step==7 && q.pos.x>0 && q.pos.x<100 && q.pos.y>0 && q.pos.y<65){
            var v=q.pos;v.z=actor.transform.position.z;actor.transform.position=v;
        }
        actor.hp=q.hp;
        phaseControl.Fsm.SetState(steps[q.step]);
        Modding.Logger.Log("Knight phase accepted "+steps[q.step]+" at "+q.hp);
        if(actor && actors.TryGetValue(actor,out var mob) && mob.hp!=q.hp && !mob.gone && q.step!=7)
            actor.hp=mob.hp;
    }

    // Each player counts only their own accepted hits on a chain. A new
    // cumulative count can never duplicate an earlier packet. Only use the
    // scene's own HIT transition, even when both hit the same base at once.
    sealed class Chain
    {
        public PlayMakerFSM anchor;
        public int mine,theirs,played;
    }
    readonly Chain[] chains={new(),new(),new(),new()};
    bool playingHit;
    static int AnchorId(string name)=>name switch{
        "hollow_knight_chain_base"=>0,
        "hollow_knight_chain_base 2"=>1,
        "hollow_knight_chain_base 3"=>2,
        "hollow_knight_chain_base 4"=>3,
        _=>-1
    };
    void ClearChains()
    {
        phaseSteps.Clear();phaseControl=null;lastStep=0;
        foreach(var q in chains){q.anchor=null;q.mine=q.theirs=q.played=0;}
        playingHit=false;
    }
    void ChainHit(Fsm f)
    {
        if(playingHit || f.Name!="Control" || f.ActiveStateName!="Idle")return;
        int id=AnchorId(f.GameObjectName);
        if(id<0 || Scene!=CoreRoom || resident!=Scene || !SameLevel(f.FsmComponent))return;
        var q=chains[id];
        if(q.mine>=4)return;
        q.mine++;
        Say(Msg.Anchor,w=>{w.Write(roomId);w.Write((byte)id);w.Write((byte)q.mine);});
    }
    void ReadAnchor(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=CoreRoom || Scene!=resident)return;
        int id=r.ReadByte(),count=r.ReadByte();
        if(id>=chains.Length || count>4)return;
        Discover();
        chains[id].theirs=Math.Max(count,chains[id].theirs);
    }
    void PlayChains()
    {
        foreach(var q in chains){
            var f=q.anchor;
            if(q.played>=q.theirs || !f || !f.isActiveAndEnabled || f.ActiveStateName!="Idle")continue;
            var hits=f.FsmVariables.FindFsmInt("Hits");
            if(hits==null || hits.Value<=0 || q.mine+q.played>=4)continue;
            q.played++;
            playingHit=true;
            try{f.SendEvent("HIT");}finally{playingHit=false;}
        }
    }
    static bool Absorbing(string state)=>state=="Suck Pause" || state=="Set Knight Focus" || state=="Sucking" || state=="Suck Flashing" || state=="Ramp Up" || state=="Chain Break";
    void CancelAbsorb(Cue v)
    {
        if(v.machine && v.machine.isActiveAndEnabled && Absorbing(v.state))v.machine.SendEvent("DREAM FOCUS END");
        v.requested=v.started=v.finished=false;
        v.received=v.attempt=v.startedAt=0;
    }
}
