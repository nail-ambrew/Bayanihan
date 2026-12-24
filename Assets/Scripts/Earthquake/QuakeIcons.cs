using UnityEngine;

/// <summary>
/// Plain icons for the vehicles and what they do, in the flat style of the Figma ones. Placeholders: Figma has none of these
/// (Assets/UI/Figma/README.md). Drawn once and kept, like the HUD's other placeholder glyphs.
/// </summary>
public static class QuakeIcons
{
    static Vector2 V(float x, float y) => new Vector2(x, y);

    /// <summary>A van with a cross cut out of its side.</summary>
    public static Sprite Ambulance => TouchControls.Glyph("ambulance", new[]
    {
        V(0.02f, 0.24f), V(0.02f, 0.82f), V(0.62f, 0.82f), V(0.62f, 0.68f), V(0.82f, 0.68f), V(0.98f, 0.46f), V(0.98f, 0.24f),
        V(0.88f, 0.24f), V(0.84f, 0.12f), V(0.70f, 0.12f), V(0.66f, 0.24f), V(0.34f, 0.24f), V(0.30f, 0.12f), V(0.16f, 0.12f), V(0.12f, 0.24f), V(0.02f, 0.24f),
        // the cross, reached along an edge that is walked back again
        V(0.27f, 0.34f), V(0.27f, 0.48f), V(0.13f, 0.48f), V(0.13f, 0.60f), V(0.27f, 0.60f), V(0.27f, 0.74f), V(0.39f, 0.74f), V(0.39f, 0.60f),
        V(0.53f, 0.60f), V(0.53f, 0.48f), V(0.39f, 0.48f), V(0.39f, 0.34f), V(0.27f, 0.34f)
    });

    /// <summary>A long truck with a ladder on top.</summary>
    public static Sprite Truck => TouchControls.Glyph("firetruck", new[]
    {
        V(0.02f, 0.24f), V(0.02f, 0.62f), V(0.08f, 0.62f), V(0.08f, 0.70f), V(0.02f, 0.70f), V(0.02f, 0.78f), V(0.66f, 0.92f), V(0.66f, 0.84f), V(0.20f, 0.73f), V(0.20f, 0.62f),
        V(0.64f, 0.62f), V(0.64f, 0.74f), V(0.86f, 0.74f), V(0.98f, 0.50f), V(0.98f, 0.24f),
        V(0.88f, 0.24f), V(0.84f, 0.12f), V(0.70f, 0.12f), V(0.66f, 0.24f), V(0.34f, 0.24f), V(0.30f, 0.12f), V(0.16f, 0.12f), V(0.12f, 0.24f)
    });

    /// <summary>A digger: tracks, a cab, and the arm in front.</summary>
    public static Sprite Tractor => TouchControls.Glyph("tractor", new[]
    {
        V(0.04f, 0.08f), V(0.04f, 0.26f), V(0.12f, 0.30f), V(0.12f, 0.50f), V(0.22f, 0.50f), V(0.22f, 0.78f), V(0.46f, 0.78f), V(0.50f, 0.52f), V(0.74f, 0.92f),
        V(0.96f, 0.56f), V(0.98f, 0.24f), V(0.78f, 0.24f), V(0.86f, 0.54f), V(0.74f, 0.72f), V(0.58f, 0.44f), V(0.58f, 0.30f), V(0.64f, 0.26f), V(0.64f, 0.08f)
    });

    public static Sprite Drop => TouchControls.Glyph("hose drop", Teardrop());

    /// <summary>An arrow up from a bar: LIFT.</summary>
    public static Sprite Lift => TouchControls.Glyph("lift", new[]
    {
        V(0.10f, 0.06f), V(0.90f, 0.06f), V(0.90f, 0.20f), V(0.10f, 0.20f), V(0.10f, 0.06f), V(0.38f, 0.30f), V(0.38f, 0.60f), V(0.18f, 0.60f), V(0.50f, 0.96f),
        V(0.82f, 0.60f), V(0.62f, 0.60f), V(0.62f, 0.30f), V(0.38f, 0.30f)
    });

    static Vector2[] Teardrop()
    {
        var p = new Vector2[21];
        p[0] = V(0.5f, 0.98f);
        for (int i = 0; i < 20; i++)
        {
            float a = Mathf.Lerp(28f, -208f, i / 19f) * Mathf.Deg2Rad;
            p[i + 1] = V(0.5f + Mathf.Cos(a) * 0.32f, 0.36f + Mathf.Sin(a) * 0.32f);
        }
        return p;
    }

    public static Sprite Of(VehicleKind kind) =>
        kind == VehicleKind.FireTruck ? Truck : kind == VehicleKind.Tractor ? Tractor : Ambulance;
}
