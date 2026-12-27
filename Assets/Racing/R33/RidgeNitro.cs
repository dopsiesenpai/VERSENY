using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(180)]
[DisallowMultipleComponent]
public sealed class RidgeNitro : MonoBehaviour
{
    static readonly int State = Shader.PropertyToID("_Nitro");
    R33Drive driver;
    Transform body;
    Mesh paint, streams, wake;
    Material shell, flow, heat;
    Camera view;
    UniversalAdditionalCameraData cameraData;
    Light ground, tail;
    ParticleSystem flecks;
    Vector3 restScale;
    uint seenBurst, seenReset;
    float flowTime;
    readonly Matrix4x4[] history = new Matrix4x4[3];
    MaterialPropertyBlock echo;
    int samples;
    bool deformed;

    void Awake()
    {
        driver = GetComponent<R33Drive>();
        body = transform.Find("Agera Body");
        restScale = body.localScale;
        echo = new MaterialPropertyBlock();
        CreateFlecks();
        paint = body.GetComponent<MeshFilter>().sharedMesh;
        view = Camera.main;
        if (view) view.TryGetComponent(out cameraData);
        shell = MaterialFor("NitroShell");
        flow = MaterialFor("NitroFlow");
        heat = MaterialFor("NitroHeat");
        streams = Geometry(false);
        wake = Geometry(true);
        ground = Lamp("Nitro road bounce", new Vector3(0,.23f,-.55f), 2.1f);
        tail = Lamp("Plasma spill", new Vector3(0,.32f,-2.42f), 1.15f);
    }

    static Material MaterialFor(string path) =>
        new Material(Resources.Load<Shader>("RidgeFX/" + path));

    Light Lamp(string label, Vector3 position, float range)
    {
        var lamp = new GameObject(label).AddComponent<Light>();
        lamp.transform.SetParent(transform,false);
        lamp.transform.localPosition = position;
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.range = range;
        lamp.enabled = false;
        return lamp;
    }

    void LateUpdate()
    {
        float power = driver.isActiveAndEnabled && !driver.OnAutopilot && view && body
            ? driver.physicalBoost : 0;
        ground.enabled = power > 0 && driver.grounded > 0;
        tail.enabled = power > 0;
        if (seenReset != driver.resetVersion || power <= 0 || !driver.speedFX)
        {
            if (seenReset != driver.resetVersion || !driver.isActiveAndEnabled || driver.OnAutopilot || !driver.speedFX)
            {
                if (flecks.particleCount > 0) flecks.Clear();
                seenReset = driver.resetVersion;
            }
            samples = 0;
            seenBurst = driver.NitroBurst;
        }
        float stretch = power > 0 && driver.bodyMotion
            ? driver.boostPunch - .82f*driver.Windup - .54f*driver.FinalHit : 0;
        if (Mathf.Abs(stretch) < .002f) stretch = 0;
        if (stretch != 0 || deformed)
        {
            // Imported local Y is length, Z is height. Wheels and colliders stay rigid.
            body.localScale = Vector3.Scale(restScale,new Vector3(1-.009f*stretch,1+.026f*stretch,1-.019f*stretch));
            deformed = stretch != 0;
        }
        if (power <= 0) return;

        float tier = driver.NitroTier;
        if (!driver.ImpactFrame) flowTime = Time.time;
        float pulse = power * (1 - .68f*driver.Windup + .48f*driver.boostPunch
            + .56f*driver.FinalHit + .055f*Mathf.Sin(flowTime*67));
        if (seenBurst != driver.NitroBurst)
        {
            seenBurst = driver.NitroBurst;
            Burst(tier,driver.EndBurst);
        }
        ground.color = tail.color = Color.Lerp(new Color(.03f,.54f,1),new Color(.62f,.08f,1),tier);
        ground.intensity = power * 2.6f;
        tail.intensity = pulse * 3;
        var state = new Vector4(power,tier,pulse,flowTime);
        shell.SetVector(State,state);
        shell.SetFloat("_Flash", driver.speedFX ? (driver.ImpactFrame ? 1 : .48f*driver.FinalHit) : 0);
        flow.SetVector(State,state);
        // The imported Agera has Z up. Submesh zero contains only exterior paint.
        var matrix = body.localToWorldMatrix;
        Draw(paint,shell,matrix);
        if (driver.speedFX && !driver.ImpactFrame) Trail(matrix,state);
        var chassis = matrix * Matrix4x4.Rotate(Quaternion.Euler(90,0,0));
        Draw(streams,flow,chassis);
        if (cameraData && cameraData.requiresColorTexture)
        {
            heat.SetVector(State,state);
            Draw(wake,heat,chassis);
        }
    }

    void Trail(Matrix4x4 matrix, Vector4 state)
    {
        // Sample by distance so the wake stays short at high speed and low frame rates.
        Vector3 here = matrix.GetColumn(3);
        float distance = samples == 0 ? 0 : Vector3.Distance(here,history[0].GetColumn(3));
        if (distance > 5) samples = 0;
        if (samples == 0 || distance >= .42f)
        {
            for (int j=history.Length-1;j>0;j--) history[j] = history[j-1];
            history[0] = matrix;
            samples = Mathf.Min(samples+1,history.Length);
        }
        float strength = state.x * (.14f+.37f*driver.boostPunch+.22f*driver.FinalHit)
            * Mathf.InverseLerp(15,75,driver.speed);
        if (strength < .01f) return;
        for (int j=1;j<samples;j++)
        {
            Vector3 delta = (Vector3)history[j].GetColumn(3)-here;
            Matrix4x4 pose = history[j];
            Vector3 offset = Vector3.ClampMagnitude(delta,.88f*j);
            pose.SetColumn(3,new Vector4(here.x+offset.x,here.y+offset.y,here.z+offset.z,1));
            state.x = strength / j;
            echo.SetVector(State,state);
            echo.SetFloat("_Flash",0);
            Draw(paint,shell,pose,echo);
        }
    }

    void CreateFlecks()
    {
        flecks = new GameObject("Nitro spray").AddComponent<ParticleSystem>();
        flecks.transform.SetParent(transform,false);
        flecks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flecks.main;
        main.maxParticles = 96;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = .24f;
        main.playOnAwake = false;
        var emission = flecks.emission;
        emission.enabled = false;
        var shape = flecks.shape;
        shape.enabled = false;
        var shrink = flecks.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
        var renderer = flecks.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("RidgeFX/HotSteel");
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .004f;
        renderer.lengthScale = 1.6f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        flecks.Play();
    }

    void Burst(float tier,bool ending)
    {
        int count = ending ? 22 : 42;
        Color tint = Color.Lerp(new Color(.17f,.7f,1),new Color(.86f,.18f,1),tier);
        Vector3 carry = driver.rb.linearVelocity*.68f;
        for (int i=0;i<count;i++)
        {
            float side = (i&1)==0 ? 1 : -1;
            float u = Mathf.Repeat(i*.618034f,1);
            float v = Mathf.Repeat(i*.381f+i*i*.071f,1);
            bool fender = !ending && i%3 != 0;
            var particle = new ParticleSystem.EmitParams {
                position = transform.TransformPoint(side*(fender ? .99f : .09f),fender ? .72f : .31f,fender ? -1.61f : -2.26f),
                velocity = carry + transform.TransformDirection(side*(.35f+u*3.1f),v*3.7f-.4f,-4-u*9),
                startSize = .017f+v*.039f,
                startLifetime = .085f+.16f*u,
                startColor = Color.Lerp(tint,Color.white,v*v)
            };
            flecks.Emit(particle,1);
        }
    }

    void Draw(Mesh mesh, Material material, Matrix4x4 matrix, MaterialPropertyBlock props = null)
    {
        var draw = new RenderParams(material) {
            camera = view, layer = gameObject.layer, matProps = props,
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
            lightProbeUsage = LightProbeUsage.Off
        };
        Graphics.RenderMesh(draw,mesh,0,matrix);
    }

    // Closed cross sections keep the filaments round from every chase angle.
    // Store center and radial offset separately for animated taper in the vertex stage.
    static Mesh Geometry(bool distortion)
    {
        var vertices = new List<Vector3>();
        var offsets = new List<Vector3>();
        var data = new List<Vector4>();
        var indices = new List<int>();
        void Tube(Vector3[] knots, float radius, int kind, float seed, int sides, int steps)
        {
            int first = vertices.Count;
            for (int i=0;i<=steps;i++)
            {
                float t = (float)i/steps;
                float u = t*(knots.Length-1);
                int k = Mathf.Min((int)u,knots.Length-2);
                u -= k;
                Vector3 a = knots[k], b = knots[k+1];
                Vector3 m = .5f*(b-knots[Mathf.Max(0,k-1)]);
                Vector3 n = .5f*(knots[Mathf.Min(k+2,knots.Length-1)]-a);
                Vector3 c = 3*(b-a)-2*m-n, d = 2*(a-b)+m+n;
                Vector3 center = a+u*(m+u*(c+u*d));
                Vector3 axis = (m+u*(2*c+3*u*d)).normalized;
                Vector3 right = Vector3.Cross(axis,Vector3.up).normalized;
                Vector3 up = Vector3.Cross(axis,right);
                for (int j=0;j<sides;j++)
                {
                    float angle = 2*Mathf.PI*j/sides;
                    vertices.Add(center);
                    offsets.Add(radius*(Mathf.Cos(angle)*right+Mathf.Sin(angle)*up));
                    data.Add(new Vector4(t,kind,seed,radius));
                    if(i==steps) continue;
                    int p = first+i*sides+j, q = first+i*sides+(j+1)%sides;
                    indices.Add(p); indices.Add(q); indices.Add(p+sides);
                    indices.Add(q); indices.Add(q+sides); indices.Add(p+sides);
                }
            }
        }
        if(distortion)
            Tube(new[]{new Vector3(0,.3f,-2.23f),new Vector3(0,.43f,-4.05f)},.29f,3,0,14,10);
        else for(int side=-1;side<=1;side+=2)
        {
            for(int lane=0;lane<3;lane++)
            {
                float h = lane*.062f;
                Vector3 P(float x,float y,float z) => new Vector3(side*x,y,z);
                Tube(new[]{P(.48f,.39f,2.29f),P(.92f,.64f+h,1.87f),
                    P(1.04f,.71f+h,1.29f),P(1.06f,.44f+h,.47f),
                    P(1.055f,.41f+h,-.31f),P(1.09f,.72f+h,-1.25f),
                    P(.97f+h,.86f+h,-1.84f),P(1.13f,.74f+h,-2.48f),
                    P(1.24f+h,.51f+h,-3.31f),P(1.43f,.64f,-4.65f+lane*.32f)},
                    lane==1?.023f:.011f,0,lane*2.1f+side*.45f,7,72);
            }
            Vector3 nozzle = new Vector3(side*.069f,.299f,-2.13f);
            for(int core=0;core<2;core++)
                Tube(new[]{nozzle,nozzle+new Vector3(side*.048f,.045f,core==0?-1.19f:-.72f)},
                    core==0?.089f:.052f,1+core,side,12,16);
        }
        var mesh = new Mesh { name = distortion ? "Heat wake" : "Nitro filaments and jets" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,data);
        mesh.SetUVs(1,offsets);
        mesh.SetTriangles(indices,0);
        var bounds = mesh.bounds;
        bounds.Expand(1.2f);
        mesh.bounds = bounds;
        mesh.UploadMeshData(true);
        return mesh;
    }

    void OnDisable()
    {
        if (deformed && body) body.localScale = restScale;
        deformed = false;
        samples = 0;
        if (flecks) flecks.Clear();
        if (ground) ground.enabled = false;
        if (tail) tail.enabled = false;
    }

    void OnDestroy()
    {
        if (flecks) Destroy(flecks.gameObject);
        if (ground) Destroy(ground.gameObject);
        if (tail) Destroy(tail.gameObject);
        Destroy(streams); Destroy(wake);
        Destroy(shell); Destroy(flow); Destroy(heat);
    }
}
