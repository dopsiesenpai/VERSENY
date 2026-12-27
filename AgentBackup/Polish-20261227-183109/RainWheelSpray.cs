using UnityEngine;
using static UnityEngine.Mathf;

internal sealed class RainWheelSpray
{
    readonly ParticleSystem drops, mist;
    readonly Material beads, vapor, water;
    // Separate slots keep light rain from evicting the larger tire disturbances.
    readonly Vector4[] waves = new Vector4[12];
    readonly float[] nextWave = new float[4];
    int tireSlot, dropSlot;
    bool dirty;

    void Wave(Vector3 position, float energy, bool tire)
    {
        int slot = tire ? tireSlot++ % 8 : 8 + dropSlot++ % 4;
        waves[slot] = new Vector4(position.x, position.z, Time.time, energy);
        dirty = true;
    }

    public void UploadImpacts()
    {
        if (!dirty) return;
        water.SetVectorArray("_Impacts",waves);
        dirty = false;
    }

    public void Reset()
    {
        drops.Clear();
        mist.Clear();
        System.Array.Clear(waves,0,waves.Length);
        System.Array.Clear(nextWave,0,nextWave.Length);
        dirty = true;
    }
    readonly float[] pending = new float[4], sheets = new float[4], impacts = new float[4];
    readonly System.Random random = new();
    float Rand => (float)random.NextDouble();

    public RainWheelSpray(Transform car, Material surface)
    {
        water = surface;
        var shader = Resources.Load<Shader>("RidgeFX/WaterSpray");
        beads = new Material(shader);
        beads.SetFloat("_Layer",2);
        vapor = new Material(shader);
        vapor.SetFloat("_Layer",1);
        vapor.SetTexture("_Detail", Resources.Load<Texture2D>("RidgeFX/SnowDetail"));
        foreach (var material in new[] { beads, vapor })
        {
            material.SetColor("_WaterTint", water.GetColor("_WaterTint"));
            material.SetFloat("_Roughness", water.GetFloat("_Roughness"));
        }
        drops = SnowWheelSpray.Layer(car,"Water beads",beads,850,1f);
        mist = SnowWheelSpray.Layer(car,"Wheel mist",vapor,128,.12f);
        var drag = drops.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 100f;
        drag.drag = .95f;
        drag.multiplyDragByParticleSize = false;
        drag.multiplyDragByParticleVelocity = false;
        var stretch = drops.GetComponent<ParticleSystemRenderer>();
        stretch.renderMode = ParticleSystemRenderMode.Stretch;
        stretch.lengthScale = 1.25f;
        stretch.velocityScale = .006f;
        stretch.freeformStretching = true;
        var grow = mist.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.18f,1,1));
    }

    public void Impact(RaycastHit h, float strength)
    {
        if (strength < .24f || Rand > strength*.55f) return;
        Wave(h.point, .07f*strength, false);
        if (strength < .62f) return;
        for (int j=0; j<2; j++)
        {
            float a = Rand*PI*2;
            Vector3 radial = Vector3.ProjectOnPlane(new Vector3(Cos(a),0,Sin(a)),h.normal);
            drops.Emit(new ParticleSystem.EmitParams {
                position=h.point+h.normal*.009f,
                velocity=(h.normal*(.48f+Rand*.46f)+radial*.45f)*strength,
                startLifetime=.09f+Rand*.06f, startSize=.008f+Rand*.006f,
                startColor=new Color(1,1,1,.38f)
            },1);
        }
    }

    public void Emit(int i, RaycastHit h, Vector3 f, Vector3 r, float longitudinal,
        float lateral, float slip, float pool, float wet, float load, float dt)
    {
        float speed = Sqrt(longitudinal*longitudinal+lateral*lateral);
        // Suspension load includes mass transfer, compression and vehicle mass.
        float loadScale = Sqrt(Clamp(load/3600f,0,1.65f));
        float energy = Min(1.55f, Clamp01(speed/28.06f) * (1+.45f*slip) * loadScale);
        float pressure = energy * (.12f+.88f*SmoothStep(0,1,InverseLerp(.05f,.85f,pool))) * wet;
        if (pressure < .045f) return;
        if (Time.time >= nextWave[i])
        {
            Wave(h.point, Min(1,pressure), true);
            nextWave[i] = Time.time + .135f;
        }
        Vector3 side = (i%2==0 ? -r : r);
        Vector3 patch = h.point + h.normal*.035f;
        Vector3 backward = -(f*longitudinal+r*lateral).normalized;
        // Entrained water carries some tire velocity before drag slows it.
        Vector3 carried = -backward * Min(16f, speed*.48f);
        Vector3 drift = carried + backward * Min(4,speed*.1f);
        pending[i] += dt * pressure * 490;
        while (pending[i]>=1)
        {
            pending[i]--;
            drops.Emit(new ParticleSystem.EmitParams {
                position=patch+side*(Rand*.16f),
                velocity=drift + side*(.28f+Rand*3.1f*energy) + h.normal*(.65f+Rand*3.1f*energy)
                    + backward*Rand*2.5f*energy,
                startSize=.011f+Rand*.019f, startLifetime=.11f+Rand*.22f,
                startColor=new Color(.82f,.93f,1,.55f)
            },1);
        }
        sheets[i]+=dt*pressure*75;
        if (sheets[i]>=1)
        {
            sheets[i]--;
            mist.Emit(new ParticleSystem.EmitParams {
                position=patch, velocity=drift+side*(.55f+Rand)+h.normal*.52f,
                startSize=.45f+Rand*.6f, startLifetime=.42f+.36f*energy,
                startColor=new Color(1,1,1,.19f)
            },1);
        }
        // A low fan breaks away from the outer shoulder of each tire.
        impacts[i] += dt * pressure * pool * 48;
        while (impacts[i] >= 1)
        {
            impacts[i]--;
            Vector3 outward = Vector3.ProjectOnPlane(side,h.normal).normalized;
            Vector3 origin = patch + outward * .13f;
            float spread = (.65f + Rand*.55f) * energy;
            for (int j = 0; j < 5; j++)
            {
                float arc = (j + Rand) * .2f;
                drops.Emit(new ParticleSystem.EmitParams {
                    position = origin + backward * (.085f * arc),
                    velocity = carried + backward * (1.4f + 5f * arc) * energy
                        + outward * (5.4f - 3f * arc) * spread
                        + h.normal * (.75f + 2.65f * Sin(PI * arc) + Rand * .55f) * energy,
                    startSize = .012f + Rand * .015f,
                    startLifetime = .14f + Rand * .16f,
                    startColor = new Color(.76f,.91f,1,.67f)
                },1);
            }
        }
    }

    public void Dispose()
    {
        Object.Destroy(beads);
        Object.Destroy(vapor);
    }
}
