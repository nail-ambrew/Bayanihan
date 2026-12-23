using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What makes a street of the Mabuhay map read as a street, on the finished map (the last step of the build, and
/// Bayanihan > Roads > Dress Roadsides on its own). Nothing that stands is moved:
/// <list type="bullet">
/// <item>a wall wherever a road has no building beside it, and across the gaps between houses, so the way is the road:
/// hollow blocks or a patchwork of old roofing sheets;</item>
/// <item>a gutter, a painted kerb and a raised sidewalk along both sides, with drain covers, some broken or gone;</item>
/// <item>more poles, low cable bundles from pole to pole, and lines to the houses.</item>
/// </list>
/// The boat and a swimmer must still get to everybody, the hall and the lots, about as directly as before: a wall in the way
/// is left out. Nothing goes in the WalterMart and Macaria zones.
/// </summary>
public static class RoadsideBuilder
{
    public const string GroupName = "Roadside";
    public const string BundleName = "Roadside_Meshes.asset";
    const float Tile = 64f, WallTile = 32f;     // walls in smaller ones, so none goes while it is still near
    const float Step = 0.25f;                   // how closely a road's side is looked at
    const float Setback = 0.3f;                 // a wall's face from the road's edge
    const float Near = 3f;                      // a building this close to the road's edge is beside the road
    const float KerbHeight = 0.15f;

    sealed class Wall
    {
        public Vector2 a, b, outward;
        public bool blocks;
        public int look;
        public Vector2 Mid => (a + b) * 0.5f;
    }

    sealed class Side { public List<Vector2> line; public float outward; public MapRoad road; }     // outward: +1 = left of the line

    sealed class Context
    {
        public BarangayLayout layout;
        public Transform root;
        public Rect area;
        public float ground, scale;
        public MapHeightField field;
        public RoadNetwork net;
        public List<(List<Vector2> line, float half, MapRoad road, Rect box)> roads;
        public List<List<Vector2>> lots, fronts;
        public HashSet<Collider> compounds;
        public List<(List<Vector2> line, float half)> waters;
        public List<KeepClear> keep;
        public HashSet<Collider> buildings;
        public readonly HashSet<Transform> groups = new HashSet<Transform>();
        public System.Random random = new System.Random(8191);
        public float R() => (float)random.NextDouble();
        public float Y(Vector2 p) => ground + (field != null ? field.Sample(p) : 0f);
        public Vector3 At(Vector2 p, float above) => new Vector3(p.x, Y(p) + above, p.y);
    }

    [MenuItem("Bayanihan/Roads/Dress Roadsides", false, 42)]
    public static void FromMenu() =>
        Debug.Log(Build(SceneManager.GetActiveScene(), MabuhayGameplayBuilder.EnsureSettings()));

    public static string Build(Scene scene, BarangayMockSettings settings)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        var streets = root != null ? root.transform.Find(MapGroups.Roads) : null;
        if (streets == null) return "Roadside: no finished map in the open scene.";
        var old = streets.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Physics.SyncTransforms();

        var c = Look(scene, settings, root.transform);
        var walls = Walls(c);
        int planned = walls.Count;
        string reach = KeepReach(c, walls);

        // One mesh a tile for what is solid, what lies on the ground, and the lines overhead.
        var solid = new Dictionary<Vector2Int, (RoadsideMesh drawn, RoadsideMesh solid)>();
        var flat = new Dictionary<Vector2Int, RoadsideMesh>();
        var lines = new Dictionary<Vector2Int, RoadsideMesh>();
        Vector2Int Key(Vector2 p, float size = Tile) => Vector2Int.FloorToInt(p / size);
        (RoadsideMesh drawn, RoadsideMesh solid) Solid(Vector2 p) =>
            solid.TryGetValue(Key(p, WallTile), out var m) ? m : solid[Key(p, WallTile)] = (new RoadsideMesh(), new RoadsideMesh());
        RoadsideMesh Of(Dictionary<Vector2Int, RoadsideMesh> set, Vector2 p) => set.TryGetValue(Key(p), out var m) ? m : set[Key(p)] = new RoadsideMesh();

        foreach (var w in walls) Draw(c, w, Solid(w.Mid));
        string kerbs = Sidewalks(c, p => Of(flat, p));
        string wires = Lines(c, streets, walls, Solid, p => Of(lines, p));

        var group = new GameObject(GroupName).transform;
        group.SetParent(streets, false);
        group.position = Vector3.zero;
        group.localScale = Vector3.one / Mathf.Max(0.05f, streets.lossyScale.x);
        var bundle = Bundle(settings.generatedFolder + "/" + BundleName);
        var material = SheetMaterial();
        var slippery = BarangayMockBuilder.SlipperySurface();
        int triangles = 0;
        foreach (var kv in solid.OrderBy(k => k.Key.x).ThenBy(k => k.Key.y))
        {
            if (kv.Value.drawn.IsEmpty) continue;
            var go = Part(group, "Walls " + kv.Key.x + "," + kv.Key.y, kv.Value.drawn, material, bundle, true, ref triangles, 0.0031f);
            var body = kv.Value.solid.ToMesh(go.name + " solid");
            AssetDatabase.AddObjectToAsset(body, bundle);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = body;
            mc.sharedMaterial = slippery;
        }
        foreach (var kv in flat.OrderBy(k => k.Key.x).ThenBy(k => k.Key.y)) Part(group, "Sidewalks " + kv.Key.x + "," + kv.Key.y, kv.Value, material, bundle, false, ref triangles, 0.0036f);
        foreach (var kv in lines.OrderBy(k => k.Key.x).ThenBy(k => k.Key.y)) Part(group, "Lines " + kv.Key.x + "," + kv.Key.y, kv.Value, material, bundle, false, ref triangles, 0.0036f);
        EditorUtility.SetDirty(bundle);
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        string nav = MapFinisher.BakeNavMesh(root, settings);               // the walls stand on the dry land too
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

        return "Roadside: " + Mathf.RoundToInt(walls.Sum(w => Vector2.Distance(w.a, w.b))) + " m of wall in " + walls.Count + " pieces (" + (planned - walls.Count) +
               " left out to keep ways open), " + kerbs + ", " + wires + ", " + triangles + " triangles in all.\n" + reach + "\n" + nav;
    }

    // ------------------------------------------------------------------ what is there

    static Context Look(Scene scene, BarangayMockSettings settings, Transform root)
    {
        var layout = settings.Layout;
        var lib = settings.library;
        float scale = Mathf.Max(0.05f, settings.scale);
        var c = new Context
        {
            layout = layout, root = root, scale = scale, ground = root.position.y,
            area = Inset(MabuhayLevelBuilder.EdgeArea(settings, layout), 4f, scale),        // the streets run on past the houses
            field = AssetDatabase.LoadAssetAtPath<MapHeightField>(settings.generatedFolder + "/" + TerrainBuilder.FieldName),
            net = RoadNetwork.Build(layout.roads, k => lib.roadWidths.For(k)),
            keep = new List<KeepClear>(),
        };
        List<Vector2> World(IEnumerable<Vector2> pts) => pts.Select(p => p * scale).ToList();
        Rect Grown(List<Vector2> pts, float by) { var b = MapGeometry.BoundsOf(pts); return Rect.MinMaxRect(b.xMin - by, b.yMin - by, b.xMax + by, b.yMax + by); }
        c.roads = layout.roads.Where(r => r.points.Count >= 2).Select(r => (line: World(r.points), half: lib.roadWidths.For(r.roadClass) * 0.5f * scale, road: r))
                        .Select(r => (r.line, r.half, r.road, Grown(r.line, r.half + 8f))).Where(r => r.Item4.Overlaps(c.area)).ToList();
        c.waters = layout.waterways.Where(w => w.points.Count >= 2).Select(w => (World(w.points), lib.WaterWidth(w.kind) * 0.5f * scale)).ToList();
        // Grounds the boat could get into before have to stay open to it.
        c.lots = layout.landmarks.Where(l => l.footprint != null && l.footprint.Count >= 3).Select(l => World(l.footprint))
                       .Concat(layout.areas.Where(a => (a.kind == AreaKind.Institutional || a.kind == AreaKind.Commercial || a.kind == AreaKind.Industrial) && a.outline.Count >= 3)
                                     .Select(a => World(a.outline))).ToList();

        c.fronts = layout.landmarks.Where(l => l.footprint != null && l.footprint.Count >= 3).Select(l => World(l.footprint)).ToList();
        var walls = root.Find(MapGroups.CompoundWalls);
        c.compounds = new HashSet<Collider>(walls != null ? walls.GetComponentsInChildren<Collider>() : new Collider[0]);

        void Keep(Vector3 p, float radius) => c.keep.Add(new KeepClear(new Vector2(p.x, p.z), radius));
        foreach (var go in scene.GetRootGameObjects())
            switch (go.name)
            {
                case "Boat": Keep(go.transform.position, 7f); break;
                case "EvaCen":
                case "EvaCen Landing": Keep(go.transform.position, 12f); break;
                case MabuhayLevelBuilder.AnchorsName: foreach (Transform t in go.transform) Keep(t.position, 2f); break;
                case MabuhayLevelBuilder.PostsName: foreach (Transform t in go.transform) Keep(t.position, 1.2f); break;
            }

        c.buildings = new HashSet<Collider>();
        foreach (var name in new[] { MapGroups.Residential, MapGroups.Commercial, MapGroups.Landmarks, PlacedAssetBuilder.GroupName })
        {
            var g = root.Find(name);
            if (g == null) continue;
            c.groups.Add(g);
            c.buildings.UnionWith(g.GetComponentsInChildren<Collider>());
        }
        return c;
    }

    static Rect Inset(Rect r, float by, float scale) => MabuhayLevelBuilder.Scaled(Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by), scale);

    /// <summary>So far down in the flood (y = 0) that nobody sees it.</summary>
    static bool Drowned(Context c, Vector2 p) => c.Y(p) + KerbHeight < -0.6f;

    static bool Protected(Context c, Vector2 p) => OutputAssetImporter.ProtectedZone(c.layout, p / c.scale) != null;

    /// <summary>On a road, a path, a stream, a lot with its own front, a protected zone, or too near somebody.</summary>
    static bool Taken(Context c, Vector2 p, Vector2 outward)
    {
        if (!c.area.Contains(p)) return true;
        foreach (var k in c.keep) if (Vector2.Distance(k.centre, p) < k.radius) return true;
        foreach (var (line, half, _, box) in c.roads) if (box.Contains(p) && MapGeometry.DistanceToPolyline(line, p, out _) < half + 0.1f) return true;
        foreach (var (line, half) in c.waters) if (MapGeometry.DistanceToPolyline(line, p, out _) < half + 0.6f) return true;
        // A landmark, or a compound with walls and gates of its own, has its own front to the road.
        foreach (var lot in c.fronts) if (MapGeometry.Contains(lot, p) || MapGeometry.Contains(lot, p + outward * 4f)) return true;
        int n = Physics.OverlapSphereNonAlloc(c.At(p + outward * 3f, 1f), 4.5f, near, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (c.compounds.Contains(near[i])) return true;
        return Protected(c, p) || Protected(c, p + outward);
    }

    static readonly Collider[] near = new Collider[64];
    static readonly RaycastHit[] hits = new RaycastHit[48];

    /// <summary>How far from the road's side the first building is, up to <see cref="Near"/>; infinity if there is none.</summary>
    static float Front(Context c, Vector2 p, Vector2 outward, out Transform building)
    {
        float best = float.PositiveInfinity;
        building = null;
        foreach (float height in new[] { 0.7f, 1.7f })
        {
            var from = c.At(p - outward * (Setback + 0.2f), height);
            int n = Physics.SphereCastNonAlloc(from, 0.12f, new Vector3(outward.x, 0f, outward.y), hits, Near + Setback + 0.2f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) 
            {
                float far = Mathf.Max(0f, hits[i].distance - Setback - 0.2f);
                if (far >= best || !c.buildings.Contains(hits[i].collider)) continue;
                best = far;
                building = hits[i].collider.transform;
                while (building.parent != null && !c.groups.Contains(building.parent)) building = building.parent;
            }
        }
        return best;
    }

    // ------------------------------------------------------------------ the walls

    static List<Side> Sides(Context c)
    {
        var sides = new List<Side>();
        foreach (var piece in c.net.pieces)
        {
            if (piece.bridge || piece.road.roadClass < RoadClass.Service) continue;           // paths and dirt tracks stay open country
            var line = piece.points.Select(p => p * c.scale).ToList();
            float off = piece.profile.Half * c.scale + Setback;
            sides.Add(new Side { line = RoadNetwork.Offset(line, off), outward = 1f, road = piece.road });
            sides.Add(new Side { line = RoadNetwork.Offset(line, -off), outward = -1f, road = piece.road });
        }
        // The corners between the streets that meet: the edges of each junction's pad that no street leaves by.
        foreach (var j in c.net.junctions)
        {
            if (j.pad.Count < 3 || j.biggest < RoadClass.Service) continue;
            for (int i = 0; i < j.pad.Count; i++)
            {
                Vector2 a = j.pad[i] * c.scale, b = j.pad[(i + 1) % j.pad.Count] * c.scale, d = (b - a).normalized;
                Vector2 n = -MapGeometry.Left(d);                                  // the pad runs counter-clockwise: outside is on the right
                sides.Add(new Side { line = new List<Vector2> { a + n * Setback - d * Setback, b + n * Setback + d * Setback }, outward = -1f, road = null });
            }
        }
        // Across a street's end, where it just stops.
        foreach (var piece in c.net.pieces.Where(p => !p.bridge && p.road.roadClass >= RoadClass.Service))
            foreach (bool last in new[] { false, true })
            {
                var pts = piece.points;
                Vector2 end = last ? pts[pts.Count - 1] : pts[0], from = last ? pts[pts.Count - 2] : pts[1], d = (end - from).normalized;
                bool goesOn = c.net.junctions.Any(j => Vector2.Distance(j.centre, end) < j.radius + 0.6f) ||
                              c.layout.roads.Any(r => r != piece.road && r.points.Count > 1 && MapGeometry.DistanceToPolyline(r.points, end, out _) < 0.5f);
                if (goesOn) continue;
                Vector2 mid = (end + d * 0.4f) * c.scale, across = MapGeometry.Left(d) * (piece.profile.Half * c.scale + Setback);
                sides.Add(new Side { line = new List<Vector2> { mid + across, mid - across }, outward = 1f, road = null });
            }
        return sides;
    }

    static List<Wall> Walls(Context c)
    {
        var walls = new List<Wall>();
        foreach (var side in Sides(c))
        {
            if (!c.area.Overlaps(MapGeometry.BoundsOf(side.line)) && !side.line.Any(c.area.Contains)) continue;
            // Look along the side every quarter of a metre.
            var at = new List<Vector2>(); var dir = new List<Vector2>(); var bend = new List<bool>();
            for (int i = 1; i < side.line.Count; i++)
            {
                Vector2 a = side.line[i - 1], b = side.line[i];
                float len = Vector2.Distance(a, b);
                if (len < 0.01f) continue;
                Vector2 d = (b - a) / len;
                int n = Mathf.Max(1, Mathf.CeilToInt(len / Step));
                for (int k = i == 1 ? 0 : 1; k <= n; k++) { at.Add(Vector2.Lerp(a, b, (float)k / n)); dir.Add(d); bend.Add(k == n && i < side.line.Count - 1); }
            }
            int count = at.Count;
            var front = new float[count]; var taken = new bool[count]; var open = new bool[count]; var building = new Transform[count];
            Vector2 Out(int i) => MapGeometry.Left(dir[i]) * side.outward;
            for (int i = 0; i < count; i++)
            {
                taken[i] = Taken(c, at[i], Out(i));
                front[i] = taken[i] ? 0f : Front(c, at[i], Out(i), out building[i]);
                open[i] = !taken[i] && float.IsInfinity(front[i]);
            }
            // A gap between two houses' fronts with only a back wall behind it is a way in too; a shop's own recess is not.
            for (int i = 0; i < count; i++)
            {
                if (taken[i] || open[i] || front[i] < 1.2f) continue;
                int before = i, after = i;
                while (before >= 0 && !taken[before] && front[before] >= 1.2f) before--;
                while (after < count && !taken[after] && front[after] >= 1.2f) after++;
                if (before >= 0 && after < count && (after - before) * Step <= 4f && building[before] != building[after]) for (int k = before + 1; k < after; k++) open[k] = true;
                i = after;
            }

            for (int i = 0; i < count; i++)
            {
                if (!open[i]) continue;
                int first = i;
                while (i + 1 < count && open[i + 1]) i++;
                if ((i - first) * Step < 0.4f) continue;
                Run(c, walls, at, bend, first, i, k => Out(k));
                // Where the house next to it stands back from the road, a wall runs in to its corner.
                if (first > 0 && !taken[first - 1]) Leg(walls, at[first], Out(first), front[first - 1]);
                if (i + 1 < count && !taken[i + 1]) Leg(walls, at[i], Out(i), front[i + 1]);
            }
        }
        return walls;

        void Leg(List<Wall> into, Vector2 from, Vector2 outward, float front)
        {
            if (front < 0.5f || float.IsInfinity(front)) return;
            into.Add(new Wall { a = from, b = from + outward * (front + 0.25f), outward = MapGeometry.Left(outward), blocks = true, look = c.random.Next(1 << 20) });
        }
    }

    /// <summary>One stretch of wall, cut into bays; it changes from blocks to sheets now and then, as neighbours' walls do.</summary>
    static void Run(Context c, List<Wall> walls, List<Vector2> at, List<bool> bend, int first, int last, System.Func<int, Vector2> outward)
    {
        bool blocks = c.R() < 0.5f;
        int bays = 0, turnAfter = 3 + c.random.Next(5);
        for (int i = first; i < last;)
        {
            int most = Mathf.RoundToInt((blocks ? 3.2f : 2.4f) / Step), next = Mathf.Min(last, i + most);
            if (last - next < 4) next = last;                               // no slivers
            for (int k = i + 1; k < next; k++) if (bend[k]) { next = k; break; }
            Vector2 a = at[i], b = at[next], d = (b - a).normalized;
            walls.Add(new Wall { a = i == first ? a - d * 0.12f : a, b = next == last ? b + d * 0.12f : b, outward = outward(i), blocks = blocks, look = c.random.Next(1 << 20) });
            i = next;
            if (++bays >= turnAfter) { blocks = !blocks; bays = 0; turnAfter = 3 + c.random.Next(5); }
        }
    }

    const float WallTop = 2.25f, WallFoot = -0.3f;

    static void Draw(Context c, Wall w, (RoadsideMesh drawn, RoadsideMesh solid) into)
    {
        var random = new System.Random(w.look);
        float R() => (float)random.NextDouble();
        var m = into.drawn;
        float low = Mathf.Min(c.Y(w.a), c.Y(w.b)), high = Mathf.Max(c.Y(w.a), c.Y(w.b));
        Vector3 a = new Vector3(w.a.x, low + WallFoot, w.a.y), run = new Vector3(w.b.x - w.a.x, 0f, w.b.y - w.a.y), d = run.normalized;
        Vector3 back = new Vector3(w.outward.x, 0f, w.outward.y);
        float len = run.magnitude, u = w.look % 8 * 0.125f, foot = low + WallFoot, top;

        if (w.blocks)
        {
            // Some stretches were never finished: a course or two short, the bars still standing out of the posts.
            int missing = R() < 0.3f ? 1 + random.Next(2) : 0;
            top = high + WallTop - missing * 0.2f;
            Vector3 up = Vector3.up * (top - foot), right = Vector3.Cross(d, Vector3.up);
            float share = Mathf.Min(1f, 1f - missing * 0.0909f);
            const float thick = 0.15f;
            m.Face(a + right * (thick * 0.5f), run, up, RoadsideBand.Block, u, 0f, share);
            m.Face(a - right * (thick * 0.5f) + run, -run, up, RoadsideBand.Block, u, 0f, share);
            m.Face(a + up + right * (thick * 0.5f), run, -right * thick, RoadsideBand.Concrete, u, 0f, 0.2f);
            m.Beam(a, a + Vector3.up * (top - foot + 0.1f), d, 0.22f, 0.22f, RoadsideBand.Concrete, true, u);
            if (missing > 0)
                foreach (float x in new[] { -0.06f, 0.06f })
                {
                    Vector3 bar = a + d * x + Vector3.up * (top - foot), end = a + d * (x * 1.5f) + Vector3.up * (top - foot + 0.4f + R() * 0.25f);
                    m.Beam(bar, end, d, 0.022f, 0.022f, RoadsideBand.Rust, false);
                    into.solid.Beam(bar, end, d, 0.022f, 0.022f, RoadsideBand.Rust, false);
                }
        }
        else
        {
            top = high + WallTop - 0.15f + R() * 0.3f;
            Vector3 face = a - back * 0.05f;
            float height = top - foot;
            bool across = R() < 0.6f;
            if (across)
            {
                // Long sheets nailed sideways, one lapping over the other.
                float lap = height * (0.46f + R() * 0.12f);
                Vector3 tilt = Vector3.up * ((R() - 0.5f) * 0.09f), ahead = -back * 0.025f;
                m.Sheet(face, run, Vector3.up * lap, Paint(R()), u);
                m.Sheet(face + ahead + Vector3.up * (lap - 0.12f) - tilt * 0.5f, run + tilt, Vector3.up * (height - lap + 0.06f), Paint(R()), u + 0.37f);
            }
            else
            {
                int sheets = Mathf.Max(1, Mathf.RoundToInt(len / 0.8f));
                var paint = Paint(R());
                for (int i = 0; i < sheets; i++)
                {
                    if (R() < 0.45f) paint = Paint(R());
                    Vector3 lean = d * ((R() - 0.5f) * 0.05f);
                    m.Sheet(face - back * (i % 2 * 0.02f) + run * ((float)i / sheets), run / sheets * 1.05f, Vector3.up * (height - R() * 0.28f) + lean, paint, R(), true);
                }
            }
            Vector3 post = a + back * 0.03f, tip = post + Vector3.up * (height + 0.12f + R() * 0.25f);
            m.Beam(post, tip, d, 0.09f, 0.09f, RoadsideBand.Wood, true, u);
            into.solid.Beam(post, tip, d, 0.09f, 0.09f, RoadsideBand.Wood);
            m.Beam(a + back * 0.02f + Vector3.up * (height * 0.8f), a + run + back * 0.02f + Vector3.up * (height * 0.8f), Vector3.up, 0.08f, 0.05f, RoadsideBand.Wood, false, u);
        }
        // Solid as one slab, up to where it is drawn.
        into.solid.Beam(a + Vector3.up * ((top - foot) * 0.5f) - d * 0.12f, a + run + d * 0.12f + Vector3.up * ((top - foot) * 0.5f), Vector3.up, top - foot + 0.24f, 0.24f, RoadsideBand.Block);
    }

    static RoadsideBand Paint(float r) => r < 0.27f ? RoadsideBand.Blue : r < 0.5f ? RoadsideBand.Green : r < 0.8f ? RoadsideBand.Zinc : RoadsideBand.Rust;

    // ------------------------------------------------------------------ the ways that must stay open

    /// <summary>
    /// Leaves out the walls that cut the boat or a swimmer off from a resident, the hall or a lot's grounds, or make the way
    /// there much longer than it was.
    /// </summary>
    static string KeepReach(Context c, List<Wall> walls)
    {
        var boat = Object.FindFirstObjectByType<SimpleBoat>();
        if (boat == null) return "";
        var scene = boat.gameObject.scene;
        var area = c.area;
        var people = scene.GetRootGameObjects().Where(g => g.name == MabuhayLevelBuilder.AnchorsName).SelectMany(g => g.transform.Cast<Transform>()).ToList();
        var evac = Object.FindFirstObjectByType<EvacuationCenter>();

        BoatReach Flood(float radius) { var w = new BoatReach(area, 1f, radius, 0f); w.Flood(boat.transform.position); return w; }
        bool Throw(BoatReach w, Vector3 who, float range, out Vector2 from) => w.ThrowPointFor(who + Vector3.up * 1.6f, 2.05f, range, out from);
        // The jams are only solid while the game runs: without these the way to whoever is behind one would seem to go through it.
        var jams = Object.FindObjectsByType<DebrisBarrier>(FindObjectsSortMode.None).Select(MabuhayLevelBuilder.StandIn).ToList();
        Physics.SyncTransforms();
        // A swimmer, the boat just squeezing through, and the boat with room to get past what floats there: a way stays as wide as it was.
        var widths = new[] { 0.4f, BoatReach.DefaultRadius, 2.25f, 3f };
        var before = widths.Select(Flood).ToArray();
        const int Swim = 0, Boat = 1;

        // Each way wanted: whose, how wide, thrown from how far, to where, and how long it was.
        var ways = new List<(string who, int width, Vector3 person, float range, Vector2 to, float length)>();
        foreach (var t in people)
        {
            bool found = false;
            foreach (float range in new[] { 9.5f, 11.5f })                                // as easy a throw as it was
                for (int w = widths.Length - 1; w >= Boat && !found; w--)
                    if (found = Throw(before[w], t.position, range, out var from)) ways.Add((t.name, w, t.position, range, from, before[w].DistanceFromStart(from)));
            var xz = new Vector2(t.position.x, t.position.z);
            if (before[Swim].Nearest(xz, 6f, out var near) < 6f) ways.Add((t.name, Swim, t.position, 0f, near, before[Swim].DistanceFromStart(near)));
        }
        if (evac != null)
        {
            var xz = new Vector2(evac.transform.position.x, evac.transform.position.z);
            for (int w = widths.Length - 1; w >= Boat; w--)
                if (before[w].Nearest(xz, 8f, out var near) < 8f) { ways.Add(("the hall", w, evac.transform.position, 0f, near, before[w].DistanceFromStart(near))); break; }
        }
        // The open water of the big lots, a point every 6 m: as the map has them, and round each landmark's model as it stands.
        var grounds = new List<List<Vector2>>(c.lots);
        var landmarks = c.root.Find(MapGroups.Landmarks);
        if (landmarks != null)
            foreach (Transform t in landmarks)
            {
                var drawn = t.GetComponentsInChildren<MeshRenderer>();
                if (!t.name.Contains("(LM_") || drawn.Length == 0) continue;
                var b = drawn[0].bounds;
                foreach (var d in drawn) b.Encapsulate(d.bounds);
                grounds.Add(new List<Vector2> { new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.max.z) });
            }
        var lots = grounds.Select(lot =>
        {
            var b = MapGeometry.BoundsOf(lot);
            var pts = new List<Vector2>();
            for (float x = b.xMin + 3f; x < b.xMax; x += 6f) for (float y = b.yMin + 3f; y < b.yMax; y += 6f)
                if (MapGeometry.Contains(lot, new Vector2(x, y)) && before[Boat].Reached(new Vector2(x, y))) pts.Add(new Vector2(x, y));
            return pts;
        }).Where(p => p.Count >= 4).ToList();

        var temporary = new GameObject("Roadside reach");
        int passes = 0;
        var report = new List<string>();
        for (; passes < 20; passes++)
        {
            foreach (Transform t in temporary.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject);
            foreach (var tile in walls.GroupBy(w => Vector2Int.FloorToInt(w.Mid / Tile)))
            {
                var m = (drawn: new RoadsideMesh(), solid: new RoadsideMesh());
                foreach (var w in tile) Draw(c, w, m);
                var go = new GameObject("walls");
                go.transform.SetParent(temporary.transform, false);
                go.AddComponent<MeshCollider>().sharedMesh = m.solid.ToMesh("walls");
            }
            Physics.SyncTransforms();
            var now = widths.Select(Flood).ToArray();
            report.Clear();
            var lost = new List<(int width, Vector2 to)>();
            foreach (var (who, width, person, range, to, length) in ways)
            {
                float way = float.PositiveInfinity;
                if (range == 0f) { if (now[width].Nearest(to, 2f, out var near) <= 2f) way = now[width].DistanceFromStart(near); }
                else if (Throw(now[width], person, range, out var from)) way = now[width].DistanceFromStart(from);
                if (way > length * 1.15f + 12f) lost.Add((width, to));
                if (width != Swim) report.Add(who.Replace("Anchor_", "") + " " + length.ToString("0") + ">" + way.ToString("0") + " (" + widths[width] * 2f + " m wide)");
            }
            foreach (var pts in lots)
            {
                var gone = pts.Where(p => !now[Boat].Reached(p) && now[Boat].DistanceToReached(p, 3f) > 3f).ToList();
                if (gone.Count > pts.Count * 0.04f) lost.Add((Boat, gone[0]));
            }
            if (lost.Count == 0) break;

            // The way there as it was, but going round the walls where it can; what it still goes through is left out.
            var grid = new HashSet<Vector2Int>();
            foreach (var w in walls)
                for (float s = 0f; s <= 1f; s += 0.2f)
                    for (int x = -2; x <= 2; x++) for (int y = -2; y <= 2; y++) grid.Add(Vector2Int.FloorToInt(Vector2.Lerp(w.a, w.b, s)) + new Vector2Int(x, y));
            foreach (var group in lost.GroupBy(l => l.width))
            {
                var was = before[group.Key];
                was.Cost = p => grid.Contains(Vector2Int.FloorToInt(p)) ? 4f : 1f;
                was.Flood(boat.transform.position);
                foreach (var (_, to) in group)
                    foreach (var p in was.RouteTo(to, 6f, true))
                        walls.RemoveAll(w => MapGeometry.DistanceToPolyline(new[] { w.a, w.b }, p, out _) < was.Radius + 1.2f);      // the wall's own thickness and a cell's slack
            }
        }
        Object.DestroyImmediate(temporary);
        foreach (var jam in jams) Object.DestroyImmediate(jam);
        Physics.SyncTransforms();
        return "Ways by water, metres before>after: " + string.Join(", ", report) + (passes >= 20 ? ". NOT ALL WAYS ARE OPEN" : "") + ".";
    }

    // ------------------------------------------------------------------ gutters, kerbs, sidewalks, drains

    static string Sidewalks(Context c, System.Func<Vector2, RoadsideMesh> tile)
    {
        float metres = 0f;
        int covers = 0, broken = 0;
        foreach (var piece in c.net.pieces.Where(p => !p.bridge && p.road.roadClass >= RoadClass.Service))
        {
            var line = piece.points.Select(p => p * c.scale).ToList();
            float half = piece.profile.Half * c.scale;
            bool lane = piece.road.roadClass == RoadClass.Service;
            float width = lane ? 0.45f : Mathf.Max(0.95f, piece.profile.side * c.scale);
            foreach (float side in new[] { 1f, -1f })
            {
                // Where another street crosses or joins, the kerb stops for it.
                float total = 0f;
                for (int i = 1; i < line.Count; i++) total += Vector2.Distance(line[i - 1], line[i]);
                bool Crossed(float s)
                {
                    On(line, s, out var at, out var n);
                    Vector2 edge = at + n * (side * half);
                    foreach (var r in c.roads)
                        if (r.road != piece.road && r.road.roadClass >= RoadClass.Service && r.box.Contains(edge) &&
                            MapGeometry.DistanceToPolyline(r.line, edge, out _) < r.half - 0.05f) return true;
                    return false;
                }
                for (float from = 0f; from < total;)
                {
                    if (Crossed(from)) { from += Step; continue; }
                    float to = from;
                    while (to < total && !Crossed(Mathf.Min(total, to + Step))) to += Step;
                    to = Mathf.Min(to, total);
                    Kerb(from, to);
                    from = to + Step;
                }

                void Kerb(float start, float end)
                {
                    // Along the side: at every bend, every 4 m, and a short ramp at each end.
                    if (end - start < 2.5f) return;
                    var walk = new List<(Vector2 at, Vector2 n, float s)>();
                    var stops = new SortedSet<float> { start, start + 0.7f, end - 0.7f, end };
                    for (float s = start + 4f; s < end - 1.5f; s += 4f)
                    {
                        On(line, s, out var here, out _);
                        if (!Drowned(c, here) || Mathf.RoundToInt((s - start) / 4f) % 3 == 0) stops.Add(s);
                    }
                    float runLength = 0f;
                    for (int i = 1; i < line.Count - 1; i++) { runLength += Vector2.Distance(line[i - 1], line[i]); if (runLength > start + 1f && runLength < end - 1f) stops.Add(runLength); }
                    foreach (float s in stops) { On(line, s, out var at, out var n); walk.Add((at, n * side, s)); }

                    float nextCover = start + 3f + c.R() * 8f;
                    for (int i = 1; i < walk.Count; i++)
                    {
                        var (p0, n0, s0) = walk[i - 1]; var (p1, n1, s1) = walk[i];
                        if (s1 - s0 < 0.05f) continue;
                        Vector2 e0 = p0 + n0 * half, e1 = p1 + n1 * half;
                        if (!c.area.Contains(e0) || !c.area.Contains(e1) || Protected(c, e0) || Protected(c, e1)) continue;
                        var m = tile((e0 + e1) * 0.5f);
                        float up0 = s0 < start + 0.1f ? 0.01f : KerbHeight, up1 = s1 > end - 0.1f ? 0.01f : KerbHeight;
                        const float road = RoadBuilder.PaintY + 0.012f;
                        Vector3 P(Vector2 at, Vector2 n, float off, float y) => c.At(at + n * off, road + y);
                        float inner = half - width;
                        // A strip from one offset to another, facing the road or the sky.
                        void Strip(float offA, float yA0, float yA1, float offB, float yB0, float yB1, RoadsideBand band, float v0, float v1)
                        {
                            Vector3 a0 = P(p0, n0, offA, yA0), a1 = P(p1, n1, offA, yA1), b0 = P(p0, n0, offB, yB0), b1 = P(p1, n1, offB, yB1);
                            Vector3 normal = Vector3.Cross(b0 - a0, a1 - a0).normalized * side;
                            float u0 = s0 / RoadsideMesh.Repeat, u1 = s1 / RoadsideMesh.Repeat, low = RoadsideMesh.V(band, v0), high = RoadsideMesh.V(band, v1);
                            int k = m.Add(a0, normal, new Vector2(u0, low)); m.Add(b0, normal, new Vector2(u0, high)); m.Add(b1, normal, new Vector2(u1, high)); m.Add(a1, normal, new Vector2(u1, low));
                            if (side > 0f) { m.Triangle(k, k + 1, k + 2); m.Triangle(k, k + 2, k + 3); }
                            else { m.Triangle(k, k + 2, k + 1); m.Triangle(k, k + 3, k + 2); }
                        }
                        var kerb = lane ? RoadsideBand.Concrete : RoadsideBand.Yellow;
                        Strip(inner - 0.3f, 0f, 0f, inner, 0f, 0f, RoadsideBand.Concrete, 0f, 0.3f);
                        Strip(inner, 0f, 0f, inner + 0.02f, up0, up1, kerb, 0f, 0.5f);
                        Strip(inner + 0.02f, up0, up1, inner + 0.17f, up0, up1, kerb, 0.5f, 1f);
                        Strip(inner + 0.17f, up0, up1, half, up0, up1, RoadsideBand.Concrete, 0.05f, 1f);
                        metres += s1 - s0;

                        while (!lane && nextCover < s1 - 1f)
                        {
                            if (nextCover > s0 + 1f && up0 == up1)
                            {
                                Vector2 at = Vector2.Lerp(p0, p1, (nextCover - s0) / (s1 - s0)) + n0 * (inner + 0.17f + (width - 0.17f) * 0.5f);
                                if (Drowned(c, at)) { nextCover += 10f; continue; }
                                covers++;
                                if (Drain(c, m, at, (p1 - p0).normalized, Mathf.Min(0.62f, width - 0.25f), road + KerbHeight)) broken++;
                            }
                            nextCover += 7f + c.R() * 14f;
                        }
                    }
                }
            }
        }
        return Mathf.RoundToInt(metres) + " m of kerb, gutter and sidewalk, " + covers + " drain covers (" + broken + " broken or gone)";
    }

    static void On(List<Vector2> line, float s, out Vector2 at, out Vector2 left)
    {
        for (int i = 1; i < line.Count; i++)
        {
            float len = Vector2.Distance(line[i - 1], line[i]);
            Vector2 d = (line[i] - line[i - 1]) / Mathf.Max(len, 1e-4f);
            if (s <= len + 1e-3f || i == line.Count - 1)
            {
                at = line[i - 1] + d * Mathf.Min(s, len);
                left = MapGeometry.Left(d);
                if (s > len - 0.01f && i < line.Count - 1)                    // at a bend: the mitre, so the strips meet
                {
                    Vector2 next = MapGeometry.Left((line[i + 1] - line[i]).normalized), m = (left + next).normalized;
                    left = m / Mathf.Max(0.5f, Vector2.Dot(m, left));
                }
                return;
            }
            s -= len;
        }
        at = line[0]; left = Vector2.up;
    }

    /// <summary>A drain under the sidewalk and its concrete covers: whole, broken into the hole, or gone with a plank across. True if ruined.</summary>
    static bool Drain(Context c, RoadsideMesh m, Vector2 at, Vector2 along, float across, float y)
    {
        Vector3 o = c.At(at, y), d = new Vector3(along.x, 0f, along.y), s = Vector3.Cross(Vector3.up, d);
        d = (c.At(at + along * 0.8f, y) - o).normalized;
        const float length = 1.5f;
        m.Face(o - d * (length * 0.5f) - s * (across * 0.5f) + Vector3.up * 0.006f, s * across, d * length, RoadsideBand.Dark, c.R(), 0f, 1f, true);
        float fate = c.R();
        void Slab(float from, float to, float tilt, float sink, float turn)
        {
            Vector3 mid = o + d * ((from + to) * 0.5f) + Vector3.up * (0.035f - sink);
            Vector3 run = Quaternion.AngleAxis(turn, Vector3.up) * Quaternion.AngleAxis(tilt, s) * d * (to - from);
            m.Beam(mid - run * 0.5f, mid + run * 0.5f, s, across * 0.96f, 0.07f, RoadsideBand.Concrete, true, c.R());
        }
        if (fate < 0.5f) { Slab(-0.75f, -0.02f, 0f, 0f, 0f); Slab(0.02f, 0.75f, (c.R() - 0.5f) * 3f, 0f, (c.R() - 0.5f) * 5f); return false; }
        if (fate < 0.8f)
        {
            // One cracked across and fallen in, bars showing, bits of it left lying about.
            Slab(-0.75f, -0.05f, (c.R() - 0.5f) * 4f, 0f, (c.R() - 0.5f) * 8f);
            Slab(0.08f, 0.40f, 16f + c.R() * 14f, 0.02f, 6f);
            Slab(0.45f, 0.76f, -14f - c.R() * 14f, 0.01f, -8f);
            foreach (float x in new[] { -0.15f, 0.12f })
                m.Beam(o + d * 0.28f + s * (across * x) + Vector3.up * 0.03f, o + d * 0.62f + s * (across * (x + 0.05f)) + Vector3.up * 0.1f, s, 0.02f, 0.02f, RoadsideBand.Rust, false);
        }
        else
        {
            Slab(-0.75f, -0.1f, -8f - c.R() * 10f, 0.02f, 9f);
            if (c.R() < 0.6f) m.Beam(o - d * 0.1f + s * 0.05f + Vector3.up * 0.05f, o + d * 0.95f + s * 0.1f + Vector3.up * 0.04f, s, 0.2f, 0.035f, RoadsideBand.Wood);
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = o + d * ((c.R() - 0.5f) * 1.9f) + s * ((c.R() - 0.5f) * across);
            Vector3 lump = Quaternion.Euler(c.R() * 60f, c.R() * 360f, 0f) * Vector3.forward * (0.08f + c.R() * 0.12f);
            m.Beam(p, p + lump, Vector3.right, 0.1f, 0.08f, RoadsideBand.Concrete, true, c.R());
        }
        return true;
    }

    // ------------------------------------------------------------------ the electric lines

    const float PoleTop = 9f, KitPoleTop = 9.6f;

    static string Lines(Context c, Transform streets, List<Wall> walls, System.Func<Vector2, (RoadsideMesh drawn, RoadsideMesh solid)> solid, System.Func<Vector2, RoadsideMesh> tile)
    {
        var furniture = streets.Find("Street Furniture");
        var poles = new List<(Vector2 at, Vector3 foot, bool kit)>();
        var spans = new List<(Vector2 a, Vector2 b)>();
        Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        if (furniture != null && furniture.Find("Utility Poles") is Transform kitPoles)
            foreach (Transform t in kitPoles) poles.Add((Flat(t.position), t.position, true));
        if (furniture != null && furniture.Find("Wires") is Transform kitWires)
            foreach (Transform t in kitWires) spans.Add((Flat(t.position), Flat(t.position + t.forward * (8f * t.localScale.z * c.scale))));

        // New poles where a street has none for a while, the mission's streets too: on its edge, never in the lane.
        int added = 0;
        foreach (var piece in c.net.pieces.Where(p => !p.bridge && p.road.roadClass >= RoadClass.Residential))
        {
            var line = piece.points.Select(p => p * c.scale).ToList();
            float half = piece.profile.Half * c.scale, total = 0f;
            for (int i = 1; i < line.Count; i++) total += Vector2.Distance(line[i - 1], line[i]);
            bool mission = piece.road.osmId == MabuhayLevelBuilder.BagumbayanId || piece.road.osmId == MabuhayLevelBuilder.MapaladId;
            for (float s = 3f; s < total - 2f; s += 1f)
            {
                On(line, s, out var on, out var left);
                if (poles.Any(p => Vector2.Distance(p.at, on) < 23f)) continue;
                foreach (float off in mission ? new[] { half + 0.22f, -half - 0.22f } : new[] { half + 0.22f, -half - 0.22f, half - 0.3f, 0.3f - half })
                {
                    Vector2 at = on + left.normalized * off;
                    if (!c.area.Contains(at) || Protected(c, at) || c.keep.Any(k => Vector2.Distance(k.centre, at) < k.radius + 3.5f)) continue;
                    if (c.roads.Any(r => r.road != piece.road && r.box.Contains(at) && MapGeometry.DistanceToPolyline(r.line, at, out _) < r.half + 0.2f)) continue;
                    if (Physics.CheckCapsule(c.At(at, 0.6f), c.At(at, PoleTop - 0.3f), 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var foot = c.At(at, 0f);
                    poles.Add((at, foot, false));
                    Pole(c, solid(at), foot, new Vector3(left.x, 0f, left.y).normalized);
                    added++;
                    break;
                }
            }
        }

        // Wire them up: each pole to its nearest neighbours along the way, over nothing solid.
        float Top((Vector2 at, Vector3 foot, bool kit) p) => p.foot.y + (p.kit ? KitPoleTop : PoleTop);
        bool Wired(Vector2 a, Vector2 b) => spans.Any(s => (Vector2.Distance(s.a, a) < 1f && Vector2.Distance(s.b, b) < 1f) || (Vector2.Distance(s.a, b) < 1f && Vector2.Distance(s.b, a) < 1f));
        bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(Vector3.Lerp(a, b, 0.02f), Vector3.Lerp(a, b, 0.98f), ~(1 << 2), QueryTriggerInteraction.Ignore);
        int fresh = 0;
        foreach (var p in poles.Where(q => !q.kit).ToList())
            foreach (var q in poles.Where(q => q.at != p.at).OrderBy(q => Vector2.Distance(q.at, p.at)).Take(3))
            {
                if (Vector2.Distance(p.at, q.at) > 46f || Wired(p.at, q.at)) continue;
                Vector3 a = new Vector3(p.at.x, Top(p) - 0.2f, p.at.y), b = new Vector3(q.at.x, Top(q) - 0.2f, q.at.y);
                if (!Clear(a, b) || !Clear(a + Vector3.down * 1.2f, b + Vector3.down * 1.2f)) continue;
                spans.Add((p.at, q.at));
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * 0.7f;
                foreach (float k in new[] { -1f, 0f, 1f }) Cable(tile(p.at), a + side * k + Vector3.up * 0.15f, b + side * k + Vector3.up * 0.15f, 0.5f, 0.022f);
                fresh++;
            }

        // The low bundle every barangay pole carries, sagging, with the spare rolled up at the pole.
        int bundles = 0;
        Vector3 FootOf(Vector2 at) { var p = poles.OrderBy(q => (q.at - at).sqrMagnitude).First(); return Vector2.Distance(p.at, at) < 1.5f ? p.foot : c.At(at, 0f); }
        foreach (var (a2, b2) in spans)
        {
            Vector3 a = FootOf(a2) + Vector3.up * 7.1f, b = FootOf(b2) + Vector3.up * 7.1f;
            if (Protected(c, a2) || Protected(c, b2) || !Clear(a + Vector3.down * 0.7f, b + Vector3.down * 0.7f)) continue;
            for (int k = 0; k < 3; k++)
                Cable(tile(a2), a + Vector3.down * (k * 0.28f), b + Vector3.down * (k * 0.28f + c.R() * 0.2f), 0.45f + c.R() * 0.6f, k == 0 ? 0.04f : 0.024f);
            bundles++;
            if (c.R() < 0.4f) Coil(tile(a2), a + Vector3.down * 0.55f, (b - a).normalized);
        }

        // A line or two from each pole to the houses round it.
        int drops = 0;
        var houses = MapGroups.Houses(c.root).Select(h => h.GetComponentInChildren<MeshRenderer>()).Where(r => r != null).Select(r => r.bounds).ToList();
        foreach (var p in poles)
        {
            if (Protected(c, p.at)) continue;
            var from = p.foot + Vector3.up * 6.9f;
            int here = 0;
            foreach (var h in houses.Where(h => h.SqrDistance(from) < 15f * 15f).OrderBy(h => h.SqrDistance(from)))
            {
                if (here >= 3) break;
                // To the wall or roof it meets first, never to a corner of thin air.
                var aim = new Vector3(h.center.x, Mathf.Min(from.y, h.min.y + h.size.y * 0.75f), h.center.z);
                if (!Physics.Raycast(from, aim - from, out var hit, 17f, ~0, QueryTriggerInteraction.Ignore) || !c.buildings.Contains(hit.collider)) continue;
                var to = hit.point;
                if (to.y < p.foot.y + 2.6f || hit.distance < 1.5f) continue;
                Cable(tile(p.at), from + Vector3.down * (here * 0.12f), to, 0.35f, 0.02f, 4);
                here++; drops++;
            }
        }
        return added + " more poles, " + fresh + " new spans, " + bundles + " cable bundles, " + drops + " lines to houses";
    }

    /// <summary>A concrete pole with a timber crossarm and insulators, now and then a transformer. Part of the walls' mesh, so solid like them.</summary>
    static void Pole(Context c, (RoadsideMesh drawn, RoadsideMesh solid) into, Vector3 foot, Vector3 across)
    {
        Vector3 low = foot + Vector3.down * 0.3f, top = foot + Vector3.up * PoleTop;
        into.drawn.Tube(low, top, 0.17f, 0.11f, 7, RoadsideBand.Concrete, 0.1f, 0.9f, c.R());
        into.solid.Beam(low, top, across, 0.26f, 0.26f, RoadsideBand.Concrete);
        Vector3 arm = foot + Vector3.up * (PoleTop - 0.32f);
        foreach (var m in new[] { into.drawn, into.solid }) m.Beam(arm - across * 0.85f, arm + across * 0.85f, Vector3.up, 0.12f, 0.1f, RoadsideBand.Wood);
        foreach (float x in new[] { -0.7f, 0.7f }) into.drawn.Tube(arm + across * x, arm + across * x + Vector3.up * 0.2f, 0.05f, 0.035f, 5, RoadsideBand.Zinc, 0.4f, 0.6f);
        if (c.R() > 0.3f) return;
        Vector3 can = foot + Vector3.up * (PoleTop - 1.9f) + Vector3.Cross(Vector3.up, across) * 0.42f;
        into.solid.Beam(can, can + Vector3.up * 0.9f, across, 0.54f, 0.54f, RoadsideBand.Zinc);
        into.drawn.Tube(can, can + Vector3.up * 0.9f, 0.27f, 0.27f, 9, RoadsideBand.Zinc, 0.05f, 0.95f);
        into.drawn.Disc(can + Vector3.up * 0.9f, Vector3.up, 0.27f, 9, RoadsideBand.Zinc);
    }

    /// <summary>A hanging cable, three-sided: thin, but it does not flicker the way a flat ribbon does.</summary>
    static void Cable(RoadsideMesh m, Vector3 a, Vector3 b, float sag, float radius, int pieces = 5)
    {
        Vector3 d = (b - a).normalized, s = Vector3.Cross(Vector3.up, d).normalized, t = Vector3.Cross(d, s);
        float v = RoadsideMesh.V(RoadsideBand.Dark, 0.5f);
        int first = m.VertexCount;
        for (int i = 0; i <= pieces; i++)
        {
            float k = (float)i / pieces;
            Vector3 p = Vector3.Lerp(a, b, k) + Vector3.down * (sag * 4f * k * (1f - k));
            for (int j = 0; j < 3; j++)
            {
                float angle = j * Mathf.PI * 2f / 3f;
                Vector3 n = s * Mathf.Cos(angle) + t * Mathf.Sin(angle);
                m.Add(p + n * radius, n, new Vector2(k, v));
            }
        }
        for (int i = 0; i < pieces; i++)
            for (int j = 0; j < 3; j++)
            {
                int p = first + i * 3 + j, q = first + i * 3 + (j + 1) % 3;
                m.Triangle(p, q + 3, p + 3);
                m.Triangle(p, q, q + 3);
            }
    }

    /// <summary>Spare cable rolled up and hung by the pole.</summary>
    static void Coil(RoadsideMesh m, Vector3 at, Vector3 along)
    {
        const int Sides = 9;
        Vector3 centre = at + along * 0.45f + Vector3.down * 0.25f;
        Vector3 P(int i) => centre + (along * Mathf.Cos(i * Mathf.PI * 2f / Sides) + Vector3.up * Mathf.Sin(i * Mathf.PI * 2f / Sides)) * 0.27f;
        for (int i = 0; i < Sides; i++) Cable(m, P(i), P(i + 1), 0f, 0.035f, 1);
    }

    // ------------------------------------------------------------------ assets

    static GameObject Part(Transform group, string name, RoadsideMesh m, Material material, MockMeshBundle bundle, bool shadows, ref int triangles, float cullBelow)
    {
        var mesh = m.Finish(name);
        AssetDatabase.AddObjectToAsset(mesh, bundle);
        triangles += m.triangles.Count / 3;
        var go = new GameObject(name);
        go.transform.SetParent(group, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        // Dropped in the fog, by GameplayQuality's LOD bias: walls at 75 m on Low, 140 m on Medium and 180 m on High, a little
        // after the houses (MergedMap); kerbs and lines at 65, 120 and 155 m.
        var lod = go.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.5f, new Renderer[] { r }) });
        lod.RecalculateBounds();
        lod.SetLODs(new[] { new LOD(Mathf.Clamp(lod.size * cullBelow, 0.01f, 0.9f), new Renderer[] { r }) });
        return go;
    }

    static MockMeshBundle Bundle(string path)
    {
        var bundle = AssetDatabase.LoadAssetAtPath<MockMeshBundle>(path);
        if (bundle == null)
        {
            bundle = ScriptableObject.CreateInstance<MockMeshBundle>();
            bundle.note = "Generated by RoadsideBuilder (Bayanihan > Roads > Dress Roadsides). Rebuilt each time.";
            AssetDatabase.CreateAsset(bundle, path);
        }
        foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path)) Object.DestroyImmediate(o, true);
        return bundle;
    }

    /// <summary>The one material, made on first use. In Resources because the floating wreckage wears it too.</summary>
    static Material SheetMaterial()
    {
        const string colour = "Assets/Art/Textures/Roadside_Color.png", bumps = "Assets/Art/Textures/Roadside_Normal.png";
        string path = "Assets/Art/Resources/" + RoadsideMesh.MaterialPath + ".mat";
        var importer = (TextureImporter)AssetImporter.GetAtPath(bumps);
        if (importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; importer.SaveAndReimport(); }
        foreach (var texture in new[] { colour, bumps })
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(texture);
            if (t.anisoLevel == 4) continue;
            t.anisoLevel = 4; t.maxTextureSize = 2048;
            t.SaveAndReimport();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Surface")), path);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(colour));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(bumps));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
