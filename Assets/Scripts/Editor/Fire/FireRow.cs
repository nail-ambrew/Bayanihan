using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Buffers = MapGeometry.MeshBuffers;

/// <summary>
/// Builds the burning paupahan: a row of three units of hollow block and painted plaster under one GI roof, with real rooms and
/// what the people in them own. Placeholder until there is a modelled one. Everything is in the row's own frame: x along its
/// front (east is plus), y up from its floor, z out to the street, so the inside is at minus z.
///
/// The walls that are drawn have no colliders of their own: what is solid is made beside them, because the pieces of wall that
/// frame a doorway are left out of the walkable bake (its walkers are a metre wide, the doorways 1.1 m).
/// </summary>
public static class FireRow
{
    const float High = 2.8f, Thick = 0.14f, Door = 1.1f, DoorHigh = 2.1f, Eave = 2.95f, Ridge = 4.25f, Jamb = 0.35f;
    static float Deep => FireRoute.RowDeep;
    static float Wide => FireRoute.UnitWide;

    // The sheet of colours: columns that run on without end along v, so a wall may be as long as it likes.
    const int Columns = 8, Paint = 0, Plaster = 1, Blocks = 2, Tin = 3, Board = 4, Cement = 5, Plain = 6;
    /// <summary>Metres of wall up a column, and along it before it repeats.</summary>
    const float Up = 2.8f, Turn = 1.6f;
    // Sixteen plain colours, one above the other. Muted: orange, red and green are kept for people, danger and safety.
    static readonly string[] Plains =
    {
        "E4E0D4", "C9C2B2", "49637A", "5E8A86", "8A4B3C", "7A5A3E", "57432F", "2F3336",
        "8C9194", "5F7A58", "B08A86", "C2B07E", "6F8BA0", "9A9488", "A9BCC0", "6A5560"
    };
    const int White = 0, Pale = 1, Navy = 2, Teal = 3, Brick = 4, Wood = 5, DarkWood = 6, Black = 7, Steel = 8, Leaf = 9, Rose = 10, Straw = 11, Blue = 12, Grey = 13, Glass = 14, Plum = 15;

    static string Folder => FireRoute.Plan.folder;

    /// <summary>One unit while it is being made.</summary>
    sealed class Unit
    {
        public readonly Buffers outside = new Buffers(), inside = new Buffers(), roof = new Buffers(), burnt = new Buffers(), soot = new Buffers();
        public readonly Buffers solid = new Buffers(), jambs = new Buffers(), panes = new Buffers();
        public readonly List<FireOpening> openings = new List<FireOpening>();
        public readonly List<FireRoom> rooms = new List<FireRoom>();
    }

    /// <summary>A hole in a wall: its middle along the wall, its width, its sill and its head.</summary>
    struct Hole
    {
        public float at, wide, from, to;
        public bool IsDoor => from <= 0f;
    }

    static Hole DoorAt(float x) => new Hole { at = x, wide = Door, from = 0f, to = DoorHigh };
    static Hole Window(float x, float wide = 1.2f) => new Hole { at = x, wide = wide, from = 1f, to = 2.1f };

    // ------------------------------------------------------------------ the row

    /// <summary>Stands the row at the mission's place for it.</summary>
    internal static FireUnit[] Build(EarthquakeSceneBuilder.Site site)
    {
        var place = QuakeStaging.Place("Row");
        // Its floor lies a hand above the highest ground under it, and its base goes down past the lowest.
        float floor = float.MinValue;
        for (float x = -6.6f; x <= 6.6f; x += 2.2f)
            for (float z = 0f; z >= -Deep; z -= 1.5f)
                floor = Mathf.Max(floor, site.Ground(Flat(place.TransformPoint(new Vector3(x, 0f, z)))) - place.position.y);
        var row = EarthquakeSceneBuilder.New("Paupahan", place);
        row.localPosition = Vector3.up * (floor + 0.1f);

        var walls = Sheet();
        var soot = Soot();
        var units = new[] { Middle(row, walls, soot), East(row, walls, soot), West(row, walls, soot) };
        Outside(row, walls);
        site.notes.Add("The row stands " + (floor + 0.1f).ToString("0.00") + " m above the ground at its front.");
        return units;
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    static FireUnit Middle(Transform row, Material walls, Material soot)
    {
        var u = new Unit();
        float a = -Wide * 0.5f, b = Wide * 0.5f, one = 3.9f, two = 7f;
        Shell(u, a, b, new[] { DoorAt(-0.7f), Window(1.15f) }, new[] { Window(-0.6f, 1f) }, false, false);
        Cross(u, a, b, one, DoorAt(0.4f));
        Cross(u, a, b, two, DoorAt(-0.6f));
        Room(u, "sala", a, b, 0f, one, 1f);
        Room(u, "kitchen", a, b, one, two, 0.6f);
        Room(u, "back room", a, b, two, Deep, 0.3f);
        Leaf_(u, -0.7f - Door * 0.5f, 0f, 86f, Teal);

        // The sala: a sofa, the television, an altar shelf, a fan.
        Sofa(u, a + 0.5f, 2.4f, 1.9f, Plum);
        Television(u, b - 0.36f, 2.3f, -90f);
        Altar(u, a + Thick, 1f, 90f);
        Fan(u, b - 0.4f, 0.9f);
        Mat(u, 0.35f, 1.9f, 1.5f, 1.1f, Straw);
        // The kitchen: a counter with the stove, a table for two.
        Counter(u, b - 0.4f, 5.7f, 2.1f);
        Table(u, a + 0.55f, 4.55f);
        // The back room: the bed he is under, the wardrobe, and the curtain at the window.
        Bed(u, 1.25f, 9.25f, 1.45f, 2f, Rose, 0.46f);
        Wardrobe(u, a + 0.46f, 9f, 90f);
        Curtain(u, -0.6f, Deep - Thick - 0.09f, 1.3f, Blue);
        return Finish(row, "Middle unit", u, a, b, walls, soot, 21);
    }

    static FireUnit East(Transform row, Material walls, Material soot)
    {
        var u = new Unit();
        float a = Wide * 0.5f, b = Wide * 1.5f, wall = 5.2f;
        Shell(u, a, b, new[] { DoorAt(4.4f), Window(5.75f, 0.9f) }, new[] { Window(4.4f) }, false, true);
        Cross(u, a, b, wall, DoorAt(3.3f));
        Room(u, "front room", a, b, 0f, wall, 1f);
        Room(u, "back room", a, b, wall, Deep, 0.6f);
        Leaf_(u, 4.4f - Door * 0.5f, 0f, 84f, Navy);
        Sofa(u, a + 0.5f, 1.6f, 1.7f, Teal);
        Television(u, b - 0.36f, 3.6f, -90f);
        Fan(u, b - 0.4f, 1.1f);
        Mat(u, 4.5f, 2.6f, 1.6f, 1.1f, Brick);
        Bed(u, b - 0.95f, 8.7f, 1.4f, 2f, Straw, 0.42f);
        Wardrobe(u, a + 0.46f, 8.9f, 90f);
        Table(u, b - 0.6f, 6f);
        Curtain(u, 4.4f, Deep - Thick - 0.09f, 1.4f, Leaf);
        return Finish(row, "East unit", u, a, b, walls, soot, 33);
    }

    static FireUnit West(Transform row, Material walls, Material soot)
    {
        var u = new Unit();
        float a = -Wide * 1.5f, b = -Wide * 0.5f, wall = 5.2f;
        // Two households' worth of doors: hers to the street, his to the alley, and a closed wall between.
        Shell(u, a, b, new[] { DoorAt(-4.4f), Window(-5.8f, 0.9f) }, new[] { DoorAt(-4.4f), Window(-5.8f, 0.9f) }, true, false);
        Cross(u, a, b, wall);
        Room(u, "front room", a, b, 0f, wall, 1f);
        Room(u, "back room", a, b, wall, Deep, 0.6f);
        // His own door, thrown right open: it lies against the wall outside, clear of the doorway and of the tank.
        Leaf_(u, -4.4f + Door * 0.5f, -Deep + Thick - 0.05f, 8f, DarkWood);
        Sofa(u, b - 0.5f, 3.2f, 1.7f, Rose);
        Television(u, a + 0.36f, 2f, 90f);
        Altar(u, b - Thick, 1.4f, -90f);
        Fan(u, a + 0.5f, 4.5f);
        Mat(u, -4.5f, 2.2f, 1.6f, 1.2f, Leaf);
        Bed(u, b - 0.9f, 6.6f, 1.3f, 2f, Navy, 0.42f);
        Wardrobe(u, a + 0.46f, 6.4f, 90f);
        Table(u, a + 0.55f, 8.6f);
        return Finish(row, "West unit", u, a, b, walls, soot, 47);
    }

    // ------------------------------------------------------------------ walls

    /// <summary>Floor, front, back, the wall on the west side (and on the east, for the last unit), ceiling and roof.</summary>
    static void Shell(Unit u, float a, float b, Hole[] front, Hole[] back, bool first, bool last)
    {
        Run(u, new Vector3(a, 0f, -Thick * 0.5f), Vector3.right, b - a, Vector3.forward, front.Select(h => { h.at -= a; return h; }).ToArray(), Paint, Plaster);
        Run(u, new Vector3(a, 0f, -Deep + Thick * 0.5f), Vector3.right, b - a, Vector3.back, back.Select(h => { h.at -= a; return h; }).ToArray(), Blocks, Plaster);
        // Each unit has its own skin on a shared wall, so that one can go black and the other not.
        foreach (var (x, inwards, outer) in new[] { (a, Vector3.right, first), (b, Vector3.left, last) })
        {
            float half = outer ? Thick : Thick * 0.5f;
            var on = new Vector3(x + inwards.x * half * 0.5f, 0f, -Deep);
            Panel(u, on, Vector3.forward, Deep, 0f, High + 0.02f, half, -inwards, outer ? Blocks : -1, Plaster, u.solid);
            if (outer) Gable(u.outside, x, -inwards);
        }
        // The floor, and the base it stands on.
        Box(u.inside, Cement, new Vector3((a + b) * 0.5f, -0.03f, -Deep * 0.5f), new Vector3(b - a, 0.06f, Deep));
        Box(u.outside, Blocks, new Vector3((a + b) * 0.5f, -0.76f, -Deep * 0.5f), new Vector3(b - a, 1.4f, Deep));
        Solid(u.solid, new Vector3((a + b) * 0.5f, -0.73f, -Deep * 0.5f), new Vector3(b - a, 1.46f, Deep));
        Roof(u, a, b);
        Marks(u, front, a, b, first, last, 0f, 1f);
        Marks(u, back, a, b, first, last, -Deep, -1f);
    }

    /// <summary>A wall across the unit, <paramref name="deep"/> behind its front.</summary>
    static void Cross(Unit u, float a, float b, float deep, params Hole[] holes) =>
        Run(u, new Vector3(a, 0f, -deep), Vector3.right, b - a, Vector3.forward, holes.Select(h => { h.at -= a; return h; }).ToArray(), Plaster, Plaster, true);

    static void Room(Unit u, string name, float a, float b, float from, float to, float share)
    {
        var r = new FireRoom { name = name, share = share };
        r.area = new Bounds(new Vector3((a + b) * 0.5f, High * 0.5f, -(from + to) * 0.5f), new Vector3(b - a, High + 0.6f, to - from));
        u.rooms.Add(r);
    }

    /// <summary>A wall with holes in it: solid pieces between them, and what is over and under each.</summary>
    static void Run(Unit u, Vector3 from, Vector3 along, float length, Vector3 outward, Hole[] holes, int outer, int inner, bool within = false)
    {
        float at = 0f;
        foreach (var h in holes.OrderBy(h => h.at))
        {
            float l = h.at - h.wide * 0.5f, r = h.at + h.wide * 0.5f;
            Framed(at, l);
            at = r;
            if (h.to < High) Panel(u, from + along * l, along, h.wide, h.to, High, Thick, outward, outer, inner, h.from > 0f ? u.solid : u.jambs, within);
            if (h.from > 0f)
            {
                Panel(u, from + along * l, along, h.wide, 0f, h.from, Thick, outward, outer, inner, u.solid, within);
                Grille(u, from + along * h.at, along, outward, h);
            }
            else Frame(u, from + along * h.at, along, h);
        }
        Framed(at, length);

        // A piece of wall whose ends beside a doorway are solid, but not to the walkable bake; nor is what is over the doorway.
        void Framed(float l, float r)
        {
            if (r - l < 0.01f) return;
            bool Door(float at, float side) => holes.Any(h => h.IsDoor && Mathf.Abs(h.at + side * h.wide * 0.5f - at) < 0.01f);
            float cutL = Door(l, 1f) ? Mathf.Min(l + Jamb, r) : l, cutR = Door(r, -1f) ? Mathf.Max(r - Jamb, cutL) : r;
            Panel(u, from + along * l, along, r - l, 0f, High, Thick, outward, outer, inner, null, within);
            foreach (var (s, e, into) in new[] { (l, cutL, u.jambs), (cutL, cutR, u.solid), (cutR, r, u.jambs) })
                if (e - s > 0.01f) Solid(into, from + along * ((s + e) * 0.5f) + Vector3.up * High * 0.5f, Abs(along) * (e - s) + Vector3.up * High + Abs(outward) * Thick);
        }
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    /// <summary>A flat piece of wall, both its faces painted and its edges plastered.</summary>
    static void Panel(Unit u, Vector3 from, Vector3 along, float length, float low, float high, float thick, Vector3 outward, int outer, int inner, Buffers solid, bool within = false)
    {
        Vector3 o = from + outward * (thick * 0.5f), i = from - outward * (thick * 0.5f);
        if (outer >= 0) Face(within ? u.inside : u.outside, outer, o, along, length, low, high, outward);
        Face(u.inside, inner, i, along, length, low, high, -outward);
        // The edges, seen in every opening.
        foreach (var (at, n) in new[] { (0f, -along), (length, along) })
            Quad(u.inside, Swatch(Pale), i + along * at + Vector3.up * low, i + along * at + Vector3.up * high, o + along * at + Vector3.up * high, o + along * at + Vector3.up * low, n);
        foreach (var (y, n) in new[] { (low, Vector3.down), (high, Vector3.up) })
            Quad(u.inside, Swatch(Pale), i + Vector3.up * y, i + along * length + Vector3.up * y, o + along * length + Vector3.up * y, o + Vector3.up * y, n);
        if (solid != null) Solid(solid, from + along * (length * 0.5f) + Vector3.up * ((low + high) * 0.5f), Abs(along) * length + Vector3.up * (high - low) + Abs(outward) * thick);
    }

    /// <summary>A painted face standing up: the column runs from the floor to the ceiling.</summary>
    static void Face(Buffers m, int column, Vector3 from, Vector3 along, float length, float low, float high, Vector3 n)
    {
        Vector2 Uv(float along01, float y) => new Vector2((column + 0.03f + 0.94f * Mathf.Clamp01(y / Up)) / Columns, along01 / Turn);
        float start = Vector3.Dot(from, along);
        Quad(m, new[] { Uv(start, low), Uv(start, high), Uv(start + length, high), Uv(start + length, low) },
             from + Vector3.up * low, from + Vector3.up * high, from + along * length + Vector3.up * high, from + along * length + Vector3.up * low, n);
    }

    static Vector2[] Swatch(int colour) => Enumerable.Repeat(new Vector2((Plain + 0.5f) / Columns, (colour + 0.5f) / 16f), 4).ToArray();

    /// <summary>Four corners in order round, turned so that they are seen from the side <paramref name="n"/> points to.</summary>
    static void Quad(Buffers m, Vector2[] uv, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
    {
        bool right = Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f;
        int i = m.Add(a, n, uv[0]);
        m.Add(b, n, uv[1]); m.Add(c, n, uv[2]); m.Add(d, n, uv[3]);
        if (right) { m.Triangle(i, i + 1, i + 2); m.Triangle(i, i + 2, i + 3); }
        else { m.Triangle(i, i + 2, i + 1); m.Triangle(i, i + 3, i + 2); }
    }

    /// <summary>A box in one of the columns (wrapped over it as it comes) or, for a colour above the columns, plain.</summary>
    static void Box(Buffers m, int column, Vector3 centre, Vector3 size, Quaternion turn = default)
    {
        if (turn == default) turn = Quaternion.identity;
        foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            Vector3 across = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, along = Vector3.Cross(n, across);
            float w = Vector3.Dot(Abs(across), size), l = Vector3.Dot(Abs(along), size), d = Vector3.Dot(Abs(n), size) * 0.5f;
            // A column is 2.8 m across: wider faces are cut into strips.
            int strips = Mathf.Max(1, Mathf.CeilToInt(w / Up - 0.01f));
            for (int i = 0; i < strips; i++)
            {
                float s = -w * 0.5f + w * i / strips, e = s + w / strips, u0 = 0f, u1 = Mathf.Min(1f, w / strips / Up);
                Vector2 Uv(float u, float v) => new Vector2((column + 0.03f + 0.94f * u) / Columns, v / Turn);
                Vector3 P(float x, float y) => centre + turn * (n * d + across * x + along * y);
                Quad(m, new[] { Uv(u0, 0f), Uv(u1, 0f), Uv(u1, l), Uv(u0, l) }, P(s, -l * 0.5f), P(e, -l * 0.5f), P(e, l * 0.5f), P(s, l * 0.5f), turn * n);
            }
        }
    }

    /// <summary>A box in one plain colour.</summary>
    static void Block(Buffers m, int colour, Vector3 centre, Vector3 size, Quaternion turn = default)
    {
        if (turn == default) turn = Quaternion.identity;
        foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            Vector3 across = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, along = Vector3.Cross(n, across), half = size * 0.5f;
            Vector3 P(float x, float y) => centre + turn * Vector3.Scale(n + across * x + along * y, half);
            Quad(m, Swatch(colour), P(-1f, -1f), P(1f, -1f), P(1f, 1f), P(-1f, 1f), turn * n);
        }
    }

    static void Solid(Buffers m, Vector3 centre, Vector3 size) => Block(m, 0, centre, size);

    /// <summary>A round thing standing up.</summary>
    static void Round(Buffers m, int colour, Vector3 foot, float bottom, float top, float height, int sides = 8)
    {
        Vector3 P(int i, float r, float y) { float a = i * Mathf.PI * 2f / sides; return foot + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        for (int i = 0; i < sides; i++)
        {
            Vector3 n = (P(i, 1f, 0f) + P(i + 1, 1f, 0f) - 2f * foot).normalized;
            Quad(m, Swatch(colour), P(i, bottom, 0f), P(i, top, height), P(i + 1, top, height), P(i + 1, bottom, 0f), n);
            Quad(m, Swatch(colour), foot + Vector3.up * height, P(i, top, height), P(i + 1, top, height), P(i + 1, top, height), Vector3.up);
        }
    }

    // ------------------------------------------------------------------ openings and the roof

    static void Frame(Unit u, Vector3 at, Vector3 along, Hole h)
    {
        foreach (float s in new[] { -1f, 1f }) Block(u.inside, DarkWood, at + along * (s * (h.wide * 0.5f - 0.02f)) + Vector3.up * h.to * 0.5f, Abs(along) * 0.05f + Vector3.up * h.to + Abs(Vector3.Cross(along, Vector3.up)) * (Thick + 0.04f));
        Block(u.inside, DarkWood, at + Vector3.up * (h.to - 0.02f), Abs(along) * h.wide + Vector3.up * 0.05f + Abs(Vector3.Cross(along, Vector3.up)) * (Thick + 0.04f));
    }

    /// <summary>Iron bars, a sill, and jalousie blades. Nobody and no camera gets through, but water and eyes do.</summary>
    static void Grille(Unit u, Vector3 at, Vector3 along, Vector3 outward, Hole h)
    {
        float middle = (h.from + h.to) * 0.5f, high = h.to - h.from;
        for (float x = -h.wide * 0.5f + 0.12f; x < h.wide * 0.5f; x += 0.16f) Block(u.outside, Black, at + along * x + outward * 0.05f + Vector3.up * middle, new Vector3(0.018f, high, 0.018f));
        foreach (float y in new[] { h.from + 0.06f, middle, h.to - 0.06f }) Block(u.outside, Black, at + outward * 0.05f + Vector3.up * y, Abs(along) * h.wide + Vector3.up * 0.022f + Abs(outward) * 0.022f);
        Block(u.outside, Pale, at + outward * 0.09f + Vector3.up * (h.from - 0.03f), Abs(along) * (h.wide + 0.16f) + Vector3.up * 0.06f + Abs(outward) * 0.12f);
        for (float y = h.from + 0.75f; y < h.to; y += 0.11f) Block(u.inside, Glass, at - outward * 0.03f + Vector3.up * y, Abs(along) * h.wide + Vector3.up * 0.012f + Abs(outward) * 0.09f, Quaternion.AngleAxis(35f, along));
        Solid(u.panes, at + Vector3.up * middle, Abs(along) * h.wide + Vector3.up * high + Abs(outward) * Thick);
    }

    /// <summary>A door leaf, swung open on its hinge at x.</summary>
    static void Leaf_(Unit u, float x, float z, float open, int colour)
    {
        var turn = Quaternion.Euler(0f, open, 0f);
        Block(u.inside, colour, new Vector3(x, DoorHigh * 0.5f, z - Thick) + turn * new Vector3(Door * 0.5f, 0f, 0f), new Vector3(Door - 0.06f, DoorHigh - 0.06f, 0.045f), turn);
    }

    /// <summary>Where the smoke and later the flames come out, and the soot they leave over it.</summary>
    static void Marks(Unit u, Hole[] holes, float a, float b, bool first, bool last, float z, float outward)
    {
        foreach (var h in holes)
        {
            u.openings.Add(new FireOpening { at = new Vector3(h.at, h.from, z), facing = new Vector3(0f, 0f, outward), wide = h.wide, high = h.to - h.from });
            float half = h.wide * 0.5f + Beside, room = last ? b - h.at - half : 1f;            // past the row's end there is no wall
            Tongue(u.soot, new Vector3(h.at, h.to, z), Vector3.forward * outward, h.wide, Eave - 0.06f, Mathf.Clamp(room, 0f, 0.28f));
        }
        // Smoked paint between them. It fades towards both ends of each piece, so the picture is laid from either end to the middle.
        float on = z + outward * 0.008f;
        void Upright(float from, float fromU, float to, float toU) =>
            Quad(u.soot, new[] { new Vector2(fromU, 0f), new Vector2(fromU, 1f), new Vector2(toU, 1f), new Vector2(toU, 0f) },
                 new Vector3(from, 0f, on), new Vector3(from, Eave - 0.05f, on), new Vector3(to, Eave - 0.05f, on), new Vector3(to, 0f, on), Vector3.forward * outward);
        foreach (var (s, e) in Between(a, b, holes))
        {
            float middle = (s + e) * 0.5f, u1 = SmokedU + (middle - s) / SmokedLong * (SpillU - 0.02f - SmokedU);
            Upright(s, SmokedU, middle, u1);
            Upright(e, SmokedU, middle, u1);
        }
        // The smoke does not stop where the neighbour's wall begins.
        if (!first) Upright(a, SpillU + 0.02f, a - Spill, 0.99f);
        if (!last) Upright(b, SpillU + 0.02f, b + Spill, 0.99f);
    }

    // The soot's picture, along u: a tongue up to 0.5, then smoked paint, then what spills over onto the neighbour's wall.
    const float SmokedU = 0.502f, SpillU = 0.82f;
    /// <summary>Metres: the smoked paint in the picture, its fade beside an opening, the spill, and how much wider a tongue is than its opening on each side.</summary>
    const float SmokedLong = 1.2f, Fade = 0.3f, Spill = 0.4f, Beside = 0.35f;

    /// <summary>A tongue of soot from the head of an opening up to <paramref name="top"/>, leaning the way the breeze goes (east).</summary>
    internal static void Tongue(Buffers m, Vector3 head, Vector3 facing, float wide, float top, float lean)
    {
        Vector3 along = Abs(Vector3.Cross(Vector3.up, facing)), foot = head + facing * 0.012f + Vector3.down * 0.12f, half = along * (wide * 0.5f + Beside);
        Vector3 up = Vector3.up * (top - foot.y) + along * lean;
        Quad(m, new[] { new Vector2(0.01f, 0f), new Vector2(0.01f, 1f), new Vector2(0.49f, 1f), new Vector2(0.49f, 0f) }, foot - half, foot - half + up, foot + half + up, foot + half, facing);
    }

    static IEnumerable<(float, float)> Between(float from, float to, Hole[] holes)
    {
        foreach (var h in holes.OrderBy(h => h.at))
        {
            if (h.at - h.wide * 0.5f - from > 0.1f) yield return (from, h.at - h.wide * 0.5f);
            from = h.at + h.wide * 0.5f;
        }
        if (to - from > 0.1f) yield return (from, to);
    }

    static float RoofAt(float z) => Mathf.Lerp(Ridge, Eave, Mathf.Abs(z + Deep * 0.5f) / (Deep * 0.5f));

    static void Gable(Buffers m, float x, Vector3 outward)
    {
        // The triangle over an end wall, in courses of block.
        const int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            float z0 = -Deep * i / steps, z1 = -Deep * (i + 1) / steps;
            Vector2 Uv(float z, float y) => new Vector2((Blocks + 0.03f + 0.94f * Mathf.Clamp01((y - High) / Up)) / Columns, z / Turn);
            Quad(m, new[] { Uv(z0, High), Uv(z0, RoofAt(z0)), Uv(z1, RoofAt(z1)), Uv(z1, High) }, new Vector3(x, High, z0), new Vector3(x, RoofAt(z0) - 0.04f, z0), new Vector3(x, RoofAt(z1) - 0.04f, z1), new Vector3(x, High, z1), outward);
        }
    }

    /// <summary>GI sheets on wooden purlins, and boards for a ceiling. Beside it, what is left of it afterwards.</summary>
    static void Roof(Unit u, float a, float b)
    {
        const int sheets = 5;
        float w = (b - a) / sheets, run = Deep * 0.5f + 0.65f, slope = Mathf.Atan2(Ridge - Eave, Deep * 0.5f) * Mathf.Rad2Deg, long_ = run / Mathf.Cos(slope * Mathf.Deg2Rad);
        var random = new System.Random(Mathf.RoundToInt(a * 10f));
        for (int half = -1; half <= 1; half += 2)
            for (int i = 0; i < sheets; i++)
            {
                float z = -Deep * 0.5f + half * run * 0.5f, y = Ridge - Mathf.Tan(slope * Mathf.Deg2Rad) * run * 0.5f;
                var turn = Quaternion.Euler(slope * half, 0f, 0f);
                Box(u.roof, Tin, new Vector3(a + (i + 0.5f) * w, y + 0.03f + i % 2 * 0.012f, z), new Vector3(w + 0.05f, 0.03f, long_), turn);
                // Afterwards: a few sheets hang on, buckled, and some lie inside.
                double left = random.NextDouble();
                if (left < 0.35) Box(u.burnt, Tin, new Vector3(a + (i + 0.5f) * w, y - 0.1f, z), new Vector3(w, 0.03f, long_ * 0.8f), turn * Quaternion.Euler(random.Next(-9, 10), 0f, random.Next(-16, 17)));
                else if (left < 0.7 && half * z < 0f) Box(u.burnt, Tin, new Vector3(a + (i + 0.5f) * w, 0.05f, z), new Vector3(w, 0.03f, 1.5f), Quaternion.Euler(random.Next(-3, 4), random.Next(-40, 41), random.Next(-3, 4)));
            }
        foreach (float d in new[] { 0.6f, 2.6f, 4.6f, 5.9f, 7.9f, 9.9f })
        {
            Block(u.roof, DarkWood, new Vector3((a + b) * 0.5f, RoofAt(-d) - 0.06f, -d), new Vector3(b - a, 0.08f, 0.06f));
            Block(u.burnt, Black, new Vector3((a + b) * 0.5f, RoofAt(-d) - 0.1f, -d), new Vector3(b - a, 0.07f, 0.05f), Quaternion.Euler(0f, 0f, random.Next(-2, 3)));
        }
        foreach (float x in new[] { a + 0.1f, (a + b) * 0.5f, b - 0.1f })
            foreach (float half in new[] { -1f, 1f })
                Block(u.burnt, Black, new Vector3(x, (Ridge + Eave) * 0.5f - 0.14f, -Deep * 0.5f + half * Deep * 0.25f), new Vector3(0.06f, 0.09f, Deep * 0.5f / Mathf.Cos(slope * Mathf.Deg2Rad)), Quaternion.Euler(slope * half, 0f, 0f));
        // The ceiling, on the inside only: nothing is ever seen from the attic.
        Box(u.roof, Board, new Vector3((a + b) * 0.5f, High + 0.03f, -Deep * 0.5f), new Vector3(b - a, 0.05f, Deep));
        Solid(u.solid, new Vector3((a + b) * 0.5f, High + 0.05f, -Deep * 0.5f), new Vector3(b - a, 0.1f, Deep));
    }

    // ------------------------------------------------------------------ what they own (x, metres behind the front)

    /// <summary>Drawn, and solid as one box.</summary>
    static void Thing(Unit u, float x, float deep, float yaw, Vector3 size, System.Action<System.Action<int, Vector3, Vector3>> parts, bool solid = true, float under = 0f)
    {
        var turn = Quaternion.Euler(0f, yaw, 0f);
        var at = new Vector3(x, 0f, -deep);
        parts((colour, c, s) => Block(u.inside, colour, at + turn * c, s, turn));
        if (solid) Block(u.solid, 0, at + Vector3.up * (size.y + under) * 0.5f, new Vector3(size.x, size.y - under, size.z), turn);
    }

    static void Sofa(Unit u, float x, float deep, float wide, int colour) => Thing(u, x, deep, 90f, new Vector3(wide, 0.75f, 0.7f), add =>
    {
        // Its back is to the wall it stands at.
        float back = Mathf.Repeat(x + Wide * 1.5f, Wide) > Wide * 0.5f ? 0.28f : -0.28f;
        add(DarkWood, new Vector3(0f, 0.16f, 0f), new Vector3(wide, 0.12f, 0.68f));
        add(colour, new Vector3(0f, 0.32f, -back * 0.2f), new Vector3(wide - 0.14f, 0.2f, 0.56f));
        add(colour, new Vector3(0f, 0.56f, back), new Vector3(wide - 0.14f, 0.42f, 0.14f));
        foreach (float s in new[] { -1f, 1f }) add(DarkWood, new Vector3(s * (wide * 0.5f - 0.04f), 0.3f, 0f), new Vector3(0.07f, 0.56f, 0.68f));
        add(White, new Vector3(0.4f, 0.5f, back * 0.55f), new Vector3(0.36f, 0.3f, 0.1f));
    });

    static void Television(Unit u, float x, float deep, float yaw) => Thing(u, x, deep, yaw, new Vector3(1.2f, 0.95f, 0.42f), add =>
    {
        add(Wood, new Vector3(0f, 0.25f, 0f), new Vector3(1.2f, 0.5f, 0.4f));
        add(DarkWood, new Vector3(0f, 0.25f, 0.205f), new Vector3(0.02f, 0.44f, 0.01f));
        add(Black, new Vector3(-0.08f, 0.76f, 0f), new Vector3(0.8f, 0.46f, 0.07f));
        add(Navy, new Vector3(-0.08f, 0.77f, 0.037f), new Vector3(0.74f, 0.39f, 0.006f));
        add(Straw, new Vector3(0.46f, 0.58f, 0f), new Vector3(0.12f, 0.16f, 0.12f));
    });

    static void Altar(Unit u, float x, float deep, float yaw) => Thing(u, x, deep, yaw, Vector3.zero, add =>
    {
        add(Wood, new Vector3(0f, 1.5f, 0.12f), new Vector3(0.6f, 0.04f, 0.24f));
        add(Rose, new Vector3(0f, 1.64f, 0.12f), new Vector3(0.12f, 0.24f, 0.1f));
        add(Straw, new Vector3(0f, 1.79f, 0.12f), new Vector3(0.1f, 0.06f, 0.08f));
        foreach (float s in new[] { -0.2f, 0.2f }) add(White, new Vector3(s, 1.57f, 0.12f), new Vector3(0.05f, 0.1f, 0.05f));
        add(White, new Vector3(0.75f, 1.62f, 0.01f), new Vector3(0.36f, 0.5f, 0.012f));        // the calendar from the hardware store
        add(Blue, new Vector3(0.75f, 1.75f, 0.018f), new Vector3(0.32f, 0.2f, 0.006f));
    }, false);

    static void Fan(Unit u, float x, float deep) => Thing(u, x, deep, 20f, new Vector3(0.36f, 1.2f, 0.36f), add =>
    {
        add(White, new Vector3(0f, 0.03f, 0f), new Vector3(0.34f, 0.05f, 0.34f));
        add(White, new Vector3(0f, 0.5f, 0f), new Vector3(0.04f, 0.95f, 0.04f));
        foreach (float r in new[] { 0f, 45f, 90f, 135f }) { var d = Quaternion.Euler(0f, 0f, r) * Vector3.up; add(Glass, new Vector3(0f, 1.05f, 0.05f), new Vector3(0.05f + Mathf.Abs(d.x) * 0.36f, 0.05f + Mathf.Abs(d.y) * 0.36f, 0.03f)); }
    });

    static void Mat(Unit u, float x, float deep, float wide, float long_, int colour) => Thing(u, x, deep, 4f, Vector3.zero, add =>
    {
        add(colour, new Vector3(0f, 0.008f, 0f), new Vector3(wide, 0.014f, long_));
        add(Pale, new Vector3(0f, 0.012f, 0f), new Vector3(wide - 0.3f, 0.014f, long_ - 0.3f));
    }, false);

    static void Counter(Unit u, float x, float deep, float long_)
    {
        Thing(u, x, deep, -90f, new Vector3(long_, 0.86f, 0.56f), add =>
        {
            add(White, new Vector3(0f, 0.41f, 0f), new Vector3(long_, 0.82f, 0.54f));
            add(Grey, new Vector3(0f, 0.85f, 0f), new Vector3(long_ + 0.04f, 0.05f, 0.58f));
            foreach (float s in new[] { -0.6f, 0f, 0.6f }) add(Teal, new Vector3(s, 0.42f, 0.275f), new Vector3(0.52f, 0.66f, 0.01f));
            add(Steel, new Vector3(-0.55f, 0.93f, 0f), new Vector3(0.6f, 0.1f, 0.36f));          // the two-burner stove
            add(White, new Vector3(0.65f, 0.98f, 0f), new Vector3(0.26f, 0.22f, 0.26f));         // the rice cooker
            add(Wood, new Vector3(0f, 1.75f, -0.14f), new Vector3(long_ - 0.3f, 0.035f, 0.24f));
            for (int i = 0; i < 6; i++) add(new[] { Rose, Straw, Blue, White, Leaf, Brick }[i], new Vector3(-0.75f + i * 0.28f, 1.86f, -0.14f), new Vector3(0.13f, 0.18f, 0.13f));
        });
        Round(u.inside, Steel, new Vector3(x, 0.98f, -deep + 0.42f), 0.13f, 0.15f, 0.15f);
        Round(u.inside, Black, new Vector3(x, 0.98f, -deep + 0.68f), 0.1f, 0.17f, 0.07f);
    }

    static void Table(Unit u, float x, float deep) => Thing(u, x, deep, 0f, new Vector3(0.75f, 0.74f, 0.75f), add =>
    {
        add(Wood, new Vector3(0f, 0.72f, 0f), new Vector3(0.75f, 0.04f, 0.75f));
        foreach (float a in new[] { -0.33f, 0.33f }) foreach (float b in new[] { -0.33f, 0.33f }) add(DarkWood, new Vector3(a, 0.35f, b), new Vector3(0.05f, 0.7f, 0.05f));
        add(Teal, new Vector3(0f, 0.4f, 0.05f), new Vector3(0.34f, 0.04f, 0.34f));                // a plastic stool pushed under
        foreach (float a in new[] { -0.13f, 0.13f }) add(Teal, new Vector3(a, 0.2f, 0.05f), new Vector3(0.05f, 0.4f, 0.3f));
        add(White, new Vector3(0.1f, 0.755f, -0.1f), new Vector3(0.2f, 0.025f, 0.2f));
    });

    /// <summary>High enough on its legs for a child to be seen under it by whoever is near the floor.</summary>
    static void Bed(Unit u, float x, float deep, float wide, float long_, int cover, float under) => Thing(u, x, deep, 0f, new Vector3(wide, under + 0.3f, long_), add =>
    {
        add(DarkWood, new Vector3(0f, under + 0.04f, 0f), new Vector3(wide, 0.08f, long_));
        add(White, new Vector3(0f, under + 0.17f, 0f), new Vector3(wide - 0.06f, 0.18f, long_ - 0.06f));
        add(cover, new Vector3(0f, under + 0.24f, 0.35f), new Vector3(wide, 0.08f, long_ - 0.75f));
        add(White, new Vector3(-wide * 0.22f, under + 0.31f, -long_ * 0.5f + 0.28f), new Vector3(0.52f, 0.12f, 0.32f));
        add(DarkWood, new Vector3(0f, under + 0.3f, -long_ * 0.5f), new Vector3(wide, 0.7f, 0.05f));
        foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) add(DarkWood, new Vector3(a * (wide * 0.5f - 0.05f), under * 0.5f, b * (long_ * 0.5f - 0.05f)), new Vector3(0.08f, under, 0.08f));
        add(Blue, new Vector3(wide * 0.5f + 0.14f, 0.02f, 0.5f), new Vector3(0.1f, 0.03f, 0.25f));                                                // one slipper
    }, true, under);

    static void Wardrobe(Unit u, float x, float deep, float yaw) => Thing(u, x, deep, yaw, new Vector3(1.1f, 1.9f, 0.55f), add =>
    {
        add(Wood, new Vector3(0f, 0.95f, 0f), new Vector3(1.1f, 1.9f, 0.52f));
        foreach (float s in new[] { -0.27f, 0.27f }) add(Straw, new Vector3(s, 1f, 0.265f), new Vector3(0.5f, 1.65f, 0.015f));
        foreach (float s in new[] { -0.05f, 0.05f }) add(Black, new Vector3(s, 1f, 0.28f), new Vector3(0.02f, 0.16f, 0.02f));
        add(Navy, new Vector3(0.1f, 2f, 0f), new Vector3(0.6f, 0.2f, 0.4f));                      // the bag kept on top
    });

    static void Curtain(Unit u, float x, float deep, float wide, int colour) => Thing(u, x, deep, 0f, Vector3.zero, add =>
    {
        add(DarkWood, new Vector3(0f, 2.28f, 0f), new Vector3(wide + 0.3f, 0.03f, 0.03f));
        for (int i = 0; i < 10; i++) add(i % 2 == 0 ? colour : Pale, new Vector3((i - 4.5f) * wide / 10f, 1.2f, i % 2 * 0.05f), new Vector3(wide / 10f + 0.01f, 2.14f, 0.03f));
    }, false);

    // ------------------------------------------------------------------ outside

    /// <summary>Meters, laundry, slippers, plants, the step, and the sign. The row's own things, that stay as they are.</summary>
    static void Outside(Transform row, Material walls)
    {
        var m = new Buffers();
        foreach (float x in new[] { -3.45f, -1.75f, 3.5f })
        {
            Block(m, Grey, new Vector3(x, 1.7f, 0.05f), new Vector3(0.3f, 0.4f, 0.1f));
            Round(m, Glass, new Vector3(x, 1.62f, 0.12f), 0.09f, 0.09f, 0.16f);
            Block(m, Black, new Vector3(x + 0.05f, 2.4f, 0.03f), new Vector3(0.025f, 1f, 0.025f));
        }
        foreach (float x in new[] { -4.4f, -0.7f, 4.4f }) Box(m, Cement, new Vector3(x, -0.1f, 0.22f), new Vector3(1.3f, 0.18f, 0.5f));
        foreach (var (x, z, c) in new[] { (-3.5f, 0.35f, Leaf), (0.35f, 0.3f, Leaf), (1.9f, 0.32f, Leaf), (3.35f, 0.33f, Leaf), (6.2f, 0.35f, Leaf) })
        {
            Round(m, Brick, new Vector3(x, -0.15f, z), 0.12f, 0.17f, 0.26f);
            for (int i = 0; i < 6; i++) Block(m, c, new Vector3(x, 0.26f, z) + Quaternion.Euler(0f, i * 60f + x * 50f, 0f) * new Vector3(0f, 0.05f + i % 2 * 0.07f, 0.11f), new Vector3(0.09f, 0.015f, 0.3f), Quaternion.Euler(-48f, i * 60f + x * 50f, 0f));
        }
        // Slippers left on the steps: on the ground before them they lay under the grass.
        foreach (var (x, z, yaw, c) in new[] { (-0.35f, 0.32f, 12f, Navy), (-0.2f, 0.29f, -9f, Navy), (-1.12f, 0.33f, 70f, Rose), (3.95f, 0.31f, 5f, Leaf), (4.82f, 0.3f, 24f, Plum) })
            Block(m, c, new Vector3(x, 0.005f, z), new Vector3(0.1f, 0.03f, 0.25f), Quaternion.Euler(0f, yaw, 0f));
        // The line behind the east unit's window, with this morning's laundry.
        Block(m, Black, new Vector3(5.2f, 2.5f, 0.55f), new Vector3(2.6f, 0.012f, 0.012f));
        foreach (var (x, w, h, c) in new[] { (4.25f, 0.42f, 0.5f, White), (4.8f, 0.36f, 0.62f, Blue), (5.35f, 0.5f, 0.42f, Rose), (5.95f, 0.34f, 0.66f, Navy) })
            Block(m, c, new Vector3(x, 2.48f - h * 0.5f, 0.55f), new Vector3(w, h, 0.02f));
        // The sign, nailed to the wall between two doors.
        Block(m, White, new Vector3(2.75f, 1.55f, 0.03f), new Vector3(0.78f, 0.52f, 0.03f));
        Drawn(row, "Row front", m, walls);

        var words = new GameObject("Sign", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        words.transform.SetParent(row, false);
        words.transform.localPosition = new Vector3(2.75f, 1.55f, 0.055f);
        words.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        words.rectTransform.sizeDelta = new Vector2(0.72f, 0.46f);
        words.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/LilitaOne SDF.asset");
        words.text = "ROOM\nFOR RENT";
        words.color = new Color32(0x8A, 0x2F, 0x2A, 0xFF);
        words.alignment = TextAlignmentOptions.Center;
        words.enableAutoSizing = true;
        words.fontSizeMin = 0.2f;
        words.fontSizeMax = 2f;
    }

    // ------------------------------------------------------------------ into the scene

    static FireUnit Finish(Transform row, string name, Unit u, float a, float b, Material walls, Material soot, int seed)
    {
        var at = EarthquakeSceneBuilder.New(name, row);
        var unit = at.gameObject.AddComponent<FireUnit>();
        unit.title = name.ToLowerInvariant();
        unit.rooms = u.rooms.ToArray();
        unit.openings = u.openings.ToArray();
        unit.outside = new Renderer[] { Drawn(at, name + " outside", u.outside, walls) };
        unit.inside = new Renderer[] { Drawn(at, name + " inside", u.inside, walls) };
        unit.roof = new Renderer[] { Drawn(at, name + " roof", u.roof, walls) };
        unit.burntRoof = new Renderer[] { Drawn(at, name + " burnt roof", u.burnt, walls) };
        unit.burntRoof[0].gameObject.SetActive(false);
        unit.soot = new Renderer[] { Drawn(at, name + " soot", u.soot, soot) };
        unit.soot[0].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        unit.roofAt = new Vector3((a + b) * 0.5f, Ridge - 0.3f, -Deep * 0.42f);

        Hard(at, name + " solid", u.solid, 0, true);
        Hard(at, name + " jambs", u.jambs, 0, false);
        // What only stops people and the camera: the layer that eyes, water and the walkable bake's rays pass.
        Hard(at, name + " panes", u.panes, 2, false);
        return unit;
    }

    internal static MeshRenderer Drawn(Transform on, string name, Buffers m, Material with)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(on, false);
        go.GetComponent<MeshFilter>().sharedMesh = Store(m, name);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = with;
        return r;
    }

    static void Hard(Transform on, string name, Buffers m, int layer, bool walkable)
    {
        var go = new GameObject(name, typeof(MeshCollider)) { layer = layer };
        go.transform.SetParent(on, false);
        go.GetComponent<MeshCollider>().sharedMesh = Store(m, name);
        if (!walkable) go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
    }

    static Mesh Store(Buffers m, string name)
    {
        string path = Folder + "/Row " + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        var mesh = m.ToMesh(name);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ------------------------------------------------------------------ what it is painted with

    /// <summary>Noise that meets itself at the texture's edges.</summary>
    internal static float Noise(float x, float y, int cells)
    {
        float Point(int i, int j)
        {
            uint h = (uint)((i % cells + cells) % cells * 374761393 + (j % cells + cells) % cells * 668265263 + cells * 971);
            h = (h ^ h >> 13) * 1274126177u;
            return ((h ^ h >> 16) & 0xffff) / 65535f;
        }
        x *= cells; y *= cells;
        int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
        float u = x - a, v = y - b;
        u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
        return Mathf.Lerp(Mathf.Lerp(Point(a, b), Point(a + 1, b), u), Mathf.Lerp(Point(a, b + 1), Point(a + 1, b + 1), u), v);
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    static Material Sheet()
    {
        const int wide = 1024, high = 512;
        var tex = new Texture2D(wide, high, TextureFormat.RGB24, false);
        for (int py = 0; py < high; py++)
            for (int px = 0; px < wide; px++)
            {
                float x = (px + 0.5f) / wide, y = (py + 0.5f) / high;
                int column = (int)(x * Columns);
                float u = Mathf.Clamp01((x * Columns - column - 0.03f) / 0.94f), up = u * Up, along = y * Turn;
                // The sheet is 22 m of wall one way and 1.6 m the other: stretched, so that a stain is as wide as it is high.
                float w = x * 14f, grain = Noise(w, y, 64) * 0.4f + Noise(w, y, 16) * 0.35f + Noise(w, y, 4) * 0.25f, light = 0.84f + grain * 0.24f;
                Color c;
                switch (column)
                {
                    case Paint:
                        // Two colours, as nearly every paupahan has it: the darker one to hip height, scuffed and splashed below.
                        float line = 1.02f + (Noise(w, y, 16) - 0.5f) * 0.02f;
                        c = up < line ? Hex("7E9C93") : Hex("D9CFB4");
                        if (Mathf.Abs(up - line) < 0.02f) light *= 0.8f;
                        light *= Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(up * 2.6f + (Noise(w, y, 6) - 0.4f)));                                   // splashed from the ground
                        light *= 1f - 0.22f * Mathf.Clamp01((Noise(x, y, 32) - 0.62f) * 4f) * Mathf.Clamp01((up - 1.6f) * 1.2f);           // streaks from the eave
                        break;
                    case Plaster:
                        c = Hex("CFC8B6");
                        light *= Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(up * 3f + (Noise(w, y, 5) - 0.5f) * 0.6f));
                        break;
                    case Blocks:
                    {
                        float row = up / 0.2f, v = row - Mathf.Floor(row), t = along / 0.4f + (Mathf.FloorToInt(row) % 2) * 0.5f, b = t - Mathf.Floor(t);
                        c = Hex("A9A498");
                        light *= v < 0.09f || b < 0.045f ? 0.7f : 0.94f + 0.12f * Noise(Mathf.Floor(t) * 0.27f, Mathf.Floor(row) * 0.21f, 16);
                        break;
                    }
                    case Tin:
                        // Corrugations across the sheet, rust running down them.
                        c = Color.Lerp(Hex("8F9796"), Hex("7B5442"), Mathf.Clamp01((Noise(w, y, 4) * 0.6f + Noise(w, y, 24) * 0.4f - 0.5f) * 4f));
                        light *= 0.8f + 0.2f * Mathf.Sin(up / 0.076f * Mathf.PI * 2f);
                        break;
                    case Board:
                        c = Hex("B7AE98");
                        light *= Mathf.Repeat(along, 0.8f) < 0.012f || Mathf.Repeat(up, 1.4f) < 0.014f ? 0.6f : 1f;
                        break;
                    case Cement:
                        // Linoleum in squares, worn through where people walk.
                        c = (Mathf.FloorToInt(up / 0.35f) + Mathf.FloorToInt(along / 0.4f)) % 2 == 0 ? Hex("A79A84") : Hex("8C8070");
                        c = Color.Lerp(c, Hex("8E8A80"), Mathf.Clamp01((Noise(w, y, 3) - 0.55f) * 5f));
                        break;
                    default:
                        c = Hex(Plains[Mathf.Min(15, (int)(y * 16f))]);
                        light = 0.95f + grain * 0.1f;
                        break;
                }
                tex.SetPixel(px, py, new Color(Mathf.Clamp(c.r * light, 0.1f, 0.85f), Mathf.Clamp(c.g * light, 0.1f, 0.85f), Mathf.Clamp(c.b * light, 0.1f, 0.85f)));
            }
        var m = Painted("Row", tex, "Bayanihan/Surface");
        m.SetFloat("_Smoothness", 0.12f);
        return m;
    }

    /// <summary>
    /// The one charred material of the mission: on the left half a tongue of soot, black at the opening it came out of and ragged
    /// above; on the right, smoked paint, and the smoke's edge on the wall next door. Laid over a wall and faded in as it burns.
    /// </summary>
    internal static Material Soot()
    {
        const int wide = 512, high = 256;
        var tex = new Texture2D(wide, high, TextureFormat.RGBA32, false);
        for (int py = 0; py < high; py++)
            for (int px = 0; px < wide; px++)
            {
                float x = (px + 0.5f) / wide, y = (py + 0.5f) / high;
                float n = Noise(x, y, 64) * 0.25f + Noise(x, y, 24) * 0.4f + Noise(x, y, 8) * 0.35f, a;
                if (x < 0.5f)
                {
                    float across = Mathf.Abs(x * 4f - 1f), fingers = Noise(x * 1.2f, y * 0.25f, 40);
                    float reach = 1.05f - 0.35f * across + (fingers - 0.5f) * 0.9f;
                    a = Mathf.Clamp01((reach - y) * 2.6f) * Mathf.Clamp01((1.02f - across + (n - 0.5f) * 0.5f) * 2f) * Mathf.Clamp01((1f - across) * 6f) * Mathf.Clamp01(y * 7f) * Mathf.Lerp(0.96f, 0.72f, y);
                }
                else if (x < SpillU)
                {
                    // Smoked darker towards the eave, in streaks: patches would show that the picture is mirrored.
                    float metres = Mathf.Max(0f, x - SmokedU) / (SpillU - 0.02f - SmokedU) * SmokedLong, w = metres / Wide, inside = Mathf.Clamp01(metres / Fade);
                    float blister = Mathf.Clamp01((Noise(w, y * 0.06f, 40) * 0.6f + Noise(w, y * 0.12f, 90) * 0.4f - 0.5f + y * 0.15f) * 2.5f);
                    a = Mathf.Clamp01(blister * 0.34f + y * y * 0.62f + 0.06f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inside + (n - 0.5f) * 2f * inside * (1f - inside)));
                }
                else
                {
                    // As dark at the boundary as the burnt wall is tinted there, so that no line shows between the two.
                    float away = Mathf.Clamp01((x - SpillU - 0.02f) / (0.97f - SpillU));
                    a = 0.45f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(away / Mathf.Lerp(0.6f, 1f, Noise(0.3f, y, 9)) + (n - 0.5f) * away * (1f - away))));
                }
                a *= Mathf.Clamp01(x * 80f) * Mathf.Clamp01((1f - x) * 80f);
                float dark = Mathf.Lerp(0.05f, 0.13f, n);
                tex.SetPixel(px, py, new Color(dark * 1.12f, dark, dark * 0.92f, a));
            }
        var m = Painted("Soot", tex, "Universal Render Pipeline/Simple Lit");
        SeeThrough(m);
        return m;
    }

    /// <summary>Laid over what is under it, by its texture's alpha.</summary>
    internal static void SeeThrough(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_ZWrite", 0f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_SrcBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_DstBlendAlpha", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_SPECGLOSSMAP");
        m.DisableKeyword("_SPECULAR_COLOR");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetFloat("_QueueOffset", 4f);         // or the shader's own inspector puts it back to 3000
        m.renderQueue = 3004;
        EditorUtility.SetDirty(m);
    }

    internal static Material Painted(string name, Texture2D tex, string shader)
    {
        string map = Folder + "/" + name + ".png", path = Folder + "/" + name + ".mat";
        File.WriteAllBytes(map, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(map);
        var import = (TextureImporter)AssetImporter.GetAtPath(map);
        import.wrapMode = TextureWrapMode.Repeat;
        import.alphaIsTransparency = name != "Row";
        import.SaveAndReimport();
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
        m.shader = Shader.Find(shader);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(map));
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }
}
