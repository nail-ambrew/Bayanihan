using UnityEngine;

/// <summary>
/// The air of an earthquake mission: the pale, dusty sun, the hazy sky and the tan fog of the Earthquake look. The dry
/// counterpart of TyphoonWeather, which these scenes do not have. No rain, no wet, only a light breeze. It also makes the
/// picture's filter (<see cref="QuakeFilter"/>) and what hangs in the air (<see cref="QuakeAir"/>). Everything it sets on the shaders is taken back when the scene closes, so the next scene starts clean.
/// </summary>
public class QuakeAtmosphere : MonoBehaviour
{
    [Tooltip("Empty = the Earthquake look.")]
    public LightLook look;
    [Tooltip("Exponential squared fog. At 0.011 somebody 40 m away keeps four fifths of their colour, and a street end 120 m away is gone.")]
    public float fogDensity = 0.011f;
    [Tooltip("What a full dust wave (Dust = 1) adds to it.")]
    public float dustDensity = 0.022f;
    [Range(0f, 360f)] public float windDirection = 60f;
    [Range(0f, 1f)] public float windStrength = 0.3f;

    /// <summary>Which way the breeze blows, over the ground.</summary>
    public Vector3 Wind => Quaternion.Euler(0f, windDirection, 0f) * Vector3.forward * windStrength;

    /// <summary>The one in the scene, or null.</summary>
    public static QuakeAtmosphere Instance { get; private set; }

    /// <summary>0..1: how much of a dust wave hangs in the air. It thins out by itself (<see cref="Raise"/>).</summary>
    public float Dust { get; private set; }

    static readonly int WindId = Shader.PropertyToID("_BayanihanWind"), RainId = Shader.PropertyToID("_BayanihanRain"), BoltId = Shader.PropertyToID("_BayanihanBolt");

    Light sun;
    float baseSun, dustFade = 20f;
    Material sky;
    Camera cam;

    void OnEnable() => Instance = this;

    void OnDisable() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (look == null) look = LightLook.Load("Earthquake");
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { baseSun = sun.intensity; RenderSettings.sun = sun; }

        sky = new Material(Resources.Load<Material>("Looks/Sky"));
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        Apply();
        new GameObject("Quake Filter").AddComponent<QuakeFilter>().transform.SetParent(transform, false);
        new GameObject("Quake Air").AddComponent<QuakeAir>().transform.SetParent(transform, false);
    }

    void OnDestroy()
    {
        if (sky != null) Destroy(sky);
        LightLook.Clear();
        Shader.SetGlobalVector(WindId, Vector4.zero);
    }

    /// <summary>A wave of dust goes up, and thins out over <paramref name="seconds"/>.</summary>
    public void Raise(float amount, float seconds)
    {
        Dust = Mathf.Max(Dust, Mathf.Clamp01(amount));
        dustFade = Mathf.Max(0.1f, seconds);
    }

    void Update()
    {
        Dust = Mathf.MoveTowards(Dust, 0f, Time.deltaTime / dustFade);
        Apply();
    }

    void Apply()
    {
        if (look == null) return;
        look.Push();
        Vector3 blow = Quaternion.Euler(0f, windDirection, 0f) * Vector3.forward;
        Shader.SetGlobalVector(WindId, new Vector4(blow.x, 0f, blow.z, windStrength));
        Shader.SetGlobalFloat(RainId, 0f);
        Shader.SetGlobalVector(BoltId, Vector4.zero);

        if (sun != null)
        {
            sun.intensity = baseSun * look.sunIntensity * (1f - 0.35f * Dust);
            sun.color = look.sun;
            sun.shadowStrength = Mathf.Lerp(1f, 0.72f, look.cloudCover);
            if (look.sunHeight > 0f) sun.transform.rotation = Quaternion.Euler(look.sunHeight, look.sunBearing + 180f, 0f);
        }
        RenderSettings.ambientSkyColor = look.ambientSky;
        RenderSettings.ambientEquatorColor = look.ambientSide;
        RenderSettings.ambientGroundColor = look.ambientGround;

        if (cam == null) cam = Camera.main;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = Mathf.Max(fogDensity, GameplayQuality.FogFloor) + dustDensity * Dust;
        RenderSettings.fogColor = look.FogTowards(cam != null ? cam.transform.forward : Vector3.forward, sun != null ? -sun.transform.forward : Vector3.up);
    }
}
