using System;
using System.Collections;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using GlobalEnums;
using Modding;
using FsmHooks = On.HutongGames.PlayMaker.Fsm;

namespace KnightTogether;

public sealed class KnightTogetherMod : Mod
{
    public KnightTogetherMod() : base("Knight Together") {}
    public override string GetVersion() => "1.0.4";
    public override void Initialize()
    {
        if (CoopPlugin.self != null) return;
        var controller = new GameObject("Knight Together");
        UnityEngine.Object.DontDestroyOnLoad(controller);
        var component = controller.AddComponent<CoopPlugin>();
        if (CoopPlugin.self != component)
        {
            UnityEngine.Object.Destroy(controller);
            throw new InvalidOperationException("Knight Together failed to initialize. See ModLog.txt.");
        }
    }
}

public partial class CoopPlugin
{
    // Keep an inverse operation for each successful subscription so a failed
    // initialization cannot leave part of the co-op logic active.
    readonly Stack<Action> unsubscribe = new();
    void Bind(Action subscribe, Action release)
    {
        subscribe();
        unsubscribe.Push(release);
    }
    void DetachHooks()
    {
        while (unsubscribe.Count > 0)
        {
            try { unsubscribe.Pop()(); }
            catch (Exception ex) { Modding.Logger.LogError(ex); }
        }
    }
    void AttachHooks()
    {
        Bind(() => On.HeroController.Die += HeroDeath,
             () => On.HeroController.Die -= HeroDeath);
        Bind(() => On.HutongGames.PlayMaker.Fsm.DoTransition += ChooseTransition,
             () => On.HutongGames.PlayMaker.Fsm.DoTransition -= ChooseTransition);
        Bind(() => On.CinematicPlayer.TriggerStartVideo += PlayVideo,
             () => On.CinematicPlayer.TriggerStartVideo -= PlayVideo);
        Bind(() => On.GameManager.SaveGame_int_Action1 += SaveSlot,
             () => On.GameManager.SaveGame_int_Action1 -= SaveSlot);
        Bind(() => On.GameManager.EnterHero += EnterRoom,
             () => On.GameManager.EnterHero -= EnterRoom);
        Bind(() => On.GameManager.SaveLevelState += SaveRoom,
             () => On.GameManager.SaveLevelState -= SaveRoom);
        Bind(() => On.GameManager.BeginSceneTransition += LeaveRoom,
             () => On.GameManager.BeginSceneTransition -= LeaveRoom);
        Bind(() => On.GameManager.LoadScene += LoadRoom,
             () => On.GameManager.LoadScene -= LoadRoom);
        Bind(() => On.HealthManager.TakeDamage += TakeHit,
             () => On.HealthManager.TakeDamage -= TakeHit);
        Bind(() => On.HealthManager.SubtractHealth += LoseHp,
             () => On.HealthManager.SubtractHealth -= LoseHp);
        Bind(() => On.HealthManager.Die += EnemyDeath,
             () => On.HealthManager.Die -= EnemyDeath);
        Bind(() => On.HealthManager.OnEnable += SpawnEnemy,
             () => On.HealthManager.OnEnable -= SpawnEnemy);
        Bind(() => On.GeoControl.OnEnable += SpawnCoin,
             () => On.GeoControl.OnEnable -= SpawnCoin);
        Bind(() => On.GeoControl.OnTriggerEnter2D += CollectCoin,
             () => On.GeoControl.OnTriggerEnter2D -= CollectCoin);
        Bind(() => On.PlayerData.SetBenchRespawn_string_string_int_bool += BenchNamed,
             () => On.PlayerData.SetBenchRespawn_string_string_int_bool -= BenchNamed);
        Bind(() => On.PlayerData.SetBenchRespawn_RespawnMarker_string_int += BenchAt,
             () => On.PlayerData.SetBenchRespawn_RespawnMarker_string_int -= BenchAt);
        Bind(() => On.PlayerData.SetBenchRespawn_string_string_bool += BenchFacing,
             () => On.PlayerData.SetBenchRespawn_string_string_bool -= BenchFacing);
        Bind(() => On.HutongGames.PlayMaker.Fsm.EnterState += ChangeState,
             () => On.HutongGames.PlayMaker.Fsm.EnterState -= ChangeState);
        Bind(() => On.ShopMenuStock.CanBuy += ShopAvailability,
             () => On.ShopMenuStock.CanBuy -= ShopAvailability);
        Bind(() => On.ShopItemStats.CanBuy += ItemAvailability,
             () => On.ShopItemStats.CanBuy -= ItemAvailability);
        Bind(() => On.GameManager.SetPausedState += SetPause,
             () => On.GameManager.SetPausedState -= SetPause);
        Bind(() => On.Breakable.Break += OnBreak,
             () => On.Breakable.Break -= OnBreak);
        Bind(() => On.Grass.Hit += OnGrass,
             () => On.Grass.Hit -= OnGrass);
        Bind(() => On.GrassCut.OnTriggerEnter2D += OnCut,
             () => On.GrassCut.OnTriggerEnter2D -= OnCut);
        Bind(() => On.TownGrass.OnTriggerEnter2D += OnTownCut,
             () => On.TownGrass.OnTriggerEnter2D -= OnTownCut);
        Bind(() => On.BreakableObject.OnTriggerEnter2D += OnDecor,
             () => On.BreakableObject.OnTriggerEnter2D -= OnDecor);
        Bind(() => On.BreakablePole.Hit += OnPole,
             () => On.BreakablePole.Hit -= OnPole);
        Bind(() => On.BreakablePoleSimple.OnTriggerEnter2D += OnPost,
             () => On.BreakablePoleSimple.OnTriggerEnter2D -= OnPost);
        Bind(() => On.StalactiteControl.Fall += OnFall,
             () => On.StalactiteControl.Fall -= OnFall);
        Bind(() => On.BridgeLever.OpenBridge += OnBridge,
             () => On.BridgeLever.OpenBridge -= OnBridge);
        Bind(() => On.HealthCocoon.OnTriggerEnter2D += OnCocoon,
             () => On.HealthCocoon.OnTriggerEnter2D -= OnCocoon);
    }

    static IEnumerator HeroDeath(On.HeroController.orig_Die orig, HeroController hero)
    {
        IEnumerator respawn = null;
        return FullDeath(hero, ref respawn) ? orig(hero) : respawn;
    }
    static bool ChooseTransition(FsmHooks.orig_DoTransition orig, Fsm machine, FsmTransition target, bool global)
    {
        bool result = false;
        return SelectMove(machine, ref target, global, ref result) ? orig(machine, target, global) : result;
    }
    static void ChangeState(FsmHooks.orig_EnterState orig, Fsm machine, FsmState state)
    {
        BeforeState(machine, state, out int snapshot);
        orig(machine, state);
        AfterState(machine, state, snapshot);
    }
    static void PlayVideo(On.CinematicPlayer.orig_TriggerStartVideo orig, CinematicPlayer player)
    {
        VideoStarted(player);
        orig(player);
    }
    static void SaveSlot(On.GameManager.orig_SaveGame_int_Action1 orig, GameManager gm, int slot, Action<bool> callback)
    {
        if (CanSave(callback)) orig(gm, slot, callback);
    }
    static void EnterRoom(On.GameManager.orig_EnterHero orig, GameManager gm, bool additive)
    {
        Entrance(gm);
        orig(gm, additive);
    }
    static void SaveRoom(On.GameManager.orig_SaveLevelState orig, GameManager gm)
    {
        orig(gm);
        LevelSaved();
    }
    static void LeaveRoom(On.GameManager.orig_BeginSceneTransition orig, GameManager gm, GameManager.SceneLoadInfo info)
    {
        Leaving(info);
        orig(gm, info);
    }
    static void LoadRoom(On.GameManager.orig_LoadScene orig, GameManager gm, string scene)
    {
        DirectLoad(scene);
        orig(gm, scene);
    }
    static void BenchNamed(On.PlayerData.orig_SetBenchRespawn_string_string_int_bool orig, PlayerData p, string marker, string scene, int spawn, bool right)
    {
        orig(p, marker, scene, spawn, right);
        Benched();
    }
    static void BenchFacing(On.PlayerData.orig_SetBenchRespawn_string_string_bool orig, PlayerData p, string marker, string scene, bool right)
    {
        orig(p, marker, scene, right);
        Benched();
    }
    static void BenchAt(On.PlayerData.orig_SetBenchRespawn_RespawnMarker_string_int orig, PlayerData p, RespawnMarker marker, string scene, int spawn)
    {
        orig(p, marker, scene, spawn);
        Benched();
    }
    static void SetPause(On.GameManager.orig_SetPausedState orig, GameManager gm, bool paused)
    {
        orig(gm, paused);
        PauseChanged(paused);
    }

    static void TakeHit(On.HealthManager.orig_TakeDamage orig, HealthManager enemy, HitInstance hit)
    {
        NailStart(enemy, out var prior);
        try { orig(enemy, hit); }
        finally { NailEnd(prior); }
    }
    static void LoseHp(On.HealthManager.orig_SubtractHealth orig, HealthManager enemy, int damage)
    {
        HitStart(enemy, out int hp);
        orig(enemy, damage);
        HitEnd(enemy, hp);
    }
    static void EnemyDeath(On.HealthManager.orig_Die orig, HealthManager enemy, float? angle, AttackTypes attack, bool ignore)
    {
        Dying(enemy);
        orig(enemy, angle, attack, ignore);
        Died(enemy);
    }
    static void SpawnEnemy(On.HealthManager.orig_OnEnable orig, HealthManager enemy)
    {
        orig(enemy);
        NewFoe(enemy);
    }
    static void SpawnCoin(On.GeoControl.orig_OnEnable orig, GeoControl coin)
    {
        orig(coin);
        CoinBorn(coin);
    }
    static void CollectCoin(On.GeoControl.orig_OnTriggerEnter2D orig, GeoControl coin, Collider2D collider)
    {
        if (Pickup(coin, collider)) orig(coin, collider);
    }
    static bool ShopAvailability(On.ShopMenuStock.orig_CanBuy orig, ShopMenuStock shop, int index)
    {
        var result = orig(shop, index);
        CheckShopItem(shop, index, ref result);
        return result;
    }
    static bool ItemAvailability(On.ShopItemStats.orig_CanBuy orig, ShopItemStats item)
    {
        var result = orig(item);
        CheckItem(item, ref result);
        return result;
    }

    static void OnBreak(On.Breakable.orig_Break orig, Breakable prop, float min, float max, float impact)
    {
        orig(prop, min, max, impact);
        if (self != null && self.live && prop) Broke(prop, ReflectionHelper.GetField<Breakable, bool>(prop, "isBroken"));
    }
    static void OnGrass(On.Grass.orig_Hit orig, Grass grass, HitInstance hit)
    {
        orig(grass, hit);
        if (self != null && self.live && grass) GrassHit(grass, ReflectionHelper.GetField<Grass, bool>(grass, "isCut"));
    }
    static void OnCut(On.GrassCut.orig_OnTriggerEnter2D orig, GrassCut grass, Collider2D col)
    {
        Cut(grass, col);
        orig(grass, col);
    }
    static void OnTownCut(On.TownGrass.orig_OnTriggerEnter2D orig, TownGrass grass, Collider2D col)
    {
        TownCut(grass, col);
        orig(grass, col);
    }
    static void OnDecor(On.BreakableObject.orig_OnTriggerEnter2D orig, BreakableObject prop, Collider2D col)
    {
        orig(prop, col);
        if (self != null && self.live && prop) DecorHit(prop, ReflectionHelper.GetField<BreakableObject, bool>(prop, "activated"));
    }
    static void OnPole(On.BreakablePole.orig_Hit orig, BreakablePole pole, HitInstance hit)
    {
        orig(pole, hit);
        if (pole) PoleHit(pole);
    }
    static void OnPost(On.BreakablePoleSimple.orig_OnTriggerEnter2D orig, BreakablePoleSimple pole, Collider2D col)
    {
        orig(pole, col);
        if (self != null && self.live && pole) PostHit(pole, ReflectionHelper.GetField<BreakablePoleSimple, bool>(pole, "activated"));
    }
    static IEnumerator OnFall(On.StalactiteControl.orig_Fall orig, StalactiteControl rock, float delay)
    {
        RockFall(rock);
        return orig(rock, delay);
    }
    static IEnumerator OnBridge(On.BridgeLever.orig_OpenBridge orig, BridgeLever lever)
    {
        PullBridge(lever);
        return orig(lever);
    }
    static void OnCocoon(On.HealthCocoon.orig_OnTriggerEnter2D orig, HealthCocoon cocoon, Collider2D col)
    {
        if (self == null || !self.InWorld) { orig(cocoon, col); return; }
        BeforeCocoon(ReflectionHelper.GetField<HealthCocoon, bool>(cocoon, "activated"), out bool previous);
        orig(cocoon, col);
        if (cocoon) AfterCocoon(cocoon, previous, ReflectionHelper.GetField<HealthCocoon, bool>(cocoon, "activated"));
    }
}
