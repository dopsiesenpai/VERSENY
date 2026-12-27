using UnityEngine;

public sealed class RidgeMist : MonoBehaviour
{
    private Material nightSky, sky;
    private Light keyLight;
    private Color nightAmbient, nightFog, moonColor;
    private float moonIntensity;
    private Quaternion moonRotation;
    private bool moonTemperature;
    private MapTime current;

    private void Start()
    {
        nightSky = RenderSettings.skybox;
        keyLight = GameObject.Find("Moon")?.GetComponent<Light>();
        if (!keyLight || !nightSky || !nightSky.HasProperty("_MapTime")) return;
        nightAmbient = RenderSettings.ambientLight;
        nightFog = RenderSettings.fogColor;
        moonColor = keyLight.color;
        moonIntensity = keyLight.intensity;
        moonRotation = keyLight.transform.rotation;
        moonTemperature = keyLight.useColorTemperature;
        sky = new Material(nightSky);
        ApplyTime(GameConfig.TimeOfDay);
    }

    private void ApplyTime(MapTime time)
    {
        current = time;
        bool night = time == MapTime.Night;
        bool evening = time == MapTime.Evening;
        Vector3 sun = evening ? new Vector3(-1, .105f, .04f).normalized
                              : new Vector3(-.45f, .85f, .32f).normalized;
        sky.SetFloat("_MapTime", (float)time);
        sky.SetVector("_RidgeMoonDirection", sun);
        RenderSettings.skybox = night ? nightSky : sky;
        RenderSettings.fog = time != MapTime.Day;
        keyLight.transform.rotation = night ? moonRotation : Quaternion.LookRotation(-sun);
        keyLight.useColorTemperature = night && moonTemperature;
        keyLight.intensity = night ? moonIntensity : evening ? 2.6f : 4.2f;
        keyLight.color = night ? moonColor : evening ? new Color(1, .63f, .33f) : new Color(1, .97f, .9f);
        RenderSettings.ambientLight = night ? nightAmbient : evening ? new Color(.42f, .52f, .74f) : new Color(.78f, .85f, .95f);
        RenderSettings.fogColor = night ? nightFog : evening ? new Color(.47f, .49f, .66f) : new Color(.74f, .84f, .94f);
    }

    private void OnDestroy()
    {
        if (sky) Destroy(sky);
    }

    private void LateUpdate()
    {
        if (sky && current != GameConfig.TimeOfDay) ApplyTime(GameConfig.TimeOfDay);
        if (current == MapTime.Day)
        {
            RenderSettings.fogDensity = 0f;
            return;
        }
        float valley = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 120f, transform.position.y));
        float drift = Mathf.PerlinNoise(transform.position.x * .008f + Time.time * .015f, transform.position.z * .008f);
        float density = current == MapTime.Evening ? .34f : 1.48f;
        RenderSettings.fogDensity = density * (.0078f + valley * (.002f + .004f * drift));
    }
}
