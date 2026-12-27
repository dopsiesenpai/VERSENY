using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class RidgeMist : MonoBehaviour
{
    public enum WeatherDetail { Low, Medium, High, Ultra }
    public enum Forecast { Mountain, Clearing, Drizzle, Rain, Thunderstorm, Flurries, Blizzard, Sleet }
    public WeatherDetail detail = WeatherDetail.High;
    public Forecast forecast;
    private AudioSource powder, splash;
    private float lastSplash, previousPool;
    private Material sky, eveningSource;
    private Light keyLight;
    private R33Drive driver;
    private RidgeSnow snow;
    private RidgeRain rain;
    private CameraOverrideOption previousColor;
    private UniversalAdditionalCameraData colorOverride;
    private Vector3 sun;
    private float eveningStarted;

    [SerializeField, Min(1f)] float sunsetSeconds = 185f;

    [SerializeField, Range(0, 16384)] int moteCount = 6144;
    [SerializeField, Range(0, .01f)] float absorption = .0025f;
    private Material haze, motes, rainField;
    private bool rainFieldPrimed;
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
        rainField = new Material(shader) { enableInstancing = true, renderQueue = 2991 };
        rainField.SetFloat("_RainField",1);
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
        int population=Mathf.RoundToInt(moteCount*(.5f+.25f*(int)detail));
        if (population <= 0) return;
        draw.material = motes;
        motes.SetFloat("_Snow",snowfall);
        UpdateViewMotion();
        motes.SetVector("_ObserverVelocity", eyeVelocity);
        motes.SetVector("_ObserverSpin", eyeSpin);
        motes.SetFloat("_FieldCount", population);
        motes.SetColor("_AirTint", new Color(1, .65f, .28f, .42f));
        int nearby = snowfall > 0f ? population / 4 : 0;
        if (snowfall > 0 || rain == null || rain.Strength < 1)
            Graphics.RenderMeshPrimitives(draw, quad, 0, population + nearby);
        if (rain == null || (rain.Strength <= 0 && rainFieldPrimed)) return;

        // Interleave the near and mid fields so changing population never switches layers.
        int capacity = population * 3;
        float count = capacity * rain.Emission;
        Vector3 velocity = driver.rb.linearVelocity;
        Vector3 forward = driver.transform.forward;
        rainField.SetVector("_ObserverVelocity", velocity);
        rainField.SetVector("_FieldBias", forward * Mathf.Clamp(Vector3.Dot(velocity,forward)*.095f,0,5));
        rainField.SetFloat("_FieldCount",count);
        draw.material = rainField;
        draw.worldBounds = new Bounds(view.transform.position,Vector3.one*72);
        // A zero-count instance has zero alpha, but prepares the rain render path on the grid.
        Graphics.RenderMeshPrimitives(draw,quad,0,Mathf.Max(1,Mathf.CeilToInt(count)));
        rainFieldPrimed = true;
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
        Shader.SetGlobalVector("_RidgeClimate",new Vector4(1,0,0,0));
        snow = new RidgeSnow(driver);
        RidgeSnow.Active = snow;
        UpdateSun();
        StartAir();
        if (driver && view)
        {
            colorOverride = view.GetUniversalAdditionalCameraData();
            previousColor = colorOverride.requiresColorOption;
            RidgeRain.Active = rain = new RidgeRain(driver, view);
            powder=driver.WeatherAudio("Powder",true);
            splash=driver.WeatherAudio("Splash",false);
            detail=(WeatherDetail)Mathf.Clamp(PlayerPrefs.GetInt("RidgeWeatherDetail",(int)detail),0,3);
        }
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
        DrawAir(rain==null?snowfall:rain.Surface.SnowRate*rain.Surface.Exposure);
        snow?.Draw(camera);
        rain?.Draw();
    }

    private void OnDestroy()
    {
        if (depthOverride) depthOverride.requiresDepthOption = previousDepth;
        if (powder) Destroy(powder);
        if (splash) Destroy(splash);
        if (haze) Destroy(haze);
        if (motes) Destroy(motes);
        if (rainField) Destroy(rainField);
        if (RidgeSnow.Active == snow) RidgeSnow.Active = null;
        snow?.Dispose();
        rain?.Dispose();
        if (colorOverride) colorOverride.requiresColorOption = previousColor;
        Shader.SetGlobalVector("_RidgeStorm", Vector4.zero);
        Shader.SetGlobalVector("_RidgeLampAxis",Vector4.zero);
        if (sky && RenderSettings.skybox == sky) RenderSettings.skybox = eveningSource;
        if (sky) Destroy(sky);
    }

    private void UpdateConditions(float snow)
    {
        if (rain==null) return;
        var keyboard=UnityEngine.InputSystem.Keyboard.current;
        if(keyboard!=null && keyboard.f6Key.wasPressedThisFrame)
        {
            detail=(WeatherDetail)(((int)detail+1)%4);
            PlayerPrefs.SetInt("RidgeWeatherDetail",(int)detail);
        }
        if(keyboard!=null && keyboard.f7Key.wasPressedThisFrame && !GameConfig.Online)
            forecast=(Forecast)(((int)forecast+1)%8);
        var mode=GameConfig.Online?Forecast.Mountain:forecast;
        rain.Quality=(int)detail;
        rain.Target=mode switch {
            Forecast.Mountain => -1, Forecast.Drizzle => .24f, Forecast.Rain => .61f,
            Forecast.Thunderstorm => 1, Forecast.Sleet => .39f, _ => 0 };
        rain.Tick();
        float flakes=mode switch {
            Forecast.Mountain => snow, Forecast.Flurries => .38f, Forecast.Blizzard => 1,
            Forecast.Sleet => .52f, _ => 0 };
        rain.Surface.Tick(rain.Strength,Mathf.Clamp01(sun.y*9),flakes,mode==Forecast.Blizzard);
        float dt=Time.deltaTime;
        float speed=Mathf.Clamp01(driver.speed/105);
        if(powder && powder.clip)
        {
            powder.volume=Mathf.MoveTowards(powder.volume,driver.soundFX?driver.PowderNoise*speed*.34f:0,dt*2);
            powder.pitch=.75f+.47f*speed;
            powder.panStereo=driver.SnowStereo;
            if(!powder.isPlaying && powder.volume>.001f) powder.Play();
            if(powder.isPlaying && powder.volume<.001f) powder.Stop();
        }
        if(driver.soundFX && splash && splash.clip && driver.SplashNoise>.33f && previousPool<=.33f &&
            speed>.14f && Time.time>lastSplash+.45f)
        {
            splash.panStereo=driver.WaterStereo;
            splash.pitch=.87f+speed*.3f;
            splash.PlayOneShot(splash.clip,Mathf.Min(.38f,driver.SplashNoise*speed*.54f));
            lastSplash=Time.time;
        }
        previousPool=driver.SplashNoise;
    }

    private void LateUpdate()
    {
        if (!sky || RenderSettings.skybox != sky) return;
        UpdateSun();
        float snowfall = RidgeSnow.Snowfall(driver ? driver.transform.position.y : transform.position.y);
        UpdateConditions(snowfall);
        float wet = rain?.Strength ?? 0;
        float stormSnow=rain?.Surface.Blizzard ?? 0;
        snow?.Accumulate(rain?.Surface.SnowRate ?? snowfall, driver ? driver.speed : 0f, rain?.Emission ?? 0);
        float flash = (rain?.Flash ?? 0) * wet;
        if (colorOverride)
        {
            var option = rain!=null && rain.NeedsColor ? CameraOverrideOption.On : previousColor;
            if (colorOverride.requiresColorOption != option) colorOverride.requiresColorOption = option;
        }
        Shader.SetGlobalVector("_RidgeStorm", new Vector4(wet, flash, 0, 0));
        if(driver)
        {
            Shader.SetGlobalVector("_RidgeLampOrigin",driver.transform.position+driver.transform.forward*1.6f+driver.transform.up*.6f);
            Shader.SetGlobalVector("_RidgeLampAxis",driver.transform.forward);
        }
        RenderSettings.fogColor = Color.Lerp(new Color(.47f,.49f,.66f),new Color(.26f,.315f,.43f),wet)
            + new Color(.43f,.5f,.61f,0)*flash;
        keyLight.color = Color.Lerp(keyLight.color,new Color(.58f,.72f,1),wet);
        if (flash > 0)
        {
            Vector3 strike = new Vector3(-.38f,.86f,.34f).normalized;
            keyLight.transform.rotation = Quaternion.LookRotation(-Vector3.Slerp(sun,strike,Mathf.Clamp01(flash*4)));
            keyLight.color = Color.Lerp(keyLight.color,new Color(.79f,.88f,1),flash);
        }
        keyLight.intensity = keyLight.intensity*(1-.67f*wet)+flash*5.9f;
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight,new Color(.195f,.245f,.37f),wet)
            + new Color(.54f,.65f,.83f,0)*flash;
        float valley = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 120f, transform.position.y));
        float drift = Mathf.PerlinNoise(transform.position.x * .008f + Time.time * .015f, transform.position.z * .008f);
        RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.58f,.66f,.78f),stormSnow*.56f);
        keyLight.intensity*=1-.28f*stormSnow;
        RenderSettings.fogDensity = stormSnow*.004f + wet*.0023f + .34f * (.0078f + valley * (.002f + .004f * drift));
    }
}
