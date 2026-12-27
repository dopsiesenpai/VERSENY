using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class RidgeMist : MonoBehaviour
{
    private Material sky;

    [SerializeField, Range(0, 16384)] int moteCount = 6144;
    [SerializeField, Range(0, .01f)] float absorption = .0025f;
    private Material haze, motes;
    private Mesh quad;
    private Camera view;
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
        haze = new Material(shader) { enableInstancing = true, renderQueue = 2501 };
        motes = new Material(shader) { enableInstancing = true, renderQueue = 2990 };
    }

    private void DrawAir()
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
            Graphics.RenderMeshPrimitives(draw, quad, 0, 1);
        }
        if (moteCount <= 0) return;
        draw.material = motes;
        motes.SetColor("_AirTint", new Color(1, .65f, .28f, .42f));
        Graphics.RenderMeshPrimitives(draw, quad, 0, moteCount);
    }

    private void Start()
    {
        var source = RenderSettings.skybox;
        var keyLight = GameObject.Find("Moon")?.GetComponent<Light>();
        if (!keyLight || !source || !source.HasProperty("_RidgeMoonDirection")) return;

        Vector3 sun = new Vector3(-1, .105f, .04f).normalized;
        sky = new Material(source);
        sky.SetVector("_RidgeMoonDirection", sun);
        sky.SetFloat("_EveningClouds", 1f);
        RenderSettings.skybox = sky;
        StartAir();
        RenderSettings.fog = true;
        keyLight.transform.rotation = Quaternion.LookRotation(-sun);
        keyLight.useColorTemperature = false;
        keyLight.intensity = 2.6f;
        keyLight.color = new Color(1, .63f, .33f);
        RenderSettings.ambientLight = new Color(.42f, .52f, .74f);
        RenderSettings.fogColor = new Color(.47f, .49f, .66f);
    }

    private void OnDestroy()
    {
        if (depthOverride) depthOverride.requiresDepthOption = previousDepth;
        if (haze) Destroy(haze);
        if (motes) Destroy(motes);
        if (sky) Destroy(sky);
    }

    private void LateUpdate()
    {
        if (sky && RenderSettings.skybox == sky) DrawAir();
        float valley = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 120f, transform.position.y));
        float drift = Mathf.PerlinNoise(transform.position.x * .008f + Time.time * .015f, transform.position.z * .008f);
        RenderSettings.fogDensity = .34f * (.0078f + valley * (.002f + .004f * drift));
    }
}
