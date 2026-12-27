using UnityEngine;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    Quaternion restRotation, wheelRotation;
    struct Follower {
        public Transform part;
        public Vector3 rest;
        public Quaternion rotation;
    }
    Follower[] followers;
    float torqueReturn;
    void CacheBodyFollowers(){
        if(!visualBody)return;
        var list=new System.Collections.Generic.List<Follower>();
        foreach(Transform part in transform){
            if(part==visualBody || part==steeringWheel)continue;
            if(part.name=="Agera Tail Rings" || part.name=="Agera Projectors" ||
               part.name=="Exhaust" || part.name=="Rear lamp wash" || part.name=="Agera Rear Lights" ||
               (part.TryGetComponent<Light>(out var light) && R33Lamps.IsLowBeam(light))){
                list.Add(new Follower{part=part,rest=part.localPosition,rotation=part.localRotation});
            }
        }
        followers=list.ToArray();
    }
    Vector3 attitude, springSpeed;
    internal float shiftKick, touchdown, boostPunch, impactSide, impactFront, impactTime, bite;
    internal float physicalBoost;
    float lean, sideHit;
    partial void Respond(Cue cue,float value){
        switch(cue){
            case Cue.Shift: torqueReturn=value; shiftKick=value; springSpeed.x+=value*5; break;
            case Cue.Land: touchdown=value; springSpeed.y-=value*.64f;break;
            case Cue.Bite: bite=1; springSpeed.x-=4;break;
            case Cue.Ignite: boostPunch=1;boostTail=0;break;
            case Cue.Release: boostTail=physicalBoost;break;
            case Cue.Hit:
                impactSide=sideHit*value;impactFront=lean*value;impactTime=1;
                springSpeed.z+=impactSide*17;springSpeed.x+=impactFront*15;break;
        }
        SoundEvent(cue,value);
        PadEvent(cue,value);
    }
    partial void SoundEvent(Cue cue,float value);
    partial void PadEvent(Cue cue,float value);
    partial void StopPad();
    partial void ClearResponse(){
        shiftKick=touchdown=boostPunch=impactSide=impactFront=impactTime=bite=physicalBoost=0;
        attitude=springSpeed=Vector3.zero;
        torqueReturn=0;
        if(shots)shots.Stop();
        if(impacts)impacts.Stop();
        if(loop!=null)for(int i=3;i<loop.Length;i++)if(loop[i])loop[i].volume=0;
        if(frontTyres)frontTyres.volume=0;
        if(nearWall)nearWall.volume=0;
        if(hiss)hiss.volume=0;
        if(iceSkate)iceSkate.volume=0;
        if(early)early.volume=0;
        wetPan=snowPan=gravelAt=passCooldown=0;
        passing[0]=passing[1]=false;
        leftWall=rightWall=probeAt=nearAt=knockAt=absAt=frontPan=rearPan=0;
        waterMix=iceMix=snowMix=gravelMix=driveLoad=0;
        foreach(var source in accents) if(source) source.Stop();
        StopPad();
    }
    void AnimateBody(){
        float dt=Time.deltaTime;
        float decay=Exp(-10*dt);
        shiftKick*=decay; touchdown*=decay; bite*=decay; boostPunch*=Exp(-7*dt);
        impactTime*=Exp(-9*dt);
        boostTail=MoveTowards(boostTail,0,dt*3.4f);
        physicalBoost=MoveTowards(physicalBoost,BoostDelivery,dt*(Delivering?10:boosting?12:3.6f));
        if(torqueReturn!=0 && cut<=0){
            springSpeed.x-=torqueReturn*3.8f;
            shiftKick=-torqueReturn*.32f;
            torqueReturn=0;
        }
        float compression=0,roll=0,pitch=0;
        for(int i=0;i<4;i++){
            if(!contact[i]) continue;
            float displacement=offset[i]*.25f;
            compression+=displacement;
            roll+=Sign(mounts[i].x)*displacement;
            pitch+=(i<2?1:-1)*displacement;
        }
        float weight=grounded*.25f;
        Vector3 target=new Vector3(
            Clamp(-acceleration.z*.085f*weight+pitch*6,-1,1.5f),
            Clamp(-compression*.16f,-.018f,.018f),
            Clamp(acceleration.x*.085f*weight-roll*6,-1.65f,1.65f));
        // Integrate the visual spring in short steps even during a frame hitch.
        for(float left=Min(dt,.08f);left>0;left-=.008f){
            float h=Min(left,.008f);
            springSpeed+=((target-attitude)*380f-springSpeed*27f)*h;
            attitude+=springSpeed*h;
        }
        if(!visualBody) return;
        Quaternion tilt=bodyMotion?Quaternion.Euler(Clamp(attitude.x,-1.6f,2),0,Clamp(attitude.z,-2.2f,2.2f)):Quaternion.identity;
        Vector3 lift=bodyMotion?Vector3.up*Clamp(attitude.y,-.033f,.022f):Vector3.zero;
        Vector3 pivot=massCenter;
        visualBody.SetLocalPositionAndRotation(pivot+tilt*(bodyRest-pivot)+lift,tilt*restRotation);
        if(followers!=null)foreach(var f in followers)
            if(f.part)f.part.SetLocalPositionAndRotation(pivot+tilt*(f.rest-pivot)+lift,tilt*f.rotation);
        if(steeringWheel) steeringWheel.SetLocalPositionAndRotation(pivot+tilt*(wheelRestPosition-pivot)+lift,tilt*wheelRotation);
    }
}
