using System;
using System.IO;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace KnightTogether;
public partial class CoopPlugin
{
    // One Grubfather advances the counter. The other only plays the animation
    // and presents the same numbered gift, including its pickup effects.
    int activeReward,lastGift;
    static readonly string[] giftNames={"Heart Piece","Shiny Item Grubsong","Shiny Item Relic2","Shiny Item Rancid Egg","Shiny Item Ore","Shiny Item Relic3","Shiny Item Grubberfly"};
    readonly HashSet<int> takenGifts=new();
    static bool IsGift(Fsm f,string state)=>
        (f.Name=="Heart Container Control" && state=="Get") ||
        (f.Name=="Shiny Control" && state is "Get Charm" or "Egg" or "Ore" or "Trink 2" or "Trink 3" or "Finish");
    void TakeGift(Fsm f)
    {
        if(Scene!="Crossroads_38" || !SameLevel(f.FsmComponent))return;
        int which=Array.IndexOf(giftNames,f.GameObjectName);
        if(which<0 || !takenGifts.Add(which))return;
        Say(Msg.Taken,w=>{w.Write(roomId);w.Write((byte)which);});
        if(which!=0)ProgressTick(true);
    }
    void ReadTaken(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || Scene!="Crossroads_38" || !InWorld)return;
        int which=r.ReadByte();
        if(which>=giftNames.Length || !takenGifts.Add(which))return;
        foreach(var f in Obj.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)){
            if(!f || f.name!=giftNames[which] || !SameLevel(f) || f.FsmName!=(which==0?"Heart Container Control":"Shiny Control"))continue;
            // Do not play a pickup animation on the other hero. Only retire
            // the room item, and save that record before destroying the object.
            if(f.ActiveStateName=="Hero Down" && f.Fsm.GetState("Finish")!=null)f.SetState("Finish");
            var flag=f.FsmVariables.FindFsmBool("Activated");
            if(flag!=null){
                flag.Value=true;
                if(f.TryGetComponent<PersistentBoolItem>(out var saved))saved.SaveState();
            }
            if(f.ActiveStateName is "Idle" or "Finish"){
                string end=which==0?"Activated":"Destroy";
                if(f.Fsm.GetState(end)!=null)f.SetState(end);
            }
            return;
        }
    }
    readonly Dictionary<int,int> rewardIndex=new();
    readonly Dictionary<GeoControl,int> rewardByCoin=new();
    readonly Dictionary<int,GeoControl> coinByReward=new();
    readonly HashSet<int> paidDrops=new();
    static int RewardNumber(string name)=>name!=null && name.StartsWith("Reward ",StringComparison.Ordinal)
        && int.TryParse(name.Substring(7),out int id) && id>=1 && id<=46?id:0;
    static bool GiftsDue=>Data.grubRewards>=0 && Data.grubRewards<Math.Min(46,Data.grubsCollected);
    void KingTransition(Fsm f,ref FsmTransition t)
    {
        if(t.ToState is "Fat" or "Alone" or "All Given")return;
        if(t.ToState is "Gift Anim" or "Activate Reward" or "Beckon" or "Cheer?" or "At cap?"){
            if(!host && t.ToState=="Activate Reward"){
                GoTo(f,ref t,"Recover");return;
            }
            if(!GiftsDue || (!host && t.ToState!="Beckon")){
                if(!host && GiftsDue && t.ToState=="Cheer?")Say(Msg.Gift,w=>{w.Write(roomId);w.Write(0);});
                GoTo(f,ref t,"All Given");
            }
        }
    }
    void NewGift()
    {
        int n=Data.grubRewards;
        if(n<1 || n>46 || n>Data.grubsCollected || n<=lastGift)return;
        lastGift=n;
        Say(Msg.Gift,w=>{w.Write(roomId);w.Write(n);});
        ProgressTick(true);
    }
    void ReadGift(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !InWorld || Scene!="Crossroads_38")return;
        int n=r.ReadInt32();
        if(host && (n!=0 || !GiftsDue))return;
        if(!host && (n<1 || n>46 || n<=lastGift || n>Data.grubsCollected))return;
        var list=Obj.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None);
        foreach(var f in list)if(f && SameLevel(f) && f.FsmName=="King Control" && f.name=="Grub King"){
            if(host){
                if(f.ActiveStateName=="Beckon")f.SendEvent("GIVE");
                return;
            }
            f.SetState("Gift Anim");break;
        }
        if(host)return;
        lastGift=n;
        foreach(var f in list)if(f && SameLevel(f) && f.name=="Reward "+n &&
             f.FsmName.StartsWith("grub_reward",StringComparison.Ordinal) && f.ActiveStateName=="Idle"){
            f.SendEvent("GIVE");break;
        }
    }
    void TagReward(GeoControl c)
    {
        if(rewardByCoin.TryGetValue(c,out int old)){
            rewardByCoin.Remove(c);coinByReward.Remove(old);
        }
        if(activeReward<1 || Scene!="Crossroads_38")return;
        rewardIndex.TryGetValue(activeReward,out int index);
        rewardIndex[activeReward]=++index;
        int id=activeReward*1024+index;
        rewardByCoin[c]=id;coinByReward[id]=c;
    }
    bool CollectReward(GeoControl coin,int id)
    {
        if(!paidDrops.Add(id)){coin.Disable(0);return false;}
        drops.Remove(coin);
        Say(Msg.RewardCoin,w=>{w.Write(roomId);w.Write(id);});
        if(host)return true;
        coin.Disable(0);return false;
    }
    void ReadRewardCoin(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || !InWorld || Scene!="Crossroads_38")return;
        int id=r.ReadInt32();
        if(!coinByReward.TryGetValue(id,out var c) || !c || !c.isActiveAndEnabled || Picked(c) || !paidDrops.Add(id))return;
        int value=CoinValue(c);
        drops.Remove(c);c.Disable(0);
        if(host){Hero.AddGeo(value);ProgressTick(true);}
    }
    void ClearRewards()
    {
        activeReward=lastGift=0;takenGifts.Clear();
        rewardIndex.Clear();rewardByCoin.Clear();coinByReward.Clear();paidDrops.Clear();
    }
}