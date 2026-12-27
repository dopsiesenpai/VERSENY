using UnityEngine;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    AudioSource whine, overrun, hiss, nearWall, early, frontTyres;
    float frontPan,rearPan,absAt;
    float RubberLevel=>(1-.84f*snowMix)*(1-.7f*gravelMix)*(1-.44f*waterMix)*(1-.45f*iceMix);
    readonly AudioSource[] accents=new AudioSource[6];
    AudioClip gearMesh, puff, clunk;
    int nextAccent;
    float leftWall,rightWall,probeAt,knockAt,nearAt,driveLoad,snowMix,waterMix,iceMix,gravelMix;
    bool probeLeft;
    internal static bool SoftBank(Collider c,float height){
        string n=c.name;
        return n.Contains("Snowbank",System.StringComparison.OrdinalIgnoreCase) ||
            (n.Contains("cut banks",System.StringComparison.OrdinalIgnoreCase) && RidgeSnow.RoadCover(height)>.2f);
    }
    // Short mechanical transients and a seamless gearbox loop, generated once per local car.
    static AudioClip Mechanical(int kind){
        const int hz=24000;
        float[] data=new float[kind==0?hz:kind==1?8400:3600];
        var random=new System.Random(71);
        float low=0;
        for(int i=0;i<data.Length;i++){
            float t=i/(float)hz;
            float noise=(float)random.NextDouble()*2-1;
            low=Lerp(low,noise,.15f);
            data[i]=kind==0 ? .28f*Sin(2*PI*480*t+.12f*Sin(2*PI*23*t))+.06f*Sin(2*PI*960*t) :
                kind==1 ? low*Min(1,t*50)*Exp(-13*t) :
                (.6f*Sin(2*PI*(119-235*t)*t)+.25f*noise)*Exp(-39*t);
        }
        var clip=AudioClip.Create("Ridge mechanical "+kind,data.Length,1,hz,false);
        clip.SetData(data,0);
        return clip;
    }
    void InitDrivingLayers(){
        gearMesh=Mechanical(0);puff=Mechanical(1);clunk=Mechanical(2);
        AudioSource Layer(AudioClip clip,string bus){
            var s=NewAudioSource(FindBus(bus));s.loop=true;s.clip=clip;s.volume=0;s.priority=170;
            if(clip)s.Play();return s;
        }
        frontTyres=Layer(screech,"Tires and Surface");
        frontTyres.priority=loop[6].priority=70;
        if(screech)frontTyres.timeSamples=screech.samples/3;
        whine=Layer(gearMesh,"Engine");
        overrun=Layer(pull,"Engine");
        hiss=Layer(asphalt,"Tires and Surface");
        nearWall=Layer(wind,"Boost and Wind");
        early=Layer(pull,"Engine");
        for(int i=0;i<accents.Length;i++) accents[i]=NewAudioSource(FindBus("SFX and Impacts"));
    }
    void Accent(AudioClip clip,float gain,float pitch,float pan=0){
        if(!clip||!soundFX||ai||menuDisplay||!accents[0]) return;
        var source=accents[nextAccent++%accents.Length];
        source.panStereo=Clamp(pan,-1,1);
        source.pitch=pitch*(.98f+.01f*(nextAccent%5));
        source.clip=clip;source.volume=Clamp01(gain);source.Play();
    }
    partial void SoundEvent(Cue cue,float value){
        switch(cue){
            case Cue.Ignite: if(Delivering) Accent(puff,.75f,1.25f); break;
            case Cue.Release: Accent(puff,.45f,.76f);break;
            case Cue.Shift: Accent(clunk,.095f,value>0?1.38f:1.05f);break;
            case Cue.Breakaway: Accent(puff,.53f,.89f,rearPan); break;
            case Cue.Bite: Accent(puff,.35f,1.62f);Accent(clunk,.11f,1.52f);break;
            case Cue.Land: knockAt=Time.time+.21f;Accent(clunk,.4f*value,.77f);break;
            case Cue.Hit:
                Accent(clunk,.52f*value,.84f,sideHit);
                if(value>.55f) Accent(landing,.35f*value,.71f,sideHit*.4f);
                break;
        }
    }
    void RoadMix(float speedRatio,float revs){
        float dt=Time.deltaTime;
        float snow=0,water=0,ice=0,loose=0,total=0,bump=0,side=0;
        for(int i=0;i<4;i++){
            var w=wheels[i];
            total+=w.load;snow+=w.snow*w.load;water+=w.wet*w.load;ice+=w.ice*w.load;
            loose+=w.loose*w.load;
            if(w.load>3500 && -w.rate>bump){bump=-w.rate;side=Sign(mounts[i].x);}
        }
        total=Max(1,total);
        float blend=1-Exp(-14*dt);
        snowMix=Lerp(snowMix,snow/total,blend);
        waterMix=Lerp(waterMix,water/total,blend);
        iceMix=Lerp(iceMix,ice/total,blend);
        gravelMix=Lerp(gravelMix,loose/total,blend);
        driveLoad=Lerp(driveLoad,brakingNow?0:Abs(throttle)*(1-.78f*driveRecovery)*(cut>0?.24f:1)*Clamp01(torque.Evaluate(rpm)/365f),blend);
        if(bump>1.15f && speed>14 && Time.time>knockAt){
            Accent(clunk,Min(.16f,bump*.045f),1.14f,side*.45f);knockAt=Time.time+.13f;
        }
        if(Time.time>=probeAt){
            probeAt=Time.time+.045f;probeLeft=!probeLeft;
            Vector3 axis=transform.right*(probeLeft?-1:1);
            float near=0;
            if(speed>20 && Physics.Raycast(transform.position+Vector3.up*.58f,axis,out var h,9,~(1<<gameObject.layer),QueryTriggerInteraction.Ignore) && Abs(h.normal.y)<.65f)
                near=1-h.distance/9;
            float old=probeLeft?leftWall:rightWall;
            if(near>.57f && old<.38f && Time.time>nearAt && speed>65){
                Accent(puff,speedRatio*.46f,.9f+speedRatio*.55f,probeLeft?-.85f:.85f);nearAt=Time.time+.32f;
            }
            if(probeLeft)leftWall=near;else rightWall=near;
        }
        float wall=Max(leftWall,rightWall),pan=rightWall-leftWall;
        void Set(AudioSource s,float gain,float pitch,float position=0){
            s.volume=Lerp(s.volume,soundFX?gain:0,blend);s.pitch=pitch;s.panStereo=Lerp(s.panStereo,position,blend);
        }
        // High front scrub precedes the lower rear slide. Keep brake chatter
        // independent so straight-line ABS is audible without steering input.
        Set(frontTyres,grounded>0?frontScrub*.4f*RubberLevel*(1-.45f*rearScrub):0,
            1.18f+.16f*speedRatio+.09f*frontScrub,frontPan);
        if(absPulse>.015f && grounded>0 && Time.time>=absAt){
            Accent(clunk,.075f+.14f*absPulse,1.95f);
            absAt=Time.time+.087f;
        }
        Set(whine,.072f*speedRatio*(.4f+driveLoad),.52f+1.6f*speedRatio+.04f*gear);
        Set(overrun,(1-driveLoad)*revs*.095f,.5f+revs*.71f);
        Set(hiss,(waterMix*.26f+iceMix*.14f)*speedRatio,1.33f+iceMix*.52f);
        Set(nearWall,wall*wall*speedRatio*.32f,.75f+.67f*speedRatio,pan);
        if(pull && early.isPlaying && loop[1].isPlaying){
            // Delayed copy tracks the engine phase even after virtualization.
            if(early.volume<.001f && wall>.01f) early.timeSamples=(loop[1].timeSamples+pull.samples-Min(pull.samples-1,pull.frequency/40))%pull.samples;
            Set(early,wall*loop[1].volume*.25f,loop[1].pitch,pan);
        }
    }
    void DisposeLayers(){
        if(gearMesh)Destroy(gearMesh);
        if(puff)Destroy(puff);
        if(clunk)Destroy(clunk);
    }
}
