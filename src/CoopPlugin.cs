using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using GlobalEnums;
using Scenes=UnityEngine.SceneManagement.SceneManager;

[assembly: AssemblyTitle("Knight Together — Co-op Mod")]
[assembly: AssemblyDescription("Unofficial two-player co-op plugin for Hollow Knight using Hollow Knight Modding API v78.")]
[assembly: AssemblyInformationalVersion("1.0.4.0")]
[assembly: AssemblyFileVersion("1.0.4.0")]
namespace KnightTogether;

public partial class CoopPlugin:MonoBehaviour
{
    internal static CoopPlugin self;
    static GameManager GM=>GameManager.UnsafeInstance;
    static HeroController Hero=>HeroController.instance;
    static PlayerData Data=>PlayerData.instance;
    static float Now=>Time.realtimeSinceStartup;
    static string Scene=>Scenes.GetActiveScene().name;
    static bool Play=>GM!=null && GM.gameState==GameState.PLAYING && !GM.IsInSceneTransition && !GM.IsLoadingSceneTransition && Hero!=null;
    static bool Movie=>GM!=null && (GM.gameState==GameState.CUTSCENE || InGameCutsceneInfo.IsInCutscene || GM.IsCinematicScene());
    static bool Available=>Play && !Movie && !Hero.cState.dead && !Hero.cState.hazardDeath && !Hero.cState.transitioning && Data.health>0 && Data.permadeathMode==0 && !BossSequenceController.IsInSequence;
    static string LabDirectory=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"KnightTogether");
    LabSession _lab;
    bool installed,active,live,host,guestSave,overlayActive,oldFocus,blockedInput,hadCursor,_restoreBackground;
    CursorLockMode oldLock;
    float nextListen=2,noticeEnd,nextKey;
    string message="";
    bool keyHeld;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    static bool Pressed(int k)=>(GetAsyncKeyState(k)&0x8000)!=0;
    void Awake()
    {
        self=this;
        try{
            AttachHooks();
            PrepareFields();
            Scenes.activeSceneChanged+=SceneChanged;
            installed=true;
            Modding.Logger.Log("Knight Together 1.0.4 installed via Modding API, game "+Application.version);
        }catch(Exception e){Modding.Logger.LogError(e);DetachHooks();self=null;}
    }
    void Notice(string text,float seconds=4){message=text;noticeEnd=Now+seconds;}
    static bool DesktopSteam()
    {
        var all=System.Diagnostics.Process.GetProcessesByName("steam");
        foreach(var p in all)p.Dispose();
        return all.Length!=0;
    }
    void Listen()
    {
        if(Now<nextListen || _lab!=null || !File.Exists(Path.Combine(LabDirectory,"KnightOverlay.exe")))return;
        nextListen=Now+5;
        if(!DesktopSteam())return;
        StartOverlaySession(false,Now);
    }
    void Toggle(bool exit)
    {
        if(!Application.isFocused || Now<nextKey)return;
        nextKey=Now+.28f;
        try{
            if(exit){
                if(active || _lab?.Pending==true){StopNetwork();Notice(guestSave?"Выйдите в меню и загрузите свой мир":"Сессия закрыта");}
                return;
            }
            OverlayKey();
        }catch(Exception e){Fail(e);}
    }
    void OverlayKey()
    {
        if(InsideOverlay){_lab.Hide();return;}
        if(_lab==null){nextListen=0;Listen();}
        if(_lab==null){Notice("Запустите Steam и проверьте установку мода");return;}
        if(_lab.Pending){Notice("Загрузите обычное сохранение");return;}
        if(_lab.OfferUntil>Now || active){_lab.Show();FocusOverlay();return;}
        if(guestSave){Notice("Сначала выйдите в меню и загрузите свой мир");return;}
        if(!Available){Notice("Загрузите обычное сохранение и дождитесь окончания сцены");return;}
        StartSession(true);
    }
    void StartSession(bool server)
    {
        active=true;host=server;live=false;
        if(!server){keyHeld=true;nextKey=Now+1.2f;}
        if(server)_lab.Host(Now);else _lab.Join(Now);
        linkedAt=lastPacket=Now;sentHello=0;hello=Nonce();
        FocusOverlay();Notice(server?"Открываем приглашения Steam…":"Подключаемся к миру друга…");
        Modding.Logger.Log(server?"Steam lobby requested":"Accepted lobby, starting guest");
    }
    void FocusOverlay()
    {
        bool on=InsideOverlay;
        if(on==oldFocus)return;
        oldFocus=on;
        if(on){
            oldLock=Cursor.lockState;hadCursor=Cursor.visible;
            blockedInput=Play && Hero.CanInput();
            if(blockedInput)Hero.IgnoreInput();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }else{
            nextKey=Now+.32f;
            Cursor.lockState=oldLock;Cursor.visible=hadCursor;
            if(blockedInput && Hero!=null && !down && !Hero.cState.dead && !Hero.controlReqlinquished)Hero.AcceptInput();
            blockedInput=false;
        }
    }
    void Update()
    {
        if(!installed)return;
        try{
            bool shift=Application.isFocused && Pressed(16) && Pressed(9);
            bool exit=Application.isFocused && Pressed(17) && Pressed(119);
            if((shift||exit)&&!keyHeld)Toggle(exit);
            keyHeld=shift||exit;
            if(GM!=null && GM.gameState==GameState.MAIN_MENU && Scene=="Menu_Title"){
                if(active)StopNetwork();
                guestSave=false;
            }
            Listen();
            if(_lab==null)return;
            bool waiting=_lab.Ready,inside=_lab.Inside;
            float offer=_lab.OfferUntil;
            _lab.Tick(Now);
            overlayActive=_lab.Overlay;
            FocusOverlay();
            if(!waiting && _lab.Ready && !active && noticeEnd<Now)Notice("Knight Together    •    Steam готов    •    Shift + Tab");
            if(offer<_lab.OfferUntil)Notice("Приглашение Steam    •    Shift + Tab",10);
            if(inside && !InsideOverlay){
                if(_lab.ViewError)Notice(_lab.Status,8);
                else if(host && !live)Notice("Лобби открыто    •    Выход по Ctrl + F8");
            }
            if(!active && _lab.Pending){
                if(Available)StartSession(false);
                else Notice("Приглашение принято. Загрузите обычное сохранение",2);
            }
            if(active && _lab.Linked)Pump();
            if(live){
                if(PauseTick()){DrawFriend();return;}
                RefreshInventory();
                StoryTick();MoveTick();WorldTick();
                LifeTick();
                if(Play && !Movie && !wiping){if(!down)ProgressTick();CombatTick();WorldEventsTick();}
            }
        }catch(Exception e){Fail(e);}
    }
    void Fail(Exception e)
    {
        Modding.Logger.LogWarn(e is IOException?e.Message:e.ToString());
        bool notify=active || (_lab!=null && (_lab.Inside || _lab.Pending));
        StopNetwork();
        nextListen=Now+(notify?3:25);
        if(notify)Notice("Кооп    •    "+e.Message,8);
    }
    void StopNetwork()
    {
        bool wasDown=down;
        active=live=false;
        if(_lab!=null){
            try{if(link!=null)_lab.Send(Link.Packet(Link.Kind.Bye,link.Token));}catch{}
            _lab.Dispose();_lab=null;
        }
        nextListen=Now+2.6f;
        overlayActive=false;ReleaseOverlay();FocusOverlay();
        if(_restoreBackground){Application.runInBackground=false;_restoreBackground=false;}
        if(wasDown && Hero!=null)ReleaseBody(true);
        ResetPause();ReleaseTurns();ResetLife();ClearWorld();ClearProgress();ClearCombat();
        link=null;host=false;sentMove=receivedMove=0;
    }
    static bool CanSave(Action<bool> __1)
    {
        if(self==null || (!self.guestSave && !self.down))return true;
        if(self.guestSave && GM!=null && !self.down)GM.SaveLevelState();
        __1?.Invoke(true);
        return false;
    }
    void OnGUI()
    {
        if(!installed)return;
        var e=Event.current;
        if(e.type==EventType.KeyDown && ((e.shift && e.keyCode==KeyCode.Tab)||(e.control && e.keyCode==KeyCode.F8))){
            Toggle(e.keyCode==KeyCode.F8);e.Use();
        }
        if(InsideOverlay)return;
        string text=live && otherPaused && !LocalMenu?"Напарник поставил игру на паузу":down?LifeText:Now<noticeEnd?message:live && otherDown?"Напарник ждёт возрождения":null;
        if(string.IsNullOrEmpty(text))return;
        var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Clamp(Screen.height/54,15,24),wordWrap=true};
        style.normal.textColor=new Color(.8f,.94f,1);
        float w=Mathf.Min(Screen.width-20,760);
        GUI.Box(new Rect((Screen.width-w)/2,down?Screen.height*.54f:Screen.height*.055f,w,58),text,style);
    }
    void OnDestroy()
    {
        Scenes.activeSceneChanged-=SceneChanged;
        try { if(installed) StopNetwork(); } finally { DetachHooks(); if(self==this)self=null; }
    }
}
