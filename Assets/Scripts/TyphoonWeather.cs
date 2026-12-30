using System.Collections;
using UnityEngine;

/// <summary>
/// One-stop typhoon atmosphere: falling rain that follows the viewer, darker sky and light, fog,
/// lightning flashes with thunder, and rougher seas (it scales the WaterSurface waves).
/// Put this on an empty GameObject called "Weather". Everything is built in code - no assets needed
/// (the rain and wind sounds are optional).
/// </summary>
public class TyphoonWeather : MonoBehaviour
{
    [Header("Storm strength")]
    [Range(0f, 1f)] public float intensity = 0.7f;
    [Tooltip("0 = constant storm. Above 0 = the storm grows from Start Intensity up to Intensity over this many seconds (nice for a mission that gets worse).")]
    public float buildUpSeconds = 0f;
    [Range(0f, 1f)] public float startIntensity = 0.2f;

    [Header("Rain")]
    [Tooltip("What the rain follows. Leave empty to follow the Main Camera, so it rains on the player whether " +
             "they are driving the boat or swimming away from it.")]
    public Transform followTarget;
    public float rainMaxRate = 3500f;      // particles per second at full intensity
    public float rainArea = 60f;           // size of the rain box around the target (metres)
    public float rainHeight = 20f;         // how high above the target it spawns
    public float rainSpeed = 30f;
    public Color rainColor = new Color(0.78f, 0.86f, 1f, 0.4f);
    [Tooltip("Optional. Leave empty to use a simple built-in unlit material.")]
    public Material rainMaterial;
    [Header("Wind")]
    [Range(0f, 360f)] public float windDirection = 45f;
    [Tooltip("How far the rain leans at full intensity (degrees)")]
    [Range(0f, 45f)] public float windTilt = 18f;

    [Header("Sky, light & fog")]
    public Light sun;                                               // auto-found if empty
    [Tooltip("The looks at no storm, at a mission's storm and at full storm. Empty = Clear, Flood and Storm.")]
    public LightLook calmLook, missionLook, stormLook;
    public float fogDensityAtMax = 0.018f;

    [Header("Rough sea")]
    [Tooltip("Wave height multiplier at full intensity")]
    public float waveAmplitudeAtMax = 2f;
    public float waveSpeedAtMax = 1.5f;
    [Tooltip("Flood current multiplier at full intensity (needs a FloodCurrent in the scene)")]
    public float currentAtMax = 1.5f;

    [Header("Lightning")]
    [Range(0f, 1f)] public float lightningThreshold = 0.5f;   // storm must be at least this strong
    public Vector2 lightningInterval = new Vector2(6f, 16f);  // seconds between strikes (at full intensity)
    public float flashBrightness = 3f;

    [Header("Audio (optional)")]
    public AudioClip rainLoop;
    [Range(0f, 1f)] public float rainVolume = 0.6f;
    [Tooltip("Wind that roars with the storm; it gets louder as the storm grows.")]
    public AudioClip windLoop;
    [Range(0f, 1f)] public float windVolume = 0.5f;

    [Header("Loadout")]
    [Tooltip("With the Kapote (raincoat) packed, fog and rain are scaled by this (0.45 = 55% less visibility penalty).")]
    [Range(0.1f, 1f)] public float raincoatVisibilityFactor = 0.45f;

    static readonly int RainId = Shader.PropertyToID("_BayanihanRain");

    // --- internals ---
    float current;
    float elapsed;
    float flash;
    Vector2 boltWay = Vector2.up;       // where the lightning strikes (x east, y north), and which shape it has
    float boltSeed;

    ParticleSystem rain;
    Transform rainTf;
    Material builtRainMaterial;
    Camera cam;
    AudioSource loopSource, windSource;
    readonly AudioSource[] thunder = new AudioSource[2];        // so never more than two claps at once
    int nextThunder;

    /// <summary>The storm strength at which <see cref="missionLook"/> is reached.</summary>
    const float MissionStorm = 0.7f;

    float baseSunIntensity;
    bool baseFog;
    float baseFogDensity;
    Material skyMat;
    LightLook now;          // the mix being shown
    StormEffects effects;

    float[] baseAmp, baseSpeed;

    void Start()
    {
        // Kapote: everyone in the boat sees further through the rain
        if (LoadoutState.Has(RescueItemId.Raincoat))
        {
            fogDensityAtMax *= raincoatVisibilityFactor;
            rainColor.a *= 0.6f;
        }

        // Sun
        if (sun == null) sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { baseSunIntensity = sun.intensity; RenderSettings.sun = sun; }

        baseFog = RenderSettings.fog;
        baseFogDensity = RenderSettings.fogDensity;

        if (calmLook == null) calmLook = LightLook.Load("Clear");
        if (missionLook == null) missionLook = LightLook.Load("Flood");
        if (stormLook == null) stormLook = LightLook.Load("Storm");
        now = ScriptableObject.CreateInstance<LightLook>();
        now.hideFlags = HideFlags.HideAndDontSave;

        // The sky follows the looks. A copy, so lightning does not change the asset.
        skyMat = new Material(Resources.Load<Material>("Looks/Sky"));
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

        // Waves
        if (WaterSurface.Instance != null)
        {
            var w = WaterSurface.Instance.waves;
            baseAmp = new float[w.Length];
            baseSpeed = new float[w.Length];
            for (int i = 0; i < w.Length; i++) { baseAmp[i] = w[i].amplitude; baseSpeed[i] = w[i].speed; }
        }

        BuildRain();
        BuildAudio();
        current = buildUpSeconds > 0f ? startIntensity : intensity;

        StartCoroutine(LightningRoutine());
    }

    void OnDestroy()
    {
        // Copies made in Start; nothing else owns them.
        if (skyMat != null) Destroy(skyMat);
        if (now != null) Destroy(now);
        LightLook.Clear();
        Shader.SetGlobalFloat(RainId, 0f);
        Shader.SetGlobalVector(BoltId, Vector4.zero);
        if (builtRainMaterial != null) { Destroy(builtRainMaterial.mainTexture); Destroy(builtRainMaterial); }
    }

    /// <summary>Where the rain box is centred: the override if one is set, otherwise wherever the player is looking from.</summary>
    Transform RainAnchor()
    {
        if (followTarget != null) return followTarget;
        if (cam == null) cam = Camera.main;
        return cam != null ? cam.transform : transform;
    }

    void Update()
    {
        elapsed += Time.deltaTime;

        // Storm strength
        if (buildUpSeconds > 0f)
            current = Mathf.Lerp(startIntensity, intensity, Mathf.Clamp01(elapsed / buildUpSeconds));
        else
            current = Mathf.MoveTowards(current, intensity, Time.deltaTime * 0.5f);

        flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 6f);      // also while paused, or the screen would stay lit

        UpdateRain();
        UpdateAtmosphere();
        UpdateWaves();
        UpdateAudio();
    }

    // ------------------------------------------------------------------ rain
    void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform, false);
        rainTf = go.transform;

        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = rain.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = (rainHeight + 6f) / rainSpeed;
        main.startSpeed = rainSpeed;
        main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.04f);
        main.startColor = rainColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 10000;

        var em = rain.emission;
        em.rateOverTime = 0f;

        var shape = rain.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(rainArea, rainArea, 1f);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 14f;          // long and thin: a streak, not a stick
        r.velocityScale = 0.012f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        if (rainMaterial != null) r.sharedMaterial = rainMaterial;
        else
        {
            var sh = Shader.Find("Sprites/Default"); // simple unlit alpha shader, works in URP
            if (sh != null)
            {
                builtRainMaterial = new Material(sh) { mainTexture = ProceduralArt.SoftDot() };
                r.sharedMaterial = builtRainMaterial;
            }
        }

        rain.Play();
        effects = go.AddComponent<StormEffects>();
    }

    /// <summary>The streaks are thinner than the rates were first tuned for, so more of them fall.</summary>
    const float DropsPerRate = 2.2f;
    static readonly int WindId = Shader.PropertyToID("_BayanihanWind"), BoltId = Shader.PropertyToID("_BayanihanBolt");

    void UpdateRain()
    {
        if (rain == null) return;

        var em = rain.emission;
        // Fewer on phones, but still a typhoon's rain. A film has set its own rate by the same setting already.
        float share = rainRateScale == 1f ? Mathf.Lerp(0.3f, 1f, GameplayQuality.Applied.foliageDensity) : rainRateScale;
        em.rateOverTime = current < 0.02f ? 0f : rainMaxRate * current * share * DropsPerRate;
        effects.strength = current;
        Shader.SetGlobalFloat(RainId, current);     // the flood shader's rain rings

        // follow the viewer, lean with the wind
        rainTf.position = RainAnchor().position + Vector3.up * rainHeight;
        float tilt = windTilt * current;
        Vector3 blow = Quaternion.Euler(0f, windDirection, 0f) * Vector3.forward;
        Shader.SetGlobalVector(WindId, new Vector4(blow.x, 0f, blow.z, 0.25f + 0.75f * current));      // leaves, clouds, foam
        rainTf.rotation = Quaternion.Euler(0f, windDirection, 0f) * Quaternion.Euler(90f - tilt, 0f, 0f);
    }

    // ------------------------------------------------------------------ sky / light / fog
    void UpdateAtmosphere()
    {
        if (current < MissionStorm) now.Blend(calmLook, missionLook, current / MissionStorm);
        else now.Blend(missionLook, stormLook, (current - MissionStorm) / (1f - MissionStorm));
        now.Push(flash);
        Shader.SetGlobalVector(BoltId, new Vector4(boltWay.x, boltSeed, boltWay.y, flash));

        if (sun != null)
        {
            sun.intensity = baseSunIntensity * now.sunIntensity + flash * flashBrightness;
            sun.color = Color.Lerp(now.sun, Color.white, flash * 0.7f);
            sun.shadowStrength = Mathf.Lerp(1f, 0.72f, now.cloudCover);     // the sun shines in under the cloud; the rest of the sky fills
            if (now.sunHeight > 0f) sun.transform.rotation = Quaternion.Euler(now.sunHeight, now.sunBearing + 180f, 0f);
        }

        float lift = 1f + flash * 0.8f;
        RenderSettings.ambientSkyColor = now.ambientSky * lift;
        RenderSettings.ambientEquatorColor = now.ambientSide * lift;
        RenderSettings.ambientGroundColor = now.ambientGround * lift;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        // Never thinner than the GRAPHICS setting's floor, which hides where a shortened view ends (GameplayQuality).
        RenderSettings.fogDensity = Mathf.Max(Mathf.Lerp(baseFog ? baseFogDensity : 0f, fogDensityAtMax, current), GameplayQuality.FogFloor);
        RenderSettings.fogColor = now.FogTowards(RainAnchor().forward, sun != null ? -sun.transform.forward : Vector3.up, flash);
        skyMat.SetFloat("_Exposure", 1f + flash * 0.25f);      // the bolt has to stand out from it
    }

    // ------------------------------------------------------------------ waves
    void UpdateWaves()
    {
        // A harder storm drives the flood harder
        if (FloodCurrent.Instance != null)
            FloodCurrent.Instance.StormScale = Mathf.Lerp(1f, currentAtMax, current);

        if (WaterSurface.Instance == null || baseAmp == null) return;
        var w = WaterSurface.Instance.waves;
        float amp = Mathf.Lerp(1f, waveAmplitudeAtMax, current);
        float spd = Mathf.Lerp(1f, waveSpeedAtMax, current);
        for (int i = 0; i < w.Length && i < baseAmp.Length; i++)
        {
            w[i].amplitude = baseAmp[i] * amp;
            w[i].speed = baseSpeed[i] * spd;
        }
    }

    // ------------------------------------------------------------------ lightning
    IEnumerator LightningRoutine()
    {
        while (true)
        {
            // stronger storm = more frequent strikes
            float scale = Mathf.Lerp(1.6f, 0.7f, current);
            yield return new WaitForSeconds(Random.Range(lightningInterval.x, lightningInterval.y) * scale);

            if (current < lightningThreshold || !autoLightning) continue;
            yield return Strike(Random.Range(0.4f, 2.5f));
        }
    }

    /// <summary>
    /// One lightning strike: a few flickers, then thunder after <paramref name="thunderDelay"/> seconds. The flickers go
    /// through <see cref="FlashLimiter"/>: never more than three a second, and none with Reduce Motion on (the thunder
    /// is still heard).
    /// </summary>
    IEnumerator Strike(float thunderDelay)
    {
        // Somewhere ahead of the viewer, or nobody would see it. It is only as bright as the flash, so Reduce Motion hides it too.
        Vector3 way = Quaternion.Euler(0f, Random.Range(-32f, 32f), 0f) * Vector3.ProjectOnPlane(RainAnchor().forward, Vector3.up).normalized;
        boltWay = new Vector2(way.x, way.z);
        boltSeed = Random.value;
        int flickers = Random.Range(1, 4);
        for (int i = 0; i < flickers; i++)
        {
            if (FlashLimiter.Allow()) flash = 1f;
            yield return new WaitForSeconds(Random.Range(0.05f, 0.1f));
            flash = Mathf.Min(flash, 0.2f);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.12f));
        }

        // thunder arrives a moment after the light
        if (thunderDelay < 0f) yield break;
        yield return new WaitForSeconds(thunderDelay);
        Thunder();
    }

    /// <summary>One clap: the films' short ones, which start at once, so it follows its flash.</summary>
    void Thunder()
    {
        var claps = CutsceneAssets.Current.thunder;
        if (claps == null || claps.Length == 0) return;
        var s = thunder[nextThunder];
        nextThunder = (nextThunder + 1) % thunder.Length;
        s.clip = claps[Random.Range(0, claps.Length)];
        s.volume = Random.Range(0.6f, 1f) * GameSettings.SfxVolume;
        s.Play();
    }

    // ------------------------------------------------------------------ cutscene control
    [Tooltip("Random lightning while the storm is strong. A cutscene turns it off and strikes on its own beats.")]
    public bool autoLightning = true;
    [Tooltip("Rain particles per second are multiplied by this (cutscenes raise it for a denser downpour).")]
    public float rainRateScale = 1f;

    /// <summary>The storm's strength right now (it eases towards <see cref="intensity"/>).</summary>
    public float CurrentIntensity => current;

    /// <summary>Sets the storm at once, with no easing (a cutscene drives it frame by frame).</summary>
    public void SnapIntensity(float value)
    {
        intensity = current = Mathf.Clamp01(value);
        buildUpSeconds = 0f;
    }

    /// <summary>A scripted lightning strike, with thunder after <paramref name="thunderDelay"/> seconds (negative: none).</summary>
    public void StrikeNow(float thunderDelay = 0.6f)
    {
        if (isActiveAndEnabled) StartCoroutine(Strike(thunderDelay));
    }

    /// <summary>The lightning flash now, 0..1.</summary>
    public float Flash => flash;

    // ------------------------------------------------------------------ audio
    void BuildAudio()
    {
        for (int i = 0; i < thunder.Length; i++)
        {
            thunder[i] = gameObject.AddComponent<AudioSource>();
            thunder[i].spatialBlend = 0f;
            thunder[i].playOnAwake = false;
        }

        if (rainLoop != null)
        {
            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.clip = rainLoop;
            loopSource.loop = true;
            loopSource.spatialBlend = 0f;
            loopSource.volume = 0f;
            loopSource.Play();
        }

        if (windLoop != null)
        {
            windSource = gameObject.AddComponent<AudioSource>();
            windSource.clip = windLoop;
            windSource.loop = true;
            windSource.spatialBlend = 0f;
            windSource.volume = 0f;
            windSource.Play();
        }
    }

    void UpdateAudio()
    {
        if (loopSource != null) loopSource.volume = rainVolume * current * GameSettings.SfxVolume;     // the Sound Effects setting
        if (windSource != null) windSource.volume = windVolume * current * GameSettings.SfxVolume;     // heavier wind as the storm grows
    }

    /// <summary>Change the storm at runtime (e.g. from a mission event).</summary>
    public void SetIntensity(float value) { intensity = Mathf.Clamp01(value); buildUpSeconds = 0f; }
}