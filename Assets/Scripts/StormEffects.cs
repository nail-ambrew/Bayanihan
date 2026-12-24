using UnityEngine;

/// <summary>
/// What the rain does when it lands: drops jumping off the flood round the viewer, and mist hanging over the water further
/// out. Made by TyphoonWeather. The rings on the water are the flood shader's.
/// </summary>
public class StormEffects : MonoBehaviour
{
    /// <summary>The storm now, 0..1.</summary>
    [HideInInspector] public float strength;

    const float SplashRadius = 16f, MistRadius = 55f;

    ParticleSystem splashes, mist;
    Material material;
    Camera cam;

    void Start()
    {
        material = ProceduralArt.OnWater(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3005;                        // after the water, or it is painted over

        splashes = Make("Splashes", 500, new Color(0.82f, 0.82f, 0.78f, 0.32f), 0.14f, 0.26f, 0.012f, 0.03f);
        var main = splashes.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
        main.gravityModifier = 1f;
        var shape = splashes.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = SplashRadius;
        shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
        // A circle throws outwards; these go straight up.
        var speed = splashes.velocityOverLifetime;
        speed.enabled = false;
        shape.randomDirectionAmount = 0f;
        var r = splashes.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1.6f;
        r.velocityScale = 0.03f;

        mist = Make("Mist", 28, new Color(0.72f, 0.77f, 0.79f, 0.07f), 7f, 11f, 9f, 17f);
        main = mist.main;
        main.startSpeed = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        shape = mist.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = MistRadius;
        shape.radiusThickness = 0.65f;          // none right in front of the eye
        var fade = mist.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var drift = mist.velocityOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.x = drift.z = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        drift.y = new ParticleSystem.MinMaxCurve(0f, 0.12f);
    }

    // Not under the rain, which leans with the wind.
    ParticleSystem Make(string label, int most, Color colour, float lifeA, float lifeB, float sizeA, float sizeB) =>
        Make(label, transform.parent, material, most, colour, lifeA, lifeB, sizeA, sizeB);

    /// <summary>A quiet system in the world's space that throws no shadows, for weather and dust: its owner sets how much and from where.</summary>
    internal static ParticleSystem Make(string label, Transform under, Material material, int most, Color colour, float lifeA, float lifeB, float sizeA, float sizeB)
    {
        var go = new GameObject(label);
        go.transform.SetParent(under, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = most;
        main.startColor = colour;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeA, lifeB);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeA, sizeB);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        var water = WaterSurface.Instance;
        if (cam == null || water == null) return;

        // Fewer on phones: Low draws a fifth of the plants, and the same share of these.
        float share = GameplayQuality.Applied.foliageDensity * Mathf.InverseLerp(0.1f, 0.8f, strength);
        Vector3 eye = cam.transform.position, ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        bool close = eye.y < water.transform.position.y + 14f;       // from high up they would be specks
        Place(splashes, eye + ahead * SplashRadius * 0.7f, water, 0.02f, close ? 1500f * share : 0f);
        Place(mist, eye, water, 2.2f, share > 0.3f ? 3f * share : 0f);
    }

    static void Place(ParticleSystem ps, Vector3 at, WaterSurface water, float lift, float rate)
    {
        at.y = water.GetHeight(at) + lift;
        ps.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
        var emission = ps.emission;
        emission.rateOverTime = rate;
    }

    void OnDestroy()
    {
        if (splashes != null) Destroy(splashes.gameObject);
        if (mist != null) Destroy(mist.gameObject);
        if (material != null) { Destroy(material.mainTexture); Destroy(material); }
    }
}
