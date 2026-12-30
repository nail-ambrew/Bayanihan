using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Icons for what the big button and the joystick do at the moment, in the flat style of the Figma ones. Placeholders: Figma
/// has none of these (Assets/UI/Figma/README.md). Drawn once and kept, like the HUD's other placeholder glyphs.
/// </summary>
public static class ActionIcons
{
    static Vector2 V(float x, float y) => new Vector2(x, y);

    /// <summary>An open hand: the button when there is nothing to do.</summary>
    public static Sprite Hand => TouchControls.Glyph("hand", new[]
    {
        V(0.28f, 0.03f), V(0.70f, 0.03f), V(0.78f, 0.28f), V(0.97f, 0.52f), V(0.88f, 0.61f), V(0.74f, 0.47f), V(0.74f, 0.86f), V(0.64f, 0.86f), V(0.63f, 0.54f),
        V(0.60f, 0.54f), V(0.60f, 0.97f), V(0.49f, 0.97f), V(0.48f, 0.54f), V(0.46f, 0.54f), V(0.45f, 0.93f), V(0.34f, 0.93f), V(0.34f, 0.52f),
        V(0.31f, 0.52f), V(0.30f, 0.78f), V(0.20f, 0.78f), V(0.19f, 0.30f)
    });

    /// <summary>A magnifying glass: CHECK.</summary>
    public static Sprite Check => TouchControls.Glyph("check", Rings(V(0.40f, 0.62f), 0.36f, 0.24f, V(0.60f, 0.32f), V(0.86f, 0.04f), V(0.97f, 0.15f), V(0.70f, 0.42f)));

    /// <summary>Somebody walking: LEAD, and the joystick on foot.</summary>
    public static Sprite Walk => TouchControls.Glyph("walk", new[]
    {
        V(0.48f, 0.99f), V(0.60f, 0.99f), V(0.65f, 0.91f), V(0.60f, 0.81f), V(0.56f, 0.79f),
        V(0.64f, 0.66f), V(0.84f, 0.57f), V(0.80f, 0.48f), V(0.58f, 0.57f), V(0.57f, 0.42f), V(0.74f, 0.27f), V(0.80f, 0.03f), V(0.68f, 0.02f), V(0.62f, 0.21f),
        V(0.47f, 0.33f), V(0.36f, 0.18f), V(0.18f, 0.03f), V(0.10f, 0.12f), V(0.27f, 0.26f), V(0.38f, 0.46f), V(0.40f, 0.62f), V(0.30f, 0.56f), V(0.25f, 0.40f),
        V(0.15f, 0.43f), V(0.22f, 0.63f), V(0.44f, 0.79f), V(0.43f, 0.90f)
    });

    /// <summary>Somebody with another lying across their arms: CARRY, where there is no stretcher.</summary>
    public static Sprite Carry => TouchControls.Glyph("carry", new[]
    {
        V(0.43f, 0.99f), V(0.57f, 0.99f), V(0.63f, 0.90f), V(0.57f, 0.80f), V(0.54f, 0.77f), V(0.65f, 0.72f), V(0.67f, 0.60f), V(0.79f, 0.60f), V(0.83f, 0.68f), V(0.93f, 0.68f), V(0.99f, 0.58f),
        V(0.93f, 0.47f), V(0.82f, 0.45f), V(0.64f, 0.44f), V(0.62f, 0.38f), V(0.65f, 0.02f), V(0.53f, 0.02f), V(0.50f, 0.30f), V(0.47f, 0.02f), V(0.35f, 0.02f), V(0.38f, 0.38f), V(0.36f, 0.44f),
        V(0.14f, 0.44f), V(0.12f, 0.26f), V(0.02f, 0.26f), V(0.02f, 0.52f), V(0.08f, 0.60f), V(0.33f, 0.60f), V(0.35f, 0.72f), V(0.46f, 0.77f), V(0.43f, 0.80f), V(0.37f, 0.90f)
    });

    /// <summary>A roof over a wall.</summary>
    public static Sprite House => TouchControls.Glyph("roof", new[] { V(0.5f, 0.95f), V(0.98f, 0.52f), V(0.84f, 0.52f), V(0.84f, 0.08f), V(0.16f, 0.08f), V(0.16f, 0.52f), V(0.02f, 0.52f) });

    /// <summary>What is left of a house: broken walls, and no roof.</summary>
    public static Sprite Ruin => TouchControls.Glyph("ruin", new[]
    {
        V(0.04f, 0.06f), V(0.04f, 0.50f), V(0.16f, 0.64f), V(0.22f, 0.46f), V(0.34f, 0.58f), V(0.38f, 0.34f), V(0.54f, 0.28f), V(0.60f, 0.42f), V(0.70f, 0.34f), V(0.78f, 0.68f), V(0.90f, 0.84f), V(0.96f, 0.06f)
    });

    public static Sprite Flame => TouchControls.Glyph("flame", new[]
    {
        V(0.52f, 0.98f), V(0.60f, 0.72f), V(0.74f, 0.80f), V(0.88f, 0.44f), V(0.80f, 0.16f), V(0.56f, 0.02f), V(0.62f, 0.26f), V(0.48f, 0.40f), V(0.40f, 0.18f), V(0.42f, 0.02f),
        V(0.20f, 0.16f), V(0.12f, 0.42f), V(0.30f, 0.70f)
    });

    /// <summary>A wisp of smoke: down to embers.</summary>
    public static Sprite Wisp => TouchControls.Glyph("wisp", Smoke());

    public static Sprite Tick => TouchControls.Glyph("tick", new[] { V(0.04f, 0.48f), V(0.19f, 0.63f), V(0.39f, 0.42f), V(0.81f, 0.90f), V(0.96f, 0.76f), V(0.39f, 0.10f) });

    /// <summary>An arrow down onto a bar: RELEASE.</summary>
    public static Sprite Release => TouchControls.Glyph("release", new[]
    {
        V(0.10f, 0.06f), V(0.90f, 0.06f), V(0.90f, 0.20f), V(0.10f, 0.20f), V(0.10f, 0.06f), V(0.50f, 0.28f), V(0.82f, 0.62f), V(0.62f, 0.62f), V(0.62f, 0.96f),
        V(0.38f, 0.96f), V(0.38f, 0.62f), V(0.18f, 0.62f), V(0.50f, 0.28f)
    });

    /// <summary>An arrow out of a doorway: GET OUT.</summary>
    public static Sprite GetOut => TouchControls.Glyph("get out", new[]
    {
        V(0.06f, 0.05f), V(0.56f, 0.05f), V(0.56f, 0.28f), V(0.43f, 0.28f), V(0.43f, 0.17f), V(0.19f, 0.17f), V(0.19f, 0.83f), V(0.43f, 0.83f), V(0.43f, 0.72f),
        V(0.56f, 0.72f), V(0.56f, 0.95f), V(0.06f, 0.95f), V(0.06f, 0.05f),
        V(0.32f, 0.42f), V(0.70f, 0.42f), V(0.70f, 0.24f), V(0.98f, 0.50f), V(0.70f, 0.76f), V(0.70f, 0.58f), V(0.32f, 0.58f), V(0.32f, 0.42f)
    });

    /// <summary>An arrow going round: RESET.</summary>
    public static Sprite Reset => TouchControls.Glyph("reset", Turning());

    /// <summary>A steering wheel: the joystick in a vehicle.</summary>
    public static Sprite Wheel => TouchControls.Glyph("wheel", SteeringWheel());

    /// <summary>A head and an arm over the waves: the joystick in the water.</summary>
    public static Sprite Swim => TouchControls.Glyph("swim", new[]
    {
        V(0.02f, 0.10f), V(0.18f, 0.22f), V(0.34f, 0.10f), V(0.50f, 0.22f), V(0.66f, 0.10f), V(0.82f, 0.22f), V(0.98f, 0.10f), V(0.98f, 0.24f), V(0.82f, 0.36f),
        V(0.66f, 0.24f), V(0.50f, 0.36f), V(0.34f, 0.24f), V(0.18f, 0.36f), V(0.02f, 0.24f), V(0.02f, 0.10f),
        V(0.12f, 0.46f), V(0.42f, 0.69f), V(0.34f, 0.78f), V(0.14f, 0.70f), V(0.10f, 0.81f), V(0.40f, 0.93f), V(0.66f, 0.46f), V(0.12f, 0.46f), V(0.02f, 0.10f),
        V(0.78f, 0.46f), V(0.92f, 0.54f), V(0.92f, 0.70f), V(0.78f, 0.78f), V(0.65f, 0.70f), V(0.65f, 0.54f), V(0.78f, 0.46f)
    });

    static Vector2 On(Vector2 c, float r, float degrees) => c + new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;

    static void Arc(List<Vector2> p, Vector2 c, float r, float from, float to)
    {
        for (int i = 0; i <= 16; i++) p.Add(On(c, r, Mathf.Lerp(from, to, i / 16f)));
    }

    /// <summary>A ring, and one more shape after it.</summary>
    static Vector2[] Rings(Vector2 c, float outer, float inner, params Vector2[] more)
    {
        var p = new List<Vector2>();
        Arc(p, c, outer, 0f, 360f);
        Arc(p, c, inner, 0f, 360f);
        p.Add(On(c, outer, 0f));
        p.AddRange(more);
        p.Add(more[0]);
        return p.ToArray();
    }

    static Vector2[] Smoke()
    {
        const int n = 16;
        var p = new Vector2[2 * n + 2];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, x = 0.5f + 0.2f * Mathf.Sin(t * 2f * Mathf.PI), y = 0.02f + 0.96f * t, half = 0.13f * (1f - 0.55f * t);
            p[i] = V(x - half, y);
            p[2 * n + 1 - i] = V(x + half, y);
        }
        return p;
    }

    static Vector2[] Turning()
    {
        Vector2 c = V(0.48f, 0.48f);
        var p = new List<Vector2>();
        Arc(p, c, 0.42f, 40f, 330f);
        Arc(p, c, 0.28f, 330f, 40f);
        p.Add(On(c, 0.16f, 40f));
        p.Add(On(c, 0.47f, 2f));
        p.Add(On(c, 0.58f, 42f));
        return p.ToArray();
    }

    /// <summary>A disc with three windows between its spokes. The seams to each window are walked twice, so they do not show.</summary>
    static Vector2[] SteeringWheel()
    {
        Vector2 c = V(0.5f, 0.5f);
        var p = new List<Vector2>();
        Arc(p, c, 0.48f, 0f, 180f);
        Arc(p, c, 0.48f, 180f, 360f);
        Vector2 home = p[0];
        foreach (var (from, to) in new[] { (14f, 166f), (194f, 254f), (286f, 346f) })
        {
            Vector2 start = On(c, 0.36f, from);
            Arc(p, c, 0.36f, from, to);
            Arc(p, c, 0.15f, to, from);
            p.Add(start);
            p.Add(home);
        }
        return p.ToArray();
    }
}
