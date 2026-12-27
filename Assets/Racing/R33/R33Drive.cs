using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

[RequireComponent(typeof(Rigidbody))]
public partial class R33Drive : MonoBehaviour
{
    public RaceRoute route;
    [SerializeField] private bool menuDisplay;
    [System.NonSerialized]public bool ai;
    [System.NonSerialized]public Material rivalPaint;
    public void AIInput(float steering,float gas)
    {
        if (startHeld) return;
        axis = steering;
        throttle = gas;
    }

    bool startHeld;
    RigidbodyConstraints preStartConstraints;

    internal void SetStartHold(bool hold)
    {
        if (startHeld == hold) return;
        startHeld = hold;
        if (hold)
        {
            drift=air=impact=cut=driveRecovery=0;
            boosting=false;
            ResetFeedback();
            preStartConstraints = rb.constraints;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.constraints |= RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ |
                RigidbodyConstraints.FreezeRotationY;
            axis = throttle = 0f;
            hand = driftRequested = boostEnabled = reset = false;
        }
        else rb.constraints = preStartConstraints;
    }
    public Transform[] hubs, spins;
    public Material brakeLens, headlights;
    public AudioClip idle,pull,redline,wind,asphalt,gravel,screech,jet,shift,pop,ignition,crash,landing,scrape;
    [SerializeField] private AudioMixer raceMix;
    [Header("RB26 and five-speed AWD")]
    public float finalDrive=4.111f, power=1, redlineRPM=7900, topKph=275;
    public float[] ratios={5.9591f,2.97955f,1.98637f,1.48978f,1.19182f,0.99318f};
    public AnimationCurve torque=new AnimationCurve(new Keyframe(900,190),new Keyframe(3000,305),new Keyframe(4400,368),new Keyframe(6800,289),new Keyframe(7900,210));
    [Range(.1f,.6f)] public float frontShare=.37f;
    public float braking=11, drag=.43f, downforce=.52f, grip=1.24f;
    [Header("Barrier scraping")]
    [Min(0f)] public float wallScrapeDeceleration = 1.8f;
    [Min(0f)] public float wallScrapeDrag = .12f;
    [Header("Wheel contact and body")]
    public float radius=.326f, rideHeight=0, travel=.16f, spring=38500, damper=4100, antiRoll=5400, camber=0;
    public Vector3 massCenter=new(0,.425f,.07f);
    public float maxLock=35, stability=3, driftGrip=.58f, driftAssist=3, boostForce=6400;
    [Range(0,1)]public float tractionControl=1,abs=1;
    public float speed {get;private set;}
    public float rpm {get;private set;}
    public float slip {get;private set;}
    public int gear {get;private set;}
    public int grounded {get;private set;}
    public float drift,charge=1,impact;
    public bool boosting,brakingNow,reverse,offroad;
    public Rigidbody rb {get;private set;}
    public float throttle {get;private set;}
    public string state=>grounded==0?"AIR":drift>.75f?"DRIFT":drift>.02f?(hand?"ENTRY":"RECOVER"):boosting?"BOOST":offroad?"LOOSE":"GRIP";
    Vector3[] mounts=new Vector3[4];
    
    float[] offset=new float[4],spin=new float[4],angle=new float[4];
    RaycastHit[] hits=new RaycastHit[4];
    private readonly float[] snowDepth = new float[4];
    readonly float[] trackSnow = new float[4];
    readonly bool[] asphaltContact = new bool[4];
    readonly Collider[] roadColliders=new Collider[4];
    readonly string[] surfaceNames=new string[4];
    readonly float[] looseGround=new float[4];
    private readonly float[] roadGrip = new float[4];
    private const float Wheelbase = 2.72f;
    private const float CornerAcceleration = 15f;
    bool[] contact=new bool[4];
    internal const float UpshiftRpm=6900f;
    float steer,axis,cut,rollTime,air,hitDelay;
    bool hand, reset, driftRequested, boostEnabled, boostControlHeld;
    private const float SkidLifetime = 14f;
    private Transform[] tireContacts = new Transform[4];
    private SimpleCarAutopilot autopilot;
    internal bool OnAutopilot => autopilot && autopilot.enabled;
    AudioSource[] loop;
    AudioSource shots, impacts;
    float scrapeGain, scrapeUntil;
    float lastWallDragStep = float.NegativeInfinity;
    R33SkidMark[] rubber=new R33SkidMark[4];
    SnowWheelSpray wheelSpray;
    readonly Vector3[] lastPatch=new Vector3[4];
    readonly bool[] tracking=new bool[4];
    readonly float[] slush=new float[4];
    internal float PowderNoise, SplashNoise;
    internal float ConditionGrip=1f;
    readonly float[] pool = new float[4], wetness = new float[4], wheelSlip = new float[4];

    internal AudioSource WeatherAudio(string clip, bool loop)
    {
        var source = NewAudioSource(FindBus(loop ? "Boost and Wind" : "SFX and Impacts"));
        source.clip = Resources.Load<AudioClip>("RidgeFX/" + clip);
        source.loop = loop;
        source.spatialBlend = 0;
        return source;
    }
    ParticleSystem[] smoke=new ParticleSystem[4];
    R33Lamps lamps;
    readonly float[] wheelRate = new float[4];
    R33Sidewalls sidewalls;
    public Material trailMat,smokeMat;
    public void Respawn(int i, float segmentFraction = 0, float lateralOffset = 0f)
    {
        var p=route.Center;
        var heading = Quaternion.LookRotation(p[(i+1)%p.Length] - p[i]);
        Vector3 position = Vector3.Lerp(p[i], p[(i+1)%p.Length], segmentFraction) + Vector3.up * .25f +
            heading * Vector3.right * lateralOffset;
        rb.position = position;
        rb.rotation = heading;
        if (lateralOffset != 0f) transform.SetPositionAndRotation(position, heading);
        rb.linearVelocity=rb.angularVelocity=Vector3.zero;
        ResetFeedback();
        drift=steer=rollTime=air=cut=impact=speed=slip=0; gear=0;
        rpm=925;reverse=brakingNow=offroad=false;grounded=0;
        PowderNoise=SplashNoise=0;
        scrapeGain = scrapeUntil = hitDelay = driveRecovery = lastRailLoss = 0f;
        barrierStrikes=0;
        reset = false;
        axis = throttle = 0f;
        hand = driftRequested = boostEnabled = boosting = false;
        for (int j = 0; j < 4; j++)
        {
            EndSkidMark(j);
            contact[j]=tracking[j]=false;
            if(smoke[j])smoke[j].Clear();
            wheelSlip[j]=0;
            wheelRate[j] = 0f;
        }
    }
    readonly System.Collections.Generic.List<int> straightBumps = new();
    Transform visualBody, steeringWheel;
    Vector3 wheelRestPosition;
    Vector3 bodyRest;

    void PlaceBumps()
    {
        var road = route.Center;
        float distance = 0;
        float next = 95;
        for (int i = 6; i < road.Length - 6; i++)
        {
            distance += Vector3.Distance(road[i-1], road[i]);
            if (distance < next) continue;
            Vector3 entry = road[i] - road[i-6];
            Vector3 exit = road[i+6] - road[i];
            if (Vector3.Angle(entry, exit) > 3.5f) continue;
            straightBumps.Add(i);
            next = distance + 780;
        }
    }

    float RoadRise(Vector3 point)
    {
        // A smooth eight-metre swell sampled at each contact, independent of frame rate.
        foreach (int index in straightBumps)
        {
            var center = route.Center[index];
            float distanceSquared = (point - center).sqrMagnitude;
            if (distanceSquared >= 64) continue;

            var road = route.Center;
            float along = Vector3.Dot(point-center,(road[index+1]-road[index-1]).normalized);
            if (Abs(along) < 4) return .018f * (1 + Cos(PI * along / 4));
        }
        return 0;
    }

    void Awake()
    {
        if (menuDisplay) return;
        PlaceBumps();
        steeringWheel = transform.Find("Agera Steering");
        if (steeringWheel)
        {
            wheelRestPosition = steeringWheel.localPosition;
            wheelRotation = steeringWheel.localRotation;
        }
        visualBody = transform.Find("Agera Body");
        if (visualBody) { bodyRest = visualBody.localPosition; restRotation=visualBody.localRotation; }
        TryGetComponent(out autopilot);
        rb=GetComponent<Rigidbody>();rb.centerOfMass=massCenter;rb.maxAngularVelocity=5;
        for(int i=0;i<4;i++){
            mounts[i]=transform.InverseTransformPoint(hubs[i].position);
            
            var obj=new GameObject("Contact "+i);obj.transform.SetParent(transform,false);
            tireContacts[i] = obj.transform;
            var ps=smoke[i]=obj.AddComponent<ParticleSystem>();ps.Stop();
            var main=ps.main;main.startLifetime=.65f;main.startSpeed=.54f;main.startSize=.72f;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startColor=new Color(.8f,.84f,.88f,.115f);
            var em=ps.emission;em.rateOverTime=0;
            var sz=ps.sizeOverLifetime;sz.enabled=true;sz.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.3f,1,2.9f));
            var col=ps.colorOverLifetime;col.enabled=true;var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});col.color=grad;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=smokeMat;ps.Play();
        }
        if (ai) return;
        var engine = FindBus("Engine");
        var tires = FindBus("Tires and Surface");
        var rush = FindBus("Boost and Wind");
        var sfx = FindBus("SFX and Impacts");
        var clips = new[] { idle, pull, redline, wind, asphalt, gravel, screech, jet, scrape };
        var buses = new[] { engine, engine, engine, rush, tires, tires, tires, rush, sfx };
        loop = new AudioSource[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            var source = loop[i] = NewAudioSource(buses[i], i<3 ? i : -1);
            source.clip = clips[i];
            source.loop = true;
            source.volume = 0f;
            if (source.clip) source.Play();
        }
        shots = NewAudioSource(sfx);
        impacts = NewAudioSource(sfx);
        InitDrivingLayers();
        Play(ignition, .38f);
    }
    private AudioMixerGroup FindBus(string group)
    {
        if (!raceMix) return null;
        var groups = raceMix.FindMatchingGroups(group);
        return groups.Length > 0 ? groups[0] : null;
    }

    private AudioSource NewAudioSource(AudioMixerGroup bus, int engineIndex=-1)
    {
        GameObject host=gameObject;
        if(engineIndex>=0){
            host=new GameObject("Engine layer "+engineIndex);
            host.transform.SetParent(transform,false);
        }
        var source = host.AddComponent<AudioSource>();
        if(engineIndex>=0)returns[engineIndex]=host.AddComponent<RidgeReflectedSound>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = bus;
        return source;
    }

    void Play(AudioClip clip,float gain){if(soundFX&&!ai&&clip&&shots)shots.PlayOneShot(clip,gain);}

    private void PlayImpact(AudioClip clip, float gain, float pitch)
    {
        if (!soundFX || !clip || !impacts) return;
        impacts.pitch = pitch;
        impacts.PlayOneShot(clip, gain);
    }
    void Update(){
        if (RacePauseMenu.IsPaused) {StopPad(); return;}
        if(ai || menuDisplay)return;
        // Commit the cue before all LateUpdate consumers, regardless of camera script order.
        boostPunch *= Exp(-7 * Time.deltaTime);
        AdvanceNitro(Time.deltaTime);
        SetBoostState(BoostDelivery, ignitionTier);
        var k=Keyboard.current;var pad=Gamepad.current;
        float x=0,y=0;
        driftRequested = false;
        bool boostPressed = k?.spaceKey.isPressed == true || pad?.buttonWest.isPressed == true;
        bool toggleBoost = boostPressed && !boostControlHeld;
        boostControlHeld = boostPressed;
        if(!startHeld && !OnAutopilot && k!=null){
            x=(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);
            y=(k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0);
            driftRequested = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            reset |= k.rKey.wasPressedThisFrame;
        }
        keySteering=x!=0;
        if(keySteering||y!=0||driftRequested||k?.spaceKey.isPressed==true)usingPad=false;
        else if(pad!=null && (pad.leftStick.ReadValue().sqrMagnitude>.01f || pad.leftTrigger.ReadValue()>.05f ||
            pad.rightTrigger.ReadValue()>.05f || pad.buttonWest.isPressed || pad.buttonSouth.isPressed))usingPad=true;
        if(!startHeld && !OnAutopilot && pad!=null){
            // Read the processed stick once, preserving the Input System dead zone.
            if(x==0)x=pad.leftStick.ReadValue().x;
            if(y==0)y=pad.rightTrigger.ReadValue()-pad.leftTrigger.ReadValue();
            driftRequested |= pad.buttonSouth.isPressed;
            reset |= pad.selectButton.wasPressedThisFrame;
        }
        if(!OnAutopilot){
            if(throttle>.7f&&y<=0&&rpm>5000)Play(pop,.17f);
            throttle=y;axis=x;
        }
        if (!startHeld && !OnAutopilot && toggleBoost) ToggleBoost();
        impact=MoveTowards(impact,0,Time.deltaTime*3);
        MixDrivingAudio();
        MixPad();

    }
    private void MixDrivingAudio()
    {
        float revs = Clamp01(rpm / redlineRPM);
        float motion = Clamp01(speed / topKph);
        RoadMix(motion,revs);
        float slide = grounded >= 2
            ? InverseLerp(5f, 24f, Abs(slip)) * InverseLerp(14f, 62f, speed)
            : 0f;
        float tireLoad = grounded > 0 ? Max(slide,Max(frontScrub*.78f,rearScrub)) : 0f;
        float scrape = Time.time < scrapeUntil ? scrapeGain : 0f;

        void Mix(int layer, float gain, float pitch)
        {
            var source = loop[layer];
            if(!soundFX) gain=0;
            if(layer<=3) gain*=1-.48f*impactTime-.12f*tireLoad;
            float rate = gain>source.volume ? 15f : layer==8?25f:layer==6?14f:7f;
            source.volume = Lerp(source.volume, Clamp01(gain), 1f - Exp(-rate * Time.deltaTime));
            source.pitch = pitch;
        }

        Mix(0, .29f * Clamp01(1f - revs * 3f), .9f + revs);
        Mix(1, (.13f + .27f * driveLoad) * Clamp01(revs * 4f), .6f + revs * .87f);
        Mix(2, Max(0f, revs - .67f) * .9f, .65f + revs * .52f);
        Mix(3, Pow(motion,1.55f) * .42f*(1-.35f*physicalBoost), .8f + motion * .55f);
        Mix(4, grounded > 0 ? motion*.22f*(1-tireLoad*.45f)*(1-.48f*waterMix)*(1-snowMix)*(1-gravelMix) : 0f, .88f + motion * .28f);
        Mix(5, grounded > 0 ? motion * .39f*gravelMix : 0f, .89f + motion * .23f);
        float rear=grounded>0?Max(rearScrub,slide):0;
        Mix(6,rear*.55f*RubberLevel,.82f+motion*.15f+rear*.09f);
        loop[6].panStereo=rearPan;
        Mix(7, physicalBoost*(.39f-.21f*Windup+.1f*boostPunch), .91f + motion * .18f-.19f*boostTail+.32f*Windup);
        Mix(8, scrape * .58f, .87f + scrape * .24f);
    }

    readonly Matrix4x4[] shadowPatches=new Matrix4x4[5];
    internal void DrawContactShade(Camera view){
        int n=0;
        Vector3 middle=Vector3.zero,normal=Vector3.zero;
        for(int i=0;i<4;i++){
            if(!contact[i])continue;
            Vector3 point=hits[i].point;
            middle+=point;normal+=hits[i].normal;
            shadowPatches[n++]=Matrix4x4.TRS(point,transform.rotation,new Vector3(.245f,.19f,.39f));
        }
        if(n>=3){
            var heading=Vector3.ProjectOnPlane(transform.forward,normal);
            if(heading.sqrMagnitude>.001f){
                var pose=Quaternion.LookRotation(heading,normal.normalized);
                shadowPatches[n]=Matrix4x4.TRS(middle/n,pose,new Vector3(1.12f,.25f,2.22f));
                n++;
            }
        }
        RidgeContactShade.Draw(view,shadowPatches,n);
    }

    readonly float[] looseBank = new float[4];
    float nextBankThump;

    void PushThroughBank(int wheel,RaycastHit hit,Vector3 velocity,Vector3 axis,float lateral,
                         int sample,float depth,float load)
    {
        float across=Abs(lateral);
        if(across<=5.28f || across>=6.21f || load<50 || looseBank[wheel]<=0)return;
        int side=lateral<0?-1:1;
        float shape=InverseLerp(5.28f,5.89f,across)*InverseLerp(6.21f,5.89f,across);
        float amount=Clamp01(shape*depth*looseBank[wheel]*RidgeSnow.Crest(sample,side)/.32f);
        Vector3 outward=Vector3.ProjectOnPlane(axis*side,hit.normal).normalized;
        Vector3 tangent=Vector3.ProjectOnPlane(velocity,hit.normal);
        float closing=Max(0,Vector3.Dot(tangent,outward));
        // Dissipate speed at the loaded wheel. Don't push a stationary car or replace rail contacts.
        float weight=amount*Min(load,rb.mass*3.6f);
        rb.AddForceAtPosition(-weight*(tangent.normalized*Min(.37f,tangent.magnitude*.026f)
            +outward*Min(.82f,closing*.19f)),hit.point);
        if(ai || amount<.12f || closing<1.3f || Time.time<nextBankThump)return;
        nextBankThump=Time.time+.34f;
        float pan=Clamp(Vector3.Dot(transform.right,outward),-1,1);
        float strength=Clamp01(amount*(.45f+closing*.13f));
        Accent(puff,.22f+.48f*strength,.57f,pan);
        if(Time.time>=hitDelay){
            sideHit=pan;lean=0;
            Signal(Cue.Hit,strength*.28f);
        }
    }

    void FixedUpdate(){
        if(menuDisplay || !rb)return;
        if (OnAutopilot)
        {
            autopilot.GetControls(out axis, out float cruiseThrottle);
            throttle = cruiseThrottle;
            hand = driftRequested = boostEnabled = reset = false;
        }
        float dt=Time.fixedDeltaTime;
        Vector3 up=transform.up,forward=transform.forward,v=rb.linearVelocity;
        float vz=Vector3.Dot(forward,v),vx=Vector3.Dot(transform.right,v);
        BeginSample(v,dt);
        speed=3.6f*Sqrt(vz*vz+vx*vx);slip=Atan2(vx,Max(2,Abs(vz)))*Rad2Deg;
        rollTime=up.y<.25f?rollTime+dt:0;
        if(reset||rollTime>2||rb.position.y<route.Center[route.Nearest(rb.position)].y-12){Respawn(route.Nearest(rb.position));reset=false;return;}
        steer=MoveTowards(steer,axis,dt*(axis==0?6:keySteering && steer*axis<0?keyReversal:3.8f));
        brakingNow=vz*throttle<0&&Abs(vz)>.65f;reverse=vz<-.65f;
        float engineRpm=Abs(vz)*9.5493f/radius*finalDrive;
        cut-=dt;
        if(cut<=0){
            int old=gear;
            if(engineRpm*ratios[gear]>UpshiftRpm&&gear<ratios.Length-1)gear++;
            else if(gear>0&&engineRpm*ratios[gear-1]<5350)gear--;
            if(gear!=old){
                cut=.14f;
                if(speed>7 && !startHeld){
                    Signal(Cue.Shift,gear>old?1:-1);
                    Play(shift,gear>old?.23f:.17f);
                }
            }
        }
        float ratio=ratios[gear];
        rpm=Clamp(Max(925+Abs(throttle)*2100,engineRpm*ratio),900,redlineRPM);
        grounded=0;offroad=false;
        var rain = RidgeRain.Active;
        float wet = rain?.RoadWater ?? 0;
        PowderNoise=SplashNoise=0;
        float totalRoadGrip = 0f;
        Vector3 contactNormal = Vector3.zero;
        for(int i=0;i<4;i++){
            var mount=mounts[i];mount.y=radius+travel+rideHeight;
            contact[i]=Physics.Raycast(transform.TransformPoint(mount),-up,out hits[i],radius+2*travel,~(1<<gameObject.layer),QueryTriggerInteraction.Ignore);
            offset[i]=contact[i]?radius+travel-hits[i].distance:-travel;
            if(!contact[i]) tracking[i]=false;
            if(contact[i]){
                grounded++;
                var hitCollider=hits[i].collider;
                if(roadColliders[i]!=hitCollider){
                    roadColliders[i]=hitCollider;
                    surfaceNames[i]=hitCollider.name;
                }
                string surface=surfaceNames[i];
                float dryGrip = SurfaceGrip(surface);
                looseGround[i]=dryGrip<.75f?1:0;
                offroad |= dryGrip < 1f;
                bool asphalt = surface == "Road" || surface == "EdgePaint";
                asphaltContact[i] = asphalt;
                var point=hits[i].point;
                trackSnow[i] = asphalt ? RidgeSnow.RoadCover(point.y) :
                    surface == "Ravines and cut banks" ? RidgeSnow.TerrainCover(point.y,hits[i].normal.y) : 0f;
                float ice=0; slush[i]=0;
                wetness[i] = surface == "Road" && hits[i].point.y < RidgeRain.RainAltitude ? wet : 0;
                pool[i]=wetness[i]>0 ? rain.Depth(point) : 0;
                bool active=rain!=null && (trackSnow[i]>0 || wetness[i]>0);
                if(active)
                {
                    rain.Surface.Read(point,ref wetness[i],ref pool[i],ref trackSnow[i],out ice,out slush[i]);
                    if(tracking[i]) rain.Surface.Sweep(lastPatch[i],point,wetness[i],trackSnow[i]);
                    lastPatch[i]=point;
                    PowderNoise=Max(PowderNoise,trackSnow[i]);
                    SplashNoise=Max(SplashNoise,pool[i]*wetness[i]);
                }
                looseBank[i]=trackSnow[i]>.001f && hits[i].normal.y>.72f
                    ? (active ? rain.Surface.LooseBank(point) : 1f) : 0f;
                snowDepth[i]=surface=="Road" ? trackSnow[i] : 0f;
                if(surface!="Road") { ice=0; slush[i]=0; }
                iceDepth[i]=ice;
                tracking[i]=active;
                roadGrip[i]=Max(.4f,Lerp(dryGrip,.68f,snowDepth[i])-.16f*ice-.05f*slush[i]);
                wheelSlip[i]=0;
                if (wetness[i] > 0)
                {
                    var velocity = rb.GetPointVelocity(hits[i].point);
                    float lateral = Abs(Vector3.Dot(velocity, transform.right));
                    float longitudinal = Abs(Vector3.Dot(velocity, forward) - wheelRate[i]*Deg2Rad*radius);
                    wheelSlip[i] = Clamp01((lateral + longitudinal*.55f)/Max(4, speed*.07f));
                    float hydro = SmoothStep(0,1,InverseLerp(62,118,speed)+.24f*wheelSlip[i])*pool[i];
                    float gripScale = .86f-pool[i]*(.16f+.09f*wheelSlip[i])-.39f*hydro;
                    roadGrip[i] *= Lerp(1,gripScale,wetness[i]);
                    offset[i] -= .018f*pool[i]*wetness[i];
                }
                totalRoadGrip += roadGrip[i];
                contactNormal += hits[i].normal;
                if (surface == "Road") offset[i] += RoadRise(hits[i].point);
            }
        }
        float surfaceGrip = ConditionGrip = grounded > 0 ? totalRoadGrip / grounded : 1f;
        hand = driftRequested && Abs(axis) > (hand?.10f:.16f) && vz > 6f && grounded >= 2 && up.y > .5f;
        float recovery=Max(.25f,Min(.45f,releaseTime+.18f*Clamp01(1-surfaceGrip)+.08f*InverseLerp(7,32,Abs(slip))));
        drift = MoveTowards(drift,hand?1:0,dt/Max(.05f,hand?entryTime:recovery));

        float lockAngle = maxLock / (1f + speed * speed * .000164f);
        // Grip steering limits the requested cornering force before the tires saturate.
        float gripLock = Atan2(Wheelbase * CornerAcceleration * surfaceGrip, vz * vz) * Rad2Deg;
        float steerDeg = steer * Lerp(Min(lockAngle,gripLock),lockAngle,drift);
        if (gripAssist) steerDeg += drift * Clamp(slip, -27f, 27f) * (.095f + .32f * drift);

        if(grounded==0){
            airborneVelocity=v.y;
            air+=dt;rb.AddTorque(Vector3.Cross(up,Vector3.up)*4-rb.angularVelocity*1.2f,ForceMode.Acceleration);
        }else{
            if(air>.13f && Time.time>=landingDelay && !startHeld){
                Vector3 incoming=v;
                incoming.y=Min(v.y,airborneVelocity);
                float normalSpeed=-Vector3.Dot(incoming,contactNormal.normalized);
                if(normalSpeed>1.4f)touchdownSpeed=normalSpeed;
            }
            air = 0f;
            float target = Clamp(vz * Tan(steerDeg * Deg2Rad) / Wheelbase, -1.35f, 1.35f);
            float yaw = Vector3.Dot(rb.angularVelocity, up);
            float yawResponse = stability*Lerp(1.45f,1,drift);
            float assist = (target - yaw) * yawResponse * Lerp(1,surfaceGrip,wet);
            if (gripAssist) assist += drift * (steer * .9f + slip * .028f) * driftAssist;
            rb.AddTorque(up * Clamp(assist, -6f, 6f) * Clamp01(speed / 25f), ForceMode.Acceleration);
            if (gripAssist && grounded >= 2 && up.y > .5f)
            {
                var roadRight = Vector3.Cross(contactNormal.normalized, forward).normalized;
                float lateralSpeed = Vector3.Dot(v, roadRight);
                float correction = Clamp(lateralSpeed * 8f, -6f * surfaceGrip, 6f * surfaceGrip);
                rb.AddForce(-roadRight * correction * (1-drift), ForceMode.Acceleration);
            }
            rb.AddForce(-up*downforce*v.sqrMagnitude);
        }
        UpdateBoost(vx, dt);
        float thrust=torque.Evaluate(rpm)*power*ratio*finalDrive*.9f/radius*throttle*(cut>0?.24f:1)+(boosting && throttle >= 0f && vz >= -.65f ? boostForce : 0f);
        // Keep steering and service brakes available during the torque dip.
        if(throttle>=0) thrust*=1f-.45f*driveRecovery;
        driveRecovery=MoveTowards(driveRecovery,0,dt/Max(.01f,engineRecoverySeconds));
        thrust*=Clamp01(((throttle<0?38:topKph+(boosting?36:0))-speed)/12);
        rb.AddForce(-v*v.magnitude*drag);
        int snowSection=-1;
        Vector3 shoulderAxis=Vector3.zero;
        for(int i=0;i<4;i++){
            bool front=i<2;
            angle[i]=front?steerDeg:0;
            var em=smoke[i].emission;
            if(!contact[i]){
                wheels[i]=default;
                wheelSlip[i]=0;
                wheelRate[i]=MoveTowards(wheelRate[i],0,dt*(hand&&!front?24000:90));
                spin[i]=Repeat(spin[i]+wheelRate[i]*dt,360);
                EndSkidMark(i);
                em.rateOverTime=0;continue;
            }
            var h=hits[i];var vel=rb.GetPointVelocity(h.point);
            Vector3 f=Vector3.ProjectOnPlane(Quaternion.AngleAxis(angle[i],up)*forward,h.normal).normalized,r=Vector3.Cross(h.normal,f);
            float longV=Vector3.Dot(vel,f),latV=Vector3.Dot(vel,r);
            float load=Max(0,rb.mass*9.81f*(front?.263f:.237f)+offset[i]*spring-Vector3.Dot(vel,h.normal)*damper+(offset[i]-offset[i^1])*antiRoll);
            float mu = roadGrip[i];
            wheels[i]=new TireSample { load=load, travel=offset[i], rate=Vector3.Dot(vel,h.normal), lateral=latV, grip=mu, wet=wetness[i], snow=trackSnow[i], ice=iceDepth[i], loose=looseGround[i] };
            float budget=load*grip*mu*(front?1:Lerp(1,driftGrip,drift));
            float lat=-latV*rb.mass*.25f*Min(18,168/Max(6,Abs(longV)));
            float drive=brakingNow?0:thrust*.5f*(front?frontShare:1-frontShare);
            float decel=brakingNow?braking*Abs(throttle)*(front?1.24f:.76f):Abs(throttle)<.06f?1.05f:.16f;
            if(!front)decel+=6*drift;
            // Loose-ground drag should not act as automatic braking on snow.
            if (snowDepth[i] == 0f && wetness[i] == 0f) decel += (1-mu)*6;
            if (wetness[i] > 0)
            {
                lat *= mu;
                if (brakingNow) decel *= mu;
            }
            float brake=-Clamp(longV/dt,-decel,decel)*rb.mass*.25f;
            float reserve=Sqrt(Max(0,budget*budget-Pow(Min(Abs(lat),budget*.83f),2)));
            drive=Lerp(drive,Clamp(drive,-reserve,reserve),tractionControl);
            // Compare cornering demand with the grip left while braking or accelerating.
            float used=Min(Abs(drive+brake),budget*.93f);
            float lateralBudget=Sqrt(Max(1,budget*budget-used*used));
            wheels[i].saturation=Abs(lat)/lateralBudget;
            if(brakingNow && load>100 && Abs(brake)>reserve && speed>10)
                absPulse=Max(absPulse,abs*Clamp01((Abs(brake)-reserve)/Max(1,Abs(brake))));
            brake=Lerp(brake,Clamp(brake,-reserve,reserve),abs);
            var force=Vector2.ClampMagnitude(new Vector2(drive+brake,lat),budget);
            rb.AddForceAtPosition(h.normal*load+f*force.x+r*force.y,h.point);
            wheelRate[i]=longV/radius*Rad2Deg*(front?1:1-SmoothStep(0,1,drift));
            spin[i]=Repeat(spin[i]+wheelRate[i]*dt,360);
            float amount = Clamp01((Abs(latV) - 1.3f) / 4f + (!front ? drift*.6f : 0f)) * Clamp01(speed / 25f)*Clamp01(load/1800);
            var tire = tireContacts[i];
            tire.SetPositionAndRotation(h.point + h.normal * .023f, Quaternion.LookRotation(h.normal, f));
            float snow = trackSnow[i];
            float motion = Vector3.ProjectOnPlane(vel, h.normal).magnitude;
            if (motion>.25f && (snow>.001f || (asphaltContact[i] && wetness[i]<.12f && amount>.38f)))
                AddSkidMark(i, tire, snow, Clamp(latV / 7f, -1f, 1f));
            else EndSkidMark(i);
            em.rateOverTime = !asphaltContact[i] || snow>.001f ? 0 : InverseLerp(.22f,1,amount)*47f*(1-wetness[i])*(1-snow);
            if (wetness[i] > 0 && motion > 4f)
                rain.Spray.Emit(i,h,f,r,longV,latV,Max(amount,wheelSlip[i]),pool[i],wetness[i]*(front?.63f:1f),load,dt);
            if (snow > 0f && motion > .25f)
            {
                wheelSpray ??= new SnowWheelSpray(transform);
                // Streamed collision meshes have no UVs. Use the same route frame as BuildBanks.
                var path=route.Center;
                if(snowSection<0){
                    snowSection=Clamp(route.Nearest(rb.position),1,path.Length-2);
                    shoulderAxis=Vector3.Cross(Vector3.up,path[snowSection+1]-path[snowSection-1]).normalized;
                }
                float lateralOffset=Vector3.Dot(h.point-path[snowSection],shoulderAxis);
                PushThroughBank(i,h,vel,shoulderAxis,lateralOffset,snowSection,snow,load);
                float bank=InverseLerp(5.28f,5.89f,Abs(lateralOffset))*snow*looseBank[i];
                wheelSpray.Emit(i, h, f, r, longV, latV, snow*(1-.64f*slush[i]), Max(amount,bank), wheelRate[i], radius, dt);
            }
        }
        EndSample(dt);
    }
    private static float SurfaceGrip(string surface)
    {
        const System.StringComparison ignoreCase = System.StringComparison.OrdinalIgnoreCase;
        if (surface.Contains("grass", ignoreCase) || surface.Contains("hill", ignoreCase)) return .5f;
        if (surface.Contains("gravel", ignoreCase)) return .66f;
        return surface.Contains("wet", ignoreCase) ? .79f : 1f;
    }

    private void ToggleBoost()
    {
        boostEnabled = !boostEnabled && charge > 0f;
    }

    private void UpdateBoost(float sidewaysSpeed, float deltaTime)
    {
        bool wasBoosting=boosting;
        boosting = boostEnabled && charge > 0f;
        if(boosting&&!wasBoosting)ignitionPending=true;
        if(!boosting&&wasBoosting){
            if(!ignitionPending)Signal(Cue.Release,1);
            ignitionPending=false;
        }
        if(ignitionPending && Delivering && charge>0){
            Signal(Cue.Ignite,1);
            ignitionPending=false;
        }
        launchAmount=Clamp01(charge/.025f);
        bool sliding = hand && grounded >= 2 && transform.up.y > .5f &&
            Abs(sidewaysSpeed) >= 1.1f && Abs(slip) >= 7f;
        float refill = sliding ? Lerp(.20f, .46f, InverseLerp(7f, 26f, Abs(slip))) : air > .16f ? .08f : 0f;
        float previous=charge;
        charge = Clamp01(charge + deltaTime * (boosting ? -.25f : refill));
        if(sliding && charge>previous)earnedInSlide+=charge-previous;
        if (charge <= 0f) boostEnabled = false;
    }

    readonly System.Collections.Generic.Stack<R33SkidMark> rubberPool = new();
    readonly System.Collections.Generic.Stack<R33SkidMark> snowPool = new();

    private void AddSkidMark(int wheel, Transform contactPoint, float snow, float slide)
    {
        if (!trailMat) return;
        bool packed=snow>.001f;
        if(rubber[wheel] && rubber[wheel].SnowTrack!=packed) EndSkidMark(wheel);
        var previous = rubber[wheel];
        if (previous && previous.Full)
            EndSkidMark(wheel);
        if (!rubber[wheel])
        {
            rubber[wheel] = R33SkidMark.Rent(trailMat, packed, packed ? snowPool : rubberPool);
            if (previous && previous.Full)
                rubber[wheel].ContinueFrom(previous);
        }
        rubber[wheel].Add(contactPoint.position, contactPoint.forward, snow, slide);
    }

    private void EndSkidMark(int wheel)
    {
        if (!rubber[wheel]) return;
        rubber[wheel].Finish(rubber[wheel].SnowTrack ? 30f : SkidLifetime);
        rubber[wheel] = null;
    }

    void LateUpdate(){
        if(menuDisplay || !rb)return;
        if(lamps==null){
            lamps=new R33Lamps(this);
            CacheBodyFollowers();
        }
        AnimateBody();
        sidewalls ??= new R33Sidewalls(this);
        lamps.Update(brakingNow||hand,reverse);
        // Match the interpolated chassis between fixed physics ticks.
        float lag=rb.interpolation==RigidbodyInterpolation.Interpolate
            ? Clamp(Time.fixedDeltaTime-(Time.time-Time.fixedTime),0,Time.fixedDeltaTime) : 0;
        for(int i=0;i<4;i++){
            var p=mounts[i];p.y=radius+offset[i]-rideHeight;
            hubs[i].localPosition=Vector3.Lerp(hubs[i].localPosition,p,1-Exp(-35*Time.deltaTime));
            hubs[i].localRotation=Quaternion.Euler(0,angle[i],Sign(p.x)*camber);
            spins[i].localRotation=Quaternion.Euler(spin[i]-wheelRate[i]*lag,0,0);
        }
    }
    [Header("Barrier impacts")]
    [Range(0,.35f)] public float maximumRailLoss=.08f;
    [Range(0,.6f)] public float engineRecoverySeconds=.18f;
    float driveRecovery;
    internal float lastRailLoss;
    internal int barrierStrikes;

    void AbsorbBarrierHit(Vector3 normal,float closing,bool soft)
    {
        // PhysX has already resolved the normal. Remove only residual horizontal
        // travel along the barrier, without adding rebound or changing vertical speed.
        float severity=SmoothStep(0,1,InverseLerp(3.5f,16f,closing));
        if(severity<=0 || rb.isKinematic || startHeld || OnAutopilot)return;
        Vector3 along=Vector3.Cross(Vector3.up,normal).normalized;
        float tangent=Vector3.Dot(rb.linearVelocity,along);
        float loss=Min(Abs(tangent)*maximumRailLoss,closing*.22f)*severity;
        lastRailLoss=loss*(soft?.7f:1);
        rb.linearVelocity-=along*(lastRailLoss*Sign(tangent));
        driveRecovery=severity*(soft?.45f:1f);
        barrierStrikes++;
    }
    void OnCollisionEnter(Collision collision)
    {
        float hitSpeed = 0f;
        Vector3 normalHit=Vector3.zero;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Abs(normal.y) < .8f)
            {
                // Collision.relativeVelocity can use the opposite orientation from
                // the contact normal. Only the normal component transfers energy.
                float closing=Abs(Vector3.Dot(collision.relativeVelocity,normal));
                if(closing>hitSpeed){hitSpeed=closing;normalHit=normal;}
            }
        }
        if (hitSpeed > 2.8f && Time.time >= hitDelay)
        {
            bool powder=SoftBank(collision.collider,transform.position.y);
            if(!collision.rigidbody && Abs(normalHit.y)<.45f)
                AbsorbBarrierHit(normalHit,hitSpeed,powder);
            Vector3 localHit=transform.InverseTransformDirection(-normalHit);
            sideHit=localHit.x;lean=localHit.z;
            impact = Clamp01(hitSpeed / 13f);
            float force = InverseLerp(2.8f, 17f, hitSpeed);
            float horizontal=Vector3.Dot(collision.GetContact(0).point-transform.position,transform.right);
            if(Abs(lean)>.75f)sideHit=Clamp(horizontal*.45f,-.4f,.4f);
            force=Max(force,Min(.55f,collision.impulse.magnitude/(rb.mass*22)));
            Signal(Cue.Hit,powder?force*.48f:force);
            if(impacts) impacts.panStereo=sideHit*.72f;
            if(powder) Accent(puff,.76f,.58f,sideHit);
            else if(collision.rigidbody) Accent(clunk,.29f+.52f*force,.68f,sideHit);
            else if(hitSpeed<4.5f) Accent(clunk,.17f,1.14f,sideHit*.75f);
            else PlayImpact(crash,Lerp(.22f,.93f,force),Lerp(1.13f,.86f,force));
            hitDelay = Time.time + .24f;
        }
        OnCollisionStay(collision);
    }

    void OnCollisionStay(Collision collision)
    {
        float strength = 0f;
        Vector3 wallVelocity = Vector3.zero;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Abs(normal.y) < .45f)
            {
                float alongWall = Vector3.ProjectOnPlane(rb.linearVelocity, normal).magnitude;
                strength = Max(strength, InverseLerp(4.5f, 23f, alongWall));
                Vector3 horizontalNormal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
                Vector3 tangent = Vector3.ProjectOnPlane(
                    Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up), horizontalNormal);
                if (tangent.sqrMagnitude > wallVelocity.sqrMagnitude) wallVelocity = tangent;
            }
        }
        // Apply once per physics step, even at seams between barrier colliders.
        // Oppose motion along the wall without changing suspension or jump velocity.
        float wallSpeed = wallVelocity.magnitude;
        if (wallSpeed > .1f && lastWallDragStep != Time.fixedTime)
        {
            float deceleration = Min(wallSpeed / Time.fixedDeltaTime,
                wallScrapeDeceleration + wallScrapeDrag * wallSpeed);
            rb.AddForce(-wallVelocity / wallSpeed * deceleration, ForceMode.Acceleration);
            lastWallDragStep = Time.fixedTime;
        }
        if (!impacts || strength<=0 || ai) return;
        float side=Sign(Vector3.Dot(collision.GetContact(0).point-transform.position,transform.right));
        bool soft=SoftBank(collision.collider,transform.position.y);
        if(Time.time>=scrapeUntil && Time.time>=hitDelay) Accent(soft?puff:clunk,.12f*strength,soft?.75f:1.55f,side*.75f);
        loop[8].panStereo=side*.72f;
        if(soft || collision.rigidbody) strength=0;
        scrapeGain = Time.time >= scrapeUntil ? strength : Lerp(scrapeGain, strength, .45f);
        scrapeUntil = Time.time + .09f;
    }
    void OnDestroy()
    {
        DisposeLayers();
        lamps?.Dispose();
        sidewalls?.Dispose();
        if (rivalPaint) Destroy(rivalPaint);
        wheelSpray?.Dispose();
    }
}



