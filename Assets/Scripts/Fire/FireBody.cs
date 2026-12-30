using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// What a burning home looks like: flames out of its doors, windows and roof with hot air over them, a light that wavers, and the
/// dark that hangs under its ceilings. It only follows the heat of its <see cref="FireUnit"/>. The smoke outside is <see cref="FireAir"/>'s.
/// </summary>
public class FireBody : MonoBehaviour
{
    sealed class Layer
    {
        public Renderer card;
        public FireRoom room;
    }

    static readonly int ColourId = Shader.PropertyToID("_Color");
    static readonly Color SmokeColour = new Color32(0x38, 0x32, 0x2D, 0xFF);        // at its palest; the clouds in it go down to #1E1B19

    FireUnit unit;
    readonly List<(FlameCard card, bool roof)> flames = new List<(FlameCard, bool)>();
    readonly List<Layer> layers = new List<Layer>();
    MaterialPropertyBlock block;
    Material smoke, veil;
    Light glow;
    FlameCard hotAir;
    AudioSource roar;
    Camera cam;

    static Mesh sheet, ring;

    public void Follow(FireUnit of, Material flame)
    {
        unit = of;
        transform.SetParent(of.transform, false);
        block = new MaterialPropertyBlock();
        if (sheet == null) { sheet = Sheet(); ring = Ring(); }
        if (flame != null)
        {
            foreach (var o in of.openings) flames.Add((new FlameCard(transform, flame, o.at + o.facing * 0.08f, o.facing, o.wide * 1.2f, o.high * (o.IsDoor ? 1.35f : 1.5f)), false));
            // Rooted under the sheets, or they float over the roof.
            for (int i = 0; i < 2; i++) flames.Add((new FlameCard(transform, flame, of.roofAt + new Vector3(i == 0 ? -1f : 0.9f, -0.6f, i == 0 ? 0.6f : -1.6f), Vector3.zero, 3.2f, 3.4f - i * 0.7f), true));
        }
        var air = FireAtmosphere.Instance;
        if (air != null && air.shimmer != null) hotAir = new FlameCard(transform, air.shimmer, of.roofAt + Vector3.up * 0.8f, Vector3.zero, 4.6f, 5f);
        Smoke();

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        var front = of.openings.Length > 0 ? of.openings[0] : new FireOpening { at = of.roofAt, facing = Vector3.forward };
        glow.transform.localPosition = front.at + Vector3.up * 1.4f + front.facing * 1.1f;
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.56f, 0.26f);
        glow.range = 7f;
        glow.shadows = LightShadows.None;
        roar = QuakeSounds.Loop(QuakeSound.Fire, transform);
        if (roar != null) roar.transform.localPosition = of.roofAt;
    }

    /// <summary>A flat metre, seen from both sides.</summary>
    static Mesh Sheet()
    {
        var m = new Mesh { name = "Smoke sheet", hideFlags = HideFlags.HideAndDontSave };
        m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateBounds();
        return m;
    }

    /// <summary>
    /// Four walls of a room a metre wide and long, seen from both sides, heights in metres over the smoke's own floor: clear at the
    /// foot, at its thickest from 0.4 up, and on to the ceiling.
    /// </summary>
    static Mesh Ring()
    {
        float[] y = { 0f, 0.4f, 1.9f }, v = { 0f, 1f, 1f };
        var p = new Vector3[15];
        var uv = new Vector2[15];
        var t = new List<int>();
        for (int i = 0; i < 5; i++)
            for (int k = 0; k < 3; k++)
            {
                p[i * 3 + k] = new Vector3(i % 4 == 0 || i == 3 ? -0.5f : 0.5f, y[k], i % 4 < 2 ? -0.5f : 0.5f);
                uv[i * 3 + k] = new Vector2(i, v[k]);
                int a = i * 3 + k;
                if (i < 4 && k < 2) t.AddRange(new[] { a, a + 1, a + 4, a, a + 4, a + 3 });
            }
        var m = new Mesh { name = "Smoke ring", hideFlags = HideFlags.HideAndDontSave, vertices = p, uv = uv };
        m.SetTriangles(t, 0);
        return m;
    }

    // ------------------------------------------------------------------ the smoke indoors

    /// <summary>
    /// Not a cloud of particles, which would fill the screen: one dense sheet to crouch under, and a soft veil along the walls that
    /// hides where the sheet meets them. More sheets over each other show as stripes on the walls.
    /// </summary>
    void Smoke()
    {
        smoke = ProceduralArt.Unlit(Color.white, Cloud());
        smoke.renderQueue = 3005;
        veil = ProceduralArt.Unlit(Color.white, Fall());
        veil.renderQueue = 3006;
        float floor = FireGround.Instance != null ? FireGround.Instance.smokeFloor : 1.2f;
        foreach (var r in unit.rooms)
        {
            Hang(smoke, sheet, r, new Vector3(r.area.center.x, floor + 0.08f, r.area.center.z), new Vector3(r.area.size.x - 0.1f, 1f, r.area.size.z - 0.1f));
            // In front of the curtains, which hang 0.23 m inside the room's edge.
            Hang(veil, ring, r, new Vector3(r.area.center.x, floor - 0.35f, r.area.center.z), new Vector3(r.area.size.x - 0.52f, 1f, r.area.size.z - 0.52f));
        }
    }

    void Hang(Material with, Mesh shape, FireRoom room, Vector3 at, Vector3 size)
    {
        var go = new GameObject("Smoke", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        go.transform.localScale = size;
        go.GetComponent<MeshFilter>().sharedMesh = shape;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = with;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        layers.Add(new Layer { card = r, room = room });
    }

    static Texture2D cloud, fall;
    /// <summary>Times <see cref="SmokeColour"/> this is #1E1B19.</summary>
    const float Dark = 0.6f;

    /// <summary>Soft noise that repeats, with no holes in it.</summary>
    static Texture2D Cloud()
    {
        if (cloud != null) return cloud;
        const int side = 64;
        cloud = new Texture2D(side, side, TextureFormat.RGBA32, true) { name = "Smoke", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
        float P(float x, float y, float n)
        {
            // Perlin's noise, blended over its own seam.
            float u = x / side, v = y / side;
            float A(float a, float b) => Mathf.PerlinNoise(a * n + 31f, b * n + 17f);
            return Mathf.Lerp(Mathf.Lerp(A(u, v), A(u - 1f, v), u), Mathf.Lerp(A(u, v - 1f), A(u - 1f, v - 1f), u), v);
        }
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float n = P(x, y, 3f) * 0.65f + P(x, y, 7f) * 0.35f, pale = Mathf.Lerp(Dark, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.62f, n)));
                cloud.SetPixel(x, y, new Color(pale, pale, pale, Mathf.Clamp01(0.74f + 0.5f * n)));
            }
        cloud.Apply();
        return cloud;
    }

    /// <summary>Thick at the top, nothing at the bottom, where it hangs up to 0.1 m lower in some places than in others. Once along each wall.</summary>
    static Texture2D Fall()
    {
        if (fall != null) return fall;
        const int wide = 64, high = 32;
        fall = new Texture2D(wide, high, TextureFormat.RGBA32, false) { name = "Smoke veil", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int x = 0; x < wide; x++)
        {
            float a = x / (float)wide * Mathf.PI * 2f;
            float foot = 0.125f + 0.075f * Mathf.Sin(a * 2f + 1f) + 0.05f * Mathf.Sin(a * 5f + 2f);          // of 0.4 m
            for (int y = 0; y < high; y++) fall.SetPixel(x, y, new Color(0.8f, 0.8f, 0.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(foot, 1f, y / (high - 1f)))));
        }
        fall.Apply();
        return fall;
    }

    void OnDestroy()
    {
        if (smoke != null) Destroy(smoke);
        if (veil != null) Destroy(veil);
    }

    // ------------------------------------------------------------------ each frame

    void Update()
    {
        if (unit == null) return;
        if (cam == null) cam = Camera.main;
        float heat = unit.Burning ? Mathf.InverseLerp(FireUnit.Knocked - 0.15f, 1f, unit.Heat) : unit.Smouldering ? unit.Heat * 0.35f : 0f;
        // Embers only glow low in the doorways, and a house takes a moment before it burns through the roof.
        foreach (var (card, roof) in flames) card.Show(roof ? (unit.Burning && (unit.Char >= 0.3f || unit.Lost) ? heat * 0.9f : 0f) : heat);
        // Medium and High on a PC: it needs the picture behind it, which the phone's pipeline does not keep.
        if (hotAir != null) hotAir.Show(unit.Burning && !GameSettings.ReduceMotion && GameplayQuality.Applied.msaa && UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.supportsCameraOpaqueTexture ? heat : 0f);

        // Slow and never dark, so it is no flash; with Reduce Motion it hardly moves.
        float waver = GameSettings.ReduceMotion ? 0.94f + 0.12f * Mathf.PerlinNoise(Time.time * 0.35f, transform.position.x) : 0.86f + 0.28f * Mathf.PerlinNoise(Time.time * 1.6f, transform.position.x);
        glow.intensity = 3f * heat * waver;
        glow.enabled = glow.intensity > 0.05f;

        foreach (var l in layers)
        {
            // Knocked down (0.45) there is still a ceiling to crouch under.
            float a = 0.92f * Mathf.InverseLerp(0.05f, 0.5f, l.room.smoke);
            bool on = a > 0.02f;
            if (l.card.enabled != on) l.card.enabled = on;
            if (!on) continue;
            block.Clear();
            block.SetColor(ColourId, new Color(SmokeColour.r, SmokeColour.g, SmokeColour.b, a));
            l.card.SetPropertyBlock(block);
        }

        if (unit.Smouldering && cam != null && (cam.transform.position - transform.position).sqrMagnitude < 50f * 50f && unit.openings.Length > 0)
            QuakeFx.Steam(transform.TransformPoint(unit.openings[Time.frameCount / 30 % unit.openings.Length].at + Vector3.up), 0.25f);
        bool silent = CutsceneHold.Active || (RescueManager.Instance != null && RescueManager.Instance.GameOver);
        QuakeSounds.Set(roar, silent ? 0f : 0.6f * heat, 1f);
    }
}
