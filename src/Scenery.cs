using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using GlobalEnums;
using Obj=UnityEngine.Object;

namespace KnightTogether;
public partial class CoopPlugin
{
    enum Effect:byte { Break,Grass,Cut,Town,Decor,Pole,Post,Rock,Bridge,Cocoon,Lever,Wall,Bottle,Ring,Gate }
    sealed class SceneEvent
    {
        public int room;public Effect effect;public string path;public Vector3 pos;public float expires;
    }
    readonly List<SceneEvent> waitingEffects=new();
    readonly HashSet<string> occurred=new();
    readonly Dictionary<string,List<Component>> sceneObjects=new();
    bool replay;
    float nextSearch,cacheUntil;
    bool InWorld=>live && roomId>0 && resident==Scene && !wiping && !travelling && !Movie;
    static void Broke(Breakable __instance,bool ___isBroken){if(___isBroken)self?.Emit(Effect.Break,__instance);}
    static void GrassHit(Grass __instance,bool ___isCut){if(___isCut)self?.Emit(Effect.Grass,__instance);}
    static void Cut(GrassCut __instance,Collider2D __0){if(self!=null && self.live && GrassCut.ShouldCut(__0))self.Emit(Effect.Cut,__instance);}
    static void TownCut(TownGrass __instance,Collider2D __0){if(self!=null && self.live && GrassCut.ShouldCut(__0))self.Emit(Effect.Town,__instance);}
    static void DecorHit(BreakableObject __instance,bool ___activated){if(___activated)self?.Emit(Effect.Decor,__instance);}
    static void PostHit(BreakablePoleSimple __instance,bool ___activated){if(___activated)self?.Emit(Effect.Post,__instance);}
    static void PoleHit(BreakablePole __instance){if(!__instance.enabled)self?.Emit(Effect.Pole,__instance);}
    static void PullBridge(BridgeLever __instance)=>self?.Emit(Effect.Bridge,__instance);
    static void RockFall(StalactiteControl __instance)=>self?.Emit(Effect.Rock,__instance);
    static void BeforeCocoon(bool ___activated,out bool __state)=>__state=___activated;
    static void AfterCocoon(HealthCocoon __instance,bool __state,bool ___activated)
    {
        if(__state || !___activated || self==null || !self.InWorld || !SameLevel(__instance))return;
        self.Emit(Effect.Cocoon,__instance);
        self.StartCoroutine(self.Lifeblood(__instance,self.roomId));
    }
    IEnumerator Lifeblood(HealthCocoon source,int room)
    {
        // The seeds are created by the game. ScuttlerControl ignores early
        // hits until its own Start and activation delay have both elapsed.
        yield return null;
        if(!live || roomId!=room || !source || !Hero || down || wiping)yield break;
        var seeds=source.GetComponentsInChildren<ScuttlerControl>();
        float deadline=Time.time+3f;
        while(live && roomId==room && source && Hero && !down && !wiping && Time.time<deadline){
            bool pending=false;
            foreach(var seed in seeds){
                if(!seed || !seed.healthScuttler || !seed.isActiveAndEnabled ||
                   !Modding.ReflectionHelper.GetField<ScuttlerControl,bool>(seed,"alive"))continue;
                if(!Modding.ReflectionHelper.GetField<ScuttlerControl,bool>(seed,"hasStarted") ||
                   Time.time<Modding.ReflectionHelper.GetField<ScuttlerControl,float>(seed,"activateTime")){
                    pending=true;
                    continue;
                }
                // Outside the native pickup radius the game defers healing
                // until scene exit. Bring only this player's own seed closer.
                if(Vector2.Distance(seed.transform.position,Here)>38f){
                    var target=Here+Vector3.up;
                    if(seed.TryGetComponent<Rigidbody2D>(out var body))body.position=target;
                    seed.transform.position=target;
                }
                seed.Hit(new HitInstance{Source=Hero.gameObject,AttackType=AttackTypes.Generic,DamageDealt=1,Multiplier=1});
            }
            if(!pending)yield break;
            yield return null;
        }
    }

    static string SceneKey(Effect e,string path,Vector3 p)=>((byte)e)+"|"+path+"|"+Mathf.RoundToInt(p.x*8)+"|"+Mathf.RoundToInt(p.y*8);
    void Emit(Effect effect,Component obj)
    {
        if(!live || replay || !obj || !InWorld || !SameLevel(obj))return;
        string path=MobKey(obj.transform);
        var p=obj.transform.position;
        if(!Good(p) || (effect!=Effect.Ring && !occurred.Add(SceneKey(effect,path,p))))return;
        Say(Msg.Scenery,w=>{w.Write(roomId);w.Write((byte)effect);w.Write(path);Point(w,p);});
    }
    void ReadScenery(BinaryReader r)
    {
        int room=r.ReadInt32();
        if(room!=roomId || wiping || waitingEffects.Count>=512)return;
        var effect=(Effect)r.ReadByte();string path=Name(r);var p=Point(r);
        if(effect>Effect.Gate || !Good(p) || (effect!=Effect.Ring && !occurred.Add(SceneKey(effect,path,p))))return;
        waitingEffects.Add(new SceneEvent{room=room,effect=effect,path=path,pos=p,expires=Now+6});
    }
    static bool IsLever(PlayMakerFSM ui)
    {
        var name=ui.FsmName;
        return name=="toll switch" || name=="Switch Control" || name=="Lever Control" || name=="Lever" ||
            (name=="Control" || name=="FSM" || name=="Switch") &&
            (ui.name.IndexOf("lever",StringComparison.OrdinalIgnoreCase)>=0 || ui.name.IndexOf("switch",StringComparison.OrdinalIgnoreCase)>=0);
    }
    static bool IsWall(PlayMakerFSM ui)=>ui.name.StartsWith("Break Wall",StringComparison.OrdinalIgnoreCase) || ui.FsmName=="Breakable Wall";
    static bool SwitchAction(string state)=>state is "Hit" or "Open" or "Lever Hit" or "Switch" or "Strike";
    static void BeforeState(Fsm __instance,FsmState __0,out int __state)
    {
        var p=self;__state=0;
        if(p==null || !p.live || __0==null)return;
        string next=__0.Name;
        if(__instance.Name=="grub_reward_geo"){
            __state=p.activeReward;
            p.activeReward=RewardNumber(__instance.GameObjectName);
            return;
        }
        if(p.replay || (next!="Destroy Self" && next!="Opened?" && next!="Break" && !SwitchAction(next)
            && !(next=="Idle" && __instance.Name=="Fireball Control")))return;
        if(!__instance.FsmComponent || !p.InWorld)return;
        var ui=__instance.FsmComponent;
        if(__instance.Name=="Fireball Control"){
            p.CastState(ui,next);return;
        }
        if(!SameLevel(ui))return;
        if(ui.FsmName=="Bottle Control" && next=="Destroy Self" && ui.name.StartsWith("Grub Bottle"))
            p.Emit(Effect.Bottle,ui);
        else if(ui.FsmName=="Stag Control" && next=="Opened?")p.Emit(Effect.Ring,ui);
        else if(next=="Break" && IsWall(ui))p.Emit(Effect.Wall,ui);
        else if(SwitchAction(next) && IsLever(ui))p.Emit(Effect.Lever,ui);
        else if(next=="Open" && ui.FsmName=="Toll Gate")p.Emit(Effect.Gate,ui);
    }
    static void AfterState(Fsm __instance,FsmState __0,int __state)
    {
        var p=self;
        if(p==null || !p.live || __0==null)return;
        if(__instance.Name=="grub_reward_geo"){p.activeReward=__state;return;}
        if(p.replay || p.wiping || p.roomId<1)return;
        if(IsGift(__instance,__0.Name))p.TakeGift(__instance);
        else if(__instance.Name=="Confirm Control" && __instance.GameObjectName=="UI List"){
            if(__0.Name=="Deduct Geo and set PD")p.FinishOrder(__instance);
            else if(__0.Name is "Charm" or "Notch Up" or "Increment Keys" or "Increment Eggs" or "Pin Update" or "Marker Update" or "Repair HP" or "Repair Geo" or "Repair Attack"){
                if(__0.Name=="Charm")Data.CountCharms();
                p.ProgressTick(true);
            }
        }
        else if(p.host && __instance.Name=="King Control" && __instance.GameObjectName=="Grub King" && __0.Name=="Activate Reward")
            p.NewGift();
        else if(__instance.Name=="Stag Bell" && __0.Name=="Yes")p.ProgressTick(true);
    }

    void CacheScene()
    {
        sceneObjects.Clear();
        foreach(var c in Obj.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)){
            if(!c || !(c is Breakable || c is Grass || c is GrassCut || c is TownGrass || c is BreakableObject ||
                c is BreakablePole || c is BreakablePoleSimple || c is StalactiteControl || c is HealthCocoon ||
                c is BridgeLever || c is PlayMakerFSM) || !SameLevel(c))continue;
            string path=MobKey(c.transform);
            if(!sceneObjects.TryGetValue(path,out var items))sceneObjects[path]=items=new List<Component>();
            items.Add(c);
        }
        cacheUntil=Now+10;
    }
    static bool AcceptEffect(Effect effect,Component c)=>effect switch{
        Effect.Break=>c is Breakable,Effect.Grass=>c is Grass,Effect.Cut=>c is GrassCut,Effect.Town=>c is TownGrass,
        Effect.Decor=>c is BreakableObject,Effect.Pole=>c is BreakablePole,Effect.Post=>c is BreakablePoleSimple,
        Effect.Rock=>c is StalactiteControl,Effect.Bridge=>c is BridgeLever,Effect.Cocoon=>c is HealthCocoon,
        Effect.Lever=>c is PlayMakerFSM l && IsLever(l),Effect.Wall=>c is PlayMakerFSM w && IsWall(w),
        Effect.Gate=>c is PlayMakerFSM g && g.FsmName=="Toll Gate",
        Effect.Bottle=>c is PlayMakerFSM b && b.FsmName=="Bottle Control" && b.name.StartsWith("Grub Bottle"),
        Effect.Ring=>c is PlayMakerFSM s && s.FsmName=="Stag Control",_=>false
    };
    static Collider2D Nail()
    {
        foreach(var c in Hero.GetComponentsInChildren<Collider2D>(true))
            if(c && c.CompareTag("Nail Attack") && PlayMakerFSM.FindFsmOnGameObject(c.gameObject,"damages_enemy"))return c;
        return null;
    }
    static bool Trigger(Component c)
    {
        var nail=Nail();if(!nail)return false;
        var trigger=Modding.ReflectionHelper.GetMethodInfo(c.GetType(),"OnTriggerEnter2D",instance:true);
        if(trigger==null)throw new MissingMethodException(c.GetType().FullName,"OnTriggerEnter2D");
        trigger.Invoke(c,new object[]{nail});
        return true;
    }
    static HitInstance SceneryHit()=>new HitInstance{Source=Hero.gameObject,AttackType=AttackTypes.Nail,DamageDealt=5,Direction=0,Multiplier=1,MagnitudeMultiplier=1};
    static void OpenSwitch(PlayMakerFSM f)
    {
        if(f.ActiveStateName is "Open" or "Opened" or "Hit" or "Activated" or "Activate" or "Lever Hit")return;
        if(f.Fsm.ActiveState!=null)
            foreach(var t in f.Fsm.ActiveState.Transitions)
                if(t.EventName is "NAIL HIT" or "HIT" or "SWITCH" or "LEVER HIT"){f.SendEvent(t.EventName);return;}
        foreach(string target in new[]{"Hit","Lever Hit","Open","Switch","Strike"})
            if(f.Fsm.GetState(target)!=null){f.SetState(target);return;}
    }
    bool ApplyScene(SceneEvent e)
    {
        if(!sceneObjects.TryGetValue(e.path,out var list))return false;
        Component c=null;float best=1.44f;
        foreach(var item in list){
            if(!item || !item.gameObject.activeInHierarchy || !AcceptEffect(e.effect,item))continue;
            float d=((Vector2)(item.transform.position-e.pos)).sqrMagnitude;
            if(d<best){c=item;best=d;}
        }
        if(!c)return false;
        switch(c){
            case Breakable item:item.BreakSelf();break;
            case Grass grass:grass.Hit(SceneryHit());break;
            case BreakablePole pole:if(pole.enabled)pole.Hit(SceneryHit());break;
            case StalactiteControl rock:{
                var trigger=rock.GetComponentInChildren<TriggerEnterEvent>();
                if(trigger && trigger.gameObject!=rock.gameObject)trigger.gameObject.SetActive(false);
                var routine=Modding.ReflectionHelper.CallMethod<StalactiteControl,IEnumerator>(rock,"Fall",rock.fallDelay);
                rock.StartCoroutine(routine);break;
            }
            case PlayMakerFSM f:
                switch(e.effect){
                    case Effect.Ring:if(f.ActiveStateName=="Set Can Talk")f.SendEvent("STAG BELL RUNG");break;
                    case Effect.Wall:if(f.ActiveStateName!="Break" && f.Fsm.GetState("Break")!=null)f.SetState("Break");break;
                    case Effect.Gate:if(f.ActiveStateName=="Idle")f.SendEvent("OPEN");break;
                    case Effect.Lever:OpenSwitch(f);break;
                    case Effect.Bottle:
                        if(f.ActiveStateName=="Idle"){
                            int old=Data.grubsCollected;
                            // A remote nail hit has already passed the attack test on the
                            // other screen. Never change the local hero's attack flags.
                            var actions=f.Fsm.GetState("Shatter")?.Actions;
                            var guard=actions!=null && actions.Length>0?actions[0] as HutongGames.PlayMaker.Actions.BoolTest:null;
                            var attack=guard?.boolVariable;
                            try{
                                if(guard!=null)guard.boolVariable=new FsmBool{Value=true};
                                f.SendEvent("NAIL HIT");
                            }finally{
                                if(guard!=null)guard.boolVariable=attack;
                                if(!host)Data.grubsCollected=old;
                            }
                            if(f.TryGetComponent<PersistentBoolItem>(out var saved))saved.SaveState();
                        }
                        break;
                }
                break;
            default:return Trigger(c);
        }
        return true;
    }

    void ShowStation(PlayMakerFSM[] list)
    {
        foreach(var f in list){
            if(!f || !SameLevel(f))continue;
            if(f.FsmName=="Stag Bell"){
                string key=f.FsmVariables.FindFsmString("PlayerData Bool")?.Value;
                if(!stationNames.Contains(key) || !Data.GetBool(key))continue;
                if(f.ActiveStateName is "Out Of Range" or "In Range" or "Can Inspect?" or "Cancel Frame"){
                    foreach(var grate in list)
                        if(grate && SameLevel(grate) && grate.FsmName=="Grate Control" && grate.ActiveStateName=="Idle")grate.SendEvent("OPEN");
                    f.SetState("Bell Up");
                }
            }
            if(f.FsmName=="Stag Control" && f.ActiveStateName=="Set Can Talk"){
                string key=f.FsmVariables.FindFsmString("Station Opened Bool")?.Value;
                int station=f.FsmVariables.FindFsmInt("Station Position Number")?.Value??-2;
                if(stationNames.Contains(key) && Data.GetBool(key) && Data.stagPosition==station)
                    f.SendEvent("STAG BELL RUNG");
            }
        }
    }
    void WorldEventsTick()
    {
        if(!InWorld)return;
        if(waitingEffects.Count==0 || Now<nextSearch)return;
        if(Now>=cacheUntil)CacheScene();
        replay=true;
        try{
            int i=0;
            while(i<waitingEffects.Count){
                var item=waitingEffects[i];bool handled=true;
                try{if(item.room==roomId && item.expires>=Now)handled=ApplyScene(item);}
                catch(Exception ex){Modding.Logger.LogWarn("World object "+item.effect+" "+ex.GetBaseException().Message);}
                if(handled)waitingEffects.RemoveAt(i);
                else i++;
            }
        }finally{replay=false;}
        if(waitingEffects.Count>0){nextSearch=Now+.25f;cacheUntil=Math.Min(cacheUntil,Now+.65f);}
    }
    void ClearScenery()
    {
        waitingEffects.Clear();occurred.Clear();sceneObjects.Clear();cacheUntil=nextSearch=0;replay=false;
        ClearRewards();ClearSpirits();
    }
}