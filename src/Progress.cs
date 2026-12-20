using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace KnightTogether;
public partial class CoopPlugin
{
    // Only durable inventory data passes through this table. Never share health,
    // blue masks, current soul, equipment slots in use or input/animation flags.
    sealed class Stat
    {
        public FieldInfo field;
        public bool flag,merge,delta,identity;
        public int cap;
        // Mask fragments can grant another mask to each player. Base capacity
        // before joining, like current health, never goes over the wire.
        public int Read()=>field.Name=="stagPosition"?Data.stagPosition+1:field.Name=="maxHealthBase"?Math.Max(0,Data.maxHealthBase-self.initialMasks):flag?((bool)field.GetValue(Data)?1:0):(int)field.GetValue(Data);
        public void Set(int n){if(field.Name=="stagPosition")Data.stagPosition=n-1;else if(flag)field.SetValue(Data,n!=0);else field.SetValue(Data,n);}
    }
    readonly List<Stat> fields=new();
    static HashSet<string> Keys(string s)=>new HashSet<string>(s.Split(' '));
    void PrepareFields()
    {
        var skills=Keys("hasSpell hasNailArt hasCyclone hasDashSlash hasUpwardSlash hasAllNailArts hasDreamNail hasDreamGate dreamNailUpgraded hasDash hasWalljump hasSuperDash hasShadowDash hasAcidArmour hasDoubleJump canDash canBackDash canWallJump canSuperDash canShadowDash honedNail nailSmithUpgrades nailDamage fireballLevel screamLevel quakeLevel");
        var amounts=Keys("geo simpleKeys ore rancidEggs trinket1 trinket2 trinket3 trinket4 soldTrinket1 soldTrinket2 soldTrinket3 soldTrinket4 dreamOrbs dreamOrbsSpent");
        var others=Keys("heartPieceCollected vesselFragmentCollected stagPosition fatGrubKing bankerAccountPurchased colosseumBronzeOpened colosseumSilverOpened colosseumGoldOpened queensStationNonDisplay kingsStationNonDisplay tollBenchCity tollBenchQueensGardens tollBenchAbyss cityBridge1 cityBridge2 cityLift1 cityLift2 city2_sewerDoor mineLiftOpened menderDoorOpened bathHouseOpened bathHouseWall deepnest26b_switch oneWayArchive crossroadsMawlekWall whitePalace05_lever abyssGateOpened waterwaysGate shamanPillar brokeMinersWall hornheadVinePlat deepnestWall restingGroundsCryptWall cityGateClosed deepnestBridgeCollapsed waterwaysAcidDrained ruins1_5_tripleDoor blueVineDoor abyssLighthouse jijiDoorUnlocked guardiansDefeated unchainedHollowKnight finalBossDoorUnlocked hornetFountainEncounter hornetCityBridge_completed hornetAbyssEncounter savedByHornet falseKnightWallBroken falseKnightFirstPlop dreamerScene1 charmSlots grimmChildLevel royalCharmState heartPieces vesselFragments MPReserveMax maxHealthBase grubsCollected grubRewards stationsOpened usedWhiteKey gaveSlykey gotSlyCharm gotLurkerKey gotKingFragment gotQueenFragment gotShadeCharm gotGrimmNotch gotBrummsFlame vesselFragmentMax heartPieceMax finalGrubRewardCollected salubraBlessing paidLegEater canOvercharm vesselFragStagNest xunFlowerBroken xunFlowerGiven maskBrokenLurien maskBrokenHegemol maskBrokenMonomon");
        var groups="has gotCharm_ map opened notch slyShell slyVessel slyNotch slySimple slyRancid salubraNotch foundTrinket noTrinket fragile gaveFragile pooedFragile defeated brokenCharm_".Split(' ');
        foreach(var f in typeof(PlayerData).GetFields(BindingFlags.Instance|BindingFlags.Public).OrderBy(f=>f.Name,StringComparer.Ordinal)){
            string n=f.Name;bool flag=f.FieldType==typeof(bool);
            if(!flag && f.FieldType!=typeof(int))continue;
            if(!n.EndsWith("Defeated",StringComparison.Ordinal) && !skills.Contains(n) && !amounts.Contains(n) && !others.Contains(n) && !(flag && groups.Any(prefix=>n.StartsWith(prefix,StringComparison.Ordinal))))continue;
            int cap=flag?1:n=="grubsCollected" || n=="grubRewards"?46:n=="stationsOpened"?16:n=="stagPosition"?21:n=="nailDamage"?21:n=="nailSmithUpgrades"?4:n=="charmSlots"?11:n=="maxHealthBase"?9:n=="MPReserveMax"?99:n=="geo"?9999999:n.EndsWith("Level")?(n=="grimmChildLevel"?5:2):999999;
            fields.Add(new Stat{field=f,flag=flag,cap=cap,merge=skills.Contains(n),delta=amounts.Contains(n),identity=flag && n!="hasCharm" && n!="hasPin" && n!="hasMarker" && n!="hasMap" && (stationNames.Contains(n) || n.StartsWith("gotCharm_") || n.StartsWith("sly") || n.StartsWith("salubra") || n.StartsWith("has") || n.StartsWith("map") || n.StartsWith("notch"))});
        }
        geoSlot=fields.FindIndex(f=>f.field.Name=="geo");
        Check(geoSlot>=0);
    }
    sealed class Change
    {
        public int seq,order=-1;
        public List<(int slot,int before,int after)> data=new();
        public void Write(BinaryWriter w){
            w.Write(seq);w.Write((short)order);w.Write((ushort)data.Count);
            foreach(var e in data){w.Write((ushort)e.slot);w.Write(e.before);w.Write(e.after);}
        }
    }
    int geoSlot,changeId,accepted,initialMasks;
    int[] observed;
    float nextProgress,holdUntil;
    readonly List<Change> pending=new();
    int[] Capture()
    {
        var a=new int[fields.Count];
        for(int i=0;i<a.Length;i++)a[i]=Mathf.Clamp(fields[i].Read(),0,fields[i].cap);
        return a;
    }
    void Apply(int[] state)
    {
        bool charms=false,nail=false,wallet=false;
        for(int i=0;i<state.Length;i++){
            var f=fields[i];int old=f.Read(),v=state[i];
            if(old==v)continue;
            string n=f.field.Name;
            if(n=="maxHealthBase"){
                int cap=Mathf.Clamp(initialMasks+v,1,9);
                if(!Data.equippedCharm_27)Data.maxHealth=Mathf.Clamp(Data.maxHealth+cap-Data.maxHealthBase,1,16);
                Data.maxHealthBase=cap;
                continue;
            }
            f.Set(v);
            GotProgress(n,old,v);
            wallet|=i==geoSlot;charms|=n.StartsWith("gotCharm_");nail|=n=="nailDamage";
        }
        if(charms)Data.CountCharms();
        if(wallet && Hero!=null && Hero.geoCounter!=null)Hero.geoCounter.NewSceneRefresh();
        if(nail && Play)PlayMakerFSM.BroadcastEvent("UPDATE NAIL DAMAGE");
    }
    void WriteSkills(BinaryWriter w)
    {
        w.Write((ushort)fields.Count);
        foreach(var f in fields)if(f.merge)w.Write(f.Read());
    }
    void MergeSkills(BinaryReader r)
    {
        initialMasks=Data.maxHealthBase;
        Check(r.ReadUInt16()==fields.Count);
        var a=Capture();
        for(int i=0;i<a.Length;i++)if(fields[i].merge)a[i]=Mathf.Clamp(r.ReadInt32(),a[i],fields[i].cap);
        Apply(a);
    }
    void StartProgress(){observed=Capture();nextProgress=0;}
    void WriteProgress(BinaryWriter w)
    {
        w.Write(accepted);w.Write(rejected);w.Write((ushort)fields.Count);
        for(int i=0;i<fields.Count;i++)if(fields[i].flag)w.Write((byte)observed[i]);else w.Write(observed[i]);
    }
    void ReadProgress(BinaryReader r,bool first)
    {
        if(first)initialMasks=Data.maxHealthBase;
        if(!first && !down && !wiping)ProgressTick(true);
        var ack=r.ReadInt32();int refused=r.ReadInt32();Check(r.ReadUInt16()==fields.Count && ack>=accepted && ack<=changeId);
        if(refused>0 && refused>accepted && refused<=ack)CancelOrder(refused);
        accepted=ack;pending.RemoveAll(x=>x.seq<=ack);
        var a=new int[fields.Count];
        for(int i=0;i<a.Length;i++){
            a[i]=fields[i].flag?r.ReadByte():r.ReadInt32();Check(a[i]>=0 && a[i]<=fields[i].cap);
        }
        foreach(var p in pending)Merge(a,p);
        Apply(a);observed=Capture();
    }
    bool Merge(int[] dest,Change change)
    {
        // Simultaneous purchases of the same unique stock item cost only once.
        if(change.order>=0 && dest[change.order]!=0)return false;
        bool spends=false,duplicate=false;
        foreach(var e in change.data){
            if(e.slot==geoSlot && e.after<e.before){
                if(dest[geoSlot]<e.before-e.after)return false;
                spends=true;
            }
            if(change.order<0 && fields[e.slot].identity && e.after==1 && dest[e.slot]==1)duplicate=true;
        }
        if(spends && duplicate)return false;
        foreach(var e in change.data){
            int i=e.slot;var f=fields[i];
            if(HostReward(f.field.Name))continue;
            if(Scene=="Crossroads_38" && e.after==e.before+1 && dest[i]==e.after &&
                f.field.Name is "ore" or "trinket2" or "trinket3" or "rancidEggs")continue;
            int value=f.delta?dest[i]+e.after-e.before:f.merge?Math.Max(dest[i],e.after):dest[i]==e.before?e.after:dest[i];
            dest[i]=Mathf.Clamp(value,0,f.cap);
        }
        return true;
    }
    void ReadChange(BinaryReader r)
    {
        var change=new Change{seq=r.ReadInt32(),order=r.ReadInt16()};
        Check(change.order>=-1 && change.order<fields.Count && (change.order<0 || fields[change.order].flag));
        Check(change.seq==accepted+1);
        int n=r.ReadUInt16(),last=-1;Check(n<=fields.Count);
        for(int j=0;j<n;j++){
            int i=r.ReadUInt16(),a=r.ReadInt32(),b=r.ReadInt32();
            Check(i>last && i<fields.Count && a>=0 && b>=0 && a<=fields[i].cap && b<=fields[i].cap);
            change.data.Add((i,a,b));last=i;
        }
        var state=Capture();accepted=change.seq;
        if(Merge(state,change))Apply(state);else rejected=accepted;
        observed=Capture();Say(Msg.Sync,WriteProgress);
    }
    void ProgressTick(bool force=false,int order=-1)
    {
        if(observed==null || Data==null || (!force && Now<nextProgress))return;
        nextProgress=Now+.05f;
        var state=Capture();var x=new Change{order=order};
        for(int i=0;i<fields.Count;i++)if(observed[i]!=state[i] && (host || !HostReward(fields[i].field.Name)))x.data.Add((i,observed[i],state[i]));
        if(x.data.Count==0){holdUntil=0;return;}
        if(!force && x.data.Count==1 && state[geoSlot]<observed[geoSlot]){
            if(holdUntil==0)holdUntil=Now+.27f;
            if(Now<holdUntil)return;
        }
        holdUntil=0;observed=state;
        if(host)Say(Msg.Sync,WriteProgress);
        else{x.seq=++changeId;if(order>=0)orderSeq=x.seq;pending.Add(x);Say(Msg.Change,x.Write);}
    }
    void ClearProgress(){ResetInventory();pending.Clear();observed=null;changeId=accepted=0;holdUntil=nextProgress=0;}
}
