using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class RidgeMist : MonoBehaviour
{
    private Material sky, eveningSource;
    private Light keyLight;
    private R33Drive driver;
    private RidgeSnow snow;
    private Vector3 sun;
    private float eveningStarted;

    [SerializeField, Min(1f)] float sunsetSeconds = 185f;

    [SerializeField, Range(0, 16384)] int moteCount = 6144;
    [SerializeField, Range(0, .01f)] float absorption = .0025f;
    private Material haze, motes;
    private Mesh quad;
    private Camera view;
    private Vector3 previousEye, eyeVelocity, eyeSpin;
    private Quaternion previousRotation;
    private int lastViewFrame = -1;
    private UniversalAdditionalCameraData depthOverride;
    private CameraOverrideOption previousDepth;

    private void StartAir()
    {
        view = GetComponent<Camera>();
        var shader = Resources.Load<Shader>("RidgeFX/ValleyAir");
        if (!view || !shader || !shader.isSupported || !SystemInfo.supportsInstancing) return;
        if (TryGetComponent<UniversalAdditionalCameraData>(out var data) && !data.requiresDepthTexture)
        {
            previousDepth = data.requiresDepthOption;
            depthOverride = data;
            data.requiresDepthTexture = true;
        }
        quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        haze = new Material(shader) { enableInstancing = true, renderQueue = 2502 };
        motes = new Material(shader) { enableInstancing = true, renderQueue = 2990 };
    }

    private void UpdateViewMotion()
    {
        if (lastViewFrame == Time.frameCount) return;
        var eye = view.transform;
        Vector3 travel = eye.position - previousEye;
        Quaternion change = eye.rotation * Quaternion.Inverse(previousRotation);
        float dt = Time.deltaTime;
        if (lastViewFrame == Time.frameCount - 1 && dt > 0f &&
            travel.sqrMagnitude < 144f && Quaternion.Angle(eye.rotation, previousRotation) < 40f)
        {
            change.ToAngleAxis(out float degrees, out Vector3 axis);
            if (degrees > 180f) degrees -= 360f;
            float blend = 1f - Mathf.Exp(-30f * dt);
            eyeVelocity = Vector3.Lerp(eyeVelocity, travel / dt, blend);
            eyeSpin = Vector3.Lerp(eyeSpin, axis * (degrees * Mathf.Deg2Rad / dt), blend);
        }
        else
        {
            eyeVelocity = eyeSpin = Vector3.zero;
        }
        previousEye = eye.position;
        previousRotation = eye.rotation;
        lastViewFrame = Time.frameCount;
    }

    private void DrawAir(float snowfall)
    {
        if (!haze || !view.isActiveAndEnabled) return;
        var draw = new RenderParams(haze)
        {
            camera = view,
            worldBounds = new Bounds(view.transform.position, Vector3.one * 40),
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows = false
        };
        if (absorption > 0)
        {
            Color fog = RenderSettings.fogColor;
            fog.a = .42f;
            haze.SetColor("_AirTint", fog);
            haze.SetFloat("_Absorption", absorption);
            haze.SetVector("_RidgeMoonDirection",sun);
            Graphics.RenderMeshPrimitives(draw, quad, 0, 1);
        }
        if (moteCount <= 0) return;
        draw.material = motes;
        motes.SetFloat("_Snow",snowfall);
        UpdateViewMotion();
        motes.SetVector("_ObserverVelocity", eyeVelocity);
        motes.SetVector("_ObserverSpin", eyeSpin);
        motes.SetFloat("_FieldCount", moteCount);
        motes.SetColor("_AirTint", new Color(1, .65f, .28f, .42f));
        int nearby = snowfall > 0f ? moteCount / 4 : 0;
        Graphics.RenderMeshPrimitives(draw, quad, 0, moteCount + nearby);
    }

    private void Start()
    {
        eveningSource = RenderSettings.skybox;
        keyLight = GameObject.Find("Moon")?.GetComponent<Light>();
        if (!keyLight || !eveningSource || !eveningSource.HasProperty("_EveningClouds")) return;

        sky = new Material(eveningSource);
        sky.SetFloat("_EveningClouds", 1f);
        RenderSettings.skybox = sky;
        eveningStarted = Time.time;
        RenderSettings.fog = true;
        keyLight.useColorTemperature = false;
        RenderSettings.fogColor = new Color(.47f, .49f, .66f);
        var race = GetComponent<R33Race>();
        driver = race ? race.car : null;
        snow = new RidgeSnow(driver);
        RidgeSnow.Active = snow;
        UpdateSun();
        StartAir();
    }

    private void UpdateSun()
    {
        float progress = Mathf.Clamp01((Time.time-eveningStarted)/sunsetSeconds);
        float altitude = Mathf.Lerp(6f,-2.5f,progress)*Mathf.Deg2Rad;
        float azimuth = Mathf.Lerp(.04f,.17f,progress);
        sun = new Vector3(-Mathf.Cos(altitude)*Mathf.Cos(azimuth),Mathf.Sin(altitude),
                          Mathf.Cos(altitude)*Mathf.Sin(azimuth));
        sky.SetVector("_RidgeMoonDirection",sun);
        keyLight.transform.rotation = Quaternion.LookRotation(-sun);
        keyLight.intensity = Mathf.Lerp(2.6f,.14f,Mathf.SmoothStep(0f,1f,progress));
        keyLight.color = Color.Lerp(new Color(1,.63f,.33f),new Color(1,.34f,.17f),progress);
        RenderSettings.ambientLight = Color.Lerp(new Color(.42f,.52f,.74f),new Color(.24f,.32f,.51f),progress);
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += DrawWeather;
    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= DrawWeather;

    private void DrawWeather(ScriptableRenderContext context, Camera camera)
    {
        if (camera != view || !sky || RenderSettings.skybox != sky) return;
        float snowfall = RidgeSnow.Snowfall(driver ? driver.transform.position.y : transform.position.y);
        DrawAir(snowfall);
        snow?.Draw(camera);
    }

    private void OnDestroy()
    {
        if (depthOverride) depthOverride.requiresDepthOption = previousDepth;
        if (haze) Destroy(haze);
        if (motes) Destroy(motes);
        if (RidgeSnow.Active == snow) RidgeSnow.Active = null;
        snow?.Dispose();
        if (sky && RenderSettings.skybox == sky) RenderSettings.skybox = eveningSource;
        if (sky) Destroy(sky);
    }

    private void LateUpdate()
    {
        if (!sky || RenderSettings.skybox != sky) return;
        UpdateSun();
        float snowfall = RidgeSnow.Snowfall(driver ? driver.transform.position.y : transform.position.y);
        snow?.Accumulate(snowfall, driver ? driver.speed : 0f);
        float valley = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 120f, transform.position.y));
        float drift = Mathf.PerlinNoise(transform.position.x * .008f + Time.time * .015f, transform.position.z * .008f);
        RenderSettings.fogDensity = .34f * (.0078f + valley * (.002f + .004f * drift));
    }
}
