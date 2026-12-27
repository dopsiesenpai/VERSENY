using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

[RequireComponent(typeof(Rigidbody))]
public class R33Drive : MonoBehaviour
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
    [Min(0f)] public float wallScrapeDeceleration = 5f;
    [Min(0f)] public float wallScrapeDrag = .45f;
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
    private readonly float[] powderRemainder = new float[4];
    private readonly float[] roadGrip = new float[4];
    private const float Wheelbase = 2.72f;
    private const float CornerAcceleration = 15f;
    bool[] contact=new bool[4];
    float steer,axis,cut,rollTime,air,hitDelay,skid;
    bool hand, reset, driftRequested, boostEnabled, boostControlHeld;
    private const float SkidLifetime = 14f;
    private readonly Transform[] tireContacts = new Transform[4];
    private SimpleCarAutopilot autopilot;
    internal bool OnAutopilot => autopilot && autopilot.enabled;
    AudioSource[] loop;
    AudioSource shots, impacts;
    float scrapeGain, scrapeUntil;
    float lastWallDragStep = float.NegativeInfinity;
    R33SkidMark[] rubber=new R33SkidMark[4];
    ParticleSystem powder;
    Material powderMaterial;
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
        drift=steer=rollTime=0; gear=0;
        scrapeGain = scrapeUntil = 0f;
        reset = false;
        axis = throttle = 0f;
        hand = driftRequested = boostEnabled = boosting = false;
        for (int j = 0; j < 4; j++)
        {
            EndSkidMark(j);
            wheelRate[j] = 0f;
        }
    }
    public float DashSpeed => speed * (260f / 180f);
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
        }
        visualBody = transform.Find("Agera Body");
        if (visualBody) bodyRest = visualBody.localPosition;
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
            var source = loop[i] = NewAudioSource(buses[i]);
            source.clip = clips[i];
            source.loop = true;
            source.volume = 0f;
            if (source.clip) source.Play();
        }
        shots = NewAudioSource(sfx);
        impacts = NewAudioSource(sfx);
        Play(ignition, .38f);
    }
    private AudioMixerGroup FindBus(string group)
    {
        if (!raceMix) return null;
        var groups = raceMix.FindMatchingGroups(group);
        return groups.Length > 0 ? groups[0] : null;
    }

    private AudioSource NewAudioSource(AudioMixerGroup bus)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = bus;
        return source;
    }

    void Play(AudioClip clip,float gain){if(!ai&&clip&&shots)shots.PlayOneShot(clip,gain);}

    private void PlayImpact(AudioClip clip, float gain, float pitch)
    {
        if (!clip || !impacts) return;
        impacts.pitch = pitch;
        impacts.PlayOneShot(clip, gain);
    }
    void Update(){
        if (RacePauseMenu.IsPaused) return;
        if(ai)return;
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
        if(!startHeld && !OnAutopilot && pad!=null){
            if(x==0)x=pad.leftStick.x.ReadValue();if(y==0)y=pad.rightTrigger.ReadValue()-pad.leftTrigger.ReadValue();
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

    }
    private void MixDrivingAudio()
    {
        float revs = Clamp01(rpm / redlineRPM);
        float motion = Clamp01(speed / topKph);
        float slide = hand && grounded >= 2 && !offroad
            ? InverseLerp(5f, 24f, Abs(slip)) * InverseLerp(14f, 62f, speed)
            : 0f;
        float tireLoad = hand && grounded > 0 && !offroad ? Max(slide, skid * .82f) : 0f;
        float scrape = Time.time < scrapeUntil ? scrapeGain : 0f;

        void Mix(int layer, float gain, float pitch)
        {
            var source = loop[layer];
            float rate = gain > source.volume ? 15f : 7f;
            source.volume = Lerp(source.volume, Clamp01(gain), 1f - Exp(-rate * Time.deltaTime));
            source.pitch = pitch;
        }

        Mix(0, .29f * Clamp01(1f - revs * 3f), .9f + revs);
        Mix(1, (.13f + .24f * Abs(throttle)) * Clamp01(revs * 4f), .6f + revs * .87f);
        Mix(2, Max(0f, revs - .67f) * .9f, .65f + revs * .52f);
        Mix(3, motion * motion * .39f, .8f + motion * .55f);
        Mix(4, grounded > 0 && !offroad ? motion * .22f * (1f - tireLoad * .45f) : 0f, .88f + motion * .28f);
        Mix(5, offroad && grounded > 0 ? motion * .39f : 0f, .89f + motion * .23f);
        Mix(6, tireLoad * .62f, .91f + motion * .18f + tireLoad * .08f);
        Mix(7, boosting ? .39f : 0f, .91f + motion * .18f);
        Mix(8, scrape * .58f, .87f + scrape * .24f);
    }

    void FixedUpdate(){
        if (OnAutopilot)
        {
            autopilot.GetControls(out axis, out float cruiseThrottle);
            throttle = cruiseThrottle;
            hand = driftRequested = boostEnabled = reset = false;
        }
        float dt=Time.fixedDeltaTime;
        Vector3 up=transform.up,forward=transform.forward,v=rb.linearVelocity;
        float vz=Vector3.Dot(forward,v),vx=Vector3.Dot(transform.right,v);
        speed=3.6f*Sqrt(vz*vz+vx*vx);slip=Atan2(vx,Max(2,Abs(vz)))*Rad2Deg;
        rollTime=up.y<.25f?rollTime+dt:0;
        if(reset||rollTime>2||rb.position.y<route.Center[route.Nearest(rb.position)].y-12){Respawn(route.Nearest(rb.position));reset=false;return;}
        steer=MoveTowards(steer,axis,dt*(axis==0?6:3.8f));
        brakingNow=vz*throttle<0&&Abs(vz)>.65f;reverse=vz<-.65f;
        float engineRpm=Abs(vz)*9.5493f/radius*finalDrive;
        cut-=dt;
        if(cut<=0){
            int old=gear;
            if(engineRpm*ratios[gear]>6900&&gear<ratios.Length-1)gear++;
            else if(gear>0&&engineRpm*ratios[gear-1]<5350)gear--;
            if(gear!=old){cut=.14f;Play(shift,.23f);}
        }
        float ratio=ratios[gear];
        rpm=Clamp(Max(925+Abs(throttle)*2100,engineRpm*ratio),900,redlineRPM);
        grounded=0;offroad=false;
        float totalRoadGrip = 0f;
        Vector3 contactNormal = Vector3.zero;
        for(int i=0;i<4;i++){
            var mount=mounts[i];mount.y=radius+travel+rideHeight;
            contact[i]=Physics.Raycast(transform.TransformPoint(mount),-up,out hits[i],radius+2*travel,~(1<<gameObject.layer),QueryTriggerInteraction.Ignore);
            offset[i]=contact[i]?radius+travel-hits[i].distance:-travel;
            if(contact[i]){
                grounded++;
                string surface = hits[i].collider.name;
                float dryGrip = SurfaceGrip(surface);
                offroad |= dryGrip < 1f;
                snowDepth[i] = surface == "Road" ? RidgeSnow.RoadCover(hits[i].point.y) : 0f;
                roadGrip[i] = Lerp(dryGrip, .54f, snowDepth[i]);
                totalRoadGrip += roadGrip[i];
                contactNormal += hits[i].normal;
                if (surface == "Road") offset[i] += RoadRise(hits[i].point);
            }
        }
        float surfaceGrip = grounded > 0 ? totalRoadGrip / grounded : 1f;
        hand = driftRequested && Abs(axis) > .16f && vz > 6f && grounded >= 2 && up.y > .5f;
        drift = hand ? MoveTowards(drift, 1f, dt * 5f) : 0f;

        float lockAngle = maxLock / (1f + speed * speed * .000164f);
        // Grip steering limits the requested cornering force before the tires saturate.
        float gripLock = Atan2(Wheelbase * CornerAcceleration * surfaceGrip, vz * vz) * Rad2Deg;
        float steerDeg = steer * (hand ? lockAngle : Min(lockAngle, gripLock));
        if (hand) steerDeg += Clamp(slip, -27f, 27f) * (.095f + .32f * drift);

        if(grounded==0){
            air+=dt;rb.AddTorque(Vector3.Cross(up,Vector3.up)*4-rb.angularVelocity*1.2f,ForceMode.Acceleration);
        }else{
            if (air > .13f && v.y < -1.4f)
            {
                impact = Clamp01(-v.y * .09f);
                PlayImpact(landing, Lerp(.19f, .72f, impact), Lerp(1.10f, .9f, impact));
            }
            air = 0f;
            float target = Clamp(vz * Tan(steerDeg * Deg2Rad) / Wheelbase, -1.35f, 1.35f);
            float yaw = Vector3.Dot(rb.angularVelocity, up);
            float yawResponse = hand ? stability : stability * 1.45f;
            float assist = (target - yaw) * yawResponse;
            if (hand) assist += drift * (steer * .9f + slip * .028f) * driftAssist;
            rb.AddTorque(up * Clamp(assist, -6f, 6f) * Clamp01(speed / 25f), ForceMode.Acceleration);
            if (!hand && grounded >= 2 && up.y > .5f)
            {
                var roadRight = Vector3.Cross(contactNormal.normalized, forward).normalized;
                float lateralSpeed = Vector3.Dot(v, roadRight);
                float correction = Clamp(lateralSpeed * 8f, -6f * surfaceGrip, 6f * surfaceGrip);
                rb.AddForce(-roadRight * correction, ForceMode.Acceleration);
            }
            rb.AddForce(-up*downforce*v.sqrMagnitude);
        }
        UpdateBoost(vx, dt);
        float thrust=torque.Evaluate(rpm)*power*ratio*finalDrive*.9f/radius*throttle*(cut>0?.24f:1)+(boosting && throttle >= 0f && vz >= -.65f ? boostForce : 0f);
        thrust*=Clamp01(((throttle<0?38:topKph+(boosting?36:0))-speed)/12);
        rb.AddForce(-v*v.magnitude*drag);
        skid=0;
        for(int i=0;i<4;i++){
            bool front=i<2;
            angle[i]=front?steerDeg:0;
            var em=smoke[i].emission;
            if(!contact[i]){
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
            float budget=load*grip*mu*(front?1:Lerp(1,driftGrip,drift));
            float lat=-latV*rb.mass*.25f*Min(18,168/Max(6,Abs(longV)));
            float drive=brakingNow?0:thrust*.5f*(front?frontShare:1-frontShare);
            float decel=brakingNow?braking*Abs(throttle)*(front?1.24f:.76f):Abs(throttle)<.06f?1.05f:.16f;
            if(hand&&!front)decel+=6;
            // Loose-ground drag should not act as automatic braking on snow.
            if (snowDepth[i] == 0f) decel += (1-mu)*6;
            float brake=-Clamp(longV/dt,-decel,decel)*rb.mass*.25f;
            float reserve=Sqrt(Max(0,budget*budget-Pow(Min(Abs(lat),budget*.83f),2)));
            drive=Lerp(drive,Clamp(drive,-reserve,reserve),tractionControl);
            brake=Lerp(brake,Clamp(brake,-reserve,reserve),abs);
            var force=Vector2.ClampMagnitude(new Vector2(drive+brake,lat),budget);
            rb.AddForceAtPosition(h.normal*load+f*force.x+r*force.y,h.point);
            wheelRate[i]=hand&&!front ? 0 : longV/radius*Rad2Deg;
            spin[i]=Repeat(spin[i]+wheelRate[i]*dt,360);
            float amount = Clamp01((Abs(latV) - 1.3f) / 4f + (hand && !front ? .6f : 0f)) * Clamp01(speed / 25f);
            skid = Max(skid, amount);
            var tire = tireContacts[i];
            tire.SetPositionAndRotation(h.point + h.normal * .023f, Quaternion.LookRotation(h.normal, f));
            // Keep tire marks through the slide, including countersteering after
            // releasing drift. Loose ground uses the existing dust effect.
            float snow = snowDepth[i];
            bool leavingRubber = snow == 0f && mu >= .79f && amount > .18f &&
                (hand || (Abs(latV) > 1.8f && speed > 20f));
            float motion = Vector3.ProjectOnPlane(vel, h.normal).magnitude;
            if (leavingRubber || (snow > .001f && motion > .25f))
                AddSkidMark(i, tire, snow);
            else EndSkidMark(i);
            em.rateOverTime = hand && snow == 0f ? amount * 47f : 0f;
            if (snow > 0f && motion > .25f)
                SprayPowder(i, h, f, r, longV, latV, motion, snow, amount, dt);
        }
    }
    private void CreatePowder()
    {
        var emitter = new GameObject("Displaced snow");
        emitter.transform.SetParent(transform, false);
        powder = emitter.AddComponent<ParticleSystem>();
        powder.Stop();
        var main = powder.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 768;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.gravityModifier = .76f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * PI);
        var emission = powder.emission;
        emission.enabled = false;
        var shape = powder.shape;
        shape.enabled = false;
        var fade = powder.colorOverLifetime;
        fade.enabled = true;
        fade.color = smoke[0].colorOverLifetime.color;
        var size = powder.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .65f, 1f, 1.8f));
        powderMaterial = new Material(Resources.Load<Shader>("RidgeFX/SnowSpray"));
        powderMaterial.SetTexture("_SnowDetail", Resources.Load<Texture2D>("RidgeFX/SnowDetail"));
        powder.GetComponent<ParticleSystemRenderer>().sharedMaterial = powderMaterial;
        powder.Play();
    }

    private void SprayPowder(int wheel, RaycastHit hit, Vector3 forward, Vector3 right,
        float longitudinal, float lateral, float motion, float snow, float slipAmount, float dt)
    {
        float intensity = InverseLerp(0f, 28f, motion);
        bool rear = wheel >= 2;
        float rate = rear ? 245f + 165f * slipAmount : 72f + 64f * slipAmount;
        powderRemainder[wheel] += dt * snow * rate * Min(1f, motion / 16f);
        int count = FloorToInt(powderRemainder[wheel]);
        powderRemainder[wheel] -= count;
        if (count == 0) return;
        if (!powder) CreatePowder();
        // Let the rear tread carry powder around the back of the tire before release.
        Vector3 back = -forward * Sign(longitudinal);
        float kick = rear ? Min(13f, motion * .44f) : Min(6f, motion * .19f);
        Vector3 sideways = -right * Clamp(lateral * .5f, -5f, 5f);
        Vector3 origin = hit.point + hit.normal * (.025f + RidgeSnow.Depth * snow);
        if (rear) origin += back * (radius * .84f) + hit.normal * .095f;
        for (int n = 0; n < count; n++)
        {
            bool mist = Random.value < .52f;
            float spread = Random.Range(-1f, 1f);
            float lift = rear ? Random.Range(1.4f, 3.8f) : Random.Range(.5f, 2.1f);
            // Fill the gap between physics samples at high speed.
            float age = Random.value * dt;
            Vector3 velocity = back * (kick * Random.Range(.55f, 1f)) + sideways
                + right * (spread * (1f + intensity * 2.2f + slipAmount))
                + hit.normal * (lift * (.45f + intensity * .65f) + slipAmount);
            var flake = new ParticleSystem.EmitParams
            {
                position = origin + right * (spread * .15f)
                    + (velocity - forward * longitudinal - right * lateral) * age,
                velocity = velocity,
                startSize = mist ? Random.Range(.36f, .72f) : Random.Range(.065f, .16f),
                startLifetime = mist ? Random.Range(.36f, .62f) : Random.Range(.22f, .43f),
                startColor = new Color(.89f, .95f, 1f, (mist ? .55f : .98f) * snow)
            };
            powder.Emit(flake, 1);
        }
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
        boosting = boostEnabled && charge > 0f;
        bool sliding = hand && grounded >= 2 && transform.up.y > .5f &&
            Abs(sidewaysSpeed) >= 1.1f && Abs(slip) >= 7f;
        float refill = sliding ? Lerp(.20f, .46f, InverseLerp(7f, 26f, Abs(slip))) : air > .16f ? .08f : 0f;
        charge = Clamp01(charge + deltaTime * (boosting ? -.25f : refill));
        if (charge <= 0f) boostEnabled = false;
    }

    private void AddSkidMark(int wheel, Transform contactPoint, float snow)
    {
        if (!trailMat) return;
        var previous = rubber[wheel];
        if (previous && (previous.Full || previous.SnowTrack != (snow > 0f)))
            EndSkidMark(wheel);
        if (!rubber[wheel])
        {
            var mark = new GameObject(snow > 0f ? "Packed snow track" : "Black tire skid mark");
            rubber[wheel] = mark.AddComponent<R33SkidMark>();
            rubber[wheel].Initialize(trailMat, snow > 0f);
            if (previous && previous.Full && previous.SnowTrack == rubber[wheel].SnowTrack)
                rubber[wheel].ContinueFrom(previous);
        }
        rubber[wheel].Add(contactPoint.position, contactPoint.forward, snow);
    }

    private void EndSkidMark(int wheel)
    {
        if (!rubber[wheel]) return;
        rubber[wheel].Finish(SkidLifetime);
        rubber[wheel] = null;
    }

    void LateUpdate(){
        if (visualBody)
        {
            float strength = grounded > 0 ? Max(0, (DashSpeed - 150f) / 110f) : 0;
            float phase = Time.time * 2 * PI;
            visualBody.localPosition = bodyRest + strength * new Vector3(
                .0028f * Sin(phase * 9), .005f * Sin(phase * 13) + .002f * Sin(phase * 7), 0);
        }
        if (steeringWheel && visualBody)
            steeringWheel.localPosition = wheelRestPosition + (visualBody.localPosition - bodyRest);
        lamps ??= new R33Lamps(this);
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
    void OnCollisionEnter(Collision collision)
    {
        float hitSpeed = 0f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Abs(normal.y) < .8f)
                hitSpeed = Max(hitSpeed, Abs(Vector3.Dot(collision.relativeVelocity, normal)));
        }
        if (hitSpeed > 2.8f && Time.time >= hitDelay)
        {
            impact = Clamp01(hitSpeed / 13f);
            float force = InverseLerp(2.8f, 17f, hitSpeed);
            PlayImpact(crash, Lerp(.22f, .93f, force), Lerp(1.13f, .86f, force));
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
        if (!impacts) return;
        if (strength <= 0f) return;
        scrapeGain = Time.time >= scrapeUntil ? strength : Lerp(scrapeGain, strength, .45f);
        scrapeUntil = Time.time + .09f;
    }
    void OnDestroy()
    {
        lamps?.Dispose();
        sidewalls?.Dispose();
        if (rivalPaint) Destroy(rivalPaint);
        if (powderMaterial) Destroy(powderMaterial);
    }
}



