using UnityEngine;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    [Header("Driving feedback")]
    public bool gripAssist=true, bodyMotion=true, cameraMotion=true, speedFX=true, soundFX=true, rumble=true;
    [Range(.1f,.6f)] public float releaseTime=.29f;
    [Range(.1f,.35f)] public float entryTime=.18f;
    [Range(3f,12f)] public float keyReversal=6f;

    struct TireSample { public float load,travel,rate,lateral,grip,wet,snow,ice,loose,saturation; }
    readonly TireSample[] wheels=new TireSample[4];
    readonly float[] iceDepth=new float[4];
    enum Cue { Shift, Land, Breakaway, Bite, Hit, Ignite, Release }
    internal uint sequence, resetVersion;
    internal Vector3 acceleration;
    internal float roughness,frontScrub,rearScrub,slideView;
    Vector3 previousVelocity;
    bool velocityReady, sliding, keySteering;
    float settle, absPulse;
    internal bool Delivering => driveRecovery<.4f && boosting && grounded>0 && throttle>=0 && !brakingNow && !reverse && !startHeld && speed<topKph+36;
    void Signal(Cue cue,float value)
    {
        if(ai || menuDisplay || startHeld || OnAutopilot) return;
        sequence++;
        // Dispatch in the physics step so short events survive a slow render frame.
        Respond(cue,value);
    }
    partial void Respond(Cue cue,float value);
    partial void ClearResponse();
    void ResetFeedback()
    {
        resetVersion++;
        velocityReady=sliding=false;
        acceleration=Vector3.zero;
        absPulse=settle=roughness=frontScrub=rearScrub=slideView=0;
        System.Array.Clear(wheels,0,4);
        ClearResponse();
    }
    void BeginSample(Vector3 velocity,float dt)
    {
        Vector3 local=transform.InverseTransformDirection((velocity-previousVelocity)/dt);
        acceleration=Vector3.Lerp(acceleration,velocityReady?Vector3.ClampMagnitude(local,35):Vector3.zero,1-Exp(-14*dt));
        previousVelocity=velocity;
        velocityReady=true;
        absPulse=0;
    }
    void EndSample(float dt)
    {
        float front=0,rear=0,bumps=0,side=0;
        float frontBalance=0,rearBalance=0;
        for(int i=0;i<4;i++){
            var w=wheels[i];
            if(w.load<100) continue;
            float scrub=InverseLerp(.43f,1.09f,w.saturation)*InverseLerp(8,36,speed)*Clamp01(w.load/1250);
            if(i<2)frontBalance+=Sign(mounts[i].x)*scrub;
            else rearBalance+=Sign(mounts[i].x)*scrub;
            if(i<2) front=Max(front,scrub);
            else {rear=Max(rear,scrub);side=Max(side,Abs(w.lateral));}
            bumps+=Abs(w.rate)*.25f;
        }
        frontPan=Lerp(frontPan,frontBalance*.46f,1-Exp(-12*dt));
        rearPan=Lerp(rearPan,rearBalance*.46f,1-Exp(-12*dt));
        frontScrub=Lerp(frontScrub,front,1-Exp(-21*dt));
        rearScrub=Lerp(rearScrub,rear,1-Exp(-16*dt));
        roughness=Lerp(roughness,Clamp01(bumps*.85f),1-Exp(-18*dt));
        slideView=Lerp(slideView,Max(drift,InverseLerp(3,24,Abs(slip))*InverseLerp(10,40,speed)),1-Exp(-10*dt));
        if(!sliding && grounded>=2 && Abs(slip)>=7 && side>1.1f && speed>20 && !reverse){
            sliding=true;settle=0;Signal(Cue.Breakaway,1);
        }
        if(sliding){
            settle=grounded>=3 && Abs(slip)<3 && side<1.1f && drift<.15f ? settle+dt:0;
            if(settle>=.08f || speed<8 || reverse){
                sliding=false;
                if(settle>=.08f && speed>18 && !reverse) Signal(Cue.Bite,1);
            }
        }
#if UNITY_EDITOR || DEBUG
        if(traceEnabled && !ai) Record();
#endif
    }

#if UNITY_EDITOR || DEBUG
    public bool traceEnabled;
    struct Sample {
        public float time,kph,angle,blend,yaw,steering,gas,energy;
        public int gear,mask;
        public uint events,reset;
        public Vector3 accel;
        public TireSample fl,fr,rl,rr;
        public bool request,boost;
    }
    Sample[] history;
    int written;
    void Record(){
        history??=new Sample[1500];
        history[written++%history.Length]=new Sample {
            time=Time.fixedTime,kph=speed,angle=slip,blend=drift,yaw=transform.InverseTransformDirection(rb.angularVelocity).y,
            steering=axis,gas=throttle,energy=charge,gear=gear,events=sequence,reset=resetVersion,accel=acceleration,
            mask=(contact[0]?1:0)|(contact[1]?2:0)|(contact[2]?4:0)|(contact[3]?8:0),
            request=driftRequested,boost=boosting,fl=wheels[0],fr=wheels[1],rl=wheels[2],rr=wheels[3]};
    }
    [ContextMenu("Export last 30 seconds of driving")]
    public void ExportTrace(){
        if(written==0) return;
        var path=System.IO.Path.Combine(Application.persistentDataPath,"RidgeTrace.csv");
        using var file=new System.IO.StreamWriter(path);
        file.Write("seconds,kph,angle,blend,yaw,axis,gas,charge,gearIndex,sequence,reset,ax,ay,az,contactMask,driftInput,boost");
        foreach(string p in new[]{"fl","fr","rl","rr"})
            foreach(string k in new[]{"load","travel","rate","lateral","grip","wet","snow","ice","saturation"}) file.Write(","+p+"_"+k);
        file.WriteLine();
        void Wheel(TireSample w)=>file.Write(System.FormattableString.Invariant($",{w.load},{w.travel},{w.rate},{w.lateral},{w.grip},{w.wet},{w.snow},{w.ice},{w.saturation}"));
        for(int i=Max(0,written-history.Length);i<written;i++){
            var s=history[i%history.Length];
            file.Write(System.FormattableString.Invariant($"{s.time},{s.kph},{s.angle},{s.blend},{s.yaw},{s.steering},{s.gas},{s.energy},{s.gear},{s.events},{s.reset},{s.accel.x},{s.accel.y},{s.accel.z},{s.mask},{s.request},{s.boost}"));
            Wheel(s.fl);Wheel(s.fr);Wheel(s.rl);Wheel(s.rr);file.WriteLine();
        }
        Debug.Log(path);
    }
#endif
}
