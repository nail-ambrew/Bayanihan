using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Shape = RuinCutter.Shape;
using Room = RuinCutter.Room;
using Break = RuinCutter.Break;
using Corner = RuinCutter.Corner;
using Face = RuinCutter.Face;
using Fall = RuinKitBuilder.Fall;
using Work = RuinKitBuilder.Work;

/// <summary>
/// Makes the burnt houses of Fire Mission 1 out of the houses that stand near the row: Bayanihan > Fire > Build Burnt Kit. The cutting
/// and saving are the ruin kit's (<see cref="RuinCutter"/>, <see cref="RuinKitBuilder"/>); here is what a fire does instead of an
/// earthquake. Grades as in <see cref="FireRoute.Houses"/>: 2 scorched, 3 half burnt, 4 burnt out. (Sooted, 1, is only another
/// material: <see cref="FireHouses"/>.) Each is made for one side towards the fire and one way of the wind, so that its marks agree
/// with where it stands. The same every time, and safe to run again: it rewrites the same assets.
/// </summary>
public static class BurntKitBuilder
{
    public const string Folder = "Assets/Prefabs/Burnt";
    const string Generated = "Assets/Generated/Burnt";
    /// <summary>The one material of everything that burned: charred walls and timber, soot, blistered paint, water stains.</summary>
    public const string CharredPath = Generated + "/Charred.mat";

    /// <summary>The most triangles for a burnt row house, a burnt street model, and for what lies loose in it.</summary>
    // Half as much again as the ruin kit's row houses: a shack that shows its room and its stilts needs it, and each stands once.
    public const int RowTriangles = 1800, StreetTriangles = 6000, LooseTriangles = RuinKitBuilder.RubbleTriangles;

    /// <summary>One finished burnt house. The two directions are in its own frame.</summary>
    public sealed class Burnt
    {
        public GameObject prefab, source;
        public int grade;
        /// <summary>The side that faced the fire.</summary>
        public Vector3 hot;
        /// <summary>Which way along its front the wind blew: 1 = its own right (+x), -1 = its left.</summary>
        public float wind;
    }

    /// <summary>One house to burn. Its <see cref="RuinKitBuilder.Source.first"/> says what a half burnt one has lost.</summary>
    internal struct Kind
    {
        public RuinKitBuilder.Source from;
        public int grade;
        public char hot;            // F front, B back, L -x, R +x
        public float wind;
        public string Name => "Burnt_G" + grade + "_" + from.label + "_" + hot;
        public Vector3 Hot => hot == 'F' ? Vector3.forward : hot == 'B' ? Vector3.back : hot == 'L' ? Vector3.left : Vector3.right;
    }

    static Kind Row(int grade, string name, char hot, float wind, float masonry = 99f, Fall lost = Fall.Corner) =>
        new Kind { from = RuinKitBuilder.Row(name, masonry, lost, lost, default), grade = grade, hot = hot, wind = wind };

    static Kind Street(string name, char hot, float wind) => new Kind { from = RuinKitBuilder.Street(name, 99f, Fall.Corner, Fall.Corner, default), grade = 2, hot = hot, wind = wind };

    // The breeze blows along the street to the east. That is the right of a house on the south side, and the left of one across from it.
    const float South = 1f, North = -1f;

    /// <summary>The houses that stand near the row, and how each of them met the fire. Masonry 0 = a shack of posts, sheets and boards.</summary>
    internal static readonly Kind[] Kinds =
    {
        // Behind the alley: these went in the first minutes.
        Row(4, "TinShack_A", 'F', South, 0f), Row(4, "TarpShack_Q", 'F', South, 0f), Row(4, "TinShack_P", 'F', South, 0f), Row(4, "TarpShack_B", 'L', South, 0f),
        Row(4, "SariSari_S", 'F', South), Row(4, "SariSari_T", 'F', South),
        // Downwind of them, and the second line behind.
        Row(3, "TinShack_M", 'L', South, 0f), Row(3, "SariSari_Q", 'L', South, 99f, Fall.Roof), Row(3, "TarpShack_T", 'L', South), Row(3, "SariSari_M", 'F', South, 99f, Fall.Roof),
        Row(3, "SariSari_A", 'F', South, 99f, Fall.Front),
        // The row's neighbours, and those who look at it from both sides of the street.
        Street("Street_House_46_White_Parapet_Box", 'R', South), Row(2, "Shanty2F_B", 'L', South), Street("Street_House_14_Timber_Garden_House", 'L', South),
        Row(2, "TinShack_M", 'L', South), Street("Street_House_78_Rose_Wall_House", 'R', South), Street("Street_House_21_Mesh_Gate_Carport_House", 'L', South),
        Row(2, "SariSari_J", 'R', South), Row(2, "SariSari_P", 'F', South),
        Street("Street_House_18_Cream_Carport_House", 'F', North), Street("Street_House_21_Mesh_Gate_Carport_House", 'F', North), Street("Street_House_76_White_Portal_House", 'F', North),
        Street("Street_House_22_Yellow_Gate_House", 'L', North), Street("Street_House_75_Plank_Wall_House", 'R', North),
    };

    // ------------------------------------------------------------------ the kit

    [MenuItem("Bayanihan/Fire/Build Burnt Kit")]
    static void BuildMenu() => Debug.Log("BurntKitBuilder: " + BuildAll());

    [MenuItem("Bayanihan/Fire/Build Burnt Kit", true)]
    static bool BuildValidate() => !Application.isPlaying;

    /// <summary>Makes the whole kit. The answer says what each house costs to draw, and what is wrong with it if anything is.</summary>
    public static string BuildAll()
    {
        PlaceholderBaker.EnsureFolder(Folder);
        PlaceholderBaker.EnsureFolder(Generated);
        var charred = Charred();
        var log = new List<string>();
        int made = 0;
        foreach (var kind in Kinds)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(kind.from.path);
            if (prefab == null) { log.Add("!! " + kind.from.path + " is missing: it is not in the burnt kit."); continue; }
            var house = RuinKitBuilder.ShapeOf(prefab, out var materials);
            var burnt = Make(house, kind);
            int body = RuinCutter.Triangles(burnt.house);
            // Counted by this kit's own limits, which are not the ruin kit's.
            log.Add(RuinKitBuilder.Save(kind.Name, burnt, materials, charred, true, Folder, Generated) + (body > (kind.from.Street ? StreetTriangles : RowTriangles) ? " !! OVER BUDGET" : ""));
            made++;
        }
        AssetDatabase.SaveAssets();
        return made + " burnt houses in " + Folder + ".\n" + string.Join("\n", log);
    }

    /// <summary>Every burnt house of the kit that has been built.</summary>
    public static List<Burnt> All()
    {
        var all = new List<Burnt>();
        foreach (var kind in Kinds)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(kind.from.path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + kind.Name + ".prefab");
            if (source != null && prefab != null) all.Add(new Burnt { prefab = prefab, source = source, grade = kind.grade, hot = kind.Hot, wind = kind.wind });
        }
        return all;
    }

    // ------------------------------------------------------------------ what the fire does to a house

    /// <summary>Burns a house. Pure geometry: the same house and kind always give the same result.</summary>
    internal static RuinKitBuilder.Made Make(Shape source, Kind kind)
    {
        // A cut that just grazes an edge can leave a sliver open: then it is made again, a little differently.
        var made = Make(source, kind, 0);
        for (int again = 1; again < 6 && made.house.unfilled > 0; again++) made = Make(source, kind, again);
        return made;
    }

    static RuinKitBuilder.Made Make(Shape source, Kind kind, int again)
    {
        int seed = kind.grade * 101 + again;
        foreach (char c in kind.Name) seed = (seed * 31 + c) & 0xffffff;         // string.GetHashCode changes from run to run
        var w = new Work { from = kind.from, house = source.Copy(), rooms = RuinCutter.Rooms(source), box = source.Bounds, random = new System.Random(seed) };
        if (w.rooms.Count == 0) w.rooms.Add(new Room { min = w.box.min, max = w.box.max });
        // Worst towards the fire; where that is the front or the back, downwind.
        w.side = kind.hot == 'R' ? 1f : kind.hot == 'L' ? -1f : kind.wind;
        var made = new RuinKitBuilder.Made { fell = kind.Hot };
        if (kind.grade == 2) Scorched(w, kind);
        else if (kind.grade == 3) HalfBurnt(w, kind, made);
        else BurntOut(w, kind, made);
        made.house = w.house;
        Atlas(made.house);
        Atlas(made.rubble);
        return made;
    }

    /// <summary>The cutter counts the texture's columns in quarters; this kit's sheet has eight of them, the cutter's four first.</summary>
    static void Atlas(Shape s)
    {
        for (int i = 0; i < s.faces.Count; i++)
        {
            var f = s.faces[i];
            if (f.material != RuinCutter.Concrete) continue;
            f.a.uv.x *= 0.5f; f.b.uv.x *= 0.5f; f.c.uv.x *= 0.5f;
            s.faces[i] = f;
        }
    }

    /// <summary>Grade 2. The house stands; heat and smoke have been over the side that looks at the fire.</summary>
    static void Scorched(Work w, Kind kind)
    {
        var whole = w.house.Copy();             // to look for the walls on, without what is being added
        var openings = RuinCutter.Openings(whole, w.rooms).Where(o => Vector3.Dot(o.outward, kind.Hot) > -0.5f).OrderByDescending(o => Vector3.Dot(o.outward, kind.Hot)).ToList();
        var marks = new Shape();
        float low = w.rooms[0].min.y, high = w.rooms[w.rooms.Count - 1].max.y, wide = Mathf.Abs(Vector3.Dot(w.rooms[0].Size, kind.Hot));
        Vector3 middle = w.rooms[0].Middle;
        // A carport or a porch can stand well out in front of the rooms: from the outermost wall of any size.
        float face = whole.faces.Where(f => f.Cross.magnitude > 0.2f && Vector3.Dot(f.Cross.normalized, kind.Hot) > 0.95f).GroupBy(f => Mathf.Round(Vector3.Dot(f.Middle, kind.Hot) * 5f))
                          .Where(g => g.Sum(f => f.Cross.magnitude) > 4f).Select(g => g.Key / 5f).DefaultIfEmpty(Edge(w, kind.Hot)).Max();
        // Darkest under the eaves of the hot side, fading as it goes round the corners, and further along the way the wind went.
        float Heat(Vector3 p) => 0.27f + 0.6f * (p.y - low) / (high - low) - (face - Vector3.Dot(p, kind.Hot)) / (wide * 0.8f) + 0.12f * kind.wind * (p.x - middle.x) / w.rooms[0].Size.x;
        Film(whole, marks, f => f.Cross.normalized.y < 0.5f && Vector3.Dot(f.Cross.normalized, kind.Hot) > -0.5f, Heat);
        Film(whole, marks, f => f.Cross.normalized.y >= 0.5f && f.Middle.y > high - 0.3f, p => 0.85f - (face - Vector3.Dot(p, kind.Hot)) / (wide * 0.7f));

        int tongues = 0, panes = 0;
        foreach (var o in openings)
        {
            bool faces = Vector3.Dot(o.outward, kind.Hot) > 0.5f;
            if (tongues < 5 && Tongue(w, whole, marks, o, kind.wind, faces ? 1.5f : 0.7f)) tongues++;
            if (faces || panes == 0) if (!o.Door && o.height < 1.5f && panes++ < 3) RuinKitBuilder.Shatter(w, o);
            // Where the crew's water ran down.
            if (faces && !o.Door) Streaks(w, whole, marks, o);
        }
        RuinKitBuilder.SlippedSheet(w, whole);
        w.house.Add(marks);
    }

    /// <summary>Grade 3. The side to the fire or the roof is gone, the rooms show, and what stands is scorched.</summary>
    static void HalfBurnt(Work w, Kind kind, RuinKitBuilder.Made made)
    {
        RuinCutter.Line(w.house, w.rooms);
        Room low = w.rooms[0];
        float height = low.Size.y, wide = Mathf.Abs(Vector3.Dot(low.Size, kind.Hot)), across = low.Size.x + low.Size.z;
        var ground = new Vector3(low.Middle.x, low.min.y, low.Middle.z);
        Vector3 along = Vector3.Cross(Vector3.up, kind.Hot), lee = Vector3.right * kind.wind;
        Break cut = w.from.first switch
        {
            Fall.Roof => Break.Jagged(ground + Vector3.up * height * w.R(0.7f, 0.78f), Vector3.up + kind.Hot * 0.42f + lee * 0.12f, along + kind.Hot * 0.8f, across * 0.85f, 0.2f, w.random),
            Fall.Front => Break.Jagged(ground + Vector3.up * height * 0.4f + kind.Hot * wide * 0.24f, kind.Hot + Vector3.up * 0.5f + lee * 0.3f, along + Vector3.up * 0.6f, (across + height) * 0.6f, 0.2f, w.random),
            _ => Break.Jagged(ground + Vector3.up * height * 0.4f + kind.Hot * wide * 0.1f, kind.Hot + Vector3.up * 0.42f + Vector3.forward * 0.25f, along + Vector3.up * 0.5f, (across + height) * 0.7f, 0.2f, w.random),
        };
        // The floor and what carries it stay: fire goes up.
        var on = w.house.Copy();
        bool Under(Face f) { var p = on.parts[f.part]; return p.Size != Vector3.zero && p.max.y < low.min.y + 0.14f; }
        var under = w.house.Copy();
        under.faces.RemoveAll(f => !Under(f));
        w.house.faces.RemoveAll(Under);
        w.house = RuinCutter.Cut(w.house, cut);
        w.house.Add(under);

        // Burnt through near the break, blistered further off.
        // Every other step of the break is enough for that line, and half the triangles.
        float[] Half(float[] of) => of.Where((_, i) => i % 4 < 2).ToArray();
        var line = new Break(cut.point - cut.away * 0.5f, cut.away, cut.along, Half(cut.at), Half(cut.reach));
        var (sound, gone) = Part(w.house, line);
        Blacken(gone, low, w.random);
        BlackenInside(sound, low, w.random);
        float Heat(Vector3 p) => 0.8f + Vector3.Dot(p - line.point, line.away) / 1.9f;
        // The things about the house, up to where the paint is still whole.
        Blacken(sound, low, w.random, f => { var p = sound.parts[f.part]; return Small(p) && Heat((p.min + p.max) * 0.5f) > 0.3f; });
        var marks = new Shape();
        Film(sound, marks, _ => true, Heat);
        int tongues = 0;
        foreach (var o in RuinCutter.Openings(sound, w.rooms)) if (tongues < 3 && Tongue(w, sound, marks, o, kind.wind, 1.2f)) tongues++;
        w.house = sound;
        w.house.Add(gone);

        RuinKitBuilder.Furnish(w, low, cut);
        // What held the roof: ribs that end in the air.
        for (int i = 0; i < 4; i++)
        {
            Vector3 at = ground + Vector3.up * (height - 0.07f) + along * (i - 1.5f) * 0.27f * Mathf.Abs(Vector3.Dot(low.Size, along));
            float from = -0.45f * wide, to = from;
            while (to < wide * 0.5f && cut.Past(at + kind.Hot * (to + 0.1f)) < 0f) to += 0.1f;
            if (to - from > 0.3f) Timber(w, w.house, at + kind.Hot * from, at + kind.Hot * Mathf.Min(to + w.R(0.35f, 0.9f), wide * 0.5f) + Vector3.down * w.R(0.05f, 0.25f), 0.075f);
        }
        w.house.Add(marks);

        Vector3 heap = ground + kind.Hot * wide * 0.22f;
        Ash(w, made.rubble, heap, low.Size.x * 0.36f, low.Size.z * 0.3f, 0.3f);
        Fallen(w, made.rubble, low, heap, 2, 5);
        made.smoulder = heap + Vector3.up * 0.3f;
    }

    /// <summary>Grade 4. A shack is posts, a few twisted sheets and ash; a house of block is black walls round a roof that fell in.</summary>
    static void BurntOut(Work w, Kind kind, RuinKitBuilder.Made made)
    {
        bool shack = w.from.masonry < 0.5f;
        var doors = shack ? new List<RuinCutter.Opening>() : RuinCutter.Openings(w.house, w.rooms);
        RuinCutter.Line(w.house, w.rooms);
        Room low = w.rooms[0];
        float floor = low.min.y, height = low.Size.y;
        var ground = new Vector3(low.Middle.x, floor, low.Middle.z);
        // Lowest where the fire came from. The roof, and an awning, a sign or a pot in front of the house, are gone altogether.
        float left = height * (shack ? w.R(0.24f, 0.32f) : w.R(0.8f, 0.86f));
        var cut = Break.Jagged(ground + Vector3.up * left, Vector3.up + kind.Hot * (shack ? 0.12f : 0.16f), new Vector3(1f, 0f, 0.8f), (low.Size.x + low.Size.z) * 0.85f, shack ? 0.3f : 0.2f, w.random);
        w.house.faces.RemoveAll(f => { var p = w.house.parts[f.part]; return !p.body && p.Size != Vector3.zero && ((p.min.z > w.Front - 0.02f && p.Size.z < 1.6f) || p.min.y > floor + height * 0.7f); });
        w.house = RuinCutter.Cut(w.house, cut);
        Blacken(w.house, low, w.random);
        // Doors and windows are holes into the dark.
        foreach (var o in doors)
        {
            var on = o.middle + o.outward * (Edge(w, o.outward) - Vector3.Dot(o.middle, o.outward) + Lift);
            Vector3 half = o.Right * o.width * 0.5f, up = Vector3.up * Mathf.Min(o.height * 0.5f, floor + left - 0.2f - o.middle.y);
            if (up.y > 0.15f) Quad(w.house, new[] { on - half - Vector3.up * o.height * 0.5f, on - half + up, on + half + up, on + half - Vector3.up * o.height * 0.5f }, o.outward, Enumerable.Repeat(RuinCutter.Uv(RuinCutter.Dark), 4).ToArray());
        }

        // The posts still stand, some shorter than others.
        var posts = new List<Vector3>();
        float x0 = low.min.x + 0.06f, x1 = low.max.x - 0.06f, z0 = low.min.z + 0.06f, z1 = low.max.z - 0.06f;
        if (shack)
        {
            foreach (var (x, z) in new[] { (x0, z0), ((x0 + x1) * 0.5f, z0), (x1, z0), (x1, (z0 + z1) * 0.5f), (x1, z1), ((x0 + x1) * 0.5f, z1), (x0, z1), (x0, (z0 + z1) * 0.5f) })
            {
                bool near = Vector3.Dot(new Vector3(x, 0f, z) - ground, kind.Hot) > 0.3f;
                var foot = new Vector3(x, floor - 0.02f, z);
                Vector3 top = foot + new Vector3(w.R(-0.1f, 0.1f), height * (near ? w.R(0.5f, 0.98f) : w.R(0.86f, 1f)), w.R(-0.1f, 0.1f));
                Timber(w, w.house, foot, top, near ? 0.085f : 0.1f);
                posts.Add(top);
            }
            // What is left of the plate on top of them, between the two that stand highest side by side.
            for (int i = 0; i < posts.Count; i++)
            {
                Vector3 a = posts[i], b = posts[(i + 1) % posts.Count];
                if (Mathf.Abs(a.y - b.y) < 0.28f && Mathf.Min(a.y, b.y) > floor + height * 0.8f) Timber(w, w.house, a, b, 0.07f);
            }
        }
        // Rafters, one end on the wall and the other in the ash.
        for (int i = 0; i < 4; i++)
        {
            float x = Mathf.Lerp(x0, x1, 0.14f + 0.24f * i);
            float back = shack ? height * w.R(0.75f, 0.9f) : left - 0.1f;
            bool whole = !shack && i % 3 == 0;                 // one still spans the walls
            Timber(w, w.house, new Vector3(x, floor + back, z0), whole ? new Vector3(x + 0.1f, floor + left - 0.32f, z1) : new Vector3(x + w.R(-0.3f, 0.3f), floor + 0.16f, Mathf.Lerp(z0, z1, w.R(0.55f, 0.9f))), 0.075f);
        }
        // Sheets of the roof: one hangs over the back wall, one leans, the others lie where they fell.
        Sheet(w, w.house, new Vector3(Mathf.Lerp(x0, x1, 0.5f - 0.22f * w.side), floor + (shack ? height * 0.62f : left - 0.42f), z0 + 0.62f), 0.8f, 1.7f, Turn(shack ? 48f : 34f, w.R(-9f, 9f), w.R(-8f, 8f)), 0.13f);
        Sheet(w, w.house, new Vector3(w.side > 0f ? x1 - 0.42f : x0 + 0.42f, floor + 0.55f, Mathf.Lerp(z0, z1, 0.6f)), 0.8f, 1.25f, Turn(0f, 90f * w.side, 0f) * Turn(-56f, 0f, w.R(-10f, 10f)), 0.1f);

        Vector3 heap = ground + kind.Hot * 0.12f * Mathf.Abs(Vector3.Dot(low.Size, kind.Hot)) + Vector3.right * kind.wind * 0.25f;
        Ash(w, made.rubble, heap, low.Size.x * 0.42f, low.Size.z * 0.4f, 0.42f);
        Fallen(w, made.rubble, low, heap, 3, 6);
        // A few black shapes that were somebody's things.
        RuinCutter.Box(made.rubble, new Vector3(w.side > 0f ? x0 + 0.5f : x1 - 0.5f, floor + 0.42f, z0 + 0.4f), new Vector3(0.62f, 0.8f, 0.5f), RuinCutter.Turned(Vector3.up, w.R(-8f, 8f)), 0, RuinCutter.Dark, false, w.random);
        RuinCutter.Box(made.rubble, new Vector3(w.side > 0f ? x0 + 1.25f : x1 - 1.25f, floor + 0.24f, z0 + 0.42f), new Vector3(0.5f, 0.45f, 0.5f), RuinCutter.Turned(Vector3.up, w.R(-20f, 20f)), 0, RuinCutter.Metal, false, w.random);
        made.smoulder = heap + Vector3.up * 0.42f;
    }

    static float Edge(Work w, Vector3 way) => Mathf.Max(Vector3.Dot(w.rooms[0].min, way), Vector3.Dot(w.rooms[0].max, way));

    // ------------------------------------------------------------------ black walls

    /// <summary>
    /// Two halves of a shape along an uneven surface, what lies past it second. Nothing is filled: both stay where they are. What
    /// is small goes to one side whole.
    /// </summary>
    static (Shape near, Shape past) Part(Shape s, Break at)
    {
        Shape Of(System.Func<RuinCutter.Part, bool> which)
        {
            var some = s.Copy();
            some.faces.RemoveAll(f => !which(s.parts[f.part]));
            return some;
        }
        Shape near = Of(p => Small(p) && at.Past((p.min + p.max) * 0.5f) <= 0f), past = Of(p => Small(p) && at.Past((p.min + p.max) * 0.5f) > 0f), large = Of(p => !Small(p));
        // As shells, or every solid would get a face inside it that nobody sees.
        for (int i = 0; i < large.parts.Count; i++) large.parts[i] = new RuinCutter.Part { body = large.parts[i].body, min = large.parts[i].min, max = large.parts[i].max };
        near.Add(RuinCutter.Cut(large, at));
        past.Add(RuinCutter.Cut(large, at.Other()));
        return (near, past);
    }

    /// <summary>A pot, a bar, a post: what is all black or not at all.</summary>
    static bool Small(RuinCutter.Part p) => p.Size != Vector3.zero && (Mathf.Max(p.Size.x, Mathf.Max(p.Size.y, p.Size.z)) <= 1.3f || (p.Size.x < 0.2f && p.Size.z < 0.2f));

    /// <summary>Everything of the house's own colours turned to char, sheet or ash.</summary>
    static void Blacken(Shape s, Room room, System.Random random, System.Func<Face, bool> which = null)
    {
        var swatch = new Dictionary<int, int>();
        for (int i = 0; i < s.faces.Count; i++)
        {
            var f = s.faces[i];
            if (f.material < 0 || (which != null && !which(f))) continue;
            Vector3 n = f.Cross.normalized, size = s.parts[f.part].Size;
            bool large = size == Vector3.zero || Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 1f;
            if (!large || (Mathf.Min(size.x, size.z) < 0.16f && size.y > 1f && Mathf.Max(size.x, size.z) < 0.3f))
            {
                if (!swatch.TryGetValue(f.part, out int colour)) swatch[f.part] = colour = new[] { RuinCutter.Dark, RuinCutter.DarkWood, RuinCutter.Metal }[random.Next(3)];
                f.a.uv = f.b.uv = f.c.uv = RuinCutter.Uv(colour);
            }
            else if (Mathf.Abs(n.y) > 0.5f)
            {
                bool roof = f.Middle.y > room.min.y + 1.4f;
                Vector2 On(Vector3 p) => roof ? RuinCutter.Uv(Tin, (p.z - room.min.z) / Mathf.Max(room.Size.z, 1f), p.x) : RuinCutter.Uv(RuinCutter.Cloth);
                f.a.uv = On(f.a.p); f.b.uv = On(f.b.p); f.c.uv = On(f.c.p);
            }
            else
            {
                Vector3 along = Vector3.Cross(Vector3.up, n).normalized;
                Vector2 On(Vector3 p) => RuinCutter.Uv(RuinCutter.Blocks, (p.y - room.min.y) / Mathf.Max(room.Size.y, 1f), Vector3.Dot(p, along));
                f.a.uv = On(f.a.p); f.b.uv = On(f.b.p); f.c.uv = On(f.c.p);
            }
            f.material = RuinCutter.Concrete;
            s.faces[i] = f;
        }
    }

    /// <summary>The inner faces of a shack made of panels, which has no lining: they looked at the fire too.</summary>
    static void BlackenInside(Shape s, Room room, System.Random random) => Blacken(s, room, random, f =>
    {
        Vector3 m = f.Middle, n = f.Cross.normalized;
        return !room.lined && m.x > room.min.x - 0.12f && m.x < room.max.x + 0.12f && m.z > room.min.z - 0.12f && m.z < room.max.z + 0.12f && m.y < room.max.y + 0.6f && Vector3.Dot(room.Middle - m, n) > 0.25f;
    });

    // ------------------------------------------------------------------ marks

    // The kit's own columns, after the cutter's four: burnt sheet, soot that fades out, and tongues of soot over streaks (two wide).
    const int Tin = 4, Soot = 5, Tongues = 6;
    const float Lift = 0.014f;

    /// <summary>
    /// Soot over the larger faces of a house: a skin a finger off them, as dark as <paramref name="heat"/> says at each corner (0 = none,
    /// 1 = black). Give it a function that changes evenly, or neighbouring triangles will not meet in the same shade.
    /// </summary>
    static void Film(Shape from, Shape into, System.Func<Face, bool> which, System.Func<Vector3, float> heat)
    {
        int part = into.NewPart(false);
        var spare = new List<Corner>();
        foreach (var f in from.faces)
        {
            if (f.material < 0 || f.Cross.magnitude < 0.004f || Small(from.parts[f.part]) || !which(f)) continue;
            Vector3 n = f.Cross.normalized, along = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
            // The part that is sooted at all, and of that the part that is wholly black: between them the shade runs straight.
            foreach (bool black in new[] { false, true })
            {
                var p = new List<Corner> { f.a, f.b, f.c };
                if (heat(f.a.p) <= 0f || heat(f.b.p) <= 0f || heat(f.c.p) <= 0f) RuinCutter.Clip(p, spare, q => 0.02f - heat(q), out _, out _);
                RuinCutter.Clip(p, spare, q => black ? 1f - heat(q) : heat(q) - 1f, out _, out _);
                for (int i = 0; i < p.Count; i++)
                {
                    var c = p[i];
                    c.uv = RuinCutter.Uv(Soot, black ? 1f : heat(c.p), Vector3.Dot(c.p, along));
                    c.p += n * Lift;
                    p[i] = c;
                }
                for (int i = 1; i + 1 < p.Count; i++) into.faces.Add(new Face { a = p[0], b = p[i], c = p[i + 1], material = RuinCutter.Concrete, part = part });
            }
        }
    }

    /// <summary>A tongue of soot over a window or a door, leaning with the wind, as high as there is wall over it.</summary>
    static bool Tongue(Work w, Shape house, Shape into, RuinCutter.Opening o, float wind, float most)
    {
        Vector3 head = o.middle + Vector3.up * (o.height * 0.5f + 0.06f);
        if (!RuinKitBuilder.WallBeside(house, o, head, out float depth)) return false;
        float up = 0f;
        while (up < most && RuinKitBuilder.OnWall(house, head + Vector3.up * (up + 0.08f), o.outward, depth, out _)) up += 0.08f;
        if (up < 0.2f) return false;
        up += 0.05f;
        Vector3 on = head - Vector3.up * 0.14f + o.outward * (depth - Vector3.Dot(head, o.outward) + Lift * 1.7f);
        float half = o.width * 0.5f, lean = Vector3.Dot(Vector3.right * wind, o.Right) * Mathf.Min(0.4f, up * 0.45f);
        // Not past the corner of the house.
        Room r = w.rooms[0];
        float Held(float x)
        {
            Vector3 p = on + o.Right * x;
            p.x = Mathf.Clamp(p.x, r.min.x, r.max.x);
            p.z = Mathf.Clamp(p.z, r.min.z, r.max.z);
            return Vector3.Dot(p - on, o.Right);
        }
        Vector3 At(float x, float y) => on + o.Right * Held(x) + Vector3.up * y;
        Vector2 Uv(float x, float y) => new Vector2((Tongues + 0.06f + 1.88f * x) * 0.25f, 0.01f + 0.47f * y);
        Quad(into, new[] { At(-half - 0.1f, 0f), At(-half - 0.12f + lean, up + 0.14f), At(half + 0.12f + lean, up + 0.14f), At(half + 0.1f, 0f) }, o.outward, new[] { Uv(0f, 0f), Uv(0f, 1f), Uv(1f, 1f), Uv(1f, 0f) });
        return true;
    }

    /// <summary>Wet soot that ran down the wall under a window.</summary>
    static void Streaks(Work w, Shape house, Shape into, RuinCutter.Opening o)
    {
        Vector3 sill = o.middle - Vector3.up * (o.height * 0.5f + 0.08f);
        if (!RuinKitBuilder.WallBeside(house, o, sill, out float depth)) return;
        float down = Mathf.Min(1.1f, sill.y - w.rooms[0].min.y - 0.05f), half = o.width * 0.5f;
        if (down < 0.3f || !RuinKitBuilder.OnWall(house, sill + Vector3.down * down, o.outward, depth, out _)) return;
        Vector3 on = sill + o.outward * (depth - Vector3.Dot(sill, o.outward) + Lift * 1.7f);
        Vector2 Uv(float x, float y) => new Vector2((Tongues + 0.06f + 1.88f * x) * 0.25f, 0.51f + 0.48f * y);
        Quad(into, new[] { on - o.Right * half + Vector3.down * down, on - o.Right * half, on + o.Right * half, on + o.Right * half + Vector3.down * down }, o.outward, new[] { Uv(0f, 0f), Uv(0f, 1f), Uv(1f, 1f), Uv(1f, 0f) });
    }

    static void Quad(Shape into, Vector3[] p, Vector3 outward, Vector2[] uv) => into.Quad(p[0], p[1], p[2], p[3], outward, uv[0], uv[1], uv[2], uv[3], into.NewPart(false));

    // ------------------------------------------------------------------ what is left lying

    /// <summary>Degrees about x, y and z, in the order of <see cref="Quaternion.Euler(float, float, float)"/>.</summary>
    static Quaternion Turn(float x, float y, float z) => RuinCutter.Turned(Vector3.up, y) * RuinCutter.Turned(Vector3.right, x) * RuinCutter.Turned(Vector3.forward, z);

    /// <summary>A charred post, plate or rafter, eaten thinner towards its far end.</summary>
    static void Timber(Work w, Shape into, Vector3 from, Vector3 to, float thick)
    {
        Vector3 way = to - from;
        if (way.magnitude < 0.1f) return;
        int first = into.faces.Count;
        RuinCutter.Box(into, (from + to) * 0.5f, new Vector3(thick, thick, way.magnitude), Turn(-Mathf.Asin(way.normalized.y) * Mathf.Rad2Deg, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f), 0, w.random.Next(3) == 0 ? RuinCutter.Wood : RuinCutter.DarkWood, true);
        Vector3 axis = way.normalized;
        Vector3 Thin(Vector3 p)
        {
            float t = Vector3.Dot(p - from, axis);
            Vector3 core = from + axis * t;
            return core + (p - core) * Mathf.Lerp(1.05f, 0.6f, t / way.magnitude);
        }
        for (int i = first; i < into.faces.Count; i++)
        {
            var f = into.faces[i];
            f.a.p = Thin(f.a.p); f.b.p = Thin(f.b.p); f.c.p = Thin(f.c.p);
            into.faces[i] = f;
        }
    }

    /// <summary>A roof sheet that buckled in the heat. Both its sides are drawn.</summary>
    static void Sheet(Work w, Shape into, Vector3 at, float wide, float length, Quaternion turn, float buckle)
    {
        const int across = 2, along = 5;
        float phase = w.R(0f, 6f), start = w.R(0f, 1.5f);
        Vector3 P(int i, int j)
        {
            float x = i / (float)across - 0.5f, z = j / (float)along - 0.5f;
            return at + turn * new Vector3(x * wide, Mathf.Sin(z * 7f + phase + x * 2.2f) * buckle + x * z * buckle * 3f, z * length);
        }
        int part = into.NewPart(false);
        Vector2 Uv(int i, int j) => RuinCutter.Uv(Tin, j / (float)along, start + i * wide / across);
        for (int i = 0; i < across; i++)
            for (int j = 0; j < along; j++)
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 n = turn * Vector3.up * side, off = n * 0.004f;
                    into.Quad(P(i, j) + off, P(i, j + 1) + off, P(i + 1, j + 1) + off, P(i + 1, j) + off, n, Uv(i, j), Uv(i, j + 1), Uv(i + 1, j + 1), Uv(i + 1, j), part);
                }
    }

    /// <summary>A low bank of ash, palest on top.</summary>
    static void Ash(Work w, Shape into, Vector3 at, float reachX, float reachZ, float high)
    {
        const int sides = 10;
        int part = into.NewPart(false);
        var top = at + Vector3.up * high;
        Vector3[] Ring(float out_, float up) => Enumerable.Range(0, sides).Select(i =>
        {
            float a = i * 2f * Mathf.PI / sides, r = out_ * w.R(0.82f, 1.05f);
            return at + new Vector3(Mathf.Cos(a) * reachX * r, high * up * w.R(0.8f, 1.2f), Mathf.Sin(a) * reachZ * r);
        }).ToArray();
        // The room's floor lies a little over the ground: the rim goes into it.
        Vector3[] inner = Ring(0.48f, 0.72f), rim = Ring(1f, 0f);
        for (int i = 0; i < sides; i++) rim[i].y = at.y + 0.04f;
        Vector2 pale = RuinCutter.Uv(RuinCutter.Pale), ash = RuinCutter.Uv(RuinCutter.Rubble), dark = RuinCutter.Uv(RuinCutter.Cloth);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Vector2 c = i % 5 == 0 ? pale : ash, d = i % 4 == 1 ? ash : dark;
            into.Triangle(top, inner[i], inner[j], Vector3.up, c, c, c, part);
            into.Quad(inner[i], inner[j], rim[j], rim[i], Vector3.up, d, d, d, d, part);
        }
    }

    /// <summary>Sheets and sticks that lie on the ash, all within the walls: the alleys round a burnt house stay clear.</summary>
    static void Fallen(Work w, Shape into, Room r, Vector3 heap, int sheets, int sticks)
    {
        Vector3 Spot(float up)
        {
            var p = heap + new Vector3(w.R(-0.3f, 0.3f) * r.Size.x, up, w.R(-0.3f, 0.3f) * r.Size.z);
            p.x = Mathf.Clamp(p.x, r.min.x + 0.75f, r.max.x - 0.75f);
            p.z = Mathf.Clamp(p.z, r.min.z + 0.75f, r.max.z - 0.75f);
            return p;
        }
        for (int i = 0; i < sheets; i++) Sheet(w, into, Spot(0.3f + 0.07f * i), 0.75f, w.R(1f, 1.3f), Turn(w.R(-14f, 14f), w.R(0f, 180f), w.R(-12f, 12f)), 0.08f);
        for (int i = 0; i < sticks; i++)
        {
            Vector3 at = Spot(w.R(0.2f, 0.45f)), way = Turn(w.R(-24f, 24f), w.R(0f, 360f), 0f) * Vector3.forward * w.R(0.35f, 0.7f);
            Timber(w, into, at - way, at + way, w.R(0.05f, 0.08f));
        }
    }

    // ------------------------------------------------------------------ the material

    /// <summary>
    /// The one charred material. Its see-through soot is drawn with the solid things, after the walls it lies on (queue 2450), and writes
    /// depth like them: so one material does for both, and it needs no sorting among the smoke.
    /// </summary>
    public static Material Charred()
    {
        PlaceholderBaker.EnsureFolder(Generated);
        const int wide = 1024, high = 512;
        string map = Generated + "/Charred.png";
        var tex = new Texture2D(wide, high, TextureFormat.RGBA32, false);
        tex.SetPixels32(Paint(wide, high));
        File.WriteAllBytes(map, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(map);
        var import = (TextureImporter)AssetImporter.GetAtPath(map);
        import.wrapMode = TextureWrapMode.Repeat;
        import.maxTextureSize = wide;
        import.SaveAndReimport();

        var m = AssetDatabase.LoadAssetAtPath<Material>(CharredPath);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Charred")), CharredPath);
        m.shader = Shader.Find("Bayanihan/Charred");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(map));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.06f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_ZWrite", 1f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// The sheet: eight columns that repeat upwards every <see cref="RuinCutter.Turn"/> metres. The cutter's four in their burnt
    /// colours (broken block, inner plaster, block wall, eight plain ones), roof sheet, and soot from nothing to black; the last two
    /// columns hold a tongue of soot below and streaks above. Charcoal and ash, never orange: that is kept for people.
    /// </summary>
    internal static Color32[] Paint(int wide, int high)
    {
        var plain = new[] { 0x211F1E, 0x57483F, 0x3B3531, 0x2A2624, 0x4B4743, 0x6E6A66, 0x625E58, 0x8A847C };
        var pixels = new Color32[wide * high];
        // Smooth noise that meets itself at every edge of the sheet.
        float Noise(float x, float y, int cellsX, int cellsY)
        {
            float Point(int i, int j)
            {
                uint h = (uint)((i % cellsX + cellsX) % cellsX * 374761393 + (j % cellsY + cellsY) % cellsY * 668265263 + cellsX * 971);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xffff) / 65535f;
            }
            x *= cellsX; y *= cellsY;
            int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
            float u = x - a, v = y - b;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Point(a, b), Point(a + 1, b), u), Mathf.Lerp(Point(a, b + 1), Point(a + 1, b + 1), u), v);
        }
        Color Hex(int c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        for (int py = 0; py < high; py++)
            for (int px = 0; px < wide; px++)
            {
                float x = (px + 0.5f) / wide, y = (py + 0.5f) / high, metres = y * RuinCutter.Turn;
                int column = (int)(x * 8f);
                float u = Mathf.Clamp01((x * 8f - column - 0.06f) / 0.88f);
                float fine = Noise(x, y, 512, 256), some = Noise(x, y, 128, 64), broad = Noise(x, y, 48, 12), grain = fine * 0.4f + some * 0.35f + broad * 0.25f, light = 0.82f + grain * 0.36f, a = 1f;
                Color c;
                if (column >= Tongues)
                {
                    float across = (x * 8f - Tongues) * 0.5f, off = Mathf.Abs(across * 2f - 1f), n = some * 0.45f + broad * 0.55f;
                    if (y < 0.5f)
                    {
                        // Black at the opening it came out of, narrower and ragged above.
                        float t = y * 2f, fingers = Noise(x, y * 0.5f, 88, 4);
                        a = Mathf.Clamp01((1.08f - 0.4f * off + (fingers - 0.5f) * 0.8f - t) * 2.4f) * Mathf.Clamp01((1f - off - t * 0.16f + (n - 0.5f) * 0.42f) * 3.6f) * Mathf.Lerp(0.95f, 0.7f, t);
                        a *= Mathf.Clamp01((1f - t) * 9f) * Mathf.Clamp01((1f - off) * 12f);
                    }
                    else
                    {
                        float t = (1f - y) * 2f, run = Noise(x, 0.3f, 176, 3) * 0.6f + Noise(x, y * 0.4f, 72, 4) * 0.4f;      // from the sill down
                        a = Mathf.Clamp01((run - 0.42f - t * 0.28f) * 4.5f) * 0.62f * Mathf.Clamp01((1f - t) * 5f) * Mathf.Clamp01((1f - off) * 7f) * Mathf.Clamp01(t * 16f);
                    }
                    c = Hex(0x24211F);
                }
                else switch (column)
                {
                    case RuinCutter.Broken:
                    {
                        // Block breaks paler than it chars: the thickness of a wall has to show against the black behind it.
                        float course = metres / 0.2f, v = course - Mathf.Floor(course), wobble = (some - 0.5f) * 0.25f;
                        float hollow = Mathf.Max(Mathf.Abs(u - 0.5f + wobble * 0.5f) / 0.27f, Mathf.Abs(v - 0.52f + wobble) / 0.3f);
                        bool open = Mathf.FloorToInt(course) % 3 != 1 && hollow < 1f;
                        c = Hex(0x645F59);
                        light *= (v < 0.1f ? 0.72f : 1f) * (open ? 0.36f + 0.22f * hollow : 1f);
                        break;
                    }
                    case RuinCutter.Plaster:
                        // Smoke hung under the ceiling; low down, and where it burned hottest, the plaster is bare and pale again.
                        c = Color.Lerp(Hex(0x67615A), Hex(0x262322), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.06f) * 1.7f + (broad - 0.5f) * 0.9f)));
                        c = Color.Lerp(c, Hex(0x8E877D), Mathf.Clamp01((Noise(x, y, 40, 9) - 0.7f) * 4f) * (1f - u) * 0.8f);
                        break;
                    case RuinCutter.Blocks:
                    {
                        float row = u * 11f, up = row - Mathf.Floor(row), along = metres / 0.4f + Mathf.FloorToInt(row) % 2 * 0.5f, block = along - Mathf.Floor(along);
                        c = Color.Lerp(Hex(0x6C665F), Hex(0x2A2725), Mathf.Clamp01(u * 1.15f + (broad - 0.45f) * 1.1f));
                        light *= up < 0.12f || block < 0.05f ? 0.72f : 0.92f + 0.16f * Noise(Mathf.Floor(along) * 0.37f, Mathf.Floor(row) * 0.21f, 16, 16);
                        break;
                    }
                    case Tin:
                        // Paint gone, blue-grey metal scaled with black and a dull brown rust, corrugated along its length.
                        c = Color.Lerp(Hex(0x76736F), Hex(0x33302E), Mathf.Clamp01((broad * 0.6f + some * 0.4f - 0.42f) * 4f));
                        c = Color.Lerp(c, Hex(0x5C4A40), Mathf.Clamp01((Noise(x, y, 64, 10) - 0.6f) * 5f) * 0.8f);
                        light *= 0.84f + 0.2f * Mathf.Sin(y * 21f * Mathf.PI * 2f);
                        break;
                    case Soot:
                        c = Color.Lerp(Hex(0x211E1D), Hex(0x2B2826), some);
                        light = 1f;
                        // Paint blisters in spots before it goes: ragged where it is thin, closed where it is thick.
                        a = Mathf.Clamp01((u * 1.2f + (some * 0.35f + broad * 0.65f - 0.5f) * 0.8f - 0.14f) * 1.35f) * Mathf.Clamp01(u * 6f) * 0.94f;
                        break;
                    default:
                        c = Hex(plain[Mathf.Min(7, (int)(y * 8f))]);
                        light = 0.93f + grain * 0.14f;
                        break;
                }
                byte Channel(float v) => (byte)Mathf.Clamp(v * light * 255f, 22f, 217f);
                pixels[py * wide + px] = new Color32(Channel(c.r), Channel(c.g), Channel(c.b), (byte)(Mathf.Clamp01(a) * 255f));
            }
        return pixels;
    }
}
