using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Covers the open ground of the finished Mabuhay map with the plants of <see cref="GreeneryPlants"/> (the last step of the
/// build, and Bayanihan > Foliage > Refresh Greenery on its own):
/// <list type="bullet">
/// <item>patches over every open spot, chosen by how deep the flood is there, how much room there is, and what grows round it,
/// so a stand of reeds runs into talahib and lawn runs into cogon;</item>
/// <item>tufts and weeds in the gaps, shrubs in the yards, weeds along the foot of the walls and creepers over some of them.</item>
/// </list>
/// It takes the place of the first low grass and of the tall grass and bushes of the foliage pack. Trees, bananas and vines stay
/// where they are, and nothing changes in the WalterMart and Macaria zones. Nothing here is solid.
/// </summary>
public static class GreeneryBuilder
{
    public const string FieldName = "Greenery";
    public const string BundlePath = "Assets/Generated/Grass/Greenery.asset";
    public const string MaterialPath = FoliageImporter.MaterialFolder + "/M_GrassGreenery.mat";
    const float Cell = 0.5f;

    [MenuItem("Bayanihan/Foliage/Refresh Greenery", false, 41)]
    public static void FromMenu() => Debug.Log(Build(SceneManager.GetActiveScene(), MabuhayGameplayBuilder.EnsureSettings()));

    /// <summary>What the map is like, on a half-metre grid.</summary>
    sealed class Land
    {
        public Rect area;
        public int w, h;
        public bool[] open, quiet;          // quiet: open, but only low plants (a shop's front, round a landmark)
        public float[] room;                // metres to the nearest thing that is not open ground
        public MapHeightField field;
        public float ground;
        public List<List<Vector2>> kept;
        public readonly Dictionary<Vector2Int, List<Vector3>> placed = new Dictionary<Vector2Int, List<Vector3>>();    // x, z, radius
        public System.Random random = new System.Random(6011);

        public float R() => (float)random.NextDouble();
        public float Y(Vector2 p) => ground + (field != null ? field.Sample(p) : 0f);
        public Vector2 Centre(int i) => new Vector2(area.xMin + (i % w + 0.5f) * Cell, area.yMin + (i / w + 0.5f) * Cell);
        public int At(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - area.xMin) / Cell), y = Mathf.FloorToInt((p.y - area.yMin) / Cell);
            return x < 0 || y < 0 || x >= w || y >= h ? -1 : y * w + x;
        }
        public bool Protected(Vector2 p) => kept.Any(r => MapGeometry.Contains(r, p) || MapGeometry.DistanceToPolyline(r, p, out _) < 5f + 2f);     // the zone, its 5 m, and a plant's width
        public bool Crowded(Vector2 p, float radius)
        {
            var key = Vector2Int.FloorToInt(p / 4f);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (placed.TryGetValue(key + new Vector2Int(dx, dy), out var list))
                        foreach (var o in list) if ((new Vector2(o.x, o.y) - p).sqrMagnitude < (o.z + radius) * (o.z + radius)) return true;
            return false;
        }
        public void Take(Vector2 p, float radius)
        {
            var key = Vector2Int.FloorToInt(p / 4f);
            if (!placed.TryGetValue(key, out var list)) placed[key] = list = new List<Vector3>();
            list.Add(new Vector3(p.x, p.y, radius));
        }
    }

    public static string Build(Scene scene, BarangayMockSettings settings)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        var foliage = root != null ? root.transform.Find(FoliageBuilder.GroupName) : null;
        if (foliage == null) return "Greenery: no planted map in the open scene.";
        var old = foliage.Find(FieldName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Physics.SyncTransforms();

        var land = Survey(scene, settings, root.transform);
        int cut = ClearOld(foliage, land);

        var holder = new GameObject(FieldName);
        holder.transform.SetParent(foliage, false);
        var field = holder.AddComponent<GrassField>();
        var kinds = GreeneryPlants.All;
        (field.patches, field.middle, field.far, field.materials) = Assets();
        field.reach = kinds.Select(k => k.reach).ToArray();
        field.groundY = land.ground;
        var count = new int[kinds.Length];

        void Plant(int kind, Vector2 at, float yaw, float size, float lift = 0f)
        {
            field.instances.Add(new Vector4(at.x, at.y, yaw, kind));
            field.heights.Add(land.Y(at) - land.ground + lift);
            field.sizes.Add(size);
            count[kind]++;
        }

        Walls(land, Plant);
        Shrubs(land, Plant);
        Patches(land, Plant);
        Tufts(land, Plant);
        Carpet(land, Plant);

        EditorUtility.SetDirty(field);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        int Of(GreenUse use) => Enumerable.Range(0, kinds.Length).Where(k => kinds[k].use == use).Sum(k => count[k]);
        return "Greenery: " + field.Count + " plants of " + count.Count(n => n > 0) + " kinds (" + Of(GreenUse.Patch) + " patches, " + Of(GreenUse.Carpet) + " of lawn, " + Of(GreenUse.Tuft) + " tufts, " + Of(GreenUse.Shrub) +
               " shrubs, " + Of(GreenUse.WallFoot) + " along walls, " + Of(GreenUse.WallTop) + " creepers), in place of " + cut + " old ones.\n" +
               "Greenery by kind: " + string.Join(", ", Enumerable.Range(0, kinds.Length).Select(k => kinds[k].name + " " + count[k])) + ".";
    }

    // ------------------------------------------------------------------ the ground

    static readonly RaycastHit[] hits = new RaycastHit[32];

    static Land Survey(Scene scene, BarangayMockSettings settings, Transform root)
    {
        var layout = settings.Layout;
        var lib = settings.library;
        float scale = Mathf.Max(0.05f, settings.scale);
        var edge = MabuhayLevelBuilder.EdgeArea(settings, layout);
        var l = new Land
        {
            area = Rect.MinMaxRect(edge.xMin * scale, edge.yMin * scale, edge.xMax * scale, edge.yMax * scale), ground = root.position.y,
            field = AssetDatabase.LoadAssetAtPath<MapHeightField>(settings.generatedFolder + "/" + TerrainBuilder.FieldName),
            kept = InfillBuilder.Protected.SelectMany(z => layout.areas.Where(a => z.ids.Contains(a.osmId)).Select(a => a.outline)
                                          .Concat(layout.landmarks.Where(m => z.ids.Contains(m.id)).Select(m => m.footprint)))
                                          .Where(r => r != null && r.Count >= 3).Select(r => r.Select(p => p * scale).ToList()).ToList(),
        };
        l.w = Mathf.CeilToInt(l.area.width / Cell);
        l.h = Mathf.CeilToInt(l.area.height / Cell);
        l.open = new bool[l.w * l.h];
        l.quiet = new bool[l.w * l.h];

        // Open where the first thing under the sky, past the flood and a tree's trunk, is the ground.
        var terrain = root.Find(MapGroups.Ground);
        var soil = new HashSet<Collider>(terrain.GetComponentsInChildren<Collider>());
        for (int i = 0; i < l.open.Length; i++)
        {
            var p = l.Centre(i);
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, 60f, p.y), Vector3.down, hits, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float top = float.NegativeInfinity;
            bool ground = false;
            for (int k = 0; k < n; k++)
            {
                if (hits[k].collider.GetComponent<WaterSurface>() != null || hits[k].point.y <= top) continue;
                top = hits[k].point.y;
                ground = soil.Contains(hits[k].collider);
            }
            l.open[i] = ground;
        }

        UnderEaves(l, soil);

        void Around(Vector2 centre, float radius, System.Action<int> mark)
        {
            for (float x = centre.x - radius; x <= centre.x + radius + Cell; x += Cell)
                for (float y = centre.y - radius; y <= centre.y + radius + Cell; y += Cell)
                {
                    int i = l.At(new Vector2(x, y));
                    if (i >= 0 && (l.Centre(i) - centre).sqrMagnitude <= radius * radius) mark(i);
                }
        }
        void Along(List<Vector2> line, float half, System.Action<int> mark)
        {
            for (int k = 1; k < line.Count; k++)
            {
                Vector2 a = line[k - 1] * scale, b = line[k] * scale;
                for (float s = 0f, len = Vector2.Distance(a, b); s <= len; s += Cell) Around(Vector2.Lerp(a, b, len > 0f ? s / len : 0f), half, mark);
            }
        }
        foreach (var r in layout.roads) Along(r.points, lib.roadWidths.For(r.roadClass) * 0.5f * scale + Cell, i => l.open[i] = false);     // a cell more: a plant may stand in its cell's corner
        foreach (var w in layout.waterways) Along(w.points, lib.WaterWidth(w.kind) * 0.5f * scale, i => l.open[i] = false);
        // Residents, the hall's landing, the boat's start and the hazards stay easy to see and get to.
        foreach (var k in FoliageBuilder.KeepClearOf(scene)) Around(k.centre, k.radius, i => l.open[i] = false);
        foreach (var ring in l.kept)
        {
            var box = MapGeometry.BoundsOf(ring);
            for (float x = box.xMin - 8f; x <= box.xMax + 8f; x += Cell)
                for (float y = box.yMin - 8f; y <= box.yMax + 8f; y += Cell)
                {
                    int i = l.At(new Vector2(x, y));
                    if (i >= 0 && l.open[i] && l.Protected(l.Centre(i))) l.open[i] = false;
                }
        }

        l.room = Distance(l, i => !l.open[i]);

        // Low plants only: between a street and a building close to it, and round a landmark's buildings and paths (in the flood only tall plants show, so there it is as anywhere).
        var houses = new bool[l.open.Length];
        foreach (var name in new[] { MapGroups.Residential, MapGroups.Commercial, MapGroups.Landmarks })
        {
            var g = root.Find(name);
            if (g == null) continue;
            foreach (var c in g.GetComponentsInChildren<Collider>())
            {
                var b = c.bounds;
                if (b.size.x > 60f || b.size.z > 60f) continue;
                for (float x = b.min.x; x <= b.max.x; x += Cell) for (float y = b.min.z; y <= b.max.z; y += Cell) { int i = l.At(new Vector2(x, y)); if (i >= 0 && !l.open[i]) houses[i] = true; }
            }
        }
        var toHouse = Distance(l, i => houses[i]);
        foreach (var r in layout.roads.Where(r => r.roadClass >= RoadClass.Service))
            Along(r.points, lib.roadWidths.For(r.roadClass) * 0.5f * scale + 4f, i => { if (toHouse[i] < 4f) l.quiet[i] = true; });
        foreach (var m in layout.landmarks.Where(m => m.footprint != null && m.footprint.Count >= 3))
        {
            var box = MapGeometry.BoundsOf(m.footprint);
            for (float x = box.xMin * scale; x <= box.xMax * scale; x += Cell)
                for (float y = box.yMin * scale; y <= box.yMax * scale; y += Cell)
                { int i = l.At(new Vector2(x, y)); if (i >= 0 && l.Y(l.Centre(i)) > -0.05f && (toHouse[i] < 9f || l.room[i] < 5f) && MapGeometry.Contains(m.footprint, new Vector2(x, y) / scale)) l.quiet[i] = true; }
        }
        yards = toHouse;
        return l;
    }

    /// <summary>Two metres in under eaves and awnings from the open, as far as no wall is in the way: low plants only.</summary>
    static void UnderEaves(Land l, HashSet<Collider> soil)
    {
        for (int ring = 0; ring < 4; ring++)
        {
            var more = new List<int>();
            for (int i = 0; i < l.open.Length; i++)
            {
                int x = i % l.w, y = i / l.w;
                if (l.open[i] || x == 0 || y == 0 || x == l.w - 1 || y == l.h - 1) continue;
                var p = l.Centre(i);
                float floor = l.Y(p);
                foreach (int from in new[] { i - 1, i + 1, i - l.w, i + l.w })
                {
                    if (!l.open[from]) continue;
                    var q = l.Centre(from);
                    Vector3 a = new Vector3(q.x, floor + 0.35f, q.y), b = new Vector3(p.x, floor + 0.35f, p.y);
                    if (Physics.Linecast(a, b, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    // The ground itself, not a porch, and headroom over it.
                    if (!Physics.Raycast(b, Vector3.down, out var hit, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !soil.Contains(hit.collider)) continue;
                    if (Physics.CheckCapsule(b + Vector3.up * 0.1f, b + Vector3.up * 1.2f, 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    more.Add(i);
                    break;
                }
            }
            foreach (int i in more) l.open[i] = l.quiet[i] = true;
        }
    }

    static float[] yards;       // metres to the nearest building

    /// <summary>Metres from every cell to the nearest marked one (two sweeps, near enough).</summary>
    static float[] Distance(Land l, System.Func<int, bool> marked)
    {
        var d = new float[l.w * l.h];
        for (int i = 0; i < d.Length; i++) d[i] = marked(i) ? 0f : 999f;
        const float Side = Cell, Diagonal = Cell * 1.41f;
        for (int pass = 0; pass < 2; pass++)
        {
            int s = pass == 0 ? 1 : -1;
            for (int y = pass == 0 ? 0 : l.h - 1; y >= 0 && y < l.h; y += s)
                for (int x = pass == 0 ? 0 : l.w - 1; x >= 0 && x < l.w; x += s)
                {
                    int i = y * l.w + x;
                    void From(int dx, int dy, float cost)
                    {
                        int nx = x + dx * s, ny = y + dy * s;
                        if (nx >= 0 && ny >= 0 && nx < l.w && ny < l.h) d[i] = Mathf.Min(d[i], d[ny * l.w + nx] + cost);
                    }
                    From(-1, 0, Side); From(0, -1, Side); From(-1, -1, Diagonal); From(1, -1, Diagonal);
                }
        }
        return d;
    }

    /// <summary>Takes out the first low grass and the pack's tall grass and bushes, except beside WalterMart and Macaria.</summary>
    static int ClearOld(Transform foliage, Land land)
    {
        int cut = 0;
        foreach (var field in foliage.GetComponentsInChildren<GrassField>(true))
        {
            bool sloped = field.heights.Count == field.instances.Count;
            var keep = Enumerable.Range(0, field.instances.Count).Where(i => land.Protected(new Vector2(field.instances[i].x, field.instances[i].y))).ToList();
            cut += field.instances.Count - keep.Count;
            if (sloped) field.heights = keep.Select(i => field.heights[i]).ToList();
            field.instances = keep.Select(i => field.instances[i]).ToList();
            EditorUtility.SetDirty(field);
        }
        var plain = new HashSet<GameObject>(FoliageBuilder.LoadLibrary().species.Where(s => s.group == FoliageGroup.TallGrass || s.group == FoliageGroup.LowPlant || s.group == FoliageGroup.Bush).Select(s => s.prefab));
        foreach (var field in foliage.GetComponentsInChildren<InstancedFoliage>(true))
        {
            cut += field.plants.RemoveAll(p => plain.Contains(field.species[p.species].prefab) && !land.Protected(new Vector2(p.position.x, p.position.z)));
            EditorUtility.SetDirty(field);
        }
        return cut;
    }

    // ------------------------------------------------------------------ choosing and planting

    delegate void Planter(int kind, Vector2 at, float yaw, float size, float lift = 0f);

    static float Noise(Vector2 p, float size, float offset) => Mathf.PerlinNoise(offset + p.x / size, offset * 1.7f + p.y / size);

    /// <summary>
    /// The plant for a spot. Each kind has its own place in a slow pattern over the map and does best near it, so two or three
    /// kinds share a stand and the next stand is another mix; now and then anything that can live there comes up.
    /// </summary>
    static int Choose(Land l, GreenUse use, Vector2 at, float room, bool low)
    {
        float y = l.Y(at), a = Noise(at, 34f, 311f), b = Noise(at, 21f, 97f), total = 0f;
        bool stray = l.R() < 0.14f;
        var kinds = GreeneryPlants.All;
        var chance = new float[kinds.Length];
        for (int k = 0; k < kinds.Length; k++)
        {
            var kind = kinds[k];
            if (kind.use != use || y < kind.lowest || y > kind.highest) continue;
            if (low && kind.height > 0.5f) continue;
            // Lower towards the edges, where people walk and cut; the long grass keeps to the open.
            float tall = kind.height > 2f ? 1f : kind.height > 0.6f ? 0.5f : 0f, open = Mathf.InverseLerp(1.5f, 7f, room);
            float fits = y < -0.3f ? 1f : Mathf.Lerp(1f, 0.08f, Mathf.Abs(tall - open));
            float ka = 0.3f + 0.4f * Mathf.Repeat(k * 0.618f, 1f), kb = 0.3f + 0.4f * Mathf.Repeat(k * 0.4142f + 0.3f, 1f);
            float near = stray ? 0.4f : Mathf.Exp(-((a - ka) * (a - ka) + (b - kb) * (b - kb)) / 0.018f) + 0.004f;
            total += chance[k] = kind.weight * fits * near;
        }
        if (total <= 0f) return -1;
        float pick = l.R() * total;
        for (int k = 0; k < kinds.Length; k++) if ((pick -= chance[k]) < 0f && chance[k] > 0f) return k;
        return -1;
    }

    static void Patches(Land l, Planter plant)
    {
        const float Gap = 2.7f;
        for (float y = l.area.yMin; y < l.area.yMax; y += Gap)
            for (float x = l.area.xMin; x < l.area.xMax; x += Gap)
            {
                var at = new Vector2(x + l.R() * Gap, y + l.R() * Gap);
                int i = l.At(at);
                if (i < 0 || !l.open[i] || l.room[i] < 1.15f) continue;
                int k = Choose(l, GreenUse.Patch, at, l.room[i], l.quiet[i]);
                if (k < 0) continue;
                float half = GreeneryPlants.All[k].width * 0.5f, size = Mathf.Min(l.R() * 0.4f + 0.82f, (l.room[i] + 0.35f) / half);
                if (size < 0.6f || l.Crowded(at, half * size * 0.45f)) continue;
                plant(k, at, l.R() * 360f, size);
                l.Take(at, half * size * 0.55f);
            }
    }

    /// <summary>Low grass under and between the rest, wherever the ground is out of the flood: no bare green between two plants.</summary>
    static void Carpet(Land l, Planter plant)
    {
        const float Gap = 1.7f;
        for (float y = l.area.yMin; y < l.area.yMax; y += Gap)
            for (float x = l.area.xMin; x < l.area.xMax; x += Gap)
            {
                var at = new Vector2(x + l.R() * Gap, y + l.R() * Gap);
                int i = l.At(at);
                if (i < 0 || !l.open[i] || l.room[i] < 0.45f) continue;
                int k = Choose(l, GreenUse.Carpet, at, 1.5f, false);
                if (k >= 0) plant(k, at, l.R() * 360f, Mathf.Min(0.85f + l.R() * 0.3f, (l.room[i] + 0.25f) / (GreeneryPlants.All[k].width * 0.5f)));
            }
    }

    static void Tufts(Land l, Planter plant)
    {
        const float Gap = 1f;
        for (float y = l.area.yMin; y < l.area.yMax; y += Gap)
            for (float x = l.area.xMin; x < l.area.xMax; x += Gap)
            {
                var at = new Vector2(x + l.R() * Gap, y + l.R() * Gap);
                int i = l.At(at);
                if (i < 0 || !l.open[i] || l.room[i] < 0.5f || l.R() > 0.7f || l.Crowded(at, 0.35f)) continue;
                int k = Choose(l, GreenUse.Tuft, at, l.room[i], l.quiet[i]);
                if (k < 0) continue;
                plant(k, at, l.R() * 360f, 0.75f + l.R() * 0.55f);
                l.Take(at, 0.45f);
            }
    }

    /// <summary>What people plant round their houses, and what comes up by itself in the open.</summary>
    static void Shrubs(Land l, Planter plant)
    {
        const float Gap = 3f;
        for (float y = l.area.yMin; y < l.area.yMax; y += Gap)
            for (float x = l.area.xMin; x < l.area.xMax; x += Gap)
            {
                var at = new Vector2(x + l.R() * Gap, y + l.R() * Gap);
                int i = l.At(at);
                if (i < 0 || !l.open[i] || l.quiet[i] || l.room[i] < 0.8f) continue;
                if (l.R() > (yards[i] < 7f ? 0.3f : 0.022f)) continue;
                int k = Choose(l, GreenUse.Shrub, at, 3f, false);
                if (k < 0) continue;
                float half = GreeneryPlants.All[k].width * 0.5f, size = Mathf.Min(0.8f + l.R() * 0.4f, (l.room[i] + 0.3f) / half);
                if (size < 0.65f || l.Crowded(at, half * size)) continue;
                plant(k, at, l.R() * 360f, size);
                l.Take(at, half * size * 0.8f);
            }
    }

    /// <summary>Weeds along the foot of walls and houses on dry ground, and creepers over some of the walls.</summary>
    static void Walls(Land l, Planter plant)
    {
        var kinds = GreeneryPlants.All;
        var foot = Enumerable.Range(0, kinds.Length).Where(k => kinds[k].use == GreenUse.WallFoot).ToArray();
        var top = Enumerable.Range(0, kinds.Length).Where(k => kinds[k].use == GreenUse.WallTop).ToArray();
        var ways = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        var near = new Dictionary<Vector2Int, List<Vector2>>[] { new Dictionary<Vector2Int, List<Vector2>>(), new Dictionary<Vector2Int, List<Vector2>>() };
        bool Free(int set, Vector2 p, float gap)
        {
            var key = Vector2Int.FloorToInt(p / 4f);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                if (near[set].TryGetValue(key + new Vector2Int(dx, dy), out var list) && list.Any(o => (o - p).sqrMagnitude < gap * gap)) return false;
            return true;
        }
        void Use(int set, Vector2 p) { var key = Vector2Int.FloorToInt(p / 4f); if (!near[set].TryGetValue(key, out var list)) near[set][key] = list = new List<Vector2>(); list.Add(p); }

        for (int i = 0; i < l.open.Length; i++)
        {
            if (!l.open[i] || l.room[i] > 0.75f) continue;
            var p = l.Centre(i);
            float y = l.Y(p);
            foreach (var way in ways)
            {
                if (!Physics.Raycast(new Vector3(p.x, y + 0.45f, p.y), way, out var hit, 0.85f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.2f || hit.rigidbody != null) continue;
                Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized, run = Vector3.Cross(Vector3.up, n);
                Vector2 at = new Vector2(hit.point.x, hit.point.z);
                float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
                // The same face on both sides for the plant's length, or it would hang off the wall's end.
                bool Whole(float half) => new[] { -half, half }.All(s => Physics.Raycast(hit.point + run * s + n * 0.5f, -n, out var e, 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Vector3.Dot(e.normal, n) > 0.95f);

                var name = hit.collider.name;
                bool wall = name.StartsWith("Walls ") || name.StartsWith("Wall");
                if (wall && Free(1, at, 2.3f) && Noise(at, 30f, 53f) > 0.52f && l.R() < 0.3f && Whole(1.05f))
                {
                    // Its top: the first thing under the sky just inside the face.
                    var inside = hit.point - n * 0.07f;
                    if (Physics.Raycast(new Vector3(inside.x, y + 6f, inside.z), Vector3.down, out var over, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && over.collider == hit.collider
                        && over.point.y - y > 1.1f && over.point.y - y < 3.4f && over.point.y > 0.5f)
                    {
                        int k = top[Mathf.FloorToInt(Mathf.Clamp01(Mathf.InverseLerp(0.25f, 0.75f, Noise(at, 45f, 211f))) * 0.999f * top.Length)];
                        plant(k, new Vector2(inside.x, inside.z), yaw, 0.85f + l.R() * 0.3f, over.point.y - l.Y(new Vector2(inside.x, inside.z)) - 0.1f);
                        Use(1, at);
                    }
                }
                if (y < 0.05f || !Free(0, at, 2.1f) || l.R() > (l.quiet[i] ? 0.25f : 0.6f) || !Whole(0.9f)) continue;
                plant(foot[l.R() < (Noise(at, 25f, 71f) - 0.25f) * 2f ? 0 : 1], at, yaw, (l.quiet[i] ? 0.55f : 0.8f) + l.R() * 0.35f);
                Use(0, at);
            }
        }
    }

    // ------------------------------------------------------------------ assets

    /// <summary>The meshes in their three versions, and the one material they share, brought up to date each time.</summary>
    public static (Mesh[] near, Mesh[] middle, Mesh[] far, Material[] materials) Assets()
    {
        PlaceholderBaker.EnsureFolder("Assets/Generated/Grass");
        var bundle = AssetDatabase.LoadAssetAtPath<MockMeshBundle>(BundlePath);
        if (bundle == null)
        {
            bundle = ScriptableObject.CreateInstance<MockMeshBundle>();
            bundle.note = "Generated by GreeneryBuilder (Bayanihan > Foliage > Refresh Greenery). Brought up to date each time.";
            AssetDatabase.CreateAsset(bundle, BundlePath);
        }
        // Written over the ones that are there, so a saved map keeps its links to them.
        var there = AssetDatabase.LoadAllAssetRepresentationsAtPath(BundlePath).ToDictionary(o => o.name);
        T Keep<T>(T made) where T : Object
        {
            if (there.TryGetValue(made.name, out var o) && o is T old)
            {
                EditorUtility.CopySerialized(made, old);
                Object.DestroyImmediate(made);
                there.Remove(old.name);
                return old;
            }
            AssetDatabase.AddObjectToAsset(made, bundle);
            return made;
        }

        var sheet = new Texture2D(GreeneryMesh.Columns * GreeneryMesh.ColumnPixels, GreeneryMesh.PaletteHeight, TextureFormat.RGBA32, false) { name = "Greenery palette", wrapMode = TextureWrapMode.Clamp };
        sheet.SetPixels32(GreeneryMesh.Palette());
        sheet.Apply(false, false);
        sheet = Keep(sheet);
        var versions = new Mesh[3][];
        for (int d = 0; d < 3; d++)
        {
            versions[d] = new Mesh[GreeneryPlants.All.Length];
            for (int k = 0; k < versions[d].Length; k++)
                versions[d][k] = Keep(GreeneryPlants.Make(k, d));
        }

        foreach (var o in there.Values) Object.DestroyImmediate(o, true);       // plants that are no longer made

        PlaceholderBaker.EnsureFolder(FoliageImporter.MaterialFolder);
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Foliage")), MaterialPath);
        m.shader = Shader.Find("Bayanihan/Foliage");
        m.SetTexture("_BaseMap", sheet);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Cull", 0f);
        m.SetFloat("_Smoothness", 0.08f);
        m.EnableKeyword("_BAYANIHAN_MEADOW");
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        EditorUtility.SetDirty(bundle);
        AssetDatabase.SaveAssets();
        return (versions[0], versions[1], versions[2], new[] { m });
    }
}
