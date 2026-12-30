using UnityEngine;

/// <summary>
/// The air of a mission on land: sun, sky, light from all round, fog and a breeze, all from one look. The dry counterpart of
/// TyphoonWeather, which these scenes do not have. Each mission has its own kind (<see cref="QuakeAtmosphere"/>,
/// <see cref="FireAtmosphere"/>), which adds its filter and what hangs in the air. Everything it sets on the shaders is taken
/// back when the scene closes, so the next scene starts clean.
/// </summary>
public abstract class LandAtmosphere : MonoBehaviour
{
    [Tooltip("Empty = the mission's own look.")]
    public LightLook look;
    [Tooltip("Exponential squared fog. At 0.011 somebody 40 m away keeps four fifths of their colour, and a street end 120 m away is gone.")]
    public float fogDensity = 0.011f;
    [Range(0f, 360f)] public float windDirection = 60f;
    [Range(0f, 1f)] public float windStrength = 0.3f;

    /// <summary>Which way the breeze blows, over the ground.</summary>
    public Vector3 Wind => Quaternion.Euler(0f, windDirection, 0f) * Vector3.forward * windStrength;

    /// <summary>The one in the scene, or null: then it is the flood, or no mission.</summary>
    public static LandAtmosphere Instance { get; private set; }

    /// <summary>How far Low sees through this air (metres): dry streets show more houses and people at once than the flood does.</summary>
    public virtual int LowView => 105;
    /// <summary>The look to use if none was given.</summary>
    protected abstract string LookName { get; }
    /// <summary>What is left of the sun, and what is added to the fog, right now.</summary>
    protected virtual float SunLeft => 1f;
    protected virtual float MoreFog => 0f;
    /// <summary>The fog's colour right now, from the look's own.</summary>
    protected virtual Color Tint(Color fog) => fog;

    static readonly int WindId = Shader.PropertyToID("_BayanihanWind"), RainId = Shader.PropertyToID("_BayanihanRain"), BoltId = Shader.PropertyToID("_BayanihanBolt");

    Light sun;
    float baseSun;
    Material sky;
    LightLook now;          // the look with its fog as it is right now
    protected Camera cam;

    void OnEnable() => Instance = this;

    void OnDisable() { if (Instance == this) Instance = null; }

    protected virtual void Start()
    {
        if (look == null) look = LightLook.Load(LookName);
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { baseSun = sun.intensity; RenderSettings.sun = sun; }

        now = ScriptableObject.CreateInstance<LightLook>();
        now.hideFlags = HideFlags.HideAndDontSave;
        sky = new Material(Resources.Load<Material>("Looks/Sky"));
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        Apply();
    }

    protected virtual void OnDestroy()
    {
        if (sky != null) Destroy(sky);
        if (now != null) Destroy(now);
        LightLook.Clear();
        Shader.SetGlobalVector(WindId, Vector4.zero);
    }

    protected virtual void Update() => Apply();

    void Apply()
    {
        if (look == null) return;
        // Tinted before anybody reads it, or the streets fade to one colour and what Unity's own shaders draw to another.
        now.Blend(look, look, 0f);
        now.fog = Tint(look.fog);
        now.Push();
        Vector3 blow = Quaternion.Euler(0f, windDirection, 0f) * Vector3.forward;
        Shader.SetGlobalVector(WindId, new Vector4(blow.x, 0f, blow.z, windStrength));
        Shader.SetGlobalFloat(RainId, 0f);
        Shader.SetGlobalVector(BoltId, Vector4.zero);

        if (sun != null)
        {
            sun.intensity = baseSun * look.sunIntensity * SunLeft;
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
        RenderSettings.fogDensity = Mathf.Max(fogDensity, GameplayQuality.FogFloor) + MoreFog;
        RenderSettings.fogColor = now.FogTowards(cam != null ? cam.transform.forward : Vector3.forward, sun != null ? -sun.transform.forward : Vector3.up);
    }
}
