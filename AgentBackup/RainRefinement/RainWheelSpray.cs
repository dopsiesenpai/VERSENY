using UnityEngine;
using static UnityEngine.Mathf;

internal sealed class RainWheelSpray
{
    readonly ParticleSystem drops, mist, rings;
    readonly Material beads, vapor, ripple;
    readonly float[] pending = new float[4], sheets = new float[4], impacts = new float[4];
    readonly System.Random random = new();
    float Rand => (float)random.NextDouble();

    public RainWheelSpray(Transform car)
    {
        var shader = Resources.Load<Shader>("RidgeFX/SnowSpray");
        beads = new Material(shader);
        beads.SetFloat("_Layer",2);
        vapor = new Material(shader);
        vapor.SetFloat("_Layer",1);
        vapor.SetTexture("_SnowDetail",Resources.Load<Texture2D>("RidgeFX/SnowDetail"));
        ripple = new Material(shader);
        ripple.SetFloat("_Layer",4);
        drops = SnowWheelSpray.Layer(car,"Water beads",beads,850,1.45f);
        mist = SnowWheelSpray.Layer(car,"Wheel mist",vapor,128,.12f);
        rings = SnowWheelSpray.Layer(car,"Tire ripples",ripple,80,0);
        var flat = rings.GetComponent<ParticleSystemRenderer>();
        flat.alignment = ParticleSystemRenderSpace.World;
        var stretch = drops.GetComponent<ParticleSystemRenderer>();
        stretch.renderMode = ParticleSystemRenderMode.Stretch;
        stretch.lengthScale = 1.6f;
        stretch.velocityScale = .008f;
        stretch.freeformStretching = true;
        foreach (var system in new[]{mist,rings})
        {
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.18f,1,1));
        }
    }

    public void Impact(RaycastHit h)
    {
        for(int j=0;j<3;j++)
        {
            float a=Rand*PI*2;
            drops.Emit(new ParticleSystem.EmitParams {
                position=h.point+h.normal*.016f,
                velocity=h.normal*(.64f+Rand*.88f)+new Vector3(Cos(a),0,Sin(a))*.55f,
                startLifetime=.105f+Rand*.065f, startSize=.013f+Rand*.018f,
                startColor=new Color(.86f,.94f,1,.88f)
            },1);
        }
    }

    public void Emit(int i, RaycastHit h, Vector3 f, Vector3 r, float longitudinal,
        float lateral, float slip, float pool, float wet, float dt)
    {
        float speed = Sqrt(longitudinal*longitudinal+lateral*lateral);
        float energy = Clamp01(speed/28.06f) * (1+.65f*slip);
        float pressure = energy*(.24f+.76f*pool)*wet;
        Vector3 side = (i%2==0 ? -r : r);
        Vector3 patch = h.point + h.normal*.035f;
        Vector3 drift = f*longitudinal*.18f + r*lateral*.3f;
        pending[i] += dt * pressure * (i<2 ? 85 : 460);
        while (pending[i]>=1)
        {
            pending[i]--;
            drops.Emit(new ParticleSystem.EmitParams {
                position=patch+side*(Rand*.16f),
                velocity=drift + side*(.6f+Rand*5*energy) + h.normal*(.55f+Rand*3.5f*energy)
                    - f*Sign(longitudinal)*Rand*3*energy,
                startSize=.018f+Rand*.046f, startLifetime=.12f+Rand*.29f,
                startColor=new Color(.94f,1,1,.9f)
            },1);
        }
        sheets[i]+=dt*pressure*(i<2?15:62);
        if (sheets[i]>=1)
        {
            sheets[i]--;
            mist.Emit(new ParticleSystem.EmitParams {
                position=patch, velocity=drift+side*1.8f+h.normal*.76f,
                startSize=1.25f+Rand*.85f, startLifetime=.58f,
                startColor=new Color(.8f,.92f,1,.3f)
            },1);
        }
        impacts[i]+=dt*Min(speed*3,30)*pool*wet;
        if (impacts[i]>=1)
        {
            impacts[i]--;
            rings.Emit(new ParticleSystem.EmitParams {
                position=patch, velocity=Vector3.zero,
                rotation3D=Quaternion.LookRotation(h.normal,f).eulerAngles,
                startSize=.85f+energy*.54f, startLifetime=.48f,
                startColor=new Color(.7f,.87f,1,.54f)
            },1);
        }
    }

    public void Dispose()
    {
        Object.Destroy(beads);
        Object.Destroy(vapor);
        Object.Destroy(ripple);
    }
}
