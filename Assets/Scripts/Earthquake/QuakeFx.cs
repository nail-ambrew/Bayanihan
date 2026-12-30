using UnityEngine;

/// <summary>
/// Dust and steam for the whole mission from one shared particle system: puffs where something lands, a haze behind tyres on
/// broken road, white steam off a wet fire. One system means one draw call and one limit on how much is in the air.
/// </summary>
public class QuakeFx : MonoBehaviour
{
    static readonly Color DustColour = new Color(0.72f, 0.61f, 0.45f, 0.46f), SteamColour = new Color(0.93f, 0.93f, 0.92f, 0.32f), SparkColour = new Color(1f, 0.72f, 0.3f, 1f);

    static QuakeFx instance;
    ParticleSystem particles;
    Material material;
    Camera cam;
    float owed;

    static QuakeFx Instance
    {
        get
        {
            if (instance == null && LandMission.Instance != null) instance = new GameObject("Quake Dust").AddComponent<QuakeFx>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    void Awake()
    {
        material = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3005;
        particles = gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.RoundToInt(Mathf.Lerp(60f, 220f, GameplayQuality.Applied.foliageDensity));
        var emission = particles.emission;
        emission.rateOverTime = 0f;
        var grow = particles.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 1.7f));
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var draw = GetComponent<ParticleSystemRenderer>();
        draw.sharedMaterial = material;
        draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        draw.receiveShadows = false;
        draw.maxParticleSize = 0.6f;
    }

    void OnDestroy() { if (material != null) Destroy(material); }

    void Emit(Vector3 at, float size, Color colour, float rise, float spread)
    {
        if (cam == null) cam = Camera.main;
        if (cam != null && (cam.transform.position - at).sqrMagnitude > 90f * 90f) return;       // nobody near enough to see it
        Vector2 out2 = Random.insideUnitCircle;
        particles.Emit(new ParticleSystem.EmitParams
        {
            position = at + new Vector3(out2.x, Random.value * 0.4f, out2.y) * (size * 0.5f),
            velocity = new Vector3(out2.x * spread, rise * Random.Range(0.5f, 1.2f), out2.y * spread),
            startSize = size * Random.Range(0.8f, 1.5f),
            startLifetime = Random.Range(1.1f, 2.4f),
            startColor = colour,
            rotation = Random.Range(0f, 360f)
        }, 1);
    }

    /// <summary>A burst of dust where something came down. <paramref name="size"/> is about how wide it is (metres).</summary>
    public static void Puff(Vector3 at, float size)
    {
        if (Instance == null) return;
        int n = Mathf.CeilToInt(Mathf.Lerp(4f, 12f, GameplayQuality.Applied.foliageDensity));
        for (int i = 0; i < n; i++) instance.Emit(at, size, DustColour, 0.7f, 0.5f + size * 0.8f);
    }

    /// <summary>Dust trailing for as long as this is called every frame. <paramref name="amount"/> 0..1.</summary>
    public static void Dust(Vector3 at, float amount) => Trail(at, amount, DustColour, 1.1f, 0.5f);

    /// <summary>Sparks and bits of ember dropping for as long as this is called every frame: something above is about to come down.</summary>
    public static void Sparks(Vector3 at) => Trail(at, 1f, SparkColour, 0.13f, -1.6f);

    /// <summary>White steam rising for as long as this is called every frame.</summary>
    public static void Steam(Vector3 at, float amount) => Trail(at, amount, SteamColour, 1f, 1.8f);

    static void Trail(Vector3 at, float amount, Color colour, float size, float rise)
    {
        if (Instance == null) return;
        instance.owed += Mathf.Clamp01(amount) * 14f * Time.deltaTime;
        while (instance.owed >= 1f) { instance.owed -= 1f; instance.Emit(at, size, colour, rise, 0.5f); }
    }
}
