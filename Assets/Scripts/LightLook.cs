using UnityEngine;

/// <summary>
/// How the light looks in one kind of weather or disaster: sun, sky, clouds, fog and ambient. Data only, so a new mission
/// gets its look by adding an asset, not code. TyphoonWeather blends between them as the storm grows; anything else can call
/// <see cref="Blend"/> and <see cref="Push"/>. The assets are in Assets/Art/Resources/Looks, made by LookBuilder.
/// Fog density is not here: how far a player sees is gameplay and stays with the weather.
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Light Look")]
public class LightLook : ScriptableObject
{
    public Color sun = Color.white;
    [Tooltip("Multiplies the scene's own sun.")]
    public float sunIntensity = 1f;
    [Tooltip("Degrees above the horizon. Low light rakes over walls and water. 0 = the scene's own sun direction.")]
    [Range(0f, 90f)] public float sunHeight;
    [Tooltip("Where the sun stands, in degrees clockwise from north.")]
    [Range(0f, 360f)] public float sunBearing = 230f;

    [Header("Sky")]
    public Color skyTop = new Color(0.25f, 0.5f, 0.71f);
    public Color skyHorizon = new Color(0.79f, 0.87f, 0.89f);
    public Color cloudLit = Color.white;
    public Color cloudDark = new Color(0.6f, 0.65f, 0.7f);
    [Range(0f, 1f)] public float cloudCover = 0.3f;
    public Color sunGlow = new Color(1f, 0.9f, 0.7f);
    [Tooltip("How much of the fog towards the sun takes the glow's colour.")]
    [Range(0f, 1f)] public float haze;
    public Color fog = new Color(0.79f, 0.87f, 0.89f);

    [Header("Ambient")]
    public Color ambientSky = Color.gray;
    public Color ambientSide = Color.gray;
    public Color ambientGround = Color.gray;

    [Header("Ground")]
    [Tooltip("How wet everything is.")]
    [Range(0f, 1f)] public float wet;

    static readonly int Top = Shader.PropertyToID("_BayanihanSkyTop"), Horizon = Shader.PropertyToID("_BayanihanSkyHorizon"),
        Lit = Shader.PropertyToID("_BayanihanCloudLit"), Dark = Shader.PropertyToID("_BayanihanCloudDark"),
        Glow = Shader.PropertyToID("_BayanihanSunGlow"), Wet = Shader.PropertyToID("_BayanihanWet"),
        Fog = Shader.PropertyToID("_BayanihanFog");

    /// <summary>How far lightning turns the sky and the fog towards white. Low, so the bolt still shows against it.</summary>
    const float SkyFlash = 0.2f;

    public static LightLook Load(string name) => Resources.Load<LightLook>("Looks/" + name);

    /// <summary>Sets this look to a mix of two others.</summary>
    public void Blend(LightLook a, LightLook b, float t)
    {
        sun = Color.Lerp(a.sun, b.sun, t);
        sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
        sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t);
        sunBearing = Mathf.LerpAngle(a.sunBearing, b.sunBearing, t);
        haze = Mathf.Lerp(a.haze, b.haze, t);
        skyTop = Color.Lerp(a.skyTop, b.skyTop, t);
        skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t);
        cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t);
        cloudDark = Color.Lerp(a.cloudDark, b.cloudDark, t);
        cloudCover = Mathf.Lerp(a.cloudCover, b.cloudCover, t);
        sunGlow = Color.Lerp(a.sunGlow, b.sunGlow, t);
        fog = Color.Lerp(a.fog, b.fog, t);
        ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t);
        ambientSide = Color.Lerp(a.ambientSide, b.ambientSide, t);
        ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t);
        wet = Mathf.Lerp(a.wet, b.wet, t);
    }

    /// <summary>Gives the sky, the flood and every wet surface this look. <paramref name="flash"/> (0..1) is lightning.</summary>
    public void Push(float flash = 0f)
    {
        Color With(Color c, float alpha) { c = Color.Lerp(c, Color.white, flash * SkyFlash).linear; c.a = alpha; return c; }
        Shader.SetGlobalVector(Top, With(skyTop, 1f));
        Shader.SetGlobalVector(Horizon, With(skyHorizon, 1f));
        Shader.SetGlobalVector(Lit, With(cloudLit, cloudCover));
        Shader.SetGlobalVector(Dark, With(cloudDark, 1f));
        Shader.SetGlobalVector(Glow, With(sunGlow, haze));
        Shader.SetGlobalVector(Fog, With(fog, 1f));
        Shader.SetGlobalFloat(Wet, wet);
    }

    /// <summary>
    /// The fog's colour looking along <paramref name="view"/>, for everything that only knows Unity's one fog colour. The same
    /// sum as BayanihanFogColor in BayanihanWeather.hlsl.
    /// </summary>
    public Color FogTowards(Vector3 view, Vector3 toSun, float flash = 0f)
    {
        float facing = Vector3.Dot(view, toSun);
        Color away = Color.Lerp(fog, Color.white, flash * SkyFlash).linear * (1f + 0.16f * haze * Mathf.Min(facing, 0f));
        Color c = Color.Lerp(away, Color.Lerp(sunGlow, Color.white, flash * SkyFlash).linear, haze * Mathf.Pow(Mathf.Max(facing, 0f), 5f) * 0.75f);
        c.a = 1f;
        return c.gamma;
    }

    /// <summary>No weather: surfaces dry, the water back on the scene's own ambient light.</summary>
    public static void Clear()
    {
        Shader.SetGlobalVector(Top, Color.clear);
        Shader.SetGlobalVector(Glow, Color.clear);
        Shader.SetGlobalVector(Fog, Color.clear);
        Shader.SetGlobalFloat(Wet, 0f);
    }
}
