using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What an earthquake leaves in the air, round the viewer: ash and dust that drift and catch the sun, and low banks of haze
/// along the streets. While the ground shakes grit rains from the eaves, dust jumps out of the road, and before it does the
/// birds fly up. The dry counterpart of <see cref="StormEffects"/>; four particle systems, so four draws at most.
/// Made by <see cref="QuakeAtmosphere"/>.
/// </summary>
public class QuakeAir : MonoBehaviour
{
    const float AshRadius = 11f, HazeRadius = 46f, GritRadius = 9f;

    static QuakeAir instance;

    ParticleSystem ash, haze, grit, birds;
    Material soft, bird;
    Camera cam;
    float nextPuffAt;
    readonly List<Transform> eaves = new List<Transform>();

    void OnEnable() => instance = this;
    void OnDisable() { if (instance == this) instance = null; }

    void Start()
    {
        soft = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        soft.renderQueue = 3004;                // under the puffs of QuakeFx
        Vector3 wind = QuakeAtmosphere.Instance != null ? QuakeAtmosphere.Instance.Wind : Vector3.zero;

        ash = StormEffects.Make("Ash", transform, soft, 220, new Color(0.96f, 0.86f, 0.68f, 0.75f), 4f, 7f, 0.018f, 0.05f);
        Box(ash, new Vector3(AshRadius * 2f, 5f, AshRadius * 2f));
        Drift(ash, wind * 1.6f, 0.35f, -0.12f);
        Fade(ash, 0.2f);
        var stir = ash.noise;
        stir.enabled = true;
        stir.strength = 0.35f;
        stir.frequency = 0.4f;
        stir.quality = ParticleSystemNoiseQuality.Low;

        haze = StormEffects.Make("Haze", transform, soft, 26, new Color(0.80f, 0.69f, 0.52f, 0.09f), 9f, 14f, 8f, 16f);
        var main = haze.main;
        main.startSpeed = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = haze.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = HazeRadius;
        shape.radiusThickness = 0.7f;           // none right in front of the eye
        Drift(haze, wind * 2.2f, 0.3f, 0.05f);
        Fade(haze, 0.4f);

        grit = StormEffects.Make("Grit", transform, soft, 340, new Color(0.40f, 0.34f, 0.27f, 0.95f), 0.9f, 1.3f, 0.05f, 0.13f);
        main = grit.main;
        main.startSpeed = 0f;
        main.gravityModifier = 0.9f;
        Box(grit, new Vector3(GritRadius * 2f, 1.5f, GritRadius * 2f));
        var r = grit.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1.4f;
        r.velocityScale = 0.02f;

        bird = ProceduralArt.Unlit(Color.white, TouchControls.Glyph("bird", new[]
        {
            new Vector2(0.02f, 0.72f), new Vector2(0.28f, 0.70f), new Vector2(0.5f, 0.46f), new Vector2(0.72f, 0.70f), new Vector2(0.98f, 0.72f),
            new Vector2(0.72f, 0.58f), new Vector2(0.5f, 0.28f), new Vector2(0.28f, 0.58f)
        }).texture);
        bird.renderQueue = 3004;
        birds = StormEffects.Make("Birds", transform, bird, 24, new Color(0.13f, 0.12f, 0.12f, 0.95f), 6f, 8f, 0.3f, 0.5f);
        main = birds.main;
        main.startSpeed = 0f;
        Box(birds, new Vector3(7f, 0.6f, 1.5f));
        Drift(birds, wind * 5f, 1.3f, 0.8f);
        Fade(birds, 0.06f);

        var loose = FindFirstObjectByType<LooseDebris>();
        if (loose != null) foreach (Transform t in loose.transform) eaves.Add(t);
    }

    static void Box(ParticleSystem ps, Vector3 size)
    {
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
        var main = ps.main;
        main.startSpeed = 0f;
    }

    static void Drift(ParticleSystem ps, Vector3 with, float spread, float up)
    {
        var v = ps.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.World;
        v.x = new ParticleSystem.MinMaxCurve(with.x - spread, with.x + spread);
        v.y = new ParticleSystem.MinMaxCurve(up * 0.6f, up * 1.4f);
        v.z = new ParticleSystem.MinMaxCurve(with.z - spread, with.z + spread);
    }

    static void Fade(ParticleSystem ps, float shownAt)
    {
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, shownAt), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
    }

    /// <summary>The birds leave the street ahead, where the camera sees them, a few seconds before the ground shakes.</summary>
    public static void Birds()
    {
        if (instance == null || instance.birds == null || instance.cam == null) return;
        Transform eye = instance.cam.transform;
        instance.birds.transform.position = eye.position + Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized * 5.5f + Vector3.down;
        instance.birds.Emit(18);
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float share = GameplayQuality.Applied.foliageDensity, shaking = Aftershock.Strength;
        float dust = QuakeAtmosphere.Instance != null ? QuakeAtmosphere.Instance.Dust : 0f;
        Vector3 eye = cam.transform.position, ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;

        Place(ash, eye + ahead * AshRadius * 0.8f, Quaternion.identity, Mathf.Lerp(12f, 34f, share) * (1f + dust));
        // Phones on Low go without the haze: big see-through sprites are what they are slowest at.
        Place(haze, new Vector3(eye.x, eye.y - 0.6f, eye.z), Quaternion.Euler(-90f, 0f, 0f), share > 0.3f ? 1.7f * share * (1f + dust) : 0f);
        Place(grit, eye + ahead * GritRadius * 0.9f + Vector3.up * 4.5f, Quaternion.identity, shaking > 0.3f ? 280f * shaking * Mathf.Lerp(0.4f, 1f, share) : 0f);

        if (shaking < 0.3f || Time.time < nextPuffAt) return;
        nextPuffAt = Time.time + Mathf.Lerp(0.45f, 0.22f, share);
        // Out of the road one time, off an eave the next.
        Transform eave = eaves.Count > 0 && Random.value < 0.35f ? eaves[Random.Range(0, eaves.Count)] : null;
        if (eave != null && (eave.position - eye).sqrMagnitude < 40f * 40f) { QuakeFx.Puff(eave.position, 1.3f); return; }
        // Half of them close by: in front of a house everything further off is behind it.
        float reach = Random.value < 0.5f ? 4f : 14f;
        Vector2 about = Random.insideUnitCircle * reach;
        Vector3 at = eye + ahead * (reach + 3f) + new Vector3(about.x, 0f, about.y);
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) QuakeFx.Puff(hit.point, 1.9f);
    }

    static void Place(ParticleSystem ps, Vector3 at, Quaternion turn, float rate)
    {
        ps.transform.SetPositionAndRotation(at, turn);
        var emission = ps.emission;
        emission.rateOverTime = rate;
    }

    void OnDestroy()
    {
        if (soft != null) { Destroy(soft.mainTexture); Destroy(soft); }
        if (bird != null) Destroy(bird);        // its picture is kept with the other glyphs
    }
}
