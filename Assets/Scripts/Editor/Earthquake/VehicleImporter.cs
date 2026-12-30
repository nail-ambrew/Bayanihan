using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the three rescue vehicles, the stretcher and the tractor's debris out of the team's models: Bayanihan > Earthquake >
/// Import Vehicles. The models come in up to 160 pieces; everything that stands still is merged here, and all the plain colours
/// of a vehicle share one material that reads them from a small palette, so a vehicle costs about a dozen draws. What moves
/// (wheels, doors, light bars, the cannon, the digger's arm) stays its own object. Safe to run again: it rewrites the same assets.
/// </summary>
public static class VehicleImporter
{
    public const string Models = "Assets/3D Models/Vehicles";
    public const string Prefabs = "Assets/Prefabs/Vehicles";
    const string Generated = "Assets/Generated/Vehicles";

    /// <summary>The names of the pieces in the tractor's file that lie about, each saved as "Debris_...".</summary>
    static readonly string[] Loose =
    {
        "Debris_Bricks", "Debris_Car_Shell", "Debris_Cinder_Block", "Debris_Metal_Sheet", "Debris_Rebar_Bundle", "Debris_Rubble_Pile", "Debris_Slab_Large",
        "Debris_Slab_Medium", "Debris_Slab_Small", "Debris_Tree_Branches", "Debris_Tree_Trunk", "Debris_Wood_Beam", "Debris_Wood_Planks"
    };

    [MenuItem("Bayanihan/Earthquake/Import Vehicles")]
    static void ImportMenu() => Debug.Log("VehicleImporter: " + ImportAll());

    [MenuItem("Bayanihan/Earthquake/Import Vehicles", true)]
    static bool ImportValidate() => !Application.isPlaying;

    /// <summary>Loads one of the finished prefabs.</summary>
    public static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/" + name + ".prefab");

    /// <summary>Makes them all. The answer says what each costs to draw.</summary>
    public static string ImportAll()
    {
        PlaceholderBaker.EnsureFolder(Prefabs);
        PlaceholderBaker.EnsureFolder(Generated);
        var log = new List<string> { Ambulance(), FireTruck(), Tractor(), Stretcher() };
        AssetDatabase.SaveAssets();
        return string.Join("\n", log);
    }

    // ------------------------------------------------------------------ the three
    // The models are full size, and the truck's 10.5 m does not go round the corners here nor its 3 m between the kerbs of the
    // lanes (2.7 m). These are the sizes a barangay buys for such streets: a minivan ambulance, a small pumper, a light digger.
    // Height and length share one number, so the wheels stay round.
    static readonly Vector3 AmbulanceSize = Vector3.one * 0.88f, FireTruckSize = new Vector3(0.74f, 0.7f, 0.7f), TractorSize = Vector3.one * 0.82f;

    static string Ambulance()
    {
        using var m = new Model("ambulance_exterior", "Ambulance");
        m.Moves("Door_Rear_Left", "Door_Rear_Right", "LightBar_Blue", "LightBar_Red", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR");
        m.Drop("Collider_Body");
        m.Size(AmbulanceSize);
        m.Build();
        // The front wheels steer and roll: a hub that turns, with the wheel on it.
        var fl = m.Hub("Wheel_FL");
        var fr = m.Hub("Wheel_FR");
        var v = m.Vehicle(VehicleKind.Ambulance, "ambulance", new Vector3(1.67f, 1.8f, 4.98f));
        v.topSpeed = v.roughSpeed = 12f;
        v.wheelBase = 2.74f;
        v.maxSteer = 42f;
        v.capacity = 2;
        v.wheelRadius = 0.3f;
        v.wheels = m.Parts("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR");
        v.steered = new[] { fl, fr };
        v.rearDoors = m.Parts("Door_Rear_Left", "Door_Rear_Right");
        v.lightBars = m.Drawn("LightBar_Blue", "LightBar_Red");
        m.Seats(v, "Seat_Driver", "Seat_Passenger", "SteeringWheel", down: 0.29f);
        v.cameraDistance = 7.6f;
        v.cameraHeight = 2.3f;
        return m.Save();
    }

    static string FireTruck()
    {
        using var m = new Model("firetruck_exterior", "FireTruck");
        m.Moves("Steer_FL", "Steer_FR", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR", "WaterCannon_Barrel");
        // The left and the right half of the bar blink in turn.
        m.Move("Light left", r => r.name.StartsWith("Lightbar_Front_") && "456".Contains(r.name[r.name.Length - 1]), "Lightbar_Front");
        m.Move("Light right", r => r.name.StartsWith("Lightbar_Front_") && "123".Contains(r.name[r.name.Length - 1]), "Lightbar_Front");
        m.Drop("Siren_Buttons", "Pump_Gauges", "Gauge_1", "Gauge_2");       // too small to be seen from behind
        m.Turned("WaterCannon_Barrel", Quaternion.Euler(-18f, 0f, 0f));     // the tube points up a little as it is drawn
        m.Size(FireTruckSize);
        m.Build();
        var v = m.Vehicle(VehicleKind.FireTruck, "fire truck", new Vector3(1.85f, 1.9f, 7.07f));
        v.topSpeed = 10f;
        v.roughSpeed = 5.5f;
        v.capacity = 2;           // people who can walk may ride along
        v.reverseSpeed = 3f;
        v.acceleration = 3.5f;
        v.wheelBase = 3.92f;
        v.maxSteer = 48f;         // more than a real one: the streets here are narrow and a thumb is not a wheel
        v.wheelRadius = 0.385f;
        v.wheels = m.Parts("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR");
        v.steered = m.Parts("Steer_FL", "Steer_FR");
        v.lightBars = m.Drawn("Light left", "Light right");
        m.Seats(v, "Seat_Driver", "Seat_Passenger", "SteeringWheel", down: 0.55f);
        v.cameraDistance = 9.4f;
        v.cameraHeight = 2.8f;
        var hose = v.gameObject.AddComponent<FireHose>();
        hose.mount = m.Part("WaterCannon_Barrel");
        hose.tip = EarthquakeSceneBuilder.New("Tip", hose.mount);
        hose.tip.localPosition = new Vector3(0f, 0f, 0.8f * FireTruckSize.z);
        return m.Save();
    }

    static string Tractor()
    {
        using var m = new Model("rescue_excavator_exterior", "Tractor");
        // The two libraries are parts of their own, not of the machine.
        foreach (var name in Loose) m.SaveAlone(name, "Debris_Library");
        m.Drop("Attachment_Library", "Debris_Library", "Bucket_Fill", "Bucket_Load_Trigger", "Hydraulic_Hoses_Stick");
        m.DropWhere(r => r.name.StartsWith("COL_") || r.name.StartsWith("Bottom_Roller") || r.name.StartsWith("Top_Carrier"));    // rollers are behind the tracks
        m.Size(TractorSize);          // after the debris, which keeps its own size
        m.Moves("Upper_Body", "Boom", "Stick", "Track_Belt_L", "Track_Belt_R");
        m.Move("Bucket arm", r => r.GetComponentsInParent<Transform>(true).Any(p => p.name == "Quick_Coupler"), "Quick_Coupler", "Stick");
        m.Build();
        var v = m.Vehicle(VehicleKind.Tractor, "tractor", new Vector3(2.46f, 1.8f, 4.0f));
        v.topSpeed = v.roughSpeed = 6f;
        v.reverseSpeed = 2.5f;
        v.acceleration = 3.5f;
        v.spinRate = 45f;
        v.wheelRadius = 0.41f;
        v.tracks = m.Drawn("Track_Belt_L", "Track_Belt_R");
        m.Seats(v, "Seat_Operator", null, null, "Upper_Body");
        v.cameraDistance = 9.2f;
        v.cameraHeight = 3f;
        var arm = v.gameObject.AddComponent<LiftArm>();
        arm.upper = m.Part("Upper_Body");
        arm.boom = m.Part("Boom");
        arm.stick = m.Part("Stick");
        arm.bucket = m.Part("Bucket arm");
        // The wall lies 6.2 m from the middle of its street, so the smaller arm needs this much.
        // shortcut: the joints stretch to 6.2 m, so at the very end the piece hangs up to a metre off the bucket; a longer stick would mend it.
        arm.reach = 7.3f;
        arm.grip = m.Point("Bucket_Load_Point", arm.bucket);
        return m.Save();
    }

    static string Stretcher()
    {
        using var m = new Model("ambulance_interior_fpv", "Stretcher");
        return m.SaveAlone("Stretcher", null, "Stretcher");
    }

    // ------------------------------------------------------------------ taking a model apart and putting it together again

    /// <summary>One model on the bench: its pieces sorted into parts, the parts merged, and the prefab made of them.</summary>
    sealed class Model : System.IDisposable
    {
        sealed class PartOf
        {
            public string name, pivot, parent;
            public System.Func<Renderer, bool> takes;
            public Quaternion rest = Quaternion.identity;
            public Transform made;
        }

        readonly string file, name;
        readonly GameObject source, root;
        readonly Transform chassis;
        readonly List<PartOf> parts = new List<PartOf>();
        readonly HashSet<Renderer> dropped = new HashSet<Renderer>();
        readonly Dictionary<string, Material> kept = new Dictionary<string, Material>();
        readonly List<Color> colours = new List<Color>();
        Material paint, glow, glass;
        int draws, triangles;

        public Model(string file, string name)
        {
            this.file = file;
            this.name = name;
            string path = Models + "/" + file + ".glb";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new FileNotFoundException("VehicleImporter: " + path + " is not imported.");
            source = Object.Instantiate(asset);
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root = new GameObject(name);
            chassis = EarthquakeSceneBuilder.New("Chassis", root.transform);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(root);
        }

        /// <summary>Makes everything of it smaller, parts and pivots alike. Before <see cref="Build"/>.</summary>
        public void Size(Vector3 by) => source.transform.localScale = by;

        Transform Node(string n) => source.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);

        /// <summary>These stay their own object, with everything under them that is not a moving part itself.</summary>
        public void Moves(params string[] names)
        {
            foreach (var n in names)
            {
                var node = Node(n);
                if (node == null) { Debug.LogWarning("VehicleImporter: " + file + " has no " + n); continue; }
                parts.Add(new PartOf { name = n, pivot = n, takes = null });
            }
        }

        /// <summary>A part made of whatever <paramref name="takes"/> picks, turning about <paramref name="pivot"/>.</summary>
        public void Move(string n, System.Func<Renderer, bool> takes, string pivot, string parent = null) =>
            parts.Add(new PartOf { name = n, pivot = pivot, takes = takes, parent = parent });

        public void Turned(string part, Quaternion rest) { var p = parts.Find(x => x.name == part); if (p != null) p.rest = rest; }

        public void Drop(params string[] names)
        {
            foreach (var n in names)
            {
                var node = Node(n);
                if (node != null) foreach (var r in node.GetComponentsInChildren<Renderer>(true)) dropped.Add(r);
            }
        }

        public void DropWhere(System.Func<Renderer, bool> which)
        {
            foreach (var r in source.GetComponentsInChildren<Renderer>(true).Where(which)) dropped.Add(r);
        }

        PartOf Owner(Renderer r)
        {
            foreach (var p in parts) if (p.takes != null && p.takes(r)) return p;
            for (var t = r.transform; t != null; t = t.parent)
            {
                var p = parts.Find(x => x.takes == null && x.name == t.name);
                if (p != null) return p;
            }
            return null;
        }

        public void Build()
        {
            Materials();
            // The parts themselves: straight, at their pivot, the way the runtime turns them.
            foreach (var p in parts)
            {
                p.made = new GameObject(p.name).transform;
                p.made.SetPositionAndRotation(Node(p.pivot).position, p.rest);
            }
            foreach (var p in parts)
            {
                Transform under = chassis;
                if (p.parent != null) under = parts.Find(x => x.name == p.parent).made;
                else
                    for (var t = Node(p.pivot).parent; t != null; t = t.parent)
                    {
                        var above = parts.Find(x => x != p && x.takes == null && x.name == t.name);
                        if (above != null) { under = above.made; break; }
                    }
                p.made.SetParent(under, true);
            }

            var groups = new Dictionary<Transform, List<Renderer>>();
            foreach (var r in source.GetComponentsInChildren<Renderer>(true))
            {
                if (dropped.Contains(r) || r.GetComponent<MeshFilter>() == null) continue;
                var owner = Owner(r)?.made ?? chassis;
                if (!groups.TryGetValue(owner, out var list)) groups[owner] = list = new List<Renderer>();
                list.Add(r);
            }
            foreach (var g in groups) Merge(g.Key, g.Value);
        }

        /// <summary>All the pieces of one part as one object with as few materials as they allow.</summary>
        void Merge(Transform onto, List<Renderer> pieces)
        {
            var by = new Dictionary<Material, List<CombineInstance>>();
            foreach (var r in pieces)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var from = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)];
                    var to = Sort(from, out int cell);
                    if (!by.TryGetValue(to, out var list)) by[to] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = Piece(mesh, s, cell), transform = onto.worldToLocalMatrix * r.transform.localToWorldMatrix });
                }
            }
            var mats = by.Keys.OrderBy(k => k.renderQueue).ThenBy(k => k.name, System.StringComparer.Ordinal).ToList();
            var perMaterial = mats.Select(k => { var one = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; one.CombineMeshes(by[k].ToArray(), true, true); return one; }).ToList();
            var all = new Mesh { name = name + "_" + onto.name };
            all.CombineMeshes(perMaterial.Select(k => new CombineInstance { mesh = k, transform = Matrix4x4.identity }).ToArray(), false, false);
            all.RecalculateBounds();
            all.RecalculateTangents();
            Store(all, Generated + "/" + all.name + ".asset", out all);
            onto.gameObject.AddComponent<MeshFilter>().sharedMesh = all;
            onto.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            draws += mats.Count;
            for (int s = 0; s < all.subMeshCount; s++) triangles += (int)all.GetIndexCount(s) / 3;
        }

        /// <summary>One submesh by itself; with a palette cell, every corner reads that one colour.</summary>
        static Mesh Piece(Mesh mesh, int submesh, int cell)
        {
            var tris = mesh.GetTriangles(submesh);
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var vs = mesh.vertices;
            var ns = mesh.normals;
            var us = mesh.uv;
            for (int i = 0; i < tris.Length; i++)
            {
                if (!map.TryGetValue(tris[i], out int at))
                {
                    map[tris[i]] = at = v.Count;
                    v.Add(vs[tris[i]]);
                    n.Add(ns.Length > 0 ? ns[tris[i]] : Vector3.up);
                    uv.Add(cell >= 0 ? new Vector2((cell % Side + 0.5f) / Side, (cell / Side + 0.5f) / Side) : us.Length > 0 ? us[tris[i]] : Vector2.zero);
                }
                tris[i] = at;
            }
            var made = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            made.SetVertices(v);
            made.SetNormals(n);
            made.SetUVs(0, uv);
            made.SetTriangles(tris, 0);
            return made;
        }

        // ---- materials
        const int Side = 4;     // cells across the palette

        static Color Base(Material m) => m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        static Texture Map(Material m) => m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
        static bool Glows(Material m) => m.name.Contains("Emissive") || m.name.StartsWith("Light_") || m.name.StartsWith("Gauge");
        static bool SeeThrough(Material m) => m.name.Contains("Glass");

        /// <summary>The material a piece ends up with, and its cell in the palette (-1: it keeps its own texture).</summary>
        Material Sort(Material from, out int cell)
        {
            cell = -1;
            if (SeeThrough(from)) return glass;
            var map = Map(from);
            if (map != null)
            {
                if (!kept.TryGetValue(from.name, out var own)) kept[from.name] = own = Asset(from.name, m => { m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Base(from)); m.SetFloat("_Smoothness", 0.35f); });
                return own;
            }
            cell = colours.IndexOf(Base(from));
            return Glows(from) ? glow : paint;
        }

        void Materials()
        {
            foreach (var r in source.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && !SeeThrough(m) && Map(m) == null && !colours.Contains(Base(m))) colours.Add(Base(m));
            if (colours.Count > Side * Side) Debug.LogWarning("VehicleImporter: " + file + " has more than " + Side * Side + " colours.");
            var tex = new Texture2D(Side, Side, TextureFormat.RGB24, false);
            for (int i = 0; i < Side * Side; i++) { var c = i < colours.Count ? colours[i] : Color.black; c.a = 1f; tex.SetPixel(i % Side, i / Side, c); }
            string path = Generated + "/" + name + "_Palette.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var import = (TextureImporter)AssetImporter.GetAtPath(path);
            import.mipmapEnabled = false;
            import.filterMode = FilterMode.Point;
            import.textureCompression = TextureImporterCompression.Uncompressed;
            import.SaveAndReimport();
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

            paint = Asset("Paint", m => { m.SetTexture("_BaseMap", palette); m.SetFloat("_Smoothness", 0.5f); });
            glow = Asset("Lamps", m =>
            {
                m.SetTexture("_BaseMap", palette);
                m.SetTexture("_EmissionMap", palette);
                m.SetColor("_EmissionColor", Color.white * 0.9f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            glass = Asset("Glass", m =>
            {
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
                m.SetColor("_BaseColor", new Color(0.20f, 0.29f, 0.34f, 0.42f));
                m.SetFloat("_Smoothness", 0.9f);
            });
        }

        Material Asset(string what, System.Action<Material> set)
        {
            string path = Generated + "/" + name + "_" + what + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Surface")), path);
            set(m);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- the prefab
        public Transform Part(string n) => parts.Find(p => p.name == n)?.made;
        public Transform[] Parts(params string[] names) => names.Select(Part).ToArray();
        public Renderer[] Drawn(params string[] names) => names.Select(n => (Renderer)Part(n).GetComponent<MeshRenderer>()).ToArray();

        /// <summary>A steering hub at a wheel: the hub turns left and right, the wheel on it rolls.</summary>
        public Transform Hub(string wheel)
        {
            var w = Part(wheel);
            var hub = EarthquakeSceneBuilder.New(wheel + " hub", w.parent);
            hub.position = w.position;
            w.SetParent(hub, true);
            return hub;
        }

        /// <summary>An empty of the model, on a part.</summary>
        public Transform Point(string node, Transform on)
        {
            var from = Node(node);
            var t = EarthquakeSceneBuilder.New(node, on);
            t.position = from != null ? from.position : on.position;
            t.rotation = Quaternion.identity;
            return t;
        }

        /// <summary>The body, its box and the script. The box starts a hand's width up, so kerbs and rubble go under it.</summary>
        public RescueVehicle Vehicle(VehicleKind kind, string says, Vector3 size)
        {
            var body = root.AddComponent<Rigidbody>();
            body.mass = 3000f;
            var b = new Bounds();
            bool first = true;
            foreach (var r in chassis.GetComponentsInChildren<MeshRenderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            var hull = root.AddComponent<BoxCollider>();
            // Well clear of the road: with less, the long nose met every kerb where the street also dips.
            const float clear = 0.55f, top = 0.35f;
            hull.size = new Vector3(size.x, size.y + top - clear, size.z);
            // The digger's arm reaches far out in front of its tracks; the box is only the machine.
            hull.center = new Vector3(0f, clear + hull.size.y * 0.5f, kind == VehicleKind.Tractor ? 0f : b.center.z);
            hull.sharedMaterial = BarangayMockBuilder.SlipperySurface();
            var v = root.AddComponent<RescueVehicle>();
            v.kind = kind;
            v.displayName = says;
            v.hull = hull;
            v.chassis = chassis;
            var ignore = root.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            ignore.ignoreFromBuild = true;
            return v;
        }

        /// <param name="down">How much lower they sit than the model has it: the crew did not shrink with the cab.</param>
        public void Seats(RescueVehicle v, string driver, string partner, string wheel, string on = null, float down = 0f)
        {
            var under = on != null ? Part(on) : chassis;
            v.driverSeat = Point(driver, under);
            if (partner != null) v.partnerSeat = Point(partner, under);
            var w = wheel != null ? Node(wheel) : null;
            v.wheelPoint = EarthquakeSceneBuilder.New("Hands", under);
            v.wheelPoint.position = w != null ? w.position : v.driverSeat.position + new Vector3(0f, 0.35f, 0.45f);
            foreach (var seat in new[] { v.driverSeat, v.partnerSeat, v.wheelPoint }) if (seat != null) seat.position += Vector3.down * down;
        }

        public string Save()
        {
            var renderers = chassis.GetComponentsInChildren<MeshRenderer>();
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.022f, renderers) });
            lod.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + name + ".prefab");
            return name + ": " + draws + " draws, " + triangles + " triangles, " + renderers.Length + " objects.";
        }

        /// <summary>One piece of the file as a prefab of its own, its base in the middle of the origin.</summary>
        public string SaveAlone(string node, string under, string says = null)
        {
            var from = under != null ? Node(under)?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == node) : Node(node);
            if (from == null) { Debug.LogWarning("VehicleImporter: " + file + " has no " + node); return node + " missing."; }
            if (paint == null) Materials();
            var pieces = from.GetComponentsInChildren<Renderer>(true).Where(r => r.GetComponent<MeshFilter>() != null && !r.name.StartsWith("COL_")).ToList();
            var go = new GameObject(says ?? node);
            var bounds = pieces[0].bounds;
            foreach (var p in pieces) bounds.Encapsulate(p.bounds);
            go.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            // Long things lie along z.
            if (bounds.size.x > bounds.size.z * 1.2f) go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            int before = draws, tris = triangles;
            Merge(go.transform, pieces);
            if (under != null)
            {
                var c = go.AddComponent<MeshCollider>();
                c.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                c.convex = true;            // these are lifted, set down and driven past; none has a hole to look through
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.02f, go.GetComponents<Renderer>()) });
                lod.RecalculateBounds();
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            PrefabUtility.SaveAsPrefabAsset(go, Prefabs + "/" + go.name + ".prefab");
            Object.DestroyImmediate(go);
            string says2 = node + ": " + (draws - before) + " draws, " + (triangles - tris) + " triangles.";
            draws = before;
            triangles = tris;
            return says2;
        }

        static void Store(Mesh mesh, string path, out Mesh stored)
        {
            stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (stored == null) { AssetDatabase.CreateAsset(mesh, path); stored = mesh; return; }
            // Rewritten in place, so the prefabs that use it keep it.
            stored.Clear();
            EditorUtility.CopySerialized(mesh, stored);
            EditorUtility.SetDirty(stored);
        }
    }
}
