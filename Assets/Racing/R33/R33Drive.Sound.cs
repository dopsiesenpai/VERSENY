using UnityEngine;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    AudioSource whine, overrun, hiss, nearWall, frontTyres;
    RidgeReflectedSound[] returns=new RidgeReflectedSound[3];

    void ReflectEngine(Vector3 side,bool left){
        Vector3 origin=transform.position+Vector3.up*1.48f;
        float sum=0, length=0;
        for(int j=-1;j<=1;j++){
            Vector3 dir=(side+transform.forward*(j*.46f)).normalized;
            if(!Physics.Raycast(origin,dir,out var hit,17f,~(1<<gameObject.layer),QueryTriggerInteraction.Ignore)
                || hit.rigidbody || Abs(hit.normal.y)>.78f)continue;
            float weight=Clamp01(Vector3.Dot(-dir,hit.normal))*(1-hit.distance/17f);
            if(hit.collider is TerrainCollider)weight*=.65f;
            length+=hit.distance*weight;
            sum+=weight;
        }
        float distance=sum>.001f?length/sum:0;
        float gain=soundFX?.18f*Pow(sum/3f,1.35f):0;
        foreach(var filter in returns)if(filter)filter.Probe(left,distance,gain);
    }
    float frontPan,rearPan,absAt,gravelAt,passCooldown;
    float wetPan,snowPan;
    internal float WaterStereo=>wetPan;
    internal float WeatherDuck=>soundFX ? 1-.34f*impactTime-.14f*Max(frontScrub,rearScrub):0;
    internal float SnowStereo=>snowPan;
    AudioSource iceSkate;
    AudioClip glassNoise,stone;
    readonly bool[] passing=new bool[2];

    // Short granular impacts and a thin, non-tonal ice layer.
    static AudioClip ContactNoise(bool chip){
        const int sampleRate=24000;
        float[] data=new float[chip?2400:sampleRate*2];
        var rand=new System.Random(chip?88:147);
        float dark=0,bright=0;
        for(int i=0;i<data.Length;i++){
            float t=(float)i/sampleRate;
            float n=(float)rand.NextDouble()*2-1;
            dark=Lerp(dark,n,.18f);
            bright=Lerp(bright,n,.72f);
            float grain=bright-dark;
            if(chip)data[i]=(grain+.4f*Sin(t*8600))*Exp(-92*t)*.7f;
            else {
                float taper=Min(1,Min(i,data.Length-1-i)/180f);
                data[i]=grain*taper*(.44f+.09f*Sin(PI*47*t)+.07f*Sin(PI*61*t));
            }
        }
        var clip=AudioClip.Create(chip?"Loose stone":"Ice edge",data.Length,1,sampleRate,false);
        clip.SetData(data,0);
        return clip;
    }
    float RubberLevel=>(1-.84f*snowMix)*(1-.7f*gravelMix)*(1-.44f*waterMix)*(1-.45f*iceMix);
    AudioSource[] accents=new AudioSource[6];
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
            if(clip)s.Play();
            return s;
        }
        frontTyres=Layer(screech,"Tires and Surface");
        frontTyres.priority=loop[6].priority=70;
        if(screech)frontTyres.timeSamples=screech.samples/3;
        whine=Layer(gearMesh,"Engine");
        overrun=Layer(pull,"Engine");
        glassNoise=ContactNoise(false);
        stone=ContactNoise(true);
        iceSkate=Layer(glassNoise,"Tires and Surface");
        hiss=Layer(Resources.Load<AudioClip>("RidgeFX/WetContact") ?? asphalt,"Tires and Surface");
        nearWall=Layer(wind,"Boost and Wind");

        for(int i=0;i<accents.Length;i++) accents[i]=NewAudioSource(FindBus("SFX and Impacts"));
    }
    void Accent(AudioClip clip,float gain,float pitch,float pan=0){
        if(!clip||!soundFX||ai||menuDisplay||!accents[0]||gain<.001f) return;
        int slot=nextAccent++%accents.Length;
        for(int n=0;n<accents.Length && accents[slot].isPlaying;n++)slot=(slot+1)%accents.Length;
        var source=accents[slot];
        source.panStereo=Clamp(pan,-1,1);
        source.pitch=pitch*(.98f+.01f*(nextAccent%5));
        source.clip=clip;source.volume=Clamp01(gain);source.Play();
    }
    partial void SoundEvent(Cue cue,float value){
        switch(cue){
            case Cue.Ignite: if(Delivering) Accent(puff,.59f,1.72f); break;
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
        if(!frontTyres || !iceSkate)return;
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
        float lateralWet=0,lateralSnow=0;
        for(int i=0;i<4;i++){
            float weight=Sign(mounts[i].x)*wheels[i].load;
            lateralWet+=weight*wheels[i].wet;
            lateralSnow+=weight*wheels[i].snow;
        }
        wetPan=Lerp(wetPan,Clamp(lateralWet/Max(water,1),-.72f,.72f),blend);
        snowPan=Lerp(snowPan,Clamp(lateralSnow/Max(snow,1),-.72f,.72f),blend);
        if(grounded>0 && gravelMix>.12f && speed>16 && Time.time>gravelAt){
            float variation=PerlinNoise(Time.time*7,3);
            Accent(stone,.08f+.16f*gravelMix,.82f+variation*.55f,variation*1.6f-.8f);
            gravelAt=Time.time+Lerp(.19f,.048f,Clamp01(gravelMix*speedRatio*2))+.025f*variation;
        }
        if(bump>1.15f && speed>14 && Time.time>knockAt){
            Accent(clunk,Min(.16f,bump*.045f),1.14f,side*.45f);knockAt=Time.time+.13f;
        }
        if(Time.time>=probeAt){
            probeAt=Time.time+.045f;probeLeft=!probeLeft;
            Vector3 axis=transform.right*(probeLeft?-1:1);
            ReflectEngine(axis,probeLeft);
            float near=0;
            if(speed>20 && Physics.Raycast(transform.position+Vector3.up*.58f,axis,out var h,9,~(1<<gameObject.layer),QueryTriggerInteraction.Ignore) && Abs(h.normal.y)<.65f)
                near=1-h.distance/9;
            int probeIndex=probeLeft?0:1;
            float old=probeLeft?leftWall:rightWall;
            // Intermittent posts beside a continuous wall should not retrigger a pass.
            if(near>old+.065f && near>.31f)passing[probeIndex]=true;
            if(passing[probeIndex] && old>near+.04f){
                if(old>.4f && speed>52 && Time.time>passCooldown && Time.time>nearAt){
                    Accent(puff,Min(.48f,old*speedRatio*.72f),1.05f+speedRatio*.48f,probeLeft?-.9f:.9f);
                    passCooldown=Time.time+.38f;
                }
                passing[probeIndex]=false;
            }

            if(near>.57f && old<.38f && Time.time>nearAt && Time.time>passCooldown && speed>65 && Time.time>=scrapeUntil){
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
        float contact=grounded>0?InverseLerp(4,100,speed):0;
        Set(hiss,waterMix*contact*(.17f+.08f*speedRatio),.88f+speedRatio*.42f,wetPan);
        Set(iceSkate,iceMix*contact*(.12f+.26f*Max(frontScrub,rearScrub)),.76f+.52f*speedRatio,snowPan);
        Set(nearWall,wall*wall*speedRatio*.32f,.75f+.67f*speedRatio,pan);

    }
    void DisposeLayers(){
        if(glassNoise)Destroy(glassNoise);
        if(stone)Destroy(stone);
        if(gearMesh)Destroy(gearMesh);
        if(puff)Destroy(puff);
        if(clunk)Destroy(clunk);
    }
}
