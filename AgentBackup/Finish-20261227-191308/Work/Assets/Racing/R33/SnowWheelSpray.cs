using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

internal sealed class SnowWheelSpray
{
    readonly ParticleSystem chunks, streaks, mist, shadows;
    readonly Mesh[] shapes;
    readonly Material ice, vapor, streak, shade;
    readonly float[] remainder = new float[4];
    readonly float[] burstPhase = new float[4];

    public SnowWheelSpray(Transform car)
    {
        var shader = Resources.Load<Shader>("RidgeFX/SnowSpray");
        ice = new Material(shader) { renderQueue = 3002 };
        ice.SetFloat("_WriteDepth", 1);
        vapor = new Material(shader) { renderQueue = 3004 };
        vapor.SetFloat("_Layer", 1);
        vapor.SetTexture("_SnowDetail", Resources.Load<Texture2D>("RidgeFX/SnowDetail"));
        streak = new Material(shader) { renderQueue = 3003 };
        streak.SetFloat("_Layer", 2);

        shade = new Material(shader) { renderQueue = 3001 };
        shade.SetFloat("_Layer", 3);
        shadows = Layer(car, "Snow contact shadows", shade, 256, 0);
        shadows.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

        shapes = new[] { Crystal(5, .46f), Crystal(7, .22f), Crystal(6, .085f) };
        chunks = Layer(car, "Snow clods and ice", ice, 1800, 1f);
        var main = chunks.main;
        main.startRotation3D = true;
        var rocks = chunks.GetComponent<ParticleSystemRenderer>();
        rocks.renderMode = ParticleSystemRenderMode.Mesh;
        rocks.alignment = ParticleSystemRenderSpace.World;
        rocks.SetMeshes(shapes);
        var spin = chunks.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
        var shrink = chunks.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
            new Keyframe(0, 1), new Keyframe(.75f, .94f), new Keyframe(1, 0)));

        mist = Layer(car, "Contact mist", vapor, 96, .45f);
        streaks = Layer(car, "Ice streaks", streak, 192, 1f);
        var trails = streaks.GetComponent<ParticleSystemRenderer>();
        trails.renderMode = ParticleSystemRenderMode.Stretch;
        trails.velocityScale = .009f;
        trails.lengthScale = 1.3f;
        trails.freeformStretching = true;
    }

    internal static ParticleSystem Layer(Transform car, string label, Material material, int capacity, float gravity)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(car, false);
        var ps = obj.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = capacity;
        main.gravityModifier = gravity;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        if (material.GetFloat("_Layer") > 0)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
        }
        ps.Play();
        return ps;
    }

    // Flat faces with offset tips give the clods, chips and thin flakes distinct silhouettes.
    static Mesh Crystal(int sides, float height)
    {
        var vertices = new Vector3[6 * sides];
        var indices = new int[vertices.Length];
        Vector3 Rim(int i)
        {
            float angle = 2 * PI * i / sides;
            float radius = .47f + .09f * Sin(3 * angle + .4f);
            return new Vector3(Cos(angle) * radius, .035f * Cos(2 * angle), Sin(angle) * radius * .78f);
        }
        for (int i = 0; i < sides; i++)
        {
            int v = 6 * i;
            vertices[v] = new Vector3(.12f, height, .04f);
            vertices[v + 1] = vertices[v + 5] = Rim((i + 1) % sides);
            vertices[v + 2] = vertices[v + 4] = Rim(i);
            vertices[v + 3] = new Vector3(-.08f, -height * .8f, -.06f);
        }
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        var mesh = new Mesh { name = "Fractured ice", vertices = vertices, triangles = indices };
        mesh.RecalculateNormals();
        return mesh;
    }

    public void Emit(int wheel, RaycastHit hit, Vector3 forward, Vector3 right, float longitudinal,
        float lateral, float snow, float slip, float wheelDegrees, float radius, float dt)
    {
        bool rear = wheel >= 2;
        Vector3 travel = forward * longitudinal + right * lateral;
        float speed = travel.magnitude;
        float spin = Abs(wheelDegrees) * Deg2Rad;
        float rolling = Clamp01(spin * radius / 28f);
        float energy = Clamp01(speed / 28f) * (.68f + .32f * rolling) + .45f * slip;
        float rate = (rear ? 720f : 95f) * energy;
        remainder[wheel] += dt * snow * rate;
        int count = FloorToInt(remainder[wheel]);
        remainder[wheel] -= count;
        // Periodic release from the tread, including lateral ploughing with locked wheels.
        burstPhase[wheel] += dt * (spin * .16f + Abs(lateral));
        if (burstPhase[wheel] >= 1f)
        {
            burstPhase[wheel] %= 1f;
            count += RoundToInt(snow * energy * (rear ? 7 + 10 * slip : 2));
        }
        if (count == 0) return;

        Vector3 back = -forward * Sign(longitudinal);
        Vector3 patch = hit.point + hit.normal * (.018f + RidgeSnow.Depth * snow);
        Vector3 release = patch + back * (radius * .82f) + hit.normal * (rear ? .11f : .055f);
        float power = energy * (rear ? 1f : .52f);
        float outside = Sign(Vector3.Dot(hit.point - chunks.transform.position, right));
        for (int i = 0; i < count; i++)
        {
            bool crest = rear && Random.value < .31f;
            float spread = crest ? outside * Random.Range(.32f, .86f) : Random.Range(-.68f, .68f);
            float lift = crest ? Random.Range(4.1f, 5.75f) * Min(1f, power * 1.35f)
                               : Random.Range(1.5f, 4.1f) * power;
            // Retain forward momentum while the tread ejects fragments back relative to the car.
            float carry = crest ? Random.Range(.84f, .92f) : Random.Range(.64f, .84f);
            float kick = crest ? Random.Range(3.5f, 5.5f) : Random.Range(4f, 8f);
            Vector3 velocity = travel * carry + back * (kick * power)
                + right * (spread * (1 + 2.6f * power) - Clamp(lateral * .42f, -4, 4))
                + hit.normal * lift;
            float age = dt * (i + Random.value) / count;
            float size = crest ? Random.Range(.032f, .063f) : Lerp(.024f, .092f, Random.value * Random.value);
            float tint = Random.Range(.74f, 1f);
            var chip = new ParticleSystem.EmitParams
            {
                position = release + right * (spread * .137f) + (velocity - travel) * age,
                velocity = velocity,
                rotation3D = Random.insideUnitSphere * 180f,
                startSize = size * Lerp(.52f, 1f, snow),
                startLifetime = Min(crest ? .49f : .78f, (lift + Sqrt(lift * lift + 1.9f)) / 9.81f),
                startColor = new Color(tint, tint, tint, 1)
            };
            chunks.Emit(chip, 1);
            if (size > .054f)
            {
                shadows.Emit(new ParticleSystem.EmitParams
                {
                    position = chip.position - hit.normal * Vector3.Dot(chip.position - patch, hit.normal),
                    velocity = Vector3.ProjectOnPlane(velocity, hit.normal),
                    startSize = size * 2.2f,
                    startLifetime = .105f,
                    startColor = new Color(1, 1, 1, .42f)
                }, 1);
            }
            if (rear && i % 5 == 0 && speed > 9)
            {
                chip.velocity = velocity - travel;
                chip.startSize = .021f;
                chip.startLifetime = .14f;
                chip.rotation3D = Vector3.zero;
                streaks.Emit(chip, 1);
            }
        }
        mist.Emit(new ParticleSystem.EmitParams
        {
            position = patch + back * .13f + right * Random.Range(-.1f, .1f),
            velocity = back * (2f * power) + hit.normal * .62f,
            startSize = Random.Range(.14f, .26f),
            startLifetime = Random.Range(.075f, .15f),
            startColor = new Color(1, 1, 1, .31f * snow)
        }, 1);
    }

    public void Dispose()
    {
        foreach (var mesh in shapes) Object.Destroy(mesh);
        Object.Destroy(ice);
        Object.Destroy(vapor);
        Object.Destroy(streak);
        Object.Destroy(shade);
    }
}
