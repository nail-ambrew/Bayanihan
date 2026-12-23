using UnityEngine;

/// <summary>The colours of the greenery, one column each on its palette sheet (dark at the root, light at the tip).</summary>
public enum GreenTone
{
    Turf, TurfDry, Cogon, Straw, Talahib, TalahibDry, Guinea, Reed, Cattail, LeafDark, LeafMid, LeafLight, Taro, Fern, Lemongrass,
    PlumeCream, PlumeBrown, Spike, Stem, Trunk, Dead, Red, Orange, Magenta, Pink, Yellow, White, CrotonRed, CrotonGold, Fruit
}

/// <summary>
/// The shapes the greenery is made of: bent blades, folded leaves, feathery plumes, flowers and stems. A plant is made three
/// times from the same numbers (<see cref="Detail"/> 0 near, 1 middle, 2 far); the farther ones leave out blades and widen the
/// rest, so the plant keeps its outline and colour. Everything wears one palette sheet and so one material.
/// </summary>
public sealed class GreeneryMesh : MapGeometry.MeshBuffers
{
    public const int Columns = 32, PaletteHeight = 64, ColumnPixels = 4;

    /// <summary>Root and tip of each <see cref="GreenTone"/>, sRGB, within Docs/ART_BIBLE.md (no reserved colour at full strength).</summary>
    static readonly string[] Tones =
    {
        "4C5C28 8A9C4A", "646030 B0A662", "34451F 84914A", "565130 BDAA6C", "2D4022 748A48", "5A4B2B B39D62", "304B24 86A04C", "2F4532 74906A",
        "33482A 7F9552", "22341F 4C6B38", "2C4324 648243", "3C5228 8DA04F", "2C442A 648850", "2C4526 74944A", "3B5236 93A86A",
        "988866 DED3B8", "5C4339 A3857A", "3A281C 5E4229", "3D4727 7D7D48", "5A5042 8E8474", "4A3A26 8C724C", "6E2E27 B0503F", "80432B BC6E45",
        "6E3350 B06488", "84506C BC86A2", "8C7434 C8B062", "A8A290 D6D2C4", "56282A A4533C", "66602C BCA652", "5E6A2C B89A48"
    };

    public readonly int Detail;
    int asked;

    public GreeneryMesh(int detail) { Detail = detail; }

    public static Color32[] Palette()
    {
        var pixels = new Color32[Columns * ColumnPixels * PaletteHeight];
        for (int x = 0; x < Columns * ColumnPixels; x++)
        {
            var pair = Tones[Mathf.Min(x / ColumnPixels, Tones.Length - 1)].Split(' ');
            ColorUtility.TryParseHtmlString("#" + pair[0], out var root);
            ColorUtility.TryParseHtmlString("#" + pair[1], out var tip);
            for (int y = 0; y < PaletteHeight; y++)
                pixels[y * Columns * ColumnPixels + x] = Color.Lerp(root, tip, Mathf.Pow((y + 0.5f) / PaletteHeight, 0.85f));
        }
        return pixels;
    }

    public static Vector2 UV(GreenTone tone, float t) => new Vector2(((int)tone + 0.5f) / Columns, Mathf.Lerp(0.03f, 0.97f, t));

    public static Vector3 Way(float yaw) => new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));

    /// <summary>One in so many of a shape is kept in the middle and far versions.</summary>
    bool Keep(int middle, int far) { asked++; return Detail == 0 || asked % (Detail == 1 ? middle : far) == 0; }

    static Vector3 Lit(Vector3 n, float up = 0.8f) { if (n.y < 0f) n = -n; return (n + Vector3.up * up).normalized; }      // lit like the ground, not edge-on

    void Two(int a, int b, int c, int d) { Triangle(a, b, c); Triangle(c, b, d); }

    /// <summary>
    /// A blade of grass: grows <paramref name="lean"/> degrees off upright towards <paramref name="yaw"/> (radians) and bends
    /// <paramref name="curl"/> degrees more along its length. A fold gives it a midrib.
    /// </summary>
    public void Blade(Vector3 root, float yaw, float length, float width, float lean, float curl, int segments, GreenTone tone, float fold = 0f, float pale = 1f)
    {
        if (!Keep(2, 6)) return;
        width *= Detail == 0 ? 1f : Detail == 1 ? 1.6f : 3f;
        int count = Detail == 0 ? segments : Detail == 1 ? Mathf.Max(1, segments - 1) : 1;
        bool rib = fold > 0f && Detail == 0;
        Vector3 way = Way(yaw), side = Vector3.Cross(Vector3.up, way), at = root;
        const int Fine = 12;
        bool low = length < 0.6f;                     // short grass takes the ground's light and hardly darkens to its root, or it is dark specks
        float up = low ? 2.5f : 0.8f;
        int first = VertexCount, ring = rib ? 3 : 2;
        for (int k = 0, step = 0; k <= count; k++)
        {
            for (int until = Fine * k / count; step < until; step++)
            {
                float a = (lean + curl * (step + 0.5f) / Fine) * Mathf.Deg2Rad;
                at += (Vector3.up * Mathf.Cos(a) + way * Mathf.Sin(a)) * (length / Fine);
            }
            float t = (float)k / count, angle = (lean + curl * t) * Mathf.Deg2Rad;
            Vector3 dir = Vector3.up * Mathf.Cos(angle) + way * Mathf.Sin(angle), n = Vector3.Cross(dir, side).normalized;
            if (n.y < 0f) n = -n;
            var uv = UV(tone, (low ? 0.35f + 0.65f * t : t) * pale);
            if (k == count) { Add(at, Lit(n, up), uv); break; }
            float w = width * 0.5f * (t < 0.25f ? Mathf.Lerp(0.6f, 1f, t * 4f) : 1f - Mathf.Pow((t - 0.25f) / 0.75f, 1.7f));
            Add(at - side * w, Lit(n - side * fold, up), uv);
            if (rib) Add(at - n * (w * fold), Lit(n, up), UV(tone, t * pale * 0.8f));
            Add(at + side * w, Lit(n + side * fold, up), uv);
        }
        int tip = VertexCount - 1;
        for (int k = 0; k < count; k++)
            for (int s = 0; s < ring - 1; s++)
            {
                int a = first + k * ring + s;
                if (k == count - 1) Triangle(a, tip, a + 1); else Two(a, a + ring, a + 1, a + ring + 1);
            }
    }

    /// <summary>A leaf folded along its rib, from its stalk to its tip.</summary>
    public void Leaf(Vector3 at, Vector3 dir, float length, float width, GreenTone tone, float light = 1f, float droop = 0.25f)
    {
        if (!Keep(2, 5)) return;
        float grow = Detail == 0 ? 1f : Detail == 1 ? 1.35f : 2f;
        length *= grow; width *= grow;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        side = side.sqrMagnitude < 0.01f ? Vector3.right : side.normalized;
        Vector3 up = Vector3.Cross(dir, side), tip = at + dir * length - Vector3.up * (length * droop), mid = at + dir * (length * 0.42f);
        int i = Add(at, Lit(up), UV(tone, 0.35f * light));
        Add(mid - side * (width * 0.5f), Lit(up - side * 0.5f), UV(tone, 0.75f * light));
        Add(tip, Lit(up + dir * 0.3f), UV(tone, light));
        Add(mid + side * (width * 0.5f), Lit(up + side * 0.5f), UV(tone, 0.75f * light));
        if (Detail > 0) { Triangle(i, i + 1, i + 2); Triangle(i, i + 2, i + 3); return; }
        int rib = Add(mid - up * (width * 0.18f), Lit(up), UV(tone, 0.5f * light));
        Triangle(i, i + 1, rib); Triangle(i + 1, i + 2, rib); Triangle(rib, i + 2, i + 3); Triangle(i, rib, i + 3);
    }

    /// <summary>A broad leaf with its outline given round its stalk (angle in degrees from the tip, reach 0..1): taro, papaya, cassava.</summary>
    public void Broad(Vector3 at, Vector3 dir, float size, float tilt, GreenTone tone, Vector2[] outline)
    {
        if (!Keep(1, 2)) return;
        if (Detail == 2) size *= 1.25f;
        dir.y = 0f; dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir), down = Quaternion.AngleAxis(tilt, side) * dir, n = Vector3.Cross(down, side);
        if (n.y < 0f) n = -n;
        int centre = Add(at, Lit(n), UV(tone, 0.35f)), every = Detail == 0 ? 1 : 2, first = VertexCount, count = 0;
        for (int k = 0; k < outline.Length; k += every)
        {
            float a = outline[k].x * Mathf.Deg2Rad, r = outline[k].y * size;
            Add(at + (down * Mathf.Cos(a) + side * Mathf.Sin(a)) * r - n * (r * r * 0.35f / Mathf.Max(0.1f, size)), Lit(n + side * Mathf.Sin(a) * 0.4f), UV(tone, 0.45f + 0.55f * outline[k].y));
            count++;
        }
        for (int k = 0; k < count; k++) Triangle(centre, first + k, first + (k + 1) % count);
    }

    public static readonly Vector2[] Heart =
        { new Vector2(0, 1f), new Vector2(38, 0.72f), new Vector2(80, 0.55f), new Vector2(125, 0.6f), new Vector2(158, 0.6f), new Vector2(180, 0.2f),
          new Vector2(202, 0.6f), new Vector2(235, 0.6f), new Vector2(280, 0.55f), new Vector2(322, 0.72f) };
    public static readonly Vector2[] Hand =
        { new Vector2(0, 1f), new Vector2(25, 0.32f), new Vector2(50, 0.95f), new Vector2(75, 0.3f), new Vector2(102, 0.82f), new Vector2(128, 0.25f), new Vector2(150, 0.55f),
          new Vector2(180, 0.12f), new Vector2(210, 0.55f), new Vector2(232, 0.25f), new Vector2(258, 0.82f), new Vector2(285, 0.3f), new Vector2(310, 0.95f), new Vector2(335, 0.32f) };

    /// <summary>A flowering head: two crossed ribbons with loose barbs all along them.</summary>
    public void Plume(Vector3 at, Vector3 dir, float length, float width, GreenTone tone, float turn = 0f)
    {
        if (!Keep(1, 2)) return;
        dir.Normalize();
        Vector3 a = Vector3.Cross(dir, Way(turn)).normalized, b = Vector3.Cross(dir, a);
        float w = width * (Detail == 0 ? 0.32f : Detail == 1 ? 0.6f : 0.9f);
        for (int k = 0; k < (Detail == 2 ? 1 : 2); k++)
        {
            Vector3 s = (k == 0 ? a : b) * w * 0.5f, belly = at + dir * (length * 0.4f);
            int i = Add(at, Lit(dir), UV(tone, 0.2f));
            Add(belly - s, Lit(Vector3.up - s), UV(tone, 0.6f)); Add(at + dir * length, Vector3.up, UV(tone, 1f)); Add(belly + s, Lit(Vector3.up + s), UV(tone, 0.6f));
            Triangle(i, i + 1, i + 2); Triangle(i, i + 2, i + 3);
        }
        if (Detail > 0) return;
        for (int k = 0; k < 18; k++)
        {
            float t = 0.02f + k * 0.045f, swing = turn + k * 2.4f, reach = width * (0.16f + 0.24f * Mathf.Sin((t + 0.12f) * Mathf.PI));
            Vector3 from = at + dir * (t * length), way = Way(swing);
            Vector3 end = from + way * reach + dir * (length * 0.26f) - Vector3.up * (reach * 0.2f), thick = Vector3.Cross(way, dir).normalized * (width * 0.09f);
            int i = Add(from - thick, Lit(way), UV(tone, 0.4f)); Add(from + thick + dir * (length * 0.05f), Lit(way), UV(tone, 0.6f)); Add(end, Lit(way), UV(tone, 0.95f));
            Triangle(i, i + 1, i + 2);
        }
    }

    /// <summary>An open flower: petals round a paler middle, facing <paramref name="face"/>.</summary>
    public void Flower(Vector3 at, Vector3 face, float size, GreenTone tone, GreenTone middle, int petals = 5)
    {
        if (!Keep(1, 3)) return;
        face.Normalize();
        Vector3 x = Vector3.Cross(face, Mathf.Abs(face.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(face, x);
        int points = Detail == 0 ? petals * 2 : 4;
        float r = size * 0.5f * (Detail == 2 ? 1.7f : Detail == 1 ? 1.15f : 1f);
        int centre = Add(at, Lit(face), UV(Detail == 0 ? middle : tone, 0.7f)), first = VertexCount;
        for (int k = 0; k < points; k++)
        {
            float a = k * Mathf.PI * 2f / points, reach = Detail > 0 || k % 2 == 0 ? r : r * 0.45f;
            Add(at + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * reach + face * (reach * 0.3f), Lit(face), UV(tone, reach < r ? 0.5f : 0.95f));
        }
        for (int k = 0; k < points; k++) Triangle(centre, first + k, first + (k + 1) % points);
    }

    /// <summary>A small round head or fruit: an eight-sided bead.</summary>
    public void Bead(Vector3 at, float width, float height, GreenTone tone)
    {
        if (!Keep(1, 3)) return;
        float w = width * 0.5f * (Detail == 2 ? 1.6f : 1f);
        int low = Add(at - Vector3.up * (height * 0.5f), Vector3.down, UV(tone, 0.2f)), first = VertexCount;
        for (int k = 0; k < 4; k++) { var way = Way(k * Mathf.PI * 0.5f); Add(at + way * w, Lit(way), UV(tone, 0.6f)); }
        int high = Add(at + Vector3.up * (height * 0.5f), Vector3.up, UV(tone, 1f));
        for (int k = 0; k < 4; k++)
        {
            int a = first + k, b = first + (k + 1) % 4;
            Triangle(high, a, b);
            if (Detail == 0) Triangle(low, b, a);
        }
    }

    /// <summary>A stalk or trunk from one point to another.</summary>
    public void Stem(Vector3 from, Vector3 to, float bottom, float top, GreenTone tone, int sides = 3, bool always = false)
    {
        if (!always && !Keep(1, 3)) return;
        if (Detail > 0) sides = 3;
        Vector3 d = (to - from).normalized, x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(d, x);
        int first = VertexCount;
        for (int k = 0; k <= sides; k++)
        {
            float a = k * Mathf.PI * 2f / sides;
            Vector3 n = x * Mathf.Cos(a) + y * Mathf.Sin(a);
            Add(from + n * bottom, (n + Vector3.up * 0.3f).normalized, UV(tone, 0.15f)); Add(to + n * top, (n + Vector3.up * 0.3f).normalized, UV(tone, 0.85f));
        }
        for (int k = 0; k < sides; k++) { int a = first + k * 2; Two(a, a + 1, a + 2, a + 3); }
    }

    /// <summary>The dark inside of a shrub, so nobody sees through it.</summary>
    public void Core(Vector3 at, float width, float height, GreenTone tone)
    {
        // Two rings and two caps, a little lopsided.
        int sides = Detail == 0 ? 8 : Detail == 1 ? 6 : 4, first = VertexCount;
        for (int ring = 0; ring < 2; ring++)
            for (int k = 0; k < sides; k++)
            {
                Vector3 way = Way((k + ring * 0.5f) * Mathf.PI * 2f / sides);
                float r = width * 0.5f * (0.9f + 0.08f * Mathf.Sin(k * 2.7f + ring * 1.9f));
                Add(at + way * r + Vector3.up * (height * (ring == 0 ? -0.2f : 0.22f)), Lit(way), UV(tone, ring == 0 ? 0.12f : 0.4f));
            }
        int low = Add(at - Vector3.up * (height * 0.5f), Vector3.down, UV(tone, 0f)), high = Add(at + Vector3.up * (height * 0.5f), Vector3.up, UV(tone, 0.6f));
        for (int k = 0; k < sides; k++)
        {
            int a = first + k, b = first + (k + 1) % sides;
            Two(a, a + sides, b, b + sides);
            Triangle(high, a + sides, b + sides);
            if (Detail < 2) Triangle(low, b, a);
        }
    }
}
