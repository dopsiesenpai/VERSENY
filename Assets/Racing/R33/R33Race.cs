using System;
using static UnityEngine.Mathf;
using UnityEngine;
using UnityEngine.InputSystem;

public class R33Race : MonoBehaviour
{
	public R33Drive car;

	[SerializeField] private RaceFinishManager finishManager;

	public float distance = 4.9f;

	public float height = 1.94f;

	public float baseFov = 55f;

	public float fastFov = 70f;

	public float shake = 0.065f;

	public float follow = 0.105f;

	public bool dynamicFov = true;

	public bool showMap = true;

	public int laps = 1;

	private Camera cam;
	private R33Pack pack;
    [SerializeField, Min(0f)] private float countdownSeconds = 3f;
    private double goAt = double.NaN;
    private GUIStyle countdownFont;
    private float wrongWayTime;
    private float recoveryCue;
    private const float WrongWayWarning = .55f;
    private const float WrongWayRecovery = 2.4f;

    internal bool HasStarted => started;
    internal bool WaitingForStart => !double.IsNaN(goAt) && !started;
    private float SecondsToGo => GameConfig.Online && RaceRoom.Active ?
        (RaceRoom.Active.GoAt > 0 ? (float)(RaceRoom.Active.GoAt - RaceRoom.Active.Now) : 4f)
        : (float)(goAt - Time.timeAsDouble);

	private Vector3 dir;

	private Vector3 pos;

	private Vector3 velocity;

	private Vector3 previousAnchor;

	float obstructionDistance=100, lookSide;
    float viewSettle=1, fovVelocity;
    internal bool InstrumentsVisible=>instruments;
    int lastView=-1;
    uint lastReset;
    bool wasReverse;

	private float boost;

	private float kick;

	private float clock;

	private float best;

	private int mode;

	private int index;
    internal int CurrentSample=>index;

	private int next;

	private int lap = 1;

	private bool started;

	private bool finished;
	private bool debugRun;

	private Vector3[] road;

	private float[] limit;

	private float[] length;

	private float total;

	private readonly Color cream = new Color(1f, .9f, .78f);

	private readonly Color gold = new Color(1f, 0.72f, 0.15f);

	private readonly Color red = new Color(1f, .19f, .25f);

	private readonly Color dark = new Color(0.09f, 0.08f, 0.11f, 0.84f);

	private GUIStyle font;
    float hudOpacity=1, drawOpacity=1, launchFlash;
    uint hudReset;
    string difficultyLabel;
    public bool instruments=true;
    private void Update(){
        float target=RacePauseMenu.IsPaused?0:1;
        hudOpacity=MoveTowards(hudOpacity,target,Time.unscaledDeltaTime*7);
    }
    int lastMetres=int.MinValue;
    bool lastFinish;
    string rangeLabel;
    float lastDelta=float.NaN;
    string deltaLabel;

	public float clockSeconds => clock;

	public bool complete => finishManager ? finishManager.Finished : finished;
	internal int FinishBoardIndex => finishManager ? finishManager.FinishRouteIndex : -1;

	internal void ResetRun()
	{
		started = finished = debugRun = false;
        wrongWayTime = recoveryCue = 0f;
		lap = 1;
		clock = 0f;
		next = road.Length / 8;
		RidgeRain.Active?.ResetWeather();
		car.Respawn(0);
		if (pack) pack.RestartGrid();
		car.charge = previousCharge = 1f;
        gainUntil=expanded=0;
        BeginCountdown();
	}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
	internal void JumpToFinishApproach(int finishIndex)
	{
		JumpToDistance(length[finishIndex] - 100f);
	}

	internal void JumpToSnowApproach()
	{
		for (int i = 1; i < road.Length; i++)
		{
			if (road[i - 1].y >= RidgeSnow.RoadStart || road[i].y < RidgeSnow.RoadStart) continue;
			float fraction = Mathf.InverseLerp(road[i - 1].y, road[i].y, RidgeSnow.RoadStart);
			float snowStart = Mathf.Lerp(length[i - 1], length[i], fraction);
			RidgeRain.Active?.ResetWeather();
			JumpToDistance(snowStart - 200f);
			return;
		}
	}

	internal void JumpToRainApproach()
	{
		int i = RidgeRain.FindDescent(road);
		if (i == road.Length) return;
		float fraction = Mathf.InverseLerp(road[i - 1].y, road[i].y, RidgeRain.RainAltitude);
		float rainStart = Mathf.Lerp(length[i - 1], length[i], fraction);
		RidgeRain.Active?.ResetWeather();
		JumpToDistance(rainStart - 200f);
	}

	private void JumpToDistance(float metres)
	{
		float target = Mathf.Repeat(metres, total);
		int sample = System.Array.BinarySearch(length, target);
		if (sample < 0) sample = ~sample - 1;
		float segmentEnd = sample + 1 < length.Length ? length[sample + 1] : total;
		car.Respawn(sample, Mathf.InverseLerp(length[sample], segmentEnd, target));
		previousAnchor = car.rb.position;
		dir = car.rb.rotation * Vector3.forward;
		pos = previousAnchor - dir * distance + Vector3.up * height;
		velocity = Vector3.zero;
		debugRun = true;
        ReleaseGrid();
        wrongWayTime = recoveryCue = 0f;
        goAt = double.NaN;
		started = true;
		finished = false;
		clock = 0;
		next = 0;
		lap = laps;
	}
#endif

	public float LimitAt(int i)
	{
		return limit[i];
	}

	private int Id(int i)
	{
		return (i + road.Length) % road.Length;
	}

	private void Start()
	{
        if (!GameConfig.Online) gameObject.AddComponent<RacePauseMenu>();
		cam = GetComponent<Camera>();
		TryGetComponent(out pack);
		road = car.route.Center;
		dir = car.transform.forward;
		previousAnchor = car.transform.position;
		pos = car.transform.position - dir * distance + Vector3.up * height;
		limit = new float[road.Length];
		length = new float[road.Length];
		next = road.Length / 8;
		for (int i = 0; i < road.Length; i++)
		{
			Vector3 vector = road[i] - road[Id(i - 2)];
			Vector3 to = road[Id(i + 2)] - road[i];
			float b = Vector3.Angle(vector, to) * (MathF.PI / 180f) / Mathf.Max(0.01f, (vector.magnitude + to.magnitude) * 0.5f);
			limit[i] = Mathf.Sqrt(8.9f / Mathf.Max(0.001f, b));
			length[i] = total;
			total += Vector3.Distance(road[i], road[Id(i + 1)]);
		}
		for (int num = road.Length * 2 - 1; num >= 0; num--)
		{
			int num2 = num % road.Length;
			int num3 = Id(num2 + 1);
			limit[num2] = Mathf.Min(limit[num2], Mathf.Sqrt(limit[num3] * limit[num3] + 16f * Vector3.Distance(road[num2], road[num3])));
		}
		gameObject.AddComponent<RidgeBends>().Build(road, FinishBoardIndex);
        gameObject.AddComponent<RidgeDetails>();
		float.TryParse(PlayerPrefs.GetString("R33Best" + laps), out best);
        if (GameConfig.Online && RaceRoom.Active) RaceRoom.Active.Bind(this, finishManager);
        BeginCountdown();
	}

    private void BeginCountdown()
    {
        if (!finishManager || countdownSeconds <= 0f) return;
        goAt = Time.timeAsDouble + countdownSeconds;
        car.SetStartHold(true);
        if (pack) pack.SetStartHold(true);
        previousAnchor = car.rb.position;
        dir = car.rb.rotation * Vector3.forward;
        pos = previousAnchor - dir * distance + Vector3.up * height;
        velocity = Vector3.zero;
    }

    private void ReleaseGrid()
    {
        car.SetStartHold(false);
        if (pack) pack.SetStartHold(false);
    }

    internal float CourseLength => total;

    internal float CourseDistance(Vector3 position, int sample)
    {
        var (segment, fraction) = ClosestCourseSegment(position, sample);
        float segmentLength = Vector3.Distance(road[segment], road[Id(segment + 1)]);
        // Keep the distance continuous on either side of the cached sample, including at the lap seam.
        return length[sample] + (segment == sample ? fraction : fraction - 1f) * segmentLength;
    }

    private (int segment, float fraction) ClosestCourseSegment(Vector3 point, int sample)
    {
        int previous = Id(sample - 1);
        float behind = SegmentFraction(previous);
        float ahead = SegmentFraction(sample);
        Vector3 before = Vector3.Lerp(road[previous], road[sample], behind);
        Vector3 after = Vector3.Lerp(road[sample], road[Id(sample + 1)], ahead);
        return (point - before).sqrMagnitude < (point - after).sqrMagnitude
            ? (previous, behind) : (sample, ahead);

        float SegmentFraction(int start)
        {
            Vector3 edge = road[Id(start + 1)] - road[start];
            return Clamp01(Vector3.Dot(point - road[start], edge) / Max(.001f, edge.sqrMagnitude));
        }
    }

    private Vector3 CourseForward(int segment) =>
        Vector3.ProjectOnPlane(road[Id(segment + 1)] - road[segment], Vector3.up).normalized;

    private bool UpdateWrongWay(float deltaTime)
    {
        recoveryCue = Max(0f, recoveryCue - deltaTime);
        if (WaitingForStart || complete || car.OnAutopilot || recoveryCue > 0f)
        {
            wrongWayTime = 0f;
            return false;
        }

        var (segment, fraction) = ClosestCourseSegment(car.rb.position, index);
        Vector3 forward = CourseForward(segment);
        Vector3 travel = Vector3.ProjectOnPlane(car.rb.linearVelocity, Vector3.up);
        bool wrongWay = car.grounded >= 2 && travel.sqrMagnitude >= 4f &&
            Vector3.Dot(travel.normalized, forward) < -.65f;
        wrongWayTime = wrongWay ? wrongWayTime + deltaTime : 0f;
        if (wrongWayTime < WrongWayRecovery) return false;

        float offset = 0f;
        Vector3 center = Vector3.Lerp(road[segment], road[Id(segment + 1)], fraction);
        var rival = pack ? pack.Rival : null;
        if (rival && (rival.rb.position - center).sqrMagnitude < 25f)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            offset = Vector3.Dot(rival.rb.position - center, right) >= 0f ? -2f : 2f;
        }
        car.Respawn(segment, fraction, offset);
        dir = forward;
        previousAnchor = car.rb.position;
        pos = previousAnchor - dir * distance + Vector3.up * height;
        velocity = Vector3.zero;
        wrongWayTime = 0f;
        recoveryCue = 1f;
        return true;
    }

	private void LateUpdate()
	{
        if (RacePauseMenu.IsPaused) return;
		Keyboard current = Keyboard.current;
		if (current != null)
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			if (!finishManager && current.f1Key.wasPressedThisFrame)
				JumpToFinishApproach(0);
			else if (!finishManager && !GameConfig.Online && current.f2Key.wasPressedThisFrame)
				JumpToSnowApproach();
			else if (!finishManager && !GameConfig.Online && current.f3Key.wasPressedThisFrame)
				JumpToRainApproach();
#endif
			if(current.hKey.wasPressedThisFrame)instruments=!instruments;
            if (current.cKey.wasPressedThisFrame)
			{
				mode = (mode + 1) % 3;
			}
			if (current.mKey.wasPressedThisFrame)
			{
				showMap = !showMap;
			}
			if (current.enterKey.wasPressedThisFrame)
			{
				if (finishManager) finishManager.Restart();
				else ResetRun();
			}
		}
		Transform transform = car.transform;
		float deltaTime = Time.deltaTime;
		float num = Mathf.Clamp01(car.speed / car.topKph);
        float motion=car.cameraMotion?RidgePreferences.Motion*(mode==2?.22f:1):0;
        if(lastView!=mode || lastReset!=car.resetVersion || wasReverse!=car.reverse){
            lastView=mode;lastReset=car.resetVersion;wasReverse=car.reverse;
            obstructionDistance=100;lookSide=kick=boost=viewSettle=fovVelocity=0;
            previousAnchor=transform.position;velocity=Vector3.zero;
            dir=transform.forward*(car.reverse?-1:1);
            pos=transform.position-dir*(distance+(mode==1?2:0))+Vector3.up*height;
        }
		viewSettle=MoveTowards(viewSettle,1,deltaTime*5);
        motion*=viewSettle;
        Vector3 normalized = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
		if (normalized.sqrMagnitude < 0.1f)
		{
			normalized = dir;
		}
		Vector3 normalized2 = Vector3.ProjectOnPlane(car.rb.linearVelocity, Vector3.up).normalized;
		Vector3 b = (car.reverse ? (-normalized) : Vector3.Slerp(normalized, normalized2, (car.speed < 6f) ? 0f : (0.04f + 0.06f * num + 0.58f * car.slideView)));
		dir = Vector3.Slerp(dir, b, 1f - Mathf.Exp((0f - deltaTime) * (float)((car.grounded == 0) ? 2 : 8))).normalized;
		boost = car.physicalBoost;
        kick = Lerp(kick,Clamp(car.acceleration.z*.03f,-.36f,.32f),1-Exp(-9*deltaTime));
		index = car.route.Nearest(transform.position);
        if (UpdateWrongWay(deltaTime)) return;
		Vector3 vector = transform.position + Vector3.up * 0.87f;
		float num2 = Mathf.Clamp((road[Id(index + 2)] - road[index]).normalized.y, -0.22f, 0.22f);
		float num3 = distance + num + motion*(.6f*boost + kick + .24f*car.boostPunch*boost - .1f*car.shiftKick - .26f*car.impactFront*car.impactTime) + (float)((mode == 1) ? 2 : 0);
		Vector3 vector2 = transform.position - dir * num3 + Vector3.up * (height + 0.29f * num + (float)((mode == 1) ? 1 : 0) - num2 * num3);
		pos += (transform.position - previousAnchor) * 0.87f;
		previousAnchor = transform.position;
		if ((vector2 - pos).sqrMagnitude > 225f)
		{
			pos = vector2;
			velocity = Vector3.zero;
		}
		pos = Vector3.SmoothDamp(pos, vector2, ref velocity, follow);
		Vector3 vector3 = pos;
        // Apply the dolly before the obstruction test, outside the normal follow damping.
        if (mode != 2)
            vector3 += motion * (dir * (.34f*car.Windup - .43f*car.boostPunch + .19f*car.FinalHit)
                + Vector3.up * (.078f*car.boostPunch - .046f*car.Windup - .044f*car.FinalHit));
		if (Physics.SphereCast(vector, 0.22f, (pos - vector).normalized, out var hitInfo, Vector3.Distance(pos, vector), ~(1 << car.gameObject.layer), QueryTriggerInteraction.Ignore))
		{
			vector3 = vector + (pos - vector).normalized * Mathf.Max(0.34f, hitInfo.distance - 0.1f);
		}
		float clear=Vector3.Distance(vector,vector3);
        obstructionDistance=Min(clear,obstructionDistance+deltaTime*8);
        vector3=vector+(vector3-vector).normalized*obstructionDistance;
        Vector3 rightAxis=Vector3.Cross(Vector3.up,dir).normalized;
        Vector3 bend=(road[Id(index+5)]-road[Id(index+1)]).normalized;
        float bendStrength=Vector3.Dot(rightAxis,bend);
        float peek=car.reverse || Vector3.Dot(dir,bend)<.25f ? 0 :
            Clamp(bendStrength*3,-1.25f,1.25f)*InverseLerp(26,100,car.speed)*(1-.45f*car.slideView);
        lookSide=Lerp(lookSide,peek,1-Exp(-4*deltaTime));
        Vector3 vector4 = transform.position + rightAxis*lookSide*motion + dir * (4.5f + 7f * num) + Vector3.up * (0.87f + num2 * (4.5f + 7f * num));
		if (mode == 2)
		{
			vector3 = transform.TransformPoint(0f, 1.08f, 0.91f);
			vector4 = vector3 + transform.forward * 10f - transform.up * 0.68f;
		}
		float speedFov=(fastFov-baseFov)*SmoothStep(0,1,InverseLerp(10,220,car.speed));
        float addedFov=(speedFov+(5+1.5f*car.NitroTier)*boost+motion*(3.2f*car.boostPunch-8*car.Windup-3*car.FinalHit)+Clamp(kick*3,-1,1)*motion)*(mode==2?.55f:1);
        float targetFov=baseFov+(dynamicFov && RidgePreferences.Fov?addedFov:0);
        if (!car.ImpactFrame || motion <= 0)
            cam.fieldOfView=SmoothDamp(cam.fieldOfView,targetFov,ref fovVelocity,
                car.Windup > 0 || car.boostPunch > .4f ? .065f : car.Delivering?.135f:.235f,100,deltaTime);
        float tick=Time.time*41;
        float roadBuzz=car.grounded>0?(Mathf.PerlinNoise(tick,1.4f)-.5f)*car.roughness*InverseLerp(12,120,car.speed):0;
        Vector3 chasePosition=vector3+motion*shake*(rightAxis*(car.impactSide*car.impactTime*2.4f)
            +Vector3.up*(roadBuzz*.64f-car.touchdown*1.45f+car.bite*.18f));
        // Keep high-amplitude hits inside the same collision envelope as the chase rig.
        if(mode!=2 && (chasePosition-vector3).sqrMagnitude>.0001f){
            Vector3 ray=chasePosition-vector;
            if(Physics.SphereCast(vector,.18f,ray.normalized,out var shakeHit,ray.magnitude,
                ~(1<<car.gameObject.layer),QueryTriggerInteraction.Ignore))
                chasePosition=vector+ray.normalized*Max(.32f,shakeHit.distance-.06f);
        }
        Quaternion chaseRotation = Quaternion.LookRotation(vector4 - vector3, Vector3.up) *
            Quaternion.Euler(0f, 0f, motion*Clamp(car.slip*.055f-car.impactSide*car.impactTime*2,-2.5f,2.5f));
        if (WaitingForStart)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 gridCenter = road[0];
            Vector3 target = gridCenter + dir * 1.3f + Vector3.up * .73f;
            Vector3 opening = gridCenter - dir * 4.6f + right * 3.1f + Vector3.up * 2.9f;
            Vector3 offset = opening - target;
            if (Physics.SphereCast(target, .22f, offset.normalized, out var obstruction,
                offset.magnitude, ~(1 << car.gameObject.layer), QueryTriggerInteraction.Ignore))
                opening = target + offset.normalized * Max(.45f, obstruction.distance - .12f);

            float blend = SmoothStep(0f, 1f, 1f - Clamp01(SecondsToGo / countdownSeconds));
            base.transform.SetPositionAndRotation(Vector3.Lerp(opening, chasePosition, blend),
                Quaternion.Slerp(Quaternion.LookRotation(target - opening), chaseRotation, blend));
            cam.fieldOfView = Lerp(54f, baseFov, blend);
            if (SecondsToGo > 0f) return;
            if (!GameConfig.Online) { ReleaseGrid(); started = true; }
        }
        else
        {
            bool holdPose = car.ImpactFrame && motion > 0 && mode != 2 && (base.transform.position-chasePosition).sqrMagnitude < 6.25f
                && !Physics.Linecast(vector,base.transform.position,~(1<<car.gameObject.layer),QueryTriggerInteraction.Ignore);
            if (!holdPose) base.transform.SetPositionAndRotation(chasePosition, chaseRotation);
            if (car.speed > 4f) started = true;
        }
		if (!started || finished)
		{
			return;
		}
		clock = double.IsNaN(goAt) ? clock + deltaTime : Max(0f, -SecondsToGo);
		if (finishManager) return;
		int num4 = Mathf.Abs(index - next);
		if (Mathf.Min(num4, road.Length - num4) >= 3 || !(Vector3.Dot(car.rb.linearVelocity, road[Id(index + 1)] - road[index]) > 0f))
		{
			return;
		}
		if (next == 0)
		{
			if (lap >= laps)
			{
				finished = true;
				if (!debugRun && (best == 0f || clock < best))
				{
					best = clock;
					PlayerPrefs.SetString("R33Best" + laps, best.ToString());
					PlayerPrefs.Save();
				}
			}
			else
			{
				lap++;
			}
			next = road.Length / 8;
		}
		else
		{
			next += road.Length / 8;
			if (next >= road.Length - 7)
			{
				next = 0;
			}
		}
	}

	private void Panel(float x, float y, float w, float h, Color c)
	{
		c.a*=drawOpacity;
        GUI.color = c;
		GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
		GUI.color = Color.white;
	}

	private void Text(float x, float y, float w, string value, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft)
	{
		font.fontSize = size;
		font.normal.textColor = c;
		font.alignment = align;
		GUI.Label(new Rect(x, y, w, (float)size * 1.5f), value, font);
	}

	private void Line(Vector2 a, Vector2 b, float width, Color color)
    {
        var matrix = GUI.matrix;
        Vector2 delta = b-a;
        GUI.matrix = matrix * Matrix4x4.TRS(a, Quaternion.Euler(0,0,Atan2(delta.y,delta.x)*Rad2Deg), Vector3.one);
        Panel(0,-width/2,delta.magnitude,width,color);
        GUI.matrix = matrix;
    }

    private void OnGUI()
    {
        if (!instruments || hudOpacity<=0 || road == null || Event.current.type != EventType.Repaint) return;
        if(hudReset!=car.resetVersion){
            hudReset=car.resetVersion;
            previousCharge=car.charge;
            expanded=gainUntil=launchFlash=0;
            gainStart=car.charge;
            lastDelta=float.NaN;
        }
        font ??= new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,padding=new RectOffset()};
        float scale=Min(Screen.width/1280f,Screen.height/720f)*RidgePreferences.Hud;
        var old=GUI.matrix;
        float h=Screen.height/scale;
        void Origin(float x,float y)
        {
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1))*Matrix4x4.Translate(new Vector3(x,y,0));
        }
        float w=Screen.width/scale;
        float alpha=WaitingForStart?Lerp(.25f,1,1-Clamp01(SecondsToGo/countdownSeconds)):1;
        var oldContent=GUI.contentColor;
        var oldColor=GUI.color;
        bool warningActive=wrongWayTime>=WrongWayWarning || recoveryCue>0;
        drawOpacity=hudOpacity*alpha*(warningActive?.68f:1);
        GUI.contentColor=new Color(1,1,1,drawOpacity);
        var oldBackground=GUI.backgroundColor;
        GUI.backgroundColor=Color.white;
        Origin(w-332,h-204);
        Color ice=new(.51f,.91f,1f);
        int speed=RoundToInt(car.speed);
        float rpm=car.rpm/Max(1,car.redlineRPM);
        bool canShift=car.gear<car.ratios.Length-1 && !car.reverse;
        bool warning=canShift && car.rpm>=R33Drive.UpshiftRpm-450;
        float shiftMark=(R33Drive.UpshiftRpm-450)/Max(1,car.redlineRPM);
        bool limit=car.rpm>=car.redlineRPM*.97f;
        Color accent=limit?red:warning?gold:ice;
        Panel(0,0,300,166,dark);
        Panel(0,0,3,166,accent);
        Text(12,0,124,Digits[Clamp(speed,0,999)],57,cream,TextAnchor.MiddleRight);
        Text(146,41,70,"KM/H",15,cream);
        float shift=Abs(car.shiftKick);
        Panel(221,15,63,55,warning?accent:new Color(.2f,.23f,.28f,.85f));
        Text(221,17-shift*4,63,car.reverse?"R":GearLabels[Clamp(car.gear+1,0,11)],
            33+RoundToInt(shift*5),warning?dark:cream,TextAnchor.MiddleCenter);
        for(int i=0;i<32;i++){
            float high=canShift && i/32f>=shiftMark?3:0;
            Panel(18+i*8.35f,85-high,6.4f,9+high,i<rpm*32?(i/32f>=shiftMark?accent:cream):new Color(.31f,.31f,.37f));
        }
        Text(18,96,176,limit?"LIMIT":warning?"SHIFT  ▲":"RPM",13,accent);
        Text(179,96,104,RpmLabels[Clamp(RoundToInt(car.rpm/50),0,RpmLabels.Length-1)],13,cream,TextAnchor.MiddleRight);
        DrawBoost();
        int targetIndex=finishManager?finishManager.NextRouteIndex:next;
        float record=finishManager?finishManager.BestTime:best;
        float remaining=length[targetIndex]-length[index];
        if(remaining<0)remaining+=total;
        Origin(32,30);
        Panel(0,0,255,93,dark);
        Panel(0,0,3,93,ice);
        Text(16,9,78,"TIME",15,ice);
        DrawLiveClock(clock);
        if(GameConfig.Online) Text(16,39,220,"PRIVATE RACE",15,cream);
        else {
            Text(16,39,65,"BEST",15,cream);
            if(lastRecord!=record){recordLabel=record>0?FormatClock(record):"—";lastRecord=record;}
            Text(75,36,164,recordLabel,18,cream,TextAnchor.MiddleRight);
        }
        int metres=RoundToInt(remaining);
        bool finishNext=finishManager && finishManager.IsFinishNext;
        if(metres!=lastMetres || finishNext!=lastFinish){
            lastMetres=metres;lastFinish=finishNext;
            rangeLabel=(finishNext?"FINISH    ":"CHECKPOINT    ")+metres+" M";
        }
        Text(16,65,225,finished?"FINISH   ENTER TO RETRY":rangeLabel,14,cream);
        if(finishManager && finishManager.DeltaUntil>Time.time && !warningActive && !WaitingForStart){
            float a=Min(Clamp01((finishManager.DeltaUntil-Time.time)*4),Clamp01((Time.time+2.5f-finishManager.DeltaUntil)*9));
            Color tint=finishManager.Delta<=0?ice:gold;
            tint.a=a;
            Panel(0,99-5*(1-a),216,36,new Color(.05f,.06f,.09f,.87f*a));
            if(lastDelta!=finishManager.Delta){
                lastDelta=finishManager.Delta;
                deltaLabel="SPLIT   "+lastDelta.ToString("+0.000;-0.000;0.000")+" s";
            }
            Text(14,102-5*(1-a),198,deltaLabel,18,tint);
        }
        GUI.contentColor=new Color(1,1,1,drawOpacity);
        if (showMap && road.Length > 1)
        {
            Origin(24, h - 252);
            GUI.BeginGroup(new Rect(0, 0, MapSize, MapSize));
            DrawMap();
            GUI.EndGroup();
            if (pack && pack.Rival) DrawRivalGap(pack.RivalGapMeters);
        }
        if (pack && pack.opponents && GameConfig.SelectedMode == RaceMode.VsAI)
        {
            Origin(Screen.width/scale-302,32);
            Panel(0,0,270,44,dark);
            Panel(0,0,3,44,red);
            difficultyLabel??="VS AI   " + GameConfig.SelectedDifficulty.ToString().ToUpperInvariant();
            Text(17,8,160,difficultyLabel,18,cream);
            Text(182,8,70,pack.Place==1?"1 / 2":"2 / 2",18,cream,TextAnchor.MiddleRight);
        }
        drawOpacity=hudOpacity;
        GUI.contentColor=new Color(1,1,1,hudOpacity);
        if (warningActive)
        {
            Origin(Screen.width / scale * .5f - 106f, h * .12f);
            Panel(0, 0, 212, 55, dark);
            Panel(0, 0, 212, 3, red);
            bool correcting = recoveryCue > 0f;
            Text(0, 5, 212, correcting ? "BACK ON COURSE" : "WRONG WAY", 21,
                correcting ? cream : red, TextAnchor.MiddleCenter);
            if (!correcting)
                Text(0, 29, 212, "AUTO RE-ALIGNING", 12, cream, TextAnchor.MiddleCenter);
        }
        else if (!double.IsNaN(goAt) && SecondsToGo > -.85f)
        {
            bool go = !WaitingForStart;
            int number = Clamp(CeilToInt(SecondsToGo), 1, CeilToInt(countdownSeconds));
            float width = Screen.width / scale;
            Origin(width * .5f - 78f, h * .12f);
            Panel(0f, 0f, 156f, 114f, dark);
            Panel(0f, 0f, 156f, 3f, red);
            countdownFont ??= new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic,
                fontSize = 68, padding = new RectOffset()
            };
            countdownFont.normal.textColor = go ? cream : red;
            GUI.Label(new Rect(0f, 2f, 156f, 99f), go ? "GO" : number.ToString(), countdownFont);
            for (int tick = 0; tick < 3; tick++)
                Panel(37f + tick * 29f, 96f, 24f, 4f, go || tick >= 3 - number ? red : new Color(.35f,.27f,.31f));
        }
        GUI.matrix=old;
        GUI.color=oldColor;GUI.contentColor=oldContent;GUI.backgroundColor=oldBackground;
        drawOpacity=1;
    }

    static string[] Labels(int count,int step,string format){
        var values=new string[count];
        for(int i=0;i<count;i++)values[i]=(i*step).ToString(format);
        return values;
    }
    static readonly string[] Digits=Labels(1000,1,"000"), RpmLabels=Labels(221,50,"0"), GearLabels=Labels(12,1,"0");
    float lastRecord=-1, previousCharge=1, gainUntil, expanded;
    string recordLabel;
    static string FormatClock(float seconds){
        int ms=RoundToInt(seconds*1000);
        return $"{ms/60000:00}:{ms/1000%60:00}.{ms%1000:000}";
    }
    // Fixed character slots keep the timer stable and avoid formatting a new string every repaint.
    void DrawLiveClock(float seconds){
        int ms=Max(0,RoundToInt(seconds*1000));
        int minutes=ms/60000;
        if(minutes>99){Text(75,3,164,FormatClock(seconds),21,cream,TextAnchor.MiddleRight);return;}
        int value=minutes*100000+ms/1000%60*1000+ms%1000;
        float x=239;
        for(int i=0;i<7;i++){
            if(i==3 || i==5){
                x-=8;Text(x,3,9,i==3?".":":",23,cream,TextAnchor.MiddleCenter);
            }
            x-=15;Text(x,3,16,GearLabels[value%10],23,cream,TextAnchor.MiddleCenter);
            value/=10;
        }
    }
    float gainStart;
    void DrawBoost(){
        float charge=Clamp01(car.charge);
        if(charge>previousCharge+.0001f){
            if(Time.time>=gainUntil)gainStart=previousCharge;
            gainUntil=Time.time+.65f;
        }
        if(car.boosting || charge<previousCharge)gainUntil=0;
        launchFlash=Max(car.boostPunch,MoveTowards(launchFlash,0,Time.deltaTime*4));
        bool gaining=Time.time<gainUntil;
        previousCharge=charge;
        expanded=MoveTowards(expanded,car.boosting||gaining?1:0,Time.deltaTime*6);
        float height=5+expanded*6;
        Color tint=car.boosting?Color.Lerp(new Color(.35f,.8f,1),Color.white,launchFlash):cream;
        bool reward=Time.time<car.cleanExitUntil && wrongWayTime<WrongWayWarning && recoveryCue<=0 && !car.boosting;
        Text(18,120,158,reward?"CLEAN EXIT":car.boosting?(car.Delivering?"BOOST  ON":"BOOST  ARMED"):"BOOST",14,reward?new Color(.47f,1,.72f):tint);
        Text(180,120,103,charge<=0?"EMPTY":BoostLabels[RoundToInt(charge*100)],14,charge<=0?gold:tint,TextAnchor.MiddleRight);
        Panel(18,146,265,height,new Color(.27f,.29f,.34f));
        if(charge>0)Panel(18,146,265*charge,height,tint);
        if(gaining){
            float pulse=Clamp01((gainUntil-Time.time)*3);
            Panel(18+265*gainStart,146,265*Max(0,charge-gainStart),height,new Color(.24f,1,.57f,pulse));
            Panel(16+265*charge,143,3,height+6,new Color(1,1,1,pulse));
        }
    }
    static readonly string[] BoostLabels=System.Array.ConvertAll(Labels(101,1,"0"),s=>s+"%");

    int cachedGap;
    string gapLabel;
    private void DrawRivalGap(float meters)
    {
        float distance = Abs(meters);
        int gapValue=distance<2?0:RoundToInt(distance)*(meters>0?1:-1);
        if(cachedGap!=gapValue || gapLabel==null){
            cachedGap=gapValue;
            gapLabel=distance<2f?"ALONGSIDE":
                (distance>=1000f?$"{distance/1000f:0.0} km":$"{RoundToInt(distance)} m")+
                (meters>0?" AHEAD":" BEHIND");
        }
        string gap=gapLabel;
        Panel(0, MapSize + 5, MapSize, 26, dark);
        Panel(0, MapSize + 5, 3, 26, RivalMarkerColor);
        Text(10, MapSize + 8, 30, "AI", 13, RivalMarkerColor);
        Text(38, MapSize + 8, MapSize - 48, gap, 13, cream, TextAnchor.MiddleRight);
    }

    private const float MapSize = 200f;
    private static readonly Color RivalMarkerColor = new(1f, .29f, .37f);

    private void FixedUpdate()
    {
        if (!GameConfig.Online || !WaitingForStart || !RaceRoom.Active || SecondsToGo > 0) return;
        ReleaseGrid();
        started = true;
    }

    private void DrawMap()
    {
        Panel(0,0,MapSize,MapSize,new Color(.035f,.045f,.07f,.48f));
        Vector2 marker = new(100, 150);
        Vector3 position = car.transform.position;
        var (segment, _) = ClosestCourseSegment(position, index);
        Vector3 forward = CourseForward(segment);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector2 ProjectPosition(Vector3 worldPosition)
        {
            Vector3 offset = worldPosition - position;
            return marker + new Vector2(Vector3.Dot(offset,right),-Vector3.Dot(offset,forward))*.85f;
        }

        Vector2 Project(int i) => ProjectPosition(road[Id(i)]);

        Vector2 center = Project(index);
        Vector2 Closest(Vector2 neighbor)
        {
            Vector2 segment = neighbor-center;
            return center + segment*Clamp01(Vector2.Dot(marker-center,segment)/Max(.001f,segment.sqrMagnitude));
        }
        Vector2 behind = Closest(Project(index-1));
        Vector2 ahead = Closest(Project(index+1));
        bool pastCenter = (ahead-marker).sqrMagnitude < (behind-marker).sqrMagnitude;
        Vector2 last = pastCenter ? ahead : behind;
        float traveled = 0;
        for(int j=pastCenter?1:0;j<road.Length && traveled<165;j++)
        {
            Vector2 point = Project(index+j);
            float span = Vector2.Distance(last,point);
            if(span<.01f) continue;
            int pieces = CeilToInt(span/4);
            Vector2 start = last;
            for(int k=1;k<=pieces && traveled<165;k++)
            {
                Vector2 end = Vector2.Lerp(last,point,k/(float)pieces);
                traveled += span/pieces;
                float alpha = Clamp01((165-traveled)/42);
                float tightness=1-InverseLerp(11,30,limit[Id(index+j)]);
                Color route=Color.Lerp(Color.Lerp(cream,new Color(.42f,.88f,1),Clamp01(traveled/88)),gold,tightness*.85f);
                route.a = alpha;
                Vector2 overlap=(end-start).normalized*.65f;
                Line(start-overlap,end+overlap,11,new Color(.035f,.045f,.07f,.85f*alpha));
                Line(start-overlap,end+overlap,6,route);
                start = end;
            }
            last = point;
        }
        if(finishManager){
            var gate=Project(finishManager.NextRouteIndex);
            // Distant checkpoints project far outside the local map.
            if (gate.x >= 12 && gate.x <= MapSize - 12 && gate.y >= 7 && gate.y <= MapSize - 7)
            {
                if(finishManager.IsFinishNext){
                    for(int i=0;i<6;i++) Panel(gate.x-12+i*4,gate.y-4,4,8,i%2==0?cream:dark);
                }else{
                    Line(gate+Vector2.left*10,gate+Vector2.right*10,4,gold);
                    Panel(gate.x-2,gate.y-7,4,14,gold);
                }
            }
        }
        var rival = pack ? pack.Rival : null;
        if (rival) DrawRivalMarker(marker, ProjectPosition(rival.transform.position));
        if (GameConfig.Online && RaceRoom.Active) RaceRoom.Active.DrawMap(ProjectPosition);

        Vector2 arrow = ProjectPosition(position + car.transform.forward) - marker;
        var matrix = GUI.matrix;
        GUI.matrix *= Matrix4x4.TRS(marker, Quaternion.Euler(0, 0, Atan2(arrow.x, -arrow.y) * Rad2Deg), Vector3.one);
        for (int row = 0; row < 18; row++)
        {
            float halfWidth = row * .48f;
            Panel(-halfWidth, -10 + row, 1f + 2f * halfWidth, 1.45f, Color.white);
        }
        GUI.matrix = matrix;

        Color cue = wrongWayTime >= WrongWayWarning ? red : new Color(.68f, .94f, 1f);
        for (int step = 0; step < 2; step++)
        {
            Vector2 tip = marker + new Vector2(15f, -27f - step * 13f);
            Line(tip + new Vector2(-7, 6), tip, 2.7f, cue);
            Line(tip, tip + new Vector2(7, 6), 2.7f, cue);
        }
    }

    private void DrawRivalMarker(Vector2 player, Vector2 projected)
    {
        Vector2 separation = projected - player;
        // Keep both icons distinguishable when the cars are side by side.
        if (separation.sqrMagnitude < 14f * 14f)
            projected = player + (separation.sqrMagnitude > .001f ? separation.normalized : Vector2.right) * 14f;
        Vector2 point = ConstrainToMap(player, projected, out bool offMap);
        int radius = offMap ? 4 : 7;
        // A dark outline keeps the diamond readable over the map's racing line.
        for (int row = -radius; row <= radius; row++)
        {
            int halfWidth = radius - Abs(row);
            Panel(Round(point.x) - halfWidth, Round(point.y) + row, 2 * halfWidth + 1, 1, dark);
            if (halfWidth > 1)
                Panel(Round(point.x) - halfWidth + 1, Round(point.y) + row,
                    2 * halfWidth - 1, 1, RivalMarkerColor);
        }
    }

    private static Vector2 ConstrainToMap(Vector2 player, Vector2 projected, out bool offMap)
    {
        const float inset = 8f;
        var bounds = new Rect(inset, inset, MapSize - 2f * inset, MapSize - 2f * inset);
        Vector2 delta = projected - player;
        float x = delta.x > 0f ? (bounds.xMax - player.x) / delta.x
            : delta.x < 0f ? (bounds.xMin - player.x) / delta.x : float.PositiveInfinity;
        float y = delta.y > 0f ? (bounds.yMax - player.y) / delta.y
            : delta.y < 0f ? (bounds.yMin - player.y) / delta.y : float.PositiveInfinity;
        float fraction = Min(x, y);
        offMap = fraction < 1f;
        return offMap ? player + delta * fraction : projected;
    }
}
