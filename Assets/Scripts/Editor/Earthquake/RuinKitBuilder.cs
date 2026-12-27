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

/// <summary>
/// Makes the ruined houses of Earthquake Mission 1 out of the houses that stand along its route: Bayanihan > Earthquake > Build
/// Ruin Kit. Each house gives two cracked, two broken and one collapsed (grades 1, 2 and 3), with the pivot, facing and place of
/// the house itself, so one can stand in for the other. The breaking is in <see cref="RuinCutter"/>; here is what breaks where.
/// The same every time, and safe to run again: it rewrites the same assets.
/// </summary>
public static class RuinKitBuilder
{
    public const string Folder = "Assets/Prefabs/Ruins";
    const string Generated = "Assets/Generated/Ruins";

    /// <summary>The most triangles for a ruin of a row house, of a street model, and for the rubble at its foot.</summary>
    public const int RowTriangles = 1200, StreetTriangles = 7000, RubbleTriangles = 500;
    /// <summary>How far rubble may lie past the front of the house, and past its sides (metres).</summary>
    public const float FrontReach = 2.5f, SideReach = 0.6f;
    /// <summary>How many of grade 1, 2 and 3 are made of each house.</summary>
    static readonly int[] Each = { 0, 2, 2, 1 };

    /// <summary>One finished ruin. Its size is that of the house it was, without the rubble.</summary>
    public sealed class Ruin
    {
        public GameObject prefab, source;
        public int grade;
        public Vector3 size;
    }

    internal enum Fall { Corner, Front, Roof }
    internal enum Collapse { Lean, Soft, Heap }

    /// <summary>A house the kit is made from. Below <see cref="masonry"/> (metres) its walls are block and plaster; above it, sheet and board.</summary>
    internal struct Source
    {
        public string path, label;
        public float masonry;
        public Fall first, second;
        public Collapse end;
        public bool Street => path.StartsWith(OutputAssetImporter.Folder);
    }

    internal static Source Row(string name, float masonry, Fall first, Fall second, Collapse end) => new Source
    { path = "Assets/Prefabs/Residential/BAY_I_" + name + ".prefab", label = name, masonry = masonry, first = first, second = second, end = end };

    // Labelled as in the map's house names (BAY_I_Out_...).
    internal static Source Street(string name, float masonry, Fall first, Fall second, Collapse end) => new Source
    { path = OutputAssetImporter.Folder + "/" + name + "/" + name + ".prefab", label = "Out_" + name, masonry = masonry, first = first, second = second, end = end };

    /// <summary>The houses there are most of within 60 m of the route, one of each family and look.</summary>
    internal static readonly Source[] Sources =
    {
        Row("SariSari_F", 99f, Fall.Corner, Fall.Roof, Collapse.Lean),
        Row("SariSari_K", 99f, Fall.Front, Fall.Corner, Collapse.Heap),
        Row("SariSari_P", 99f, Fall.Roof, Fall.Front, Collapse.Lean),
        Row("TinShack_A", 0f, Fall.Corner, Fall.Front, Collapse.Heap),
        Row("TarpShack_B", 1f, Fall.Corner, Fall.Roof, Collapse.Lean),
        Row("Shanty2F_H", 2.4f, Fall.Corner, Fall.Front, Collapse.Soft),
        Row("Shanty2F_D", 2.4f, Fall.Roof, Fall.Corner, Collapse.Soft),
        Street("Street_House_14_Timber_Garden_House", 2.7f, Fall.Front, Fall.Corner, Collapse.Soft),
        Street("Street_House_46_White_Parapet_Box", 99f, Fall.Corner, Fall.Roof, Collapse.Heap),
        Street("Street_House_62_Bougainvillea_Fence_House", 99f, Fall.Corner, Fall.Front, Collapse.Lean),
    };

    // ------------------------------------------------------------------ the kit

    [MenuItem("Bayanihan/Earthquake/Build Ruin Kit")]
    static void BuildMenu() => Debug.Log("RuinKitBuilder: " + BuildAll());

    [MenuItem("Bayanihan/Earthquake/Build Ruin Kit", true)]
    static bool BuildValidate() => !Application.isPlaying;

    static string NameOf(Source from, int grade, int n) => "Ruin_G" + grade + "_" + from.label + "_" + (n + 1);

    /// <summary>Makes the whole kit. The answer says what each ruin costs to draw, and what is wrong with it if anything is.</summary>
    public static string BuildAll()
    {
        PlaceholderBaker.EnsureFolder(Folder);
        PlaceholderBaker.EnsureFolder(Generated);
        var concrete = Concrete();
        var log = new List<string>();
        int made = 0;
        foreach (var from in Sources)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(from.path);
            if (prefab == null) { log.Add(from.path + " is missing: no ruins of it."); continue; }
            var house = ShapeOf(prefab, out var materials);
            for (int grade = 1; grade <= 3; grade++)
                for (int n = 0; n < Each[grade]; n++, made++)
                    log.Add(Save(NameOf(from, grade, n), Make(house, from, grade, n), materials, concrete, from.Street));
        }
        AssetDatabase.SaveAssets();
        return made + " ruins in " + Folder + ".\n" + string.Join("\n", log);
    }

    /// <summary>Every ruin of the kit that has been built.</summary>
    public static List<Ruin> All()
    {
        var all = new List<Ruin>();
        foreach (var from in Sources)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(from.path);
            if (source == null) continue;
            for (int grade = 1; grade <= 3; grade++)
                for (int n = 0; n < Each[grade]; n++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + NameOf(from, grade, n) + ".prefab");
                    if (prefab != null) all.Add(new Ruin { prefab = prefab, source = source, grade = grade, size = PlaceholderLibrary.Measure(source) });
                }
        }
        return all;
    }

    /// <summary>The ruins of one house, given its prefab or the model file that prefab is made of.</summary>
    public static List<Ruin> For(GameObject sourcePrefab)
    {
        if (sourcePrefab == null) return new List<Ruin>();
        // The prefab and its model file have the same name, in different folders for the packs.
        string name = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sourcePrefab));
        return All().Where(r => Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(r.source)) == name).ToList();
    }

    // ------------------------------------------------------------------ in and out of the project

    /// <summary>
    /// A house prefab as loose triangles in its own space, sorted into pieces, and the project materials it is drawn with on the
    /// map (<see cref="RuinCutter.Face.material"/> counts them).
    /// </summary>
    public static Shape ShapeOf(GameObject prefab, out List<Material> materials)
    {
        var s = new Shape();
        materials = new List<Material>();
        // On the map all houses of the two packs are drawn with one shared material (RowBuilder).
        var shared = OutputAssetImporter.IsFromOutput(prefab) ? null : AssetDatabase.LoadAssetAtPath<Material>(RowBuilder.SharedMaterialPath);
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var drawn = filter.GetComponent<MeshRenderer>();
            if (filter.sharedMesh == null || drawn == null || !drawn.enabled) continue;
            RuinCutter.Add(s, filter.sharedMesh, prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, materials.Count);
            var own = drawn.sharedMaterials;
            for (int i = 0; i < filter.sharedMesh.subMeshCount; i++) materials.Add(shared != null ? shared : own[Mathf.Min(i, own.Length - 1)]);
        }
        RuinCutter.FindParts(s);
        return s;
    }

    internal static string Save(string name, Made made, List<Material> materials, Material concrete, bool street, string folder = Folder, string generated = Generated)
    {
        var root = new GameObject(name);
        try
        {
            var surface = BarangayMockBuilder.SlipperySurface();
            Renderer Child(string what, Shape s, string mesh)
            {
                var go = new GameObject(what);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = Store(RuinCutter.ToMesh(s, mesh, out var used), generated);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = used.Select(m => m == RuinCutter.Concrete ? concrete : materials[m]).ToArray();
                return r;
            }

            var house = Child("House", made.house, name);
            var levels = new List<LOD> { new LOD(RowBuilder.CullBelowScreenHeight, new[] { house }) };
            if (made.rubble.faces.Count > 0)
            {
                var rubble = Child("Rubble", made.rubble, name + "_Rubble");
                // From about 60 m the rubble is a few pixels in the dust; the house goes on without it.
                levels.Insert(0, new LOD(0.06f, new[] { house, rubble }));
                var fell = new GameObject("Fell").transform;
                fell.SetParent(root.transform, false);
                fell.localRotation = Quaternion.LookRotation(made.fell);
            }
            if (made.smoulder is Vector3 hottest)
            {
                var smoulder = new GameObject("Smoulder").transform;
                smoulder.SetParent(root.transform, false);
                smoulder.localPosition = hottest;
            }
            BarangayMockBuilder.SolidWhereDrawn(root, surface);
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(levels.ToArray());
            lod.RecalculateBounds();
            // Not an occluder: a ruin has holes to look through.
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + name + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }

        int body = RuinCutter.Triangles(made.house), loose = RuinCutter.Triangles(made.rubble), most = street ? StreetTriangles : RowTriangles;
        return name + ": " + body + " + " + loose + " triangles" + (body > most || loose > RubbleTriangles ? " OVER BUDGET" : "") +
               (made.house.unfilled > 0 ? ", " + made.house.unfilled + " cuts not filled" : "") + ".";
    }

    /// <summary>Saves a mesh over the one of the same name, so the prefabs that use it keep it.</summary>
    static Mesh Store(Mesh mesh, string folder)
    {
        string path = folder + "/" + mesh.name + ".asset";
        var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (stored == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        stored.Clear();
        EditorUtility.CopySerialized(mesh, stored);
        EditorUtility.SetDirty(stored);
        Object.DestroyImmediate(mesh);
        return stored;
    }

    /// <summary>The one material for everything the houses did not have: broken block, inner plaster, bars, furniture, cracks, rubble.</summary>
    public static Material Concrete()
    {
        PlaceholderBaker.EnsureFolder(Generated);
        const int side = 512;
        string map = Generated + "/Ruin_Concrete.png", path = Generated + "/Ruin_Concrete.mat";
        var tex = new Texture2D(side, side, TextureFormat.RGB24, false);
        tex.SetPixels32(Paint(side));
        File.WriteAllBytes(map, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(map);
        var import = (TextureImporter)AssetImporter.GetAtPath(map);
        import.wrapMode = TextureWrapMode.Repeat;
        import.maxTextureSize = side;
        import.SaveAndReimport();

        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Surface")), path);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(map));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.08f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ what happens to a house

    /// <summary>A ruin before it is saved: the house, the loose rubble, and which way it fell.</summary>
    internal sealed class Made
    {
        public Shape house, rubble = new Shape();
        public Vector3 fell = Vector3.forward;
        /// <summary>Where a burnt house still smokes. None for a ruin of the earthquake.</summary>
        public Vector3? smoulder;
    }

    /// <summary>What the steps share.</summary>
    internal sealed class Work
    {
        public Source from;
        public Shape house;
        public List<Room> rooms;
        public Bounds box;
        public System.Random random;
        public float side;              // -1 or 1: the side it is worst on
        public float R(float a, float b) => RuinCutter.Range(random, a, b);
        public float Front => rooms[0].max.z;
        public float Edge => side > 0f ? rooms[0].max.x : rooms[0].min.x;
    }

    /// <summary>Ruins a house. Pure geometry: the same house, grade and number always give the same ruin.</summary>
    internal static Made Make(Shape source, Source from, int grade, int n)
    {
        int seed = grade * 101 + n * 17;
        foreach (char c in from.label) seed = (seed * 31 + c) & 0xffffff;       // string.GetHashCode changes from run to run
        var w = new Work { from = from, house = source.Copy(), rooms = RuinCutter.Rooms(source), box = source.Bounds, random = new System.Random(seed) };
        w.side = ((seed >> 3) + n) % 2 == 0 ? 1f : -1f;
        if (w.rooms.Count == 0) w.rooms.Add(new Room { min = w.box.min, max = w.box.max });
        var made = new Made();
        if (grade == 1) Cracked(w, made);
        else if (grade == 2) Broken(w, made, n == 0 ? from.first : from.second);
        else Collapsed(w, made);
        made.house = w.house;
        return made;
    }

    /// <summary>Grade 1. The house stands; everything is drawn on it or hangs off it.</summary>
    static void Cracked(Work w, Made made)
    {
        var whole = w.house.Copy();             // to look for the walls on, without what is being added
        var openings = RuinCutter.Openings(whole, w.rooms);
        Cracks(w, whole, openings, 6);
        Patches(w, whole, openings, 3);
        int panes = 0;
        foreach (var o in openings.Where(o => !o.Door && o.height < 1.4f)) if (panes++ < 3) Shatter(w, o);
        SlippedSheet(w, whole);
        Gutter(w, whole);
        for (int i = 0; i < 5; i++)
        {
            float size = w.R(0.1f, 0.26f);
            RuinCutter.Box(w.house, new Vector3(w.R(w.rooms[0].min.x, w.rooms[0].max.x), size * 0.25f, w.Front + w.R(0.25f, 0.8f)), new Vector3(size * 1.4f, size, size),
                           RuinCutter.Turned(Vector3.up, w.R(0f, 180f)), RuinCutter.Blocks, i % 2 == 0 ? RuinCutter.Pale : RuinCutter.Rubble, false, w.random);
        }
    }

    /// <summary>Grade 2. A part of the house is gone, and the rooms behind it show.</summary>
    static void Broken(Work w, Made made, Fall fall)
    {
        var yard = Yard(w);
        RuinCutter.Line(w.house, w.rooms);
        Room low = w.rooms[0], high = w.rooms[w.rooms.Count - 1];
        float height = high.max.y - low.min.y, deep = low.Size.z, wide = low.Size.x;
        Vector3 up = Vector3.up, right = Vector3.right, ground = new Vector3(low.Middle.x, low.min.y, low.Middle.z);
        float rough = Mathf.Min(0.24f, wide * 0.06f);
        Break cut;
        switch (fall)
        {
            case Fall.Corner:
                // Slanting back as it goes up, so what is left of the roof still has a wall under it.
                var corner = new Vector3(w.Edge, low.min.y, w.Front);
                var diagonal = new Vector3(w.side, 0f, 1f).normalized;
                cut = Break.Jagged(corner - diagonal * Mathf.Min(wide, deep) * w.R(0.34f, 0.44f), diagonal + up * w.R(0.3f, 0.42f), up, height * 1.5f, rough, w.random);
                break;
            case Fall.Front:
                cut = Break.Jagged(new Vector3(ground.x, low.min.y + height * 0.3f, w.Front - deep * w.R(0.16f, 0.22f)), new Vector3(w.side * 0.22f, w.R(0.35f, 0.45f), 1f), right + up * 0.7f,
                                   (wide + height) * 0.9f, rough, w.random);
                break;
            default:
                cut = Break.Jagged(ground + up * height * w.R(0.66f, 0.74f), new Vector3(w.side * 0.55f, 1f, 0.28f), new Vector3(1f, 0f, -0.9f), (wide + deep) * 0.8f, rough * 1.2f, w.random);
                break;
        }
        w.house = RuinCutter.Cut(w.house, cut);
        foreach (var r in w.rooms) Furnish(w, r, cut);
        Bars(w, w.house, 7);
        var left = w.house.Copy();
        Cracks(w, left, RuinCutter.Openings(left, w.rooms), 3);
        w.house.Add(yard);

        made.fell = new Vector3(cut.away.x, 0f, cut.away.z).normalized;
        float pile = Mathf.Clamp(height * 0.2f, 0.45f, 0.8f);
        var heaps = new List<Heap> { new Heap(w, fall == Fall.Front, w.R(1.5f, 2f), pile) };
        if (fall != Fall.Front) heaps.Add(new Heap(w, pile * 0.8f, 0.55f));
        Rubble(w, made.rubble, heaps, 20);
    }

    /// <summary>Grade 3. Nobody could be living in it.</summary>
    static void Collapsed(Work w, Made made)
    {
        var yard = Yard(w);
        RuinCutter.Line(w.house, w.rooms);
        Room low = w.rooms[0], high = w.rooms[w.rooms.Count - 1];
        float floor = low.min.y, height = low.Size.y;
        var middle = new Vector3(low.Middle.x, floor, low.Middle.z);
        made.fell = new Vector3(w.side * 0.6f, 0f, 1f).normalized;
        float pile = 0.7f;
        if (w.from.end == Collapse.Lean)
        {
            var corner = new Vector3(-w.side > 0f ? low.max.x : low.min.x, floor + height, w.Front);
            w.house = RuinCutter.Cut(w.house, Break.Jagged(corner - new Vector3(-w.side, 0.9f, 1f) * 0.45f, new Vector3(-w.side, 0.8f, 1f), Vector3.right, 5f, 0.18f, w.random));
            Bars(w, w.house, 5);
            var left = w.house.Copy();
            Cracks(w, left, RuinCutter.Openings(left, w.rooms), 4);
            // Racked over: the floor stays where it was and every wall leans the same way.
            Vector3 lean = made.fell * Mathf.Tan(w.R(10f, 14f) * Mathf.Deg2Rad);
            w.house.Bend(p => p + lean * Mathf.Max(0f, p.y - floor) + Vector3.down * Mathf.Max(0f, p.y - floor) * 0.04f);
        }
        else if (w.from.end == Collapse.Soft)
        {
            const float left = 0.34f;           // of the ground floor's height
            float joint = low.max.y + 0.02f;
            var cut = Break.Jagged(new Vector3(middle.x, joint, middle.z), Vector3.up, new Vector3(1f, 0f, 0.8f), (low.Size.x + low.Size.z) * 0.8f, 0.1f, w.random);
            var under = RuinCutter.Cut(w.house, cut);
            var over = RuinCutter.Cut(w.house, cut.Other());
            var tilt = RuinCutter.Turned(Vector3.forward, -w.side * w.R(5f, 7f)) * RuinCutter.Turned(Vector3.right, w.R(5f, 8f));
            var hinge = new Vector3(middle.x, joint, middle.z);
            var drop = new Vector3(w.side * 0.2f, -height * (1f - left) + 0.05f, 0.25f);
            // The columns give way: the walls fold and push out, down to where the floor above now lies.
            under.Bend(p =>
            {
                float up = Mathf.Max(0f, p.y - floor), k = Mathf.Sin(Mathf.Clamp01(up / height) * Mathf.PI);
                float lid = (hinge + tilt * (new Vector3(p.x, joint, p.z) - hinge) + drop).y - floor;
                return new Vector3(p.x + (p.x - middle.x) * 0.09f * k + Mathf.Sin(p.z * 2.3f + p.y * 3f) * 0.12f * k, Mathf.Min(p.y, floor) + up * Mathf.Clamp(lid / height, 0.04f, 0.6f),
                                   p.z + (p.z - middle.z) * 0.09f * k + Mathf.Sin(p.x * 2.1f + p.y * 4f) * 0.12f * k);
            });
            over.Bend(p => hinge + tilt * (p - hinge) + drop);
            under.Add(over);
            w.house = under;
            Bars(w, w.house, 6);
            pile = Mathf.Max(0.8f, height * left + 0.1f);
        }
        else
        {
            var along = new Vector3(1f, 0f, 0.8f);
            var stubs = RuinCutter.Cut(w.house, Break.Jagged(middle + Vector3.up * height * 0.3f, new Vector3(w.side * 0.12f, 1f, 0.15f), along, (low.Size.x + low.Size.z) * 0.8f, 0.3f, w.random));
            float eaves = high.max.y - 0.22f;
            var roof = RuinCutter.Cut(w.house, Break.Jagged(new Vector3(middle.x, eaves, middle.z), Vector3.up, along, (low.Size.x + low.Size.z) * 0.8f, 0.08f, w.random).Other());
            // What stood in front (an awning's posts) goes down with the walls.
            var tilt = RuinCutter.Turned(Vector3.forward, -w.side * w.R(8f, 11f)) * RuinCutter.Turned(Vector3.right, w.R(6f, 9f));
            var hinge = new Vector3(middle.x, eaves, middle.z);
            var drop = new Vector3(w.side * 0.15f, floor + 0.62f - eaves, 0.3f);
            roof.Bend(p => hinge + tilt * (p - hinge) + drop);
            stubs.Add(roof);
            w.house = stubs;
            // The heap the roof lies on: slabs of wall, one against the other.
            for (int i = 0; i < 5; i++)
                RuinCutter.Box(w.house, new Vector3(middle.x + (i - 2) * low.Size.x * 0.2f, floor + 0.3f, middle.z + w.R(-0.3f, 0.35f) * low.Size.z), new Vector3(w.R(0.8f, 1.3f), 0.14f, w.R(0.8f, 1.5f)),
                               RuinCutter.Turned(new Vector3(w.R(-1f, 1f), 0f, w.R(-1f, 1f)), w.R(15f, 35f)), RuinCutter.Blocks, -1, true, w.random);
            Bars(w, w.house, 7);
        }
        w.house.Add(yard);
        Rubble(w, made.rubble, new List<Heap> { new Heap(w, true, w.R(1.7f, 2.1f), pile), new Heap(w, pile * 0.9f, 0.95f) }, 24);
    }

    /// <summary>Takes the front yard of a street model (fence, gate, pots) off the house: walls falling behind it leave it standing.</summary>
    internal static Shape Yard(Work w)
    {
        var yard = new Shape();
        if (!w.from.Street) return yard;
        yard.parts.AddRange(w.house.parts);
        // Not what hangs on the wall or from the eaves: an air conditioner, a flower pot.
        bool InYard(RuinCutter.Part p) => !p.body && p.min.z > w.Front - 0.05f && p.max.y < 2.2f && (p.min.y < 0.5f || (p.min.z > w.Front + 0.1f && p.min.y < 1.7f));
        yard.faces.AddRange(w.house.faces.Where(f => InYard(w.house.parts[f.part])));
        w.house.faces.RemoveAll(f => InYard(w.house.parts[f.part]));
        return yard;
    }

    // ------------------------------------------------------------------ on the walls

    /// <summary>The wall behind a point, if it is there at the depth it should be and nothing stands in front of it.</summary>
    internal static bool OnWall(Shape house, Vector3 p, Vector3 outward, float depth, out Vector3 on)
    {
        Vector3 from = p + outward * (depth - Vector3.Dot(p, outward) + 0.5f);
        bool hit = RuinCutter.Hit(house, from, -outward, 0.7f, out float far, out int face);
        on = from - outward * far;
        return hit && Mathf.Abs(far - 0.5f) < 0.012f && Vector3.Dot(house.faces[face].Cross.normalized, outward) > 0.98f;
    }

    /// <summary>How deep the wall beside an opening lies, or false if there is none.</summary>
    internal static bool WallBeside(Shape house, RuinCutter.Opening o, Vector3 p, out float depth)
    {
        depth = 0f;
        if (!RuinCutter.Hit(house, p + o.outward * 0.4f, -o.outward, 0.8f, out float far, out int face)) return false;
        depth = Vector3.Dot(p, o.outward) + 0.4f - far;
        return Vector3.Dot(house.faces[face].Cross.normalized, o.outward) > 0.98f;
    }

    /// <summary>
    /// Cracks that climb away from the corners of windows and doors, the way shaking opens a block wall, and then, if there are
    /// not enough of those, up across the bare walls from their feet.
    /// </summary>
    static void Cracks(Work w, Shape house, List<RuinCutter.Opening> openings, int most)
    {
        int made = 0;
        void Try(RuinCutter.Opening o, Vector3 start, float lr, float ud)
        {
            if (made < most && start.y < w.from.masonry && WallBeside(house, o, start, out float depth) && Crack(w, house, o, start, depth, lr, ud)) made++;
        }
        for (int round = 0; round < 2; round++)
            foreach (var o in openings)
            {
                // First the corners on the worse side, then the ones across from them.
                float lr = (o.outward.z > 0.5f ? -w.side : 1f) * (round == 0 ? 1f : -1f), ud = round == 0 || o.Door ? 1f : -1f;
                Try(o, o.middle + o.Right * lr * (o.width * 0.5f + 0.05f) + Vector3.up * ud * (o.height * 0.5f + 0.05f), lr, ud);
            }
        foreach (var r in w.rooms)
            foreach (var way in new[] { Vector3.forward, Vector3.right, Vector3.left })
            {
                var wall = new RuinCutter.Opening { outward = way };
                float half = Mathf.Abs(Vector3.Dot(r.Size, wall.Right)) * 0.5f, lr = w.R(-1f, 1f) > 0f ? 1f : -1f;
                Vector3 foot = r.Middle + way * Mathf.Abs(Vector3.Dot(r.Size, way)) * 0.5f;
                foot.y = r.min.y + w.R(0.25f, 0.6f);
                Try(wall, foot - wall.Right * lr * half * w.R(0.2f, 0.75f), lr, 1f);
            }
    }

    /// <summary>One crack, narrowing as it goes, for as long as there is flat wall under it.</summary>
    static bool Crack(Work w, Shape house, RuinCutter.Opening o, Vector3 start, float depth, float lr, float ud)
    {
        var points = new List<Vector3>();
        float length = w.R(1.2f, 2.4f), gone = 0f;
        Vector3 p = start;
        for (int i = 0; gone < length && OnWall(house, p, o.outward, depth, out var on); i++)
        {
            points.Add(on + o.outward * 0.012f);
            // Along a joint, then up through one: steps, but worn ones.
            var step = i % 2 == 0 ? o.Right * lr * w.R(0.03f, 0.12f) + Vector3.up * ud * w.R(0.16f, 0.3f) : o.Right * lr * w.R(0.14f, 0.3f) + Vector3.up * ud * w.R(0.02f, 0.1f);
            if (!OnWall(house, p + step * 0.5f, o.outward, depth, out _)) break;
            p += step;
            gone += step.magnitude;
        }
        if (points.Count < 3) return false;
        float wide = w.R(0.08f, 0.12f);
        int part = w.house.NewPart(false);
        Vector2 dark = RuinCutter.Uv(RuinCutter.Dark);
        Vector3 Across(int i) => Vector3.Cross(o.outward, points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized * wide * 0.5f * (1f - i / (points.Count - 1f));
        for (int i = 0; i + 1 < points.Count; i++)
            w.house.Quad(points[i] - Across(i), points[i] + Across(i), points[i + 1] + Across(i + 1), points[i + 1] - Across(i + 1), o.outward, dark, dark, dark, dark, part);
        return true;
    }

    /// <summary>Plaster off in patches, with the hollow blocks showing.</summary>
    static void Patches(Work w, Shape house, List<RuinCutter.Opening> openings, int most)
    {
        if (openings.Count == 0) return;
        int made = 0;
        for (int tries = 0; tries < 40 && made < most; tries++)
        {
            var o = openings[Mathf.Min(tries / 8, openings.Count - 1)];
            float radius = w.R(0.26f, 0.48f);
            Vector3 at = o.middle + o.Right * w.R(-1.4f, 1.4f) + Vector3.up * w.R(-1f, 0.9f);
            if (at.y - radius < 0.1f || at.y + radius > w.from.masonry || !WallBeside(house, o, at, out float depth) || Mathf.Abs(depth - Vector3.Dot(o.middle, o.outward)) < 0.014f) continue;
            const int sides = 9;
            var rim = new Vector3[sides];
            bool clear = OnWall(house, at, o.outward, depth, out var centre);
            for (int i = 0; i < sides && clear; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                clear = OnWall(house, centre + (o.Right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) * 0.8f) * radius * w.R(0.6f, 1.05f), o.outward, depth, out rim[i]);
            }
            if (!clear) continue;
            Vector2 Uv(Vector3 p) => RuinCutter.Uv(RuinCutter.Blocks, (p.y - centre.y) / 0.8f + 0.5f, Vector3.Dot(p, o.Right));
            Vector3 lift = o.outward * 0.008f;          // under the cracks
            int part = w.house.NewPart(false);
            for (int i = 0; i < sides; i++)
                w.house.Triangle(centre + lift, rim[i] + lift, rim[(i + 1) % sides] + lift, o.outward, Uv(centre), Uv(rim[i]), Uv(rim[(i + 1) % sides]), part);
            made++;
        }
    }

    /// <summary>A hole with long points in a window's glass.</summary>
    internal static void Shatter(Work w, RuinCutter.Opening o)
    {
        const int points = 12;
        int part = w.house.NewPart(false);
        Vector2 dark = RuinCutter.Uv(RuinCutter.Dark);
        Vector3 centre = o.middle + o.Right * o.width * w.R(-0.12f, 0.12f) + Vector3.up * o.height * w.R(-0.1f, 0.1f) + o.outward * 0.01f;
        var rim = new Vector3[points];
        for (int i = 0; i < points; i++)
        {
            float a = i * 2f * Mathf.PI / points, r = i % 2 == 0 ? w.R(0.28f, 0.34f) : w.R(0.13f, 0.2f);
            rim[i] = centre + o.Right * Mathf.Cos(a) * r * o.width + Vector3.up * Mathf.Sin(a) * r * o.height;
        }
        for (int i = 0; i < points; i++) w.house.Triangle(centre, rim[i], rim[(i + 1) % points], o.outward, dark, dark, dark, part);
    }

    // ------------------------------------------------------------------ on the roof

    /// <summary>One sheet of a sloping roof slid down and askew, and the dark gap it left.</summary>
    internal static void SlippedSheet(Work w, Shape house)
    {
        const float half = 0.42f;
        for (int tries = 0; tries < 8; tries++)
        {
            var from = new Vector3(Mathf.Lerp(w.rooms[0].min.x, w.rooms[0].max.x, w.R(0.2f, 0.8f)), w.box.max.y + 1f, Mathf.Lerp(w.rooms[0].min.z, w.Front, w.R(0.35f, 0.85f)));
            if (!RuinCutter.Hit(house, from, Vector3.down, 20f, out float far, out int face)) continue;
            var f = house.faces[face];
            Vector3 n = f.Cross.normalized, on = from + Vector3.down * far;
            if (n.y < 0.5f || n.y > 0.9995f || f.material < 0) continue;            // a concrete deck has no sheets
            Vector3 down = (Vector3.down - n * Vector3.Dot(Vector3.down, n)).normalized, right = Vector3.Cross(n, down);
            var corners = new[] { on - right * half - down * 0.6f, on + right * half - down * 0.6f, on + right * half + down * 0.6f, on - right * half + down * 0.6f };
            if (corners.Any(c => !RuinCutter.Hit(house, c + n * 0.3f, -n, 0.6f, out float d, out _) || Mathf.Abs(d - 0.3f) > 0.02f)) continue;

            // The colours of the place it comes from.
            Vector3 e = f.b.p - f.a.p, g = f.c.p - f.a.p;
            float area = f.Cross.sqrMagnitude;
            Vector2 Uv(Vector3 p)
            {
                float u = Vector3.Dot(Vector3.Cross(p - f.a.p, g), f.Cross) / area, v = Vector3.Dot(Vector3.Cross(e, p - f.a.p), f.Cross) / area;
                return f.a.uv + (f.b.uv - f.a.uv) * u + (f.c.uv - f.a.uv) * v;
            }
            Vector2 dark = RuinCutter.Uv(RuinCutter.Dark);
            int part = w.house.NewPart(false);
            w.house.Quad(corners[0] + n * 0.012f, corners[1] + n * 0.012f, corners[2] + n * 0.012f, corners[3] + n * 0.012f, n, dark, dark, dark, dark, part);
            var turn = RuinCutter.Turned(n, w.side * w.R(9f, 17f));
            Vector3 slid = down * w.R(0.5f, 0.75f) + n * 0.05f;
            var now = corners.Select(c => on + turn * (c - on) + slid).ToArray();
            var uv = corners.Select(Uv).ToArray();
            part = w.house.NewPart(false);
            w.house.Quad(now[0], now[1], now[2], now[3], n, uv[0], uv[1], uv[2], uv[3], part, f.material);
            for (int i = 0; i < 4; i++) now[i] -= n * 0.012f;
            w.house.Quad(now[0], now[1], now[2], now[3], -n, uv[0], uv[1], uv[2], uv[3], part, f.material);
            return;
        }
    }

    /// <summary>A gutter along the front eave, come off its brackets at one end.</summary>
    static void Gutter(Work w, Shape house)
    {
        // The eave: from the front, the first thing overhead.
        bool Eave(float x, out Vector3 at)
        {
            at = default;
            for (float z = w.box.max.z + 0.02f; z > w.Front - 0.5f; z -= 0.06f)
            {
                if (!RuinCutter.Hit(house, new Vector3(x, w.box.max.y + 1f, z), Vector3.down, 30f, out float far, out _)) continue;
                at = new Vector3(x, w.box.max.y + 1f - far, z);
                if (at.y > w.rooms[0].min.y + 1.7f) return true;
            }
            return false;
        }
        Room r = w.rooms[0];
        if (!Eave(r.Middle.x, out var middle)) return;
        float a = r.Middle.x, b = r.Middle.x;
        while (a > r.min.x && Eave(a - 0.25f, out var p) && Mathf.Abs(p.y - middle.y) < 0.12f && Mathf.Abs(p.z - middle.z) < 0.1f) a -= 0.25f;
        while (b < r.max.x && Eave(b + 0.25f, out var p) && Mathf.Abs(p.y - middle.y) < 0.12f && Mathf.Abs(p.z - middle.z) < 0.1f) b += 0.25f;
        if (b - a < 1.5f) return;
        Vector3 good = new Vector3(w.side > 0f ? a : b, middle.y - 0.06f, middle.z + 0.09f), bad = new Vector3(w.side > 0f ? b : a, good.y, good.z);
        RuinCutter.Bar(w.house, new[] { good, Vector3.Lerp(good, bad, 0.55f) + Vector3.down * 0.03f, Vector3.Lerp(good, bad, 0.8f) + new Vector3(0f, -0.2f, 0.05f), Vector3.Lerp(good, bad, 0.97f) + new Vector3(0f, -w.R(0.5f, 0.75f), 0.12f) },
                       0.05f, 4, RuinCutter.Metal);
    }

    // ------------------------------------------------------------------ inside, and on the ground

    /// <summary>A bed, a shelf, a table, a stool: plain boxes, where the floor is still there.</summary>
    internal static void Furnish(Work w, Room r, Break cut)
    {
        float y = r.min.y + (r.lined ? 0.02f + RuinCutter.Wall * 0.8f : 0f), wall = r.lined ? RuinCutter.Wall + 0.04f : 0.06f;
        Vector3 lo = r.min + new Vector3(wall, 0f, wall), hi = r.max - new Vector3(wall, 0f, wall);
        // x counts from the side that still stands.
        void Put(float x, float up, float z, Vector3 size, int colour)
        {
            var at = new Vector3(w.side > 0f ? lo.x + x + size.x * 0.5f : hi.x - x - size.x * 0.5f, y + up + size.y * 0.5f, lo.z + z + size.z * 0.5f);
            for (int i = 0; i < 8; i++)
                if (cut.Past(at + Vector3.Scale(size, new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f))) > -0.06f) return;
            RuinCutter.Box(w.house, at, size, Quaternion.identity, 0, colour, up > 0.3f);
        }
        float bed = Mathf.Min(1.75f, (hi.x - lo.x) * 0.55f);
        Put(0f, 0f, 0f, new Vector3(bed, 0.34f, 0.8f), RuinCutter.Wood);
        Put(0.03f, 0.34f, 0.03f, new Vector3(bed - 0.06f, 0.12f, 0.74f), RuinCutter.Cloth);
        Put(bed + 0.12f, 0f, 0f, new Vector3(0.7f, 1.35f, 0.3f), RuinCutter.DarkWood);
        Put(0.1f, 0.68f, 1.15f, new Vector3(0.8f, 0.05f, 0.55f), RuinCutter.Wood);
        Put(0.14f, 0f, 1.18f, new Vector3(0.05f, 0.68f, 0.48f), RuinCutter.DarkWood);
        Put(0.81f, 0f, 1.18f, new Vector3(0.05f, 0.68f, 0.48f), RuinCutter.DarkWood);
        Put(1.05f, 0f, 1.35f, new Vector3(0.3f, 0.42f, 0.3f), RuinCutter.Metal);
    }

    /// <summary>Reinforcing bars out of the broken concrete, each bent its own way.</summary>
    static void Bars(Work w, Shape on, int most)
    {
        var used = new List<Vector3>();
        foreach (var (at, way) in on.ends.OrderBy(_ => w.random.Next()).ToList())
        {
            if (used.Count == most) break;
            if (used.Any(u => (u - at).sqrMagnitude < 0.45f * 0.45f)) continue;
            used.Add(at);
            Vector3 bend = new Vector3(w.R(-1f, 1f), w.R(-1f, 0.6f), w.R(-1f, 1f)) * 0.22f, first = at + way * w.R(0.14f, 0.28f);
            RuinCutter.Bar(on, new[] { at - way * 0.06f, first, first + way * w.R(0.08f, 0.2f) + bend }, 0.016f, 3, RuinCutter.Rust);
        }
    }

    /// <summary>A bank of rubble against the foot of a wall: where it lies, how far it runs out and how high it is.</summary>
    sealed class Heap
    {
        public readonly Vector3 a, b, outward;
        public readonly float run, height;
        readonly Bounds box;

        /// <summary>Along the front: all of it, or the worse half.</summary>
        public Heap(Work w, bool all, float run, float height)
        {
            Room r = w.rooms[0];
            float far = w.side > 0f ? r.max.x : r.min.x, near = all ? r.min.x + r.max.x - far : Mathf.Lerp(r.min.x + r.max.x - far, far, 0.4f);
            a = new Vector3(near, 0f, w.Front);
            b = new Vector3(far, 0f, w.Front);
            outward = Vector3.forward;
            this.run = run;
            this.height = height;
            box = w.box;
        }

        /// <summary>Along the worse side, from the front back over some share of it. The alley is narrow, so it runs out steeply.</summary>
        public Heap(Work w, float height, float share)
        {
            Room r = w.rooms[0];
            a = new Vector3(w.Edge, 0f, w.Front);
            b = new Vector3(w.Edge, 0f, Mathf.Lerp(w.Front, r.min.z, share));
            outward = Vector3.right * w.side;
            run = 0.75f;
            this.height = height;
            box = w.box;
        }

        /// <summary>Held inside what a ruin may cover.</summary>
        public Vector3 Clamp(Vector3 p, float margin)
        {
            p.x = Mathf.Clamp(p.x, box.min.x - SideReach + margin, box.max.x + SideReach - margin);
            p.z = Mathf.Clamp(p.z, box.min.z - SideReach + margin, box.max.z + FrontReach - margin);
            return p;
        }

        /// <summary>The top of the bank: <paramref name="s"/> along the wall (0 to 1), <paramref name="t"/> out from it (below 0 indoors, 1 the rim).</summary>
        public Vector3 Top(float s, float t)
        {
            float ends = Mathf.Min(1f, 0.3f + 2.2f * Mathf.Min(s, 1f - s)), slope = t < 0f ? 1f + t * 0.8f : (1f - t) * (1f - t * 0.35f);
            var p = a + (b - a) * s + outward * run * t;
            p.y = height * ends * slope;
            return p;
        }
    }

    static void Rubble(Work w, Shape into, List<Heap> heaps, int chunks)
    {
        foreach (var h in heaps)
        {
            const int columns = 6, rows = 3;
            var top = new Vector3[columns + 1, rows + 1];
            var out_ = new[] { -0.3f, 0.08f, 0.5f, 1f };
            for (int i = 0; i <= columns; i++)
                for (int j = 0; j <= rows; j++)
                {
                    float s = i / (float)columns;
                    var p = h.Top(s, out_[j]) + new Vector3(w.R(-0.12f, 0.12f), w.R(-0.1f, 0.1f), w.R(-0.12f, 0.12f));
                    // The ends and the rim go into the ground, which is not quite flat.
                    if (j == rows || (j > 0 && (i == 0 || i == columns))) p.y = -0.25f;
                    top[i, j] = h.Clamp(p, 0.02f);
                }
            int part = into.NewPart(false);
            Vector2 Uv(Vector3 p) => RuinCutter.Uv(RuinCutter.Plaster, 0.45f * Mathf.Abs(Vector3.Dot(p - h.a, h.outward)) / h.run, Vector3.Dot(p - h.a, (h.b - h.a).normalized));
            for (int i = 0; i < columns; i++)
                for (int j = 0; j < rows; j++)
                    into.Quad(top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1], Vector3.up, Uv(top[i, j]), Uv(top[i + 1, j]), Uv(top[i + 1, j + 1]), Uv(top[i, j + 1]), part);
        }

        var plain = new[] { -1, RuinCutter.Rubble, RuinCutter.Pale, -1 };
        for (int i = 0; i < chunks; i++)
        {
            var h = heaps[i % 3 == 2 ? heaps.Count - 1 : 0];
            float t = Mathf.Pow(w.R(0f, 1f), 1.3f), big = Mathf.Lerp(0.5f, 0.2f, t) * w.R(0.7f, 1.15f);
            bool slab = i % 5 == 0;
            var size = slab ? new Vector3(big * 1.9f, 0.12f, big * 1.4f) : new Vector3(big * w.R(0.9f, 1.4f), big * w.R(0.6f, 0.9f), big);
            var p = h.Top(w.R(0.06f, 0.94f), t * 0.97f);
            p.y = Mathf.Max(p.y, 0f) + size.y * 0.15f;
            p = h.Clamp(p, 0.62f * Mathf.Max(size.x, size.z));
            var turn = RuinCutter.Turned(Vector3.up, w.R(0f, 360f)) * RuinCutter.Turned(new Vector3(w.R(-1f, 1f), 0f, w.R(-1f, 1f) + 0.01f), w.R(8f, 32f));
            int part = RuinCutter.Box(into, p, size, turn, RuinCutter.Blocks, plain[i % 4], false, w.random);
            if (slab) into.ends.Add((p, turn * Vector3.right));
        }
        Bars(w, into, 4);
    }

    // ------------------------------------------------------------------ the texture

    /// <summary>
    /// The concrete texture, drawn: four columns that each repeat upwards every <see cref="RuinCutter.Turn"/> metres. Broken block
    /// (courses of 20 cm with their hollows), dusty plaster, the face of a block wall, and eight plain colours.
    /// </summary>
    internal static Color32[] Paint(int side)
    {
        var plain = new[] { 0x2E2A27, 0x8A5136, 0x9A7850, 0x5E4632, 0x7F9198, 0x8C9194, 0x9A9488, 0xC9C2B2 };
        var pixels = new Color32[side * side];
        int column = side / 4;
        // Smooth noise that meets itself at the top and bottom edge.
        float Noise(float x, float y, int cells)
        {
            float Point(int i, int j)
            {
                uint h = (uint)(i * 374761393 + (j % cells + cells) % cells * 668265263 + cells * 971);
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xffff) / 65535f;
            }
            x *= cells; y *= cells;
            int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
            float u = x - a, v = y - b;
            u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Point(a, b), Point(a + 1, b), u), Mathf.Lerp(Point(a, b + 1), Point(a + 1, b + 1), u), v);
        }
        for (int py = 0; py < side; py++)
            for (int px = 0; px < side; px++)
            {
                float x = (px + 0.5f) / side, y = (py + 0.5f) / side, u = (px % column + 0.5f) / column, metres = y * RuinCutter.Turn;
                float grain = Noise(x, y, 128) * 0.5f + Noise(x, y, 32) * 0.3f + Noise(x, y, 8) * 0.2f, light;
                int colour;
                switch (px / column)
                {
                    case RuinCutter.Broken:
                    {
                        float course = metres / 0.2f, v = course - Mathf.Floor(course);
                        float wobble = (Noise(x, y, 32) - 0.5f) * 0.25f;
                        // Two of three blocks broke through their hollow.
                        float hollow = Mathf.Max(Mathf.Abs(u - 0.5f + wobble * 0.5f) / 0.27f, Mathf.Abs(v - 0.52f + wobble) / 0.3f);
                        bool open = Mathf.FloorToInt(course) % 3 != 1 && hollow < 1f;
                        colour = 0xA9A498;
                        light = (0.68f + grain * 0.5f) * (v < 0.1f ? 0.72f : 1f) * (open ? 0.34f + 0.25f * hollow : 1f);
                        break;
                    }
                    case RuinCutter.Plaster:
                        colour = 0xC9C2B2;
                        light = (0.76f + grain * 0.24f) * Mathf.Lerp(0.74f, 1f, Mathf.Clamp01(u * 3f + (Noise(x, y, 16) - 0.5f) * 0.6f));     // dirt above the floor
                        break;
                    case RuinCutter.Blocks:
                    {
                        float row = u * 4f, up = row - Mathf.Floor(row), along = metres / 0.4f + (Mathf.FloorToInt(row) % 2) * 0.5f;
                        float block = along - Mathf.Floor(along);
                        bool joint = up < 0.1f || block < 0.045f;
                        colour = 0xA9A498;
                        light = (0.72f + grain * 0.36f) * (joint ? 0.66f : 0.94f + 0.12f * Noise(Mathf.Floor(along) * 0.37f, Mathf.Floor(row) * 0.21f, 16));
                        break;
                    }
                    default:
                        colour = plain[Mathf.Min(7, (int)(y * 8f))];
                        light = 0.94f + grain * 0.12f;
                        break;
                }
                byte Channel(int shift) => (byte)Mathf.Clamp((colour >> shift & 255) * light, 24f, 217f);
                pixels[py * side + px] = new Color32(Channel(16), Channel(8), Channel(0), 255);
            }
        return pixels;
    }
}
