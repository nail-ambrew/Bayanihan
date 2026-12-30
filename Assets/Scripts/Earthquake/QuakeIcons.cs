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

    /// <summary>Two lungs under a windpipe: how they breathe.</summary>
    public static Sprite Breath => TouchControls.Glyph("breath", new[]
    {
        V(0.45f, 0.98f), V(0.55f, 0.98f), V(0.55f, 0.66f), V(0.66f, 0.80f), V(0.80f, 0.72f), V(0.94f, 0.40f), V(0.96f, 0.10f), V(0.78f, 0.08f), V(0.58f, 0.20f), V(0.56f, 0.52f),
        V(0.50f, 0.58f), V(0.44f, 0.52f), V(0.42f, 0.20f), V(0.22f, 0.08f), V(0.04f, 0.10f), V(0.06f, 0.40f), V(0.20f, 0.72f), V(0.34f, 0.80f), V(0.45f, 0.66f)
    });

    /// <summary>Two people with their arms up, side by side: ASK the neighbours.</summary>
    public static Sprite Ask => TouchControls.Glyph("ask", new[]
    {
        V(0.10f, 0.06f), V(0.10f, 0.46f), V(0.02f, 0.70f), V(0.10f, 0.74f), V(0.19f, 0.54f), V(0.19f, 0.62f), V(0.15f, 0.70f), V(0.18f, 0.80f), V(0.27f, 0.84f), V(0.36f, 0.80f), V(0.39f, 0.70f), V(0.35f, 0.62f), V(0.35f, 0.54f),
        V(0.50f, 0.62f), V(0.65f, 0.54f), V(0.65f, 0.62f), V(0.61f, 0.70f), V(0.64f, 0.80f), V(0.73f, 0.84f), V(0.82f, 0.80f), V(0.85f, 0.70f), V(0.81f, 0.62f), V(0.81f, 0.54f), V(0.90f, 0.74f), V(0.98f, 0.70f), V(0.90f, 0.46f), V(0.90f, 0.06f),
        V(0.77f, 0.06f), V(0.77f, 0.30f), V(0.69f, 0.30f), V(0.69f, 0.06f), V(0.57f, 0.06f), V(0.57f, 0.46f), V(0.50f, 0.50f), V(0.43f, 0.46f), V(0.43f, 0.06f), V(0.31f, 0.06f), V(0.31f, 0.30f), V(0.23f, 0.30f), V(0.23f, 0.06f)
    });

    /// <summary>An ear: CALL, and listen.</summary>
    public static Sprite Ear => TouchControls.Glyph("ear", new[]
    {
        V(0.24f, 0.52f), V(0.22f, 0.70f), V(0.30f, 0.88f), V(0.48f, 0.97f), V(0.68f, 0.92f), V(0.80f, 0.76f), V(0.80f, 0.56f), V(0.70f, 0.42f), V(0.62f, 0.30f), V(0.58f, 0.14f), V(0.46f, 0.04f),
        V(0.32f, 0.06f), V(0.24f, 0.18f), V(0.34f, 0.22f), V(0.40f, 0.16f), V(0.47f, 0.20f), V(0.52f, 0.36f), V(0.62f, 0.50f), V(0.68f, 0.62f), V(0.67f, 0.74f), V(0.58f, 0.83f), V(0.46f, 0.84f),
        V(0.37f, 0.77f), V(0.34f, 0.66f), V(0.35f, 0.52f), V(0.24f, 0.52f),
        V(0.44f, 0.52f), V(0.44f, 0.68f), V(0.52f, 0.74f), V(0.58f, 0.66f), V(0.52f, 0.58f), V(0.50f, 0.48f), V(0.42f, 0.40f), V(0.38f, 0.46f), V(0.44f, 0.52f), V(0.24f, 0.52f)
    });

    /// <summary>Somebody on their knees under an arch: COVER.</summary>
    public static Sprite Cover => TouchControls.Glyph("cover", new[]
    {
        V(0.02f, 0.30f), V(0.10f, 0.62f), V(0.30f, 0.86f), V(0.50f, 0.93f), V(0.70f, 0.86f), V(0.90f, 0.62f), V(0.98f, 0.30f), V(0.86f, 0.30f), V(0.79f, 0.55f), V(0.64f, 0.74f), V(0.50f, 0.79f),
        V(0.36f, 0.74f), V(0.21f, 0.55f), V(0.14f, 0.30f), V(0.02f, 0.30f),
        V(0.20f, 0.04f), V(0.80f, 0.04f), V(0.80f, 0.15f), V(0.68f, 0.17f), V(0.72f, 0.38f), V(0.58f, 0.54f), V(0.42f, 0.50f), V(0.38f, 0.44f), V(0.27f, 0.42f), V(0.24f, 0.28f), V(0.34f, 0.20f), V(0.44f, 0.27f),
        V(0.48f, 0.17f), V(0.20f, 0.15f), V(0.20f, 0.04f), V(0.02f, 0.30f)
    });

    /// <summary>A speech bubble with two lines in it: whether they answer.</summary>
    public static Sprite Answer => TouchControls.Glyph("answer", new[]
    {
        V(0.08f, 0.94f), V(0.92f, 0.94f), V(0.98f, 0.86f), V(0.98f, 0.36f), V(0.92f, 0.28f), V(0.46f, 0.28f), V(0.22f, 0.04f), V(0.24f, 0.28f), V(0.08f, 0.28f), V(0.02f, 0.36f), V(0.02f, 0.86f), V(0.08f, 0.94f),
        V(0.18f, 0.76f), V(0.82f, 0.76f), V(0.82f, 0.66f), V(0.18f, 0.66f), V(0.18f, 0.76f), V(0.18f, 0.55f), V(0.62f, 0.55f), V(0.62f, 0.45f), V(0.18f, 0.45f), V(0.18f, 0.55f), V(0.18f, 0.76f)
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
