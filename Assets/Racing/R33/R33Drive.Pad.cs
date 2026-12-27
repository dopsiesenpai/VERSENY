using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    Gamepad output;
    float lowPeak, highPeak, pulseEnd, pulseLength, padAt;
    bool usingPad;
    partial void PadEvent(Cue cue,float value){
        if(!usingPad)return;
        switch(cue){
            case Cue.Shift: Pulse(.12f,.24f,.055f);break;
            case Cue.Ignite: if(Delivering) Pulse(.48f,.26f,.115f);break;
            case Cue.Bite: Pulse(.18f,.12f,.055f);break;
            case Cue.Land: Pulse(value*.88f,value*.26f,.08f+.10f*value);break;
            case Cue.Hit: Pulse(value*(.72f-.22f*sideHit),value*(.58f+.24f*sideHit),.16f);break;
            case Cue.Breakaway: Pulse(.06f,.16f,.07f);break;
        }
    }
    void Pulse(float low,float high,float seconds){
        if(pulseEnd>Time.time && (lowPeak+highPeak)*(pulseEnd-Time.time)/pulseLength>low+high)return;
        lowPeak=low;highPeak=high;pulseLength=seconds;pulseEnd=Time.time+seconds;
    }
    void OnEnable(){
        if(!menuDisplay) InputSystem.onDeviceChange+=PadChanged;
    }
    void PadChanged(InputDevice device,InputDeviceChange change){
        if(device==output && (change==InputDeviceChange.Disconnected || change==InputDeviceChange.Removed ||
            change==InputDeviceChange.Disabled)){
            StopPad(); usingPad=false;
        }
    }
    void MixPad(){
        var pad=Gamepad.current;
        if(output!=null && output!=pad)StopPad();
        if(!rumble||!Application.isFocused||!usingPad||pad==null||!pad.added||!pad.enabled||RidgePreferences.Pad==0||OnAutopilot||startHeld){
            StopPad();return;
        }
        if(Time.unscaledTime<padAt)return;
        padAt=Time.unscaledTime+.016f;
        output=pad;
        float envelope=Clamp01((pulseEnd-Time.time)/Max(.01f,pulseLength));
        float road=grounded>0?roughness*InverseLerp(5,80,speed):0;
        float limiter=InverseLerp(6500,6900,rpm)*(.5f+.5f*Sin(Time.time*67));
        float scrape=Time.time<scrapeUntil?scrapeGain:0;
        float low=lowPeak*envelope+road*.14f+physicalBoost*.11f+scrape*.21f;
        float high=highPeak*envelope+Max(frontScrub,rearScrub)*.31f+road*.12f+limiter*.16f+
            absPulse*(.16f+.15f*Sin(Time.time*81))+scrape*.24f;
        pad.SetMotorSpeeds(Clamp01(low)*RidgePreferences.Pad,Clamp01(high)*RidgePreferences.Pad);
    }
    partial void StopPad(){
        pulseEnd=padAt=0;
        if(output!=null && output.added && output.enabled)output.SetMotorSpeeds(0,0);
        output=null;
    }
    void OnApplicationFocus(bool focused){if(!focused)StopPad();}
    void OnDisable(){ InputSystem.onDeviceChange-=PadChanged;StopPad(); }
}
