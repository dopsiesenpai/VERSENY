using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

// The downhill valley shares its altitude with the grid. Only the last descent gets rain.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // RidgeMist owns and disposes the active storm.
internal sealed class RidgeRain
{
    internal static RidgeRain Active;
    internal float Strength { get; private set; }
    internal float Emission { get; private set; }
    internal float Flash { get; private set; }
    readonly R33Drive car;
    readonly Camera view;
    readonly int descent;
    readonly (MeshRenderer renderer, Mesh mesh)[] roads;
    bool warmup = true, stormStarted;
    float nextReflection, strikeAge = 1;
    internal readonly RidgeSurfaceState Surface;
    internal float RoadWater => Surface.Water;
    internal bool NeedsColor => warmup || RoadWater > 0 || Strength > 0;
    internal int Quality = 2;
    internal float Target = -1;
    float resolutionCheck, frameAverage;
    int mirrorWidth;
    readonly Material water;
    readonly Texture2D basin;
    readonly AudioSource shower, thunder;
    readonly System.Random random = new(774);
    float impacts;
    internal RainWheelSpray Spray { get; }
    float nextStrike=8, elapsed, ramp;
    Camera mirror;
    RenderTexture reflection;
    Vector3 normal = Vector3.up;
    Vector3 lastHeading,lastEye;

    internal const float RainAltitude = 120f;

    internal static int FindDescent(Vector3[] route)
    {
        for (int i = route.Length - 1; i > 0; --i)
            if (route[i].y <= RainAltitude && route[i-1].y > RainAltitude) return i;
        return route.Length;
    }

    public RidgeRain(R33Drive driver, Camera camera)
    {
        car = driver;
        view = camera;
        descent = FindDescent(car.route.Center);

        var surfaces = new System.Collections.Generic.List<(MeshRenderer, Mesh)>();
        foreach (var road in Object.FindObjectsByType<MeshRenderer>())
            if (road.name == "Road" && road.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                surfaces.Add((road,filter.sharedMesh));
        roads = surfaces.ToArray();
        Surface = new RidgeSurfaceState(driver);
        water = new Material(Resources.Load<Shader>("RidgeFX/WetRoad"));
        // Periodic height field. Both wheel contacts and fragments bilinearly sample this exact map.
        basin = new Texture2D(256,256,TextureFormat.R8,false,true);
        var pixels = new byte[256*256];
        for (int y=0; y<256; y++)
        for (int x=0; x<256; x++)
        {
            float u=x/256f, v=y/256f;
            float Noise(float a,float b) => PerlinNoise(40+a*11,40+b*14)*.78f +
                PerlinNoise(70+a*43,70+b*37)*.17f + PerlinNoise(80+a*90,80+b*91)*.05f;
            float height = Lerp(Lerp(Noise(u,v),Noise(u-1,v),u),Lerp(Noise(u,v-1),Noise(u-1,v-1),u),v);
            pixels[y*256+x]=(byte)RoundToInt(255*SmoothStep(0,1,InverseLerp(.51f,.64f,height)));
        }
        basin.SetPixelData(pixels,0);
        basin.Apply(false);
        water.SetTexture("_DepthMap",basin);
        shower = car.WeatherAudio("Rain",true);
        thunder = car.WeatherAudio("Thunder",false);
        Spray = new RainWheelSpray(car.transform, water);
        if (shower.clip) shower.clip.LoadAudioData();
        if (thunder.clip) thunder.clip.LoadAudioData();
        PrepareMirror();
    }

    // The finish camera follows the car past the route seam. Only an explicit reset
    // or test jump back into the approach should clear the storm.
    internal void ResetWeather()
    {
        Surface.Reset();
        Spray.Reset();
        stormStarted=false;
        Strength=Emission=Flash=elapsed=impacts=ramp=nextReflection=0;
        strikeAge=1;
        nextStrike=8;
        shower.Stop();
        thunder.Stop();
        mirror.enabled=false;
    }

    public float Depth(Vector3 p) => basin.GetPixelBilinear(p.x/48f,p.z/48f).r;

    public void Tick()
    {
        if (!stormStarted && Target < 0 && Strength==0 && RoadWater==0)
        {
            Vector3 position=car.rb.position;
            if (position.y<=RainAltitude && (position-car.route.Center[0]).sqrMagnitude>25*25)
                stormStarted=car.route.Nearest(position)>=descent;
            if (!stormStarted)
            {
                // Prime the mirror and wet-road pass once on the starting grid, at zero opacity.
                if (warmup) Reflect();
                else if (mirror.enabled) mirror.enabled=false;
                return;
            }
        }
        float dt = Time.deltaTime;
        float target = Target >= 0 ? Target : !stormStarted ? 0 : elapsed < 33 ? 1 : elapsed < 51 ? .42f : elapsed < 84 ? 0 : .73f;
        ramp = MoveTowards(ramp, target, dt / (target>ramp ? 9f : 12f));
        float previous = Strength;
        Strength = SmoothStep(0,1,ramp);
        Emission = Pow(Strength,1.35f)*Surface.Exposure;
        elapsed+=Time.deltaTime;
        if (!shower.isPlaying && shower.clip) shower.Play();
        shower.volume=.62f*Strength*Lerp(.22f,1,Surface.Exposure)*car.WeatherDuck;
        thunder.volume=.68f*Strength*car.WeatherDuck;
        if (Strength>.7f && elapsed>=nextStrike)
        {
            nextStrike=elapsed+10+(float)random.NextDouble()*13;
            strikeAge=0;
            thunder.pitch=.86f+(float)random.NextDouble()*.23f;
            if (thunder.clip) thunder.PlayDelayed(.14f+(float)random.NextDouble()*.14f);
        }
        else strikeAge+=dt;
        // A hard initial strike, one weaker return stroke, then a soft afterglow.
        Flash = 0;
        if (strikeAge < .84f)
        {
            float primary = Exp(-Max(0,strikeAge-.055f)*14);
            float echo = .56f*Exp(-Abs(strikeAge-.21f)*(strikeAge < .21f ? 39 : 7));
            Flash = Max(primary,echo);
        }
        // Scattered impacts throw tiny beads above the procedural ripple field, even at rest.
        impacts=Min(4,impacts+dt*Emission*38);
        while (impacts>=1)
        {
            impacts--;
            var point=car.transform.position+car.transform.right*((float)random.NextDouble()*12-6)
                +car.transform.forward*((float)random.NextDouble()*19-5);
            if (Depth(point)<.34f) continue;
            if (Physics.Raycast(point+Vector3.up*4,Vector3.down,out var hit,9,~(1<<car.gameObject.layer),
                    QueryTriggerInteraction.Ignore) && hit.collider.name=="Road")
                Spray.Impact(hit, Emission * Depth(hit.point));
        }
        // Keep the texture and its projection paired on skipped frames.
        if(!NeedsColor)
        {
            mirror.enabled=false;
            return;
        }
        float now=Time.unscaledTime;
        frameAverage=Lerp(frameAverage,Min(Time.unscaledDeltaTime,.05f),.04f);
        if(now>resolutionCheck)
        {
            resolutionCheck=now+4;
            int limit=448+Quality*160;
            if(frameAverage>.023f) Resize(Max(384,mirrorWidth-128));
            else if(frameAverage<.0175f || mirrorWidth>limit) Resize(Min(limit,mirrorWidth+128));
        }
        float headingChange=1-Vector3.Dot(view.transform.forward,lastHeading);
        bool viewCut=(view.transform.position-lastEye).sqrMagnitude>64 || headingChange>.095f;
        if (now>=nextReflection || viewCut || Flash>.04f || (previous<=0 && Strength>0))
        {
            Reflect();
            nextReflection=now+1f/Lerp(12+Quality*5,22+Quality*9,Clamp01(car.speed/120));
        }
        else mirror.enabled=false;
    }

    void PrepareMirror()
    {
        mirror = new GameObject("Storm road reflection").AddComponent<Camera>();
        mirror.CopyFrom(view);
        // Do not reflect the player's own body or feedback particles back through the road.
        if(car.gameObject.layer!=0)mirror.cullingMask&=~(1<<car.gameObject.layer);
        mirror.enabled=false;
        mirror.depth=view.depth-1;
        mirror.allowMSAA=false;
        mirror.farClipPlane=185;
        var data=mirror.GetUniversalAdditionalCameraData();
        data.renderShadows=false;
        data.requiresDepthTexture=false;
        data.requiresColorTexture=false;
        Resize(768);
    }

    void Resize(int width)
    {
        if(width==mirrorWidth) return;
        if(reflection) {mirror.targetTexture=null; Object.Destroy(reflection);}
        mirrorWidth=width;
        nextReflection=0;
        reflection=new RenderTexture(width,Max(128,RoundToInt(width/Max(1,view.aspect))),24,RenderTextureFormat.DefaultHDR)
            { useMipMap=true, autoGenerateMips=true, wrapMode=TextureWrapMode.Clamp };
        reflection.Create();
        mirror.targetTexture=reflection;
        water.SetTexture("_Mirror",reflection);
    }

    void Reflect()
    {
        mirror.enabled=view.isActiveAndEnabled;
        var eye=view.transform;
        lastEye=eye.position;
        lastHeading=eye.forward;
        Vector3 origin=car.transform.position;
        if (Physics.Raycast(origin+Vector3.up*2, Vector3.down,out var h,8,~(1<<car.gameObject.layer),QueryTriggerInteraction.Ignore))
        {
            origin=h.point;
            normal=Vector3.Slerp(normal,h.normal,1-Exp(-12*Time.deltaTime));
        }
        var reflected=eye.position-2*normal*Vector3.Dot(eye.position-origin,normal);
        mirror.transform.SetPositionAndRotation(reflected,Quaternion.LookRotation(
            Vector3.Reflect(eye.forward,normal),Vector3.Reflect(eye.up,normal)));
        mirror.aspect=view.aspect;
        mirror.fieldOfView=view.fieldOfView;
        var matrix=mirror.worldToCameraMatrix;
        var n=matrix.MultiplyVector(normal);
        var plane=new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,matrix.MultiplyPoint(origin+normal*.028f)));
        mirror.ResetProjectionMatrix();
        mirror.projectionMatrix=mirror.CalculateObliqueMatrix(plane);
        water.SetMatrix("_MirrorVP",mirror.projectionMatrix*matrix);
    }

    public void Draw()
    {
        if (!NeedsColor) return;
        warmup=false;
        Spray.UploadImpacts();
        water.SetFloat("_Rain",RoadWater);
        water.SetFloat("_Falling",Emission);
        var draw=new RenderParams(water) { camera=view, shadowCastingMode=ShadowCastingMode.Off };
        foreach(var (road,mesh) in roads)
        {
            if(!road || !road.enabled || !road.gameObject.activeInHierarchy) continue;
            draw.worldBounds=road.bounds;
            if (draw.worldBounds.SqrDistance(view.transform.position)>180*180) continue;
            for(int i=0;i<mesh.subMeshCount;i++)
                Graphics.RenderMesh(draw,mesh,i,road.localToWorldMatrix);
        }
    }

    public void Dispose()
    {
        if (Active==this) Active=null;
        if (mirror) Object.Destroy(mirror.gameObject);
        Surface.Dispose();
        Spray.Dispose();
        Object.Destroy(reflection);
        Object.Destroy(water);
        Object.Destroy(basin);
        Object.Destroy(shower);
        Object.Destroy(thunder);
    }
}
