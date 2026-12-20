using System;
using UnityEngine;
using GlobalEnums;

namespace KnightTogether;
public partial class CoopPlugin
{
    bool otherPaused,advertisedPause,paused,holdingTime,holdingInput;
    float oldPauseRate,lastPauseTick;
    static bool LocalMenu=>GM!=null && (GM.isPaused || GM.gameState==GameState.PAUSED);
    static void PauseChanged(bool __0)
    {
        if(self!=null && self.live)self.AdvertisePause(__0);
    }
    void AdvertisePause(bool value)
    {
        if(value==advertisedPause)return;
        advertisedPause=value;
        Say(Msg.Pause,w=>w.Write(value));
    }
    // The local Esc menu owns GenericTimeScale. The partner's menu has its
    // own time factor, so closing either one cannot unpause the other.
    void PartnerHold(bool value)
    {
        if(value && !holdingTime){
            oldPauseRate=TimeController.PauseTimeScale;
            TimeController.PauseTimeScale=0;holdingTime=true;
        }
        if(!value && holdingTime){
            if(TimeController.PauseTimeScale==0)TimeController.PauseTimeScale=oldPauseRate;
            holdingTime=false;
        }
        if(value && !LocalMenu && Hero && Hero.CanInput() && !down && !InsideOverlay){
            Hero.IgnoreInput();holdingInput=true;
        }
        if(!value && holdingInput){
            if(Hero && !LocalMenu && !down && !Hero.controlReqlinquished && !Hero.cState.dead && !InsideOverlay)Hero.AcceptInput();
            holdingInput=false;
        }
    }
    bool PauseTick()
    {
        AdvertisePause(LocalMenu);
        // Never freeze the Unity loader before the target room can be entered.
        bool was=paused;
        PartnerHold(otherPaused && (Play || LocalMenu) && !Movie && !travelling && !wiping);
        paused=LocalMenu || holdingTime;
        float t=Now;
        if(was){
            float delta=Math.Max(0,t-lastPauseTick);
            if(down)reviveAt+=delta;
            if(otherDown)otherAt+=delta;
            if(wiping)wipeTime+=delta;
        }
        lastPauseTick=t;
        return paused;
    }
    void ResetPause()
    {
        PartnerHold(false);
        otherPaused=advertisedPause=paused=false;
        lastPauseTick=0;
    }
}