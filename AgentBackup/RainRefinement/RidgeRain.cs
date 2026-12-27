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
    internal float Flash { get; private set; }
    readonly R33Drive car;
    readonly Camera view;
    readonly int descent;
    readonly MeshRenderer[] roads;
    readonly Material water;
    readonly Texture2D basin, wake;
    readonly AudioSource shower, thunder;
    readonly System.Random random = new(774);
    float impacts;
    internal RainWheelSpray Spray => spray ??= new RainWheelSpray(car.transform);
    RainWheelSpray spray;
    readonly byte[] channels = new byte[Size * Size];
    readonly System.Collections.Generic.List<int> displaced = new(8192);
    const int Size = 1024;
    const float Span = 128;
    float nextStrike=4, elapsed, fade;
    Camera mirror;
    RenderTexture reflection;
    Vector3 normal = Vector3.up;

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

        roads = System.Array.FindAll(Object.FindObjectsByType<MeshRenderer>(), r => r.name == "Road");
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
        wake = new Texture2D(Size,Size,TextureFormat.R8,false,true);
        water.SetTexture("_DepthMap",basin);
        water.SetTexture("_Wake",wake);
        water.SetFloat("_Span",Span);
        shower = car.WeatherAudio("Rain",true);
        thunder = car.WeatherAudio("Thunder",false);
    }

    public bool Downhill => car.transform.position.y <= RainAltitude && car.route.Nearest(car.transform.position) >= descent;

    public float Depth(Vector3 p) => basin.GetPixelBilinear(p.x/48f,p.z/48f).r;

    public void Stamp(Vector3 from, Vector3 to, float force)
    {
        if ((to-car.transform.position).sqrMagnitude > 45*45) return;
        var delta = to-from;
        int steps = delta.sqrMagnitude > 16 ? 1 : Max(1,CeilToInt(delta.magnitude*12));
        for (int j=1;j<=steps;j++)
        {
            Vector3 p = (from+delta*(j/(float)steps))*(Size/Span);
            int cx=FloorToInt(p.x), cz=FloorToInt(p.z);
            for (int z=cz-1;z<=cz+1;z++)
            for (int x=cx-1;x<=cx+1;x++)
            {
                float dx=x+.5f-p.x, dz=z+.5f-p.z;
                int index=(z & (Size-1))*Size+(x & (Size-1));
                float displacement = Clamp01(1.55f-dx*dx-dz*dz);
                byte amount=(byte)(255*displacement*force);
                if (amount <= channels[index]) continue;
                if (channels[index]==0) displaced.Add(index);
                channels[index]=amount;
            }
        }
    }

    public void Tick(bool ready)
    {
        if (!ready)
        {
            if (Strength>0)
            {
                shower.Stop();
                thunder.Stop();
                if (mirror) mirror.enabled=false;
                displaced.Clear();
                System.Array.Clear(channels,0,channels.Length);
            }
            Strength=Flash=elapsed=0;
            nextStrike=4;
            return;
        }
        elapsed+=Time.deltaTime;
        Strength=SmoothStep(0,1,elapsed/3f);
        if (!shower.isPlaying && shower.clip) shower.Play();
        shower.volume=.66f*Strength;
        if (elapsed>=nextStrike)
        {
            nextStrike=elapsed+10+(float)random.NextDouble()*13;
            Flash=1;
            thunder.pitch=.86f+(float)random.NextDouble()*.23f;
            thunder.volume=.68f;
            if (thunder.clip) thunder.PlayDelayed(.65f+(float)random.NextDouble()*1.8f);
        }
        else Flash=MoveTowards(Flash,0,Time.deltaTime*3.8f);
        fade+=Time.deltaTime*185;
        if (fade>=5 || !mirror)
        {
            int amount=FloorToInt(fade);
            fade-=amount;
            int keep=0;
            for(int i=0;i<displaced.Count;i++)
            {
                int index=displaced[i];
                channels[index]=(byte)Max(0,channels[index]-amount);
                if (channels[index]>0) displaced[keep++]=index;
            }
            displaced.RemoveRange(keep,displaced.Count-keep);
            wake.SetPixelData(channels,0);
            wake.Apply(false);
        }
        // Scattered impacts throw tiny beads above the procedural ripple field, even at rest.
        impacts+=Time.deltaTime*Strength*95;
        while (impacts>=1)
        {
            impacts--;
            var point=car.transform.position+car.transform.right*((float)random.NextDouble()*12-6)
                +car.transform.forward*((float)random.NextDouble()*19-5);
            if (Depth(point)<.34f) continue;
            if (Physics.Raycast(point+Vector3.up*4,Vector3.down,out var hit,9,~(1<<car.gameObject.layer),
                    QueryTriggerInteraction.Ignore) && hit.collider.name=="Road")
                Spray.Impact(hit);
        }
        Reflect();
    }

    void Reflect()
    {
        if (!mirror)
        {
            mirror = new GameObject("Storm road reflection").AddComponent<Camera>();
            mirror.CopyFrom(view);
            mirror.depth=view.depth-1;
            mirror.allowMSAA=false;
            mirror.farClipPlane=260;
            var data=mirror.GetUniversalAdditionalCameraData();
            data.renderShadows=false;
            data.requiresDepthTexture=false;
            data.requiresColorTexture=false;
            reflection=new RenderTexture(960,540,24,RenderTextureFormat.DefaultHDR)
                { useMipMap=true, autoGenerateMips=true, wrapMode=TextureWrapMode.Clamp };
            mirror.targetTexture=reflection;
            water.SetTexture("_Mirror",reflection);
        }
        mirror.enabled=view.isActiveAndEnabled;
        var eye=view.transform;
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
        if (Strength<=0) return;
        water.SetFloat("_Rain",Strength);
        var draw=new RenderParams(water) { camera=view, shadowCastingMode=ShadowCastingMode.Off };
        foreach(var road in roads)
        {
            if(!road || !road.enabled || !road.gameObject.activeInHierarchy) continue;
            draw.worldBounds=road.bounds;
            if (draw.worldBounds.SqrDistance(view.transform.position)>180*180) continue;
            var mesh=road.GetComponent<MeshFilter>().sharedMesh;
            for(int i=0;i<mesh.subMeshCount;i++)
                Graphics.RenderMesh(draw,mesh,i,road.localToWorldMatrix);
        }
    }

    public void Dispose()
    {
        if (Active==this) Active=null;
        if (mirror) Object.Destroy(mirror.gameObject);
        spray?.Dispose();
        Object.Destroy(reflection);
        Object.Destroy(water);
        Object.Destroy(wake);
        Object.Destroy(basin);
        Object.Destroy(shower);
        Object.Destroy(thunder);
    }
}
