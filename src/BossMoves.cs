using System;
using System.IO;
using System.Collections.Generic;
using HutongGames.PlayMaker;
namespace KnightTogether;
public partial class CoopPlugin
{
    // Match only the branches that select attacks. Transitions for defeat,
    // impacts, collisions, stun, rewards and scene logic always remain native.
    enum Choice:byte { None,Armour,Jump,HornetA,HornetB,FirstLord,FirstDir,Pair,PairDir,Soul,Spinner,Charge,S1Dir,S2Dir,Phase1,Phase2,Phase3,Phase4,Tele1,Tele2 }
    sealed class Turn
    {
        public Fsm waiting;
        public FsmState source;
        public FsmTransition fallback;
        public float since,at;
        public int index=-1;
    }
    readonly Dictionary<Choice,Turn> turns=new();
    static Choice Branch(Fsm f)
    {
        string s=f.ActiveStateName;
        return s switch{
            "Move Choice" when f.Name=="FalseyControl"=>Choice.Armour,
            "Random" when f.Name=="FalseyControl"=>Choice.Jump,
            "Move Choice A" when f.Name=="Control" && f.GameObjectName=="Hornet Boss 1"=>Choice.HornetA,
            "Move Choice B" when f.Name=="Control" && f.GameObjectName=="Hornet Boss 1"=>Choice.HornetB,
            "Attack Choice" when f.Name=="Mantis Lord" && f.GameObjectName=="Mantis Lord"=>Choice.FirstLord,
            "Dash Dir" when f.Name=="Mantis Lord"=>f.GameObjectName switch{
                "Mantis Lord"=>Choice.FirstDir,"Mantis Lord S1"=>Choice.S1Dir,"Mantis Lord S2"=>Choice.S2Dir,_=>Choice.None},
            "Choose Move" when f.Name=="Start" && f.GameObjectName=="Battle Sub"=>Choice.Pair,
            "D Dash Dir" when f.Name=="Start" && f.GameObjectName=="Battle Sub"=>Choice.PairDir,
            "Attack Choice" when f.Name=="Mage Lord"=>Choice.Soul,
            "HS Dir" when f.Name=="Mage Lord"=>Choice.Spinner,
            "Charge Dir" when f.Name=="Mage Lord"=>Choice.Charge,
            "Choice P1" or "Choice P2" or "Choice P3" or "Choice P4" or "Tele Choice P1" or "Tele Choice P2 3" when f.Name=="Control" && f.GameObjectName=="Hollow Knight Boss"=>s switch{
                "Choice P1"=>Choice.Phase1, "Choice P2"=>Choice.Phase2, "Choice P3"=>Choice.Phase3,
                "Choice P4"=>Choice.Phase4, "Tele Choice P1"=>Choice.Tele1, _=>Choice.Tele2},
            _=>Choice.None
        };
    }
    Turn NextTurn(Choice id)
    {
        if(!turns.TryGetValue(id,out var t))turns[id]=t=new Turn();
        return t;
    }
    static bool SelectMove(Fsm __instance,ref FsmTransition __0,bool __1,ref bool __result)
    {
        var p=self;
        if(p==null || !p.live || p.wiping || p.roomId<1)return true;
        if(__instance.Name=="King Control" || __instance.Name=="Confirm Control" || __instance.Name=="Item List Control")
            p.CheckAction(__instance,ref __0);
        // Same denominations and same order even with different Unity random
        // seeds. The game's own Large -> Med -> Small chain handles change.
        if(__instance.Name=="grub_reward_geo" && __instance.ActiveState?.Name=="Remaining?" &&
            (__0.ToState=="Med" || __0.ToState=="Small"))GoTo(__instance,ref __0,"Large");
        if(__1 || p.cues.Count==0)return true;
        if(__instance.Name=="Phase Control" && !p.PhaseTransition(__instance,__0.ToState)){__result=true;return false;}
        if(__0.ToState=="Check Hits")p.ChainHit(__instance);
        var id=Branch(__instance);if(id==Choice.None || !SameLevel(__instance.FsmComponent) || Scene!=p.resident)return true;
        var list=__instance.ActiveState.Transitions;
        int n=Array.IndexOf(list,__0);
        if(n<0 || n>20 || __0.ToFsmState==null)return true;
        if(p.host){
            p.Say(Msg.MoveChoice,w=>{w.Write(p.roomId);w.Write((byte)id);w.Write((byte)n);});
            return true;
        }
        var t=p.NextTurn(id);
        if(t.index>=0 && t.index<list.Length && Now-t.at<1.6f){
            if(list[t.index].ToFsmState!=null)__0=list[t.index];
            t.waiting=null;t.index=-1;
            return true;
        }
        if(t.waiting==null || t.source!=__instance.ActiveState){
            t.waiting=__instance;t.source=__instance.ActiveState;t.since=Now;t.fallback=__0;
        }
        __result=true;return false;
    }
    void ReadMoveChoice(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=Scene)return;
        Choice id=(Choice)r.ReadByte();int n=r.ReadByte();
        if(id<=Choice.None || id>Choice.Tele2 || n>20)return;
        var t=NextTurn(id);
        t.index=n;t.at=Now;
    }
    void MoveTick()
    {
        if(host || turns.Count==0)return;
        // A missing or late packet must not freeze a fight. Do not retain
        // choices for a different phase, or override a stun or a dead actor.
        for(Choice id=Choice.Armour;id<=Choice.Tele2;id++){
            if(!turns.TryGetValue(id,out var t) || t.waiting==null)continue;
            var f=t.waiting;
            if(!f.FsmComponent || !f.FsmComponent.isActiveAndEnabled || f.ActiveState!=t.source || f.IsSwitchingState || Branch(f)!=id){
                t.waiting=null;t.index=-1;continue;
            }
            var options=t.source.Transitions;
            bool ready=t.index>=0 && t.index<options.Length && Now-t.at<1.6f;
            if(!ready && Now-t.since<.8f)continue;
            var step=ready && options[t.index].ToFsmState!=null?options[t.index]:t.fallback;
            t.waiting=null;t.index=-1;
            if(step?.ToFsmState!=null)f.SwitchState(step.ToFsmState);
        }
    }
    void ReleaseTurns()
    {
        // Resume a pending native choice if the lobby is closed mid-fight.
        var old=new List<Turn>(turns.Values);turns.Clear();
        foreach(var t in old){
            var f=t.waiting;
            if(f!=null && f.FsmComponent && f.FsmComponent.isActiveAndEnabled && f.ActiveState==t.source && t.fallback?.ToFsmState!=null)
                f.SwitchState(t.fallback.ToFsmState);
        }
    }
}
