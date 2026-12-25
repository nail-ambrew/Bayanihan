using UnityEngine;

/// <summary>
/// The LPG fire in a kitchen doorway. It takes about eight seconds of water, however they are spread, and grows back slowly
/// when it is left. When it is out, whoever it held comes to the door.
/// </summary>
public class KitchenFire : Obstacle
{
    [Tooltip("Seconds of water it takes, and how long it needs to grow back from nothing (seconds).")]
    public float waterNeeded = 8f, regrowSeconds = 45f;
    [Tooltip("How wide the fire is (metres).")]
    public float width = 1.4f;
    [Tooltip("How far from the fire the truck may stand (metres).")]
    public float hoseRange = 15f;

    /// <summary>1 = burning as it started, 0 = out.</summary>
    public float Heat { get; private set; } = 1f;
    public override VehicleKind ClearedBy => VehicleKind.FireTruck;
    public override string Hint => "Fire blocks the way out - bring the fire truck and hold " + InputHelper.Key("T", "HOSE");
    public override string Task => "put out the fire";
    /// <summary>What to aim at.</summary>
    public Vector3 Centre => transform.position + Vector3.up * 0.9f;

    float lastWet = -10f;
    ParticleSystem flames;
    Material material;
    Light glow;
    Plume smoke;
    AudioSource roar;

    void Start()
    {
        Build();
        smoke = Plume.Create(Plume.Kind.Smoke, transform.position + Vector3.up * 2.4f, 1.5f, true);
        roar = QuakeSounds.Loop(QuakeSound.Fire, transform);
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (smoke != null) Destroy(smoke.gameObject);
    }

    /// <summary>Water on it for this long.</summary>
    public void Douse(float seconds)
    {
        if (Cleared) return;
        lastWet = Time.time;
        Heat = Mathf.Max(0f, Heat - seconds / waterNeeded);
        QuakeFx.Steam(Centre, 1f);
        if (Heat > 0f) return;
        flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (smoke != null) { Destroy(smoke.gameObject, 6f); smoke.GetComponent<ParticleSystem>().Stop(true, ParticleSystemStopBehavior.StopEmitting); smoke = null; }
        QuakeSounds.At(QuakeSound.Steam, Centre, 0.8f);
        Clear();
    }

    void Update()
    {
        if (!Cleared && Time.time > lastWet + 1.5f && !CutsceneHold.Active) Heat = Mathf.Min(1f, Heat + Time.deltaTime / regrowSeconds);
        var emission = flames.emission;
        emission.rateOverTime = Cleared ? 0f : Mathf.Lerp(8f, 34f, Heat);      // not cut on LOW: a hazard has to be seen
        var main = flames.main;
        main.startSizeMultiplier = Mathf.Lerp(0.6f, 2f, Heat);
        // A slow, uneven glow. Not a flash: it never goes dark, and with Reduce Motion it stands still.
        float flicker = GameSettings.ReduceMotion ? 1f : 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 2.2f, 0.4f);
        glow.intensity = Cleared ? 0f : 3f * Heat * flicker;
        glow.enabled = glow.intensity > 0.05f;
        QuakeSounds.Set(roar, Cleared ? 0f : 0.45f * Heat, 1f);
    }

    void Build()
    {
        var go = new GameObject("Flames");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        flames = go.AddComponent<ParticleSystem>();
        flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flames.main;
        main.loop = true;
        main.maxParticles = 60;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = flames.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, 0.7f, 0.15f);
        var shrink = flames.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));
        var colour = flames.colorOverLifetime;
        colour.enabled = true;
        var g = new Gradient();
        // From a hot yellow through orange to the art bible's danger red.
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.86f, 0.42f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.10f), 0.22f), new GradientColorKey(new Color(0.75f, 0.10f, 0.13f), 0.75f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0f, 1f) });
        colour.color = g;
        material = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3006;
        var draw = go.GetComponent<ParticleSystemRenderer>();
        draw.sharedMaterial = material;
        draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flames.Play();

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.2f, 0.6f);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.2f);
        glow.range = 9f;
        glow.shadows = LightShadows.None;
    }
}
