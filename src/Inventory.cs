using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace KnightTogether;
public partial class CoopPlugin
{
    static readonly HashSet<string> stationNames=Keys("openedTown openedCrossroads openedGreenpath openedRuins1 openedRuins2 openedFungalWastes openedRoyalGardens openedRestingGrounds openedDeepnest openedStagNest openedHiddenStation");
    static bool HostReward(string key)=>key=="grubsCollected" || key=="grubRewards" || key=="finalGrubRewardCollected" || key=="fatGrubKing";
    bool stockDirty,mapDirty,keyDirty,checkStation,inventoryDirty;
    int rejected,orderSeq,orderIndex=-1;
    PlayMakerFSM orderFsm;
    string counted;
    float refreshAt;
    static bool Owned(string key)=>!string.IsNullOrEmpty(key) && key!="Null" &&
        (key.StartsWith("gotCharm_",StringComparison.Ordinal) || key.StartsWith("has",StringComparison.Ordinal)
         || key.StartsWith("map",StringComparison.Ordinal) || key.StartsWith("sly",StringComparison.Ordinal)
         || key.StartsWith("salubra",StringComparison.Ordinal)) && Data.GetBool(key);
    static void CheckShopItem(ShopMenuStock __instance,int __0,ref bool __result)
    {
        if(!__result || self==null || !self.live || __0<0 || __instance.stockInv==null || __0>=__instance.stockInv.Length)return;
        var item=__instance.stockInv[__0];
        if(item && item.TryGetComponent<ShopItemStats>(out var s) && !s.relic && Owned(s.playerDataBoolName))__result=false;
    }
    static void CheckItem(ShopItemStats __instance,ref bool __result)
    {
        if(__result && self!=null && self.live && !__instance.relic && Owned(__instance.playerDataBoolName))__result=false;
    }
    static void GoTo(Fsm f,ref FsmTransition t,string next)
    {
        var state=f.GetState(next);
        if(state!=null)t=new FsmTransition{FsmEvent=t.FsmEvent,ToState=next,ToFsmState=state};
    }
    void CheckAction(Fsm f,ref FsmTransition t)
    {
        if(f.Name=="King Control" && f.GameObjectName=="Grub King"){
            KingTransition(f,ref t);
            return;
        }
        if(f.Name=="Item List Control"){
            if(t.ToState!="Init Pos" || !f.FsmComponent || !f.FsmComponent.TryGetComponent<ShopMenuStock>(out var stock))return;
            if(stock.itemCount<0){GoTo(f,ref t,"No Stock");return;}
            var parent=f.FsmComponent.transform.parent;
            if(!parent)return;
            var shop=PlayMakerFSM.FindFsmOnGameObject(parent.gameObject,"shop_control");
            var item=shop?.FsmVariables.FindFsmInt("Current Item");
            if(item!=null)item.Value=Mathf.Clamp(item.Value,0,stock.itemCount);
            return;
        }
        if(f.Name!="Confirm Control" || f.GameObjectName!="UI List")return;
        if(counted!=null && t.ToState==counted && orderFsm && f.FsmComponent==orderFsm){
            counted=null;
            GoTo(f,ref t,"Reset");return;
        }
        if(t.ToState!="Deduct Geo and set PD")return;
        string key=f.Variables.FindFsmString("PD Bool Name")?.Value;
        int cost=f.Variables.FindFsmInt("Item Cost")?.Value??0;
        if(Owned(key) || cost>Data.geo){
            GoTo(f,ref t,"Reset");stockDirty=true;
            Notice(Owned(key)?"Предмет уже получен":"Не хватает общих гео");return;
        }
        ProgressTick(true);
    }
    void FinishOrder(Fsm f)
    {
        string key=f.Variables.FindFsmString("PD Bool Name")?.Value;
        orderFsm=f.FsmComponent;
        counted=null;
        orderIndex=fields.FindIndex(x=>x.flag && x.field.Name==key && x.Read()==1);
        // Do not wait for the shop's thank-you animation to grant a key or egg.
        // Consume its otherwise delayed increment once, in this transaction.
        if(orderIndex>=0 && observed!=null && observed[orderIndex]==0){
            if(key=="slySimpleKey"){Data.simpleKeys++;counted="Increment Keys";}
            if(key=="slyRancidEgg"){Data.rancidEggs++;counted="Increment Eggs";}
        }
        // The shop takes geo and sets the unique stock flag in one FSM state.
        // Flush that transaction before the cosmetic thank-you animation.
        ProgressTick(true,orderIndex);
    }
    void CancelOrder(int seq)
    {
        if(orderSeq!=seq || orderIndex<0)return;
        if(orderFsm && orderFsm.isActiveAndEnabled && orderFsm.ActiveStateName is "Bob" or "Thankyou" or "Thank Fade" or "Particles")
            orderFsm.SetState("Reset");
        stockDirty=true;Notice("Покупка уже выполнена или не хватает общих гео");
    }
    void GotProgress(string key,int before,int after)
    {
        if(stationNames.Contains(key) || key=="stagPosition")checkStation=true;
        bool marker=key.StartsWith("hasMarker"),pin=key.StartsWith("hasPin");
        bool charm=key.StartsWith("gotCharm_");
        bool map=marker || pin || key.StartsWith("map") || key=="hasQuill" || key=="hasMap";
        if(map)mapDirty=true;
        if(pin || marker)keyDirty=true;
        if(key=="geo")return;
        if(live && after==1 && before==0){
            string what=key switch{
                "slySimpleKey"=>"Простой ключ", "slyRancidEgg"=>"Тухлое яйцо", "hasQuill"=>"Перо",
                "gotCharm_2"=>"Капризный компас", "hasLantern"=>"Фонарь",
                _ when charm=>"Амулет", _ when pin=>"Метка на карте", _ when marker=>"Маркер карты",
                _ when key.StartsWith("slyShell")=>"Осколок маски", _ when key.StartsWith("slyVessel")=>"Осколок сосуда",
                _ when key.StartsWith("salubraNotch")=>"Ячейка амулета", _ when key.StartsWith("map")=>"Карта",
                _ when stationNames.Contains(key)=>"Станция рогача открыта", _=>null
            };
            if(what!=null)Notice("Получено вместе    •    "+what,2.7f);
        }
        if(charm && after==1){
            var field=typeof(PlayerData).GetField("newCharm_"+key.Substring("gotCharm_".Length));
            field?.SetValue(Data,true);
        }
        if(map || charm || key.StartsWith("sly") || key.StartsWith("salubra") || key.StartsWith("brokenCharm_")
            || key.StartsWith("has") || key is "simpleKeys" or "rancidEggs" or "heartPieces" or "vesselFragments" or "charmSlots"){
            stockDirty=inventoryDirty=true;
        }
    }
    static bool ConfirmBusy(PlayMakerFSM ui)=>ui && ui.isActiveAndEnabled && ui.FsmName=="Confirm Control" && ui.ActiveStateName!="Reset";
    void RefreshShop(PlayMakerFSM[] list)
    {
        PlayMakerFSM items=null;
        foreach(var f in list){
            if(!f || !SameLevel(f))continue;
            if(ConfirmBusy(f)){
                if(f.ActiveStateName=="Listen" && Owned(f.FsmVariables.FindFsmString("PD Bool Name")?.Value)){
                    f.SetState("No");Notice("Этот предмет уже есть у обоих");
                }
                return;
            }
            if(f.FsmName=="Item List Control" && f.name=="Item List")items=f;
        }
        if(items && items.isActiveAndEnabled){
            if(items.ActiveStateName!="Idle")return;
            foreach(var ui in list)if(ui && SameLevel(ui) && ui.FsmName=="shop_control"){
                var index=ui.FsmVariables.FindFsmInt("Current Item");
                if(index!=null)index.Value=0;
            }
            var value=items.FsmVariables.FindFsmInt("Current Item");
            if(value!=null)value.Value=0;
            items.SendEvent("RESET");
        }
        stockDirty=false;
    }
    void RefreshInventory()
    {
        if(!Play || Movie || travelling || wiping || resident!=Scene || Now<refreshAt)return;
        if(!stockDirty && !mapDirty && !checkStation && !inventoryDirty)return;
        refreshAt=Now+.15f;
        try{
            if(mapDirty && GM.gameMap && GM.gameMap.TryGetComponent<GameMap>(out var map)){
                mapDirty=false;map.SetupMap();
                if(keyDirty){keyDirty=false;PlayMakerFSM.BroadcastEvent("NEW MAP KEY ADDED");}
            }
            if(checkStation || stockDirty || inventoryDirty){
                var list=Obj.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None);
                if(checkStation){checkStation=false;ShowStation(list);}
                if(stockDirty)RefreshShop(list);
                if(inventoryDirty){
                    inventoryDirty=false;
                    foreach(var f in list)if(f && f.isActiveAndEnabled && f.FsmName=="Build Equipment List" && f.name=="Equipment" && f.Fsm.GetState("Init")!=null)
                        f.SetState("Init");
                }
            }
        }catch(Exception e){
            mapDirty=keyDirty=inventoryDirty=checkStation=stockDirty=false;
            Modding.Logger.LogWarn("Refresh inventory: "+e.Message);
        }
    }
    void ResetInventory()
    {
        orderIndex=-1;rejected=orderSeq=0;orderFsm=null;counted=null;refreshAt=0;
        stockDirty=checkStation=mapDirty=keyDirty=inventoryDirty=false;
    }
}