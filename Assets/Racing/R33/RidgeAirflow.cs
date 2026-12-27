using UnityEngine;
using UnityEngine.Rendering;

public sealed class RidgeAirflow : MonoBehaviour
{
    private static readonly int Shutter = Shader.PropertyToID("_PassShutter");
    private static readonly int AirSpeed = Shader.PropertyToID("_AirSpeed");
    private static readonly int Travel = Shader.PropertyToID("_Travel");
    private static RidgeAirflow current;
    private R33Drive driver;
    private Camera view;
    private Material blur, wind;
    private Mesh triangle;
    private float speed, distance;
    uint seenReset;

    public static Material TreePass(Camera camera)
    {
        return current && current.view == camera && current.speed > 38 ? current.blur : null;
    }

    private void Start()
    {
        driver = GetComponent<R33Drive>();
        view = Camera.main;
        blur = Resources.Load<Material>("RidgeFX/VergeMotion");
        wind = new Material(Resources.Load<Material>("RidgeFX/Slipstream"));
        triangle = new Mesh { name = "Peripheral air" };
        triangle.vertices = new[] { new Vector3(-1,-1,0), new Vector3(3,-1,0), new Vector3(-1,3,0) };
        triangle.triangles = new[] { 0, 1, 2 };
        current = this;
    }

    private void LateUpdate()
    {
        if (!view || !driver)return;
        if(driver.resetVersion!=seenReset || !driver.speedFX || !RidgePreferences.Blur || driver.OnAutopilot){
            speed=distance=0;
            seenReset=driver.resetVersion;
            Shader.SetGlobalFloat(Shutter,0);
            Shader.SetGlobalFloat(AirSpeed,0);
            return;
        }
        speed = Mathf.Lerp(speed, driver.speed, 1 - Mathf.Exp(-Time.deltaTime * 10));
        Shader.SetGlobalFloat(Shutter, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(48, 192, speed)));
        float boost = driver.physicalBoost;
        if ((speed <= 83 && boost <= 0) || !wind) return;
        wind.SetVector("_Nitro", new Vector4(boost, driver.NitroTier, driver.ImpactFrame ? 1 : 0, driver.boostPunch + .55f*driver.FinalHit));
        if (!driver.ImpactFrame) distance = Mathf.Repeat(distance + Time.deltaTime * (speed * .011f + boost * 1.6f), 100);
        Shader.SetGlobalFloat(Travel, distance);
        Shader.SetGlobalFloat(AirSpeed, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(83, 205, speed)));
        var draw = new RenderParams(wind) {
            camera = view, worldBounds = new Bounds(view.transform.position, Vector3.one * 20),
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false
        };
        Graphics.RenderMesh(draw, triangle, 0, Matrix4x4.Translate(view.transform.position + view.transform.forward * 3));
    }

    private void OnDestroy()
    {
        if (current == this){
            current=null;
            Shader.SetGlobalFloat(Shutter,0);
            Shader.SetGlobalFloat(AirSpeed,0);
        }
        if (triangle) Destroy(triangle);
        if (wind) Destroy(wind);
    }
}

