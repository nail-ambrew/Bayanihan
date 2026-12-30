using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a fire puts in the air: ash that drifts down round the viewer, embers the wind carries across the road, thin smoke along
/// the street, and all smoke that comes off houses: thick and dark from what burns, thin from what is about to catch, a small
/// plume from what has burned out (<see cref="FireUnit"/>s and every transform called "Smoulder"). Four particle systems, so
/// four draws at most. On Low only two homes smoke in full, which with the tall column makes three large plumes.
/// Made by <see cref="FireAtmosphere"/>.
/// </summary>
public class FireAir : MonoBehaviour
{
    const float AshRadius = 11f, HazeRadius = 34f, SmokeSeen = 90f, SmoulderSeen = 60f;

    ParticleSystem ash, embers, haze, smoke;
    Material soft, bright, billow;
    Camera cam;
    readonly List<Transform> smoulders = new List<Transform>();
    float sortAt;

    void Start()
    {
        soft = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        soft.renderQueue = 3004;
        bright = ProceduralArt.Unlit(Color.white, soft.mainTexture);
        bright.renderQueue = 3007;              // over the flames they come out of
        billow = ProceduralArt.Unlit(Color.white, Billow());
        billow.renderQueue = 3005;
        Vector3 wind = FireAtmosphere.Instance != null ? FireAtmosphere.Instance.Wind : Vector3.zero, way = wind.normalized;
        float share = GameplayQuality.Applied.foliageDensity;

        ash = StormEffects.Make("Ash", transform, soft, 140, new Color(0.62f, 0.60f, 0.58f, 0.8f), 4f, 7f, 0.018f, 0.055f);
        Box(ash, new Vector3(AshRadius * 2f, 5f, AshRadius * 2f));
        Drift(ash, wind * 2f, 0.3f, -0.28f);
        Life(ash, 0.2f, Color.white, Color.white);
        Stir(ash, 0.3f);

        embers = StormEffects.Make("Embers", transform, bright, 110, new Color(1f, 0.66f, 0.26f, 1f), 3f, 5.5f, 0.03f, 0.07f);
        Box(embers, Vector3.zero);              // each is put where it starts
        Drift(embers, way * 3.4f, 0.5f, 0.7f);
        Life(embers, 0.05f, Color.white, new Color(0.42f, 0.18f, 0.16f));       // they die dark red, not orange
        Stir(embers, 0.7f);
        embers.GetComponent<ParticleSystemRenderer>().minParticleSize = 0.0016f;        // still a point of light from across the street

        haze = StormEffects.Make("Haze", transform, soft, 24, new Color(0.50f, 0.475f, 0.45f, 0.10f), 9f, 14f, 7f, 14f);
        var main = haze.main;
        main.startSpeed = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var shape = haze.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = HazeRadius;
        shape.radiusThickness = 0.7f;           // none right in front of the eye
        Drift(haze, wind * 2.2f, 0.3f, 0.05f);
        Life(haze, 0.4f, Color.white, Color.white);

        smoke = StormEffects.Make("Smoke", transform, billow, share < 0.3f ? 56 : Mathf.RoundToInt(Mathf.Lerp(150f, 320f, share)), Color.white, 3f, 5f, 1f, 2f);
        Box(smoke, Vector3.zero);
        // Dark where it comes out, paler as it thins.
        Life(smoke, 0.12f, new Color(0.45f, 0.43f, 0.41f), Color.white);
        var grow = smoke.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 2f));
        var lean = smoke.forceOverLifetime;
        lean.enabled = true;
        lean.space = ParticleSystemSimulationSpace.World;
        lean.x = way.x * 0.45f;
        lean.z = way.z * 0.45f;

        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Smoulder") smoulders.Add(t);
    }

    static void Box(ParticleSystem ps, Vector3 size)
    {
        var shape = ps.shape;
        shape.enabled = size != Vector3.zero;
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

    static void Life(ParticleSystem ps, float shownAt, Color from, Color to)
    {
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 0.85f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, shownAt), new GradientAlphaKey(0.75f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
    }

    static void Stir(ParticleSystem ps, float strength)
    {
        var stir = ps.noise;
        stir.enabled = !GameSettings.ReduceMotion;
        stir.strength = strength;
        stir.frequency = 0.4f;
        stir.quality = ParticleSystemNoiseQuality.Low;
    }

    /// <summary>A lumpy puff of smoke, where a soft dot would look like fog. A new one each time: whoever asks destroys it.</summary>
    public static Texture2D Billow()
    {
        const int side = 64, Lumps = 30;
        var tex = new Texture2D(side, side, TextureFormat.RGBA32, true) { name = "Billow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color[side * side];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float u = (x + 0.5f) / side * 2f - 1f, v = (y + 0.5f) / side * 2f - 1f;
                // Round lumps in a spiral. Perlin's noise lies on a square grid, which showed as a weave over the sky.
                float clear = 1f;
                for (int i = 0; i < Lumps; i++)
                {
                    float r = 0.66f * Mathf.Sqrt((i + 0.5f) / Lumps), turn = i * 2.39996f, size = 0.13f + 0.17f * Mathf.Repeat(i * 0.618f, 1f);
                    float dx = u - r * Mathf.Cos(turn), dy = v - r * Mathf.Sin(turn);
                    clear *= 1f - 0.42f * Mathf.Exp(-(dx * dx + dy * dy) / (size * size));
                }
                float body = 1f - clear, light = Mathf.Lerp(0.72f, 1f, body);
                pixels[y * side + x] = new Color(light, light, light, Mathf.SmoothStep(0f, 1f, body * 1.08f - 0.04f) * Mathf.SmoothStep(0f, 1f, (1f - Mathf.Sqrt(u * u + v * v)) * 2.2f));
            }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ each frame

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        var air = FireAtmosphere.Instance;
        if (cam == null || air == null) return;
        float share = GameplayQuality.Applied.foliageDensity;
        Vector3 eye = cam.transform.position, ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 to = air.centre != null ? Vector3.ProjectOnPlane(air.centre.position - eye, Vector3.up) : Vector3.zero;
        // Along the street towards the row, and nothing of it indoors or far from the fire.
        float here = FireGround.Instance != null && FireGround.Instance.Room != null ? 0f : air.Blaze * Mathf.InverseLerp(110f, 40f, to.magnitude);

        Place(ash, eye + ahead * AshRadius * 0.8f + Vector3.up, Quaternion.identity, here * Mathf.Lerp(8f, 26f, share) * (GameSettings.ReduceMotion ? 0.5f : 1f));
        // Phones on Low go without the haze: big see-through sprites are what they are slowest at.
        Place(haze, eye + Vector3.ClampMagnitude(to, 22f) + Vector3.down * 0.4f, Quaternion.Euler(-90f, 0f, 0f), share > 0.3f ? 1.9f * share * here : 0f);
        Houses(eye, share);
        Smoulder(eye, share);
    }

    void Houses(Vector3 eye, float share)
    {
        if (FireGround.Instance == null) return;
        bool low = share < 0.3f;
        int large = 0;
        foreach (var u in FireGround.Instance.units)
        {
            Vector3 roof = u.transform.TransformPoint(u.roofAt + Vector3.up * 0.4f);
            if ((roof - eye).sqrMagnitude > SmokeSeen * SmokeSeen) continue;
            if (u.Burning)
            {
                if (low && ++large > 2) continue;
                Puff(roof, 2.8f, Mathf.Lerp(3.5f, 7f, share) * Mathf.Lerp(0.5f, 1f, u.Heat), 2.4f, 0.55f, eye);
                if (!low) foreach (var o in u.openings) Puff(u.transform.TransformPoint(o.at + Vector3.up * o.high + o.facing * 0.35f), 0.9f, 1.8f * u.Heat, 1.3f, 0.5f, eye);
                Ember(u, (low ? 3f : 10f) * u.Heat * (GameSettings.ReduceMotion ? 0.5f : 1f));
            }
            // It curls out under the eaves before it catches.
            else if (u.Threatened) foreach (var o in u.openings) Puff(u.transform.TransformPoint(new Vector3(o.at.x, 2.75f, o.at.z) + o.facing * 0.3f), 0.8f, low ? 1.2f : 3f, 0.9f, 0.4f, eye);
            else if (u.Caught) Puff(roof, 1f, 1.4f, 1.1f, 0.26f, eye);
        }
    }

    void Smoulder(Vector3 eye, float share)
    {
        if (Time.time > sortAt)
        {
            sortAt = Time.time + 0.7f;
            smoulders.RemoveAll(t => t == null);
            smoulders.Sort((a, b) => (a.position - eye).sqrMagnitude.CompareTo((b.position - eye).sqrMagnitude));
        }
        int most = share < 0.3f ? 2 : share < 0.9f ? 4 : 6;
        for (int i = 0; i < smoulders.Count && i < most; i++)
            if (smoulders[i] != null && smoulders[i].gameObject.activeInHierarchy && (smoulders[i].position - eye).sqrMagnitude < SmoulderSeen * SmoulderSeen)
                Puff(smoulders[i].position, 0.7f, 1.5f, 1f, 0.28f, eye);
    }

    /// <summary>One more puff now and then: <paramref name="rate"/> a second. Further off it takes the fog's colour, which its material knows nothing of.</summary>
    void Puff(Vector3 at, float size, float rate, float rise, float thick, Vector3 eye)
    {
        // A small plume shows its single puffs, so it gets twice as many, thinner. Not on Low, which counts them.
        if (size < 2f && GameplayQuality.Applied.foliageDensity > 0.3f) { rate *= 2f; thick *= 0.6f; }
        if (Random.value > rate * Time.deltaTime) return;
        float d = (at - eye).magnitude * RenderSettings.fogDensity;
        Color c = Color.Lerp(new Color(0.36f, 0.335f, 0.315f), RenderSettings.fogColor, 0.8f * (1f - Mathf.Exp(-d * d)));
        c.a = thick;
        Vector2 about = Random.insideUnitCircle;
        smoke.Emit(new ParticleSystem.EmitParams
        {
            position = at + new Vector3(about.x, 0f, about.y) * (size * 0.4f),
            velocity = new Vector3(about.x * 0.3f, rise * Random.Range(0.75f, 1.25f), about.y * 0.3f),
            startSize = size * Random.Range(0.8f, 1.4f),
            startLifetime = Random.Range(3f, 5f),
            startColor = c,
            rotation = Random.Range(0f, 360f)
        }, 1);
    }

    void Ember(FireUnit u, float rate)
    {
        if (Random.value > rate * Time.deltaTime) return;
        Vector3 at = u.roofAt + new Vector3(Random.Range(-1.8f, 1.8f), 0.6f, Random.Range(-2f, 2f));
        if (u.openings.Length > 0 && Random.value < 0.4f) { var o = u.openings[Random.Range(0, u.openings.Length)]; at = o.at + Vector3.up * o.high * Random.value + o.facing * 0.4f; }
        embers.Emit(new ParticleSystem.EmitParams { position = u.transform.TransformPoint(at) }, 1);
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
        if (bright != null) Destroy(bright);
        if (billow != null) { Destroy(billow.mainTexture); Destroy(billow); }
    }
}
