using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static FireRoute;
using Burnt = BurntKitBuilder.Burnt;
using Site = EarthquakeSceneBuilder.Site;

/// <summary>
/// Stands the burnt houses round the row of Fire Mission 1: those of <see cref="FireRoute.Houses"/> on their cleared ground, and in
/// place of the map's own houses near it the burnt one of the same kind, if its marks agree with where the row is and with the wind.
/// All others within <see cref="Reach"/> metres get ash and soot from another material. The same every time. Nothing in the protected
/// areas is touched. Runs after <see cref="FireStaging"/>, which sets the wind, and before <see cref="FireStreet"/>.
/// </summary>
public static class FireHouses
{
    public const string RootName = "Burnt Houses";
    /// <summary>The row's west neighbour. It stands whole: it is the last home the fire can take while the mission runs.</summary>
    public const string Beyond = "House_46_White_Parapet_Box", BeyondName = "House beyond the row", AshName = "Ash on the ground";

    /// <summary>Metres from the row within which there is soot on everything, and between two houses made from the same prefab.</summary>
    public const float Reach = 60f, Apart = 20f;
    /// <summary>How many of each grade there may be, and how near the row a house of the map must stand to be one (metres).</summary>
    public static readonly (int grade, int least, int most, float within)[] Grades = { (4, 5, 7, 12f), (3, 4, 6, 15f), (2, 10, 14, 26f) };

    public static void Stand(Site site)
    {
        if (BurntKitBuilder.All().Count < BurntKitBuilder.Kinds.Length) site.notes.Add(BurntKitBuilder.BuildAll());
        var kit = BurntKitBuilder.All();
        var air = Object.FindFirstObjectByType<FireAtmosphere>();
        if (kit.Count == 0 || air == null) { site.notes.Add("!! no burnt houses: there is no " + (air == null ? "FireAtmosphere to take the wind from" : "burnt kit")); return; }

        var root = new GameObject(RootName).transform;
        var placed = new List<(Vector2 at, GameObject prefab, int grade)>();
        foreach (var (spot, kind, grade) in Houses)
        {
            var at = site.Flat(spot);
            if (site.Protected(at)) { site.notes.Add("!! the burnt " + kind + " would stand on protected ground and was left out"); continue; }
            var t = new GameObject("spot").transform;
            site.Place(t, spot);
            GameObject prefab = kind == Beyond
                ? AssetDatabase.LoadAssetAtPath<GameObject>(OutputAssetImporter.Folder + "/Street_" + Beyond + "/Street_" + Beyond + ".prefab")
                : kit.Where(k => k.grade == grade && k.prefab.name.Contains(kind)).OrderByDescending(k => Facing(site, k, t)).FirstOrDefault()?.prefab;
            if (prefab == null) site.notes.Add("!! the kit has no " + kind + " of grade " + grade);
            else
            {
                var made = Instance(prefab, root, t.position, t.rotation);
                if (kind == Beyond) Whole(made);
                else placed.Add((at, prefab, grade));
                foreach (var old in MapHouses(site).Where(h => Overlap(made.transform, h) && !Touches(site, h)).ToList()) Remove(site, old);
            }
            Object.DestroyImmediate(t.gameObject);
        }

        // Joan's store stays the map's own: its wall, its door and she herself were placed against it.
        Vector2 joan = site.Flat(Residents["joan"]);
        var near = MapHouses(site).Where(h => FromRow(site, h.position).magnitude <= Reach && !Touches(site, h))
                                  .OrderBy(h => FromRow(site, h.position).magnitude).ThenBy(h => h.name, System.StringComparer.Ordinal).ToList();
        foreach (var (grade, least, most, within) in Grades)
        {
            foreach (var house in near.ToList())
            {
                if (placed.Count(p => p.grade == grade) >= most) break;
                var at = Flat(house.position);
                if (FromRow(site, house.position).magnitude > within || (at - joan).sqrMagnitude < 9f) continue;
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(house.gameObject);
                if (source == null) continue;
                var it = kit.Where(k => k.grade == grade && FileName(k.source) == FileName(source) && Facing(site, k, house) > 0.4f && k.wind * Vector3.Dot(air.Wind, house.right) > 0f
                                        && placed.All(p => p.prefab != k.prefab || (p.at - at).magnitude > Apart))
                            .OrderByDescending(k => Facing(site, k, house)).FirstOrDefault();
                if (it == null) continue;
                var made = Instance(it.prefab, root, house.position, house.rotation);
                // The rows squeeze some houses to their lot's depth. (Some are mirrored too: a burnt one is not, or its hot side would turn away.)
                made.transform.localScale = new Vector3(1f, 1f, house.localScale.z);
                placed.Add((at, it.prefab, grade));
                near.Remove(house);
                // On a roof that burned there is nothing left for a pail or a tyre to stand on.
                if (grade > 2) Remove(site, house); else Object.DestroyImmediate(house.gameObject);
            }
            int count = placed.Count(p => p.grade == grade);
            site.notes.Add((count < least || count > most ? "!! " : "") + count + " houses of fire grade " + grade + " (" + least + " to " + most + " wanted)");
        }

        AshOnTheGround(site, root, placed.Where(p => p.grade > 2).Select(p => p.at).ToList());
        var ash = new Dictionary<Material, Material>();
        foreach (var r in near.SelectMany(h => h.GetComponentsInChildren<MeshRenderer>(true)))
            r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null : ash.TryGetValue(m, out var a) ? a : ash[m] = Sooted(m, site.plan.folder)).ToArray();
        site.notes.Add(near.Count + " more houses within " + Reach + " m are sooted, with " + ash.Count + " materials.");
    }

    // ------------------------------------------------------------------ where things are

    /// <summary>From a place to the nearest point of the row, over the ground.</summary>
    static Vector2 FromRow(Site site, Vector3 place)
    {
        Vector2 middle = site.Flat(M(RowAt, RowFront - RowDeep * 0.5f)), along = (site.Flat(M(RowAt + 1f, RowFront)) - site.Flat(M(RowAt, RowFront))).normalized, left = MapGeometry.Left(along);
        Vector2 d = Flat(place) - middle;
        return along * Mathf.Clamp(Vector2.Dot(d, along), -1.5f * UnitWide, 1.5f * UnitWide) + left * Mathf.Clamp(Vector2.Dot(d, left), -0.5f * RowDeep, 0.5f * RowDeep) - d;
    }

    /// <summary>1 = the side that burned looks straight at the row, -1 = straight away from it.</summary>
    static float Facing(Site site, Burnt k, Transform at)
    {
        Vector2 to = FromRow(site, at.position).normalized;
        return Vector3.Dot(at.rotation * k.hot, new Vector3(to.x, 0f, to.y));
    }

    static IEnumerable<Transform> MapHouses(Site site) =>
        new[] { MapGroups.Residential, MapGroups.Commercial }.Select(n => site.map.Find(n)).Where(g => g != null).SelectMany(g => g.Cast<Transform>()).Where(t => t.name.StartsWith("House "));

    /// <summary>A house's prefab and its model file have the same name; what is inside them need not.</summary>
    static string FileName(GameObject asset) => Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(asset));

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    static Bounds Bounds(Transform t)
    {
        var r = t.GetComponentsInChildren<Renderer>();
        var b = r.Length > 0 ? r[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (var x in r) b.Encapsulate(x.bounds);
        return b;
    }

    /// <summary>Any corner of it on protected ground.</summary>
    static bool Touches(Site site, Transform house)
    {
        var b = Bounds(house);
        return new[] { b.min, b.max, new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.min.z), b.center }.Any(p => site.Protected(Flat(p)));
    }

    /// <summary>Whether two houses stand in each other by more than eaves and a porch do.</summary>
    static bool Overlap(Transform a, Transform b)
    {
        Bounds Seen(Transform t)
        {
            // In the first one's frame: the rows are turned with the street, and the bounds along the world's axes would be far too large.
            var all = new List<Vector3>();
            foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                for (int i = 0; i < 8; i++)
                {
                    var m = f.sharedMesh.bounds;
                    all.Add(a.InverseTransformPoint(f.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1)))));
                }
            var box = new Bounds(all.Count > 0 ? all[0] : Vector3.one * 1e6f, Vector3.zero);
            foreach (var p in all) box.Encapsulate(p);
            return box;
        }
        Bounds x = Seen(a), y = Seen(b);
        return Mathf.Min(x.max.x, y.max.x) - Mathf.Max(x.min.x, y.min.x) > 1.2f && Mathf.Min(x.max.z, y.max.z) - Mathf.Max(x.min.z, y.min.z) > 1.2f;
    }

    // ------------------------------------------------------------------ putting and taking

    static GameObject Instance(GameObject prefab, Transform root, Vector3 at, Quaternion turn)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        go.transform.SetPositionAndRotation(at, turn);
        return go;
    }

    /// <summary>What <see cref="RowBuilder"/> does with a house it stands in a row: solid, and not drawn from far off.</summary>
    static void Whole(GameObject house)
    {
        house.name = BeyondName;
        BarangayMockBuilder.SolidWhereDrawn(house, BarangayMockBuilder.SlipperySurface());
        var lod = house.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(RowBuilder.CullBelowScreenHeight, house.GetComponentsInChildren<Renderer>()) });
        lod.RecalculateBounds();
        foreach (var t in house.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
    }

    /// <summary>Takes a house of the map out with the props that stand on it or lean on it, as <see cref="RowBuilder"/> does.</summary>
    static void Remove(Site site, Transform house)
    {
        var b = Bounds(house);
        b.Expand(new Vector3(1.6f, 2f, 1.6f));
        if (site.map.Find(PropBuilder.GroupName) is Transform props)
            foreach (var t in props.Cast<Transform>().SelectMany(g => g.Cast<Transform>()).Where(t => b.Contains(t.position)).ToList()) Object.DestroyImmediate(t.gameObject);
        Object.DestroyImmediate(house.gameObject);
    }

    // ------------------------------------------------------------------ ash

    /// <summary>The grass is gone where a house burned: one dark patch round all of them, nearly solid, that frays over its outer metre and a half.</summary>
    static void AshOnTheGround(Site site, Transform root, List<Vector2> under)
    {
        if (under.Count == 0) return;
        const float Out = 5f, Fray = 1.5f;
        var area = MapGeometry.BoundsOf(under);
        area = Rect.MinMaxRect(area.xMin - Out - 0.5f, area.yMin - Out - 0.5f, area.xMax + Out + 0.5f, area.yMax + Out + 0.5f);
        Color light = new Color32(0x3A, 0x35, 0x31, 0xFF), dark = new Color32(0x2B, 0x27, 0x24, 0xFF);
        OnTheGround(site, root, AshName, "Ash", area, 11f, p => Frayed(Color.Lerp(dark, light, Grain(p, 5)), p, (Out - under.Min(u => (u - p).magnitude)) / Fray, 0.95f));
    }

    /// <summary>Two sizes of noise over the ground, in metres.</summary>
    internal static float Grain(Vector2 p, int seed) => FireRow.Noise(p.x / 16f + seed * 0.37f, p.y / 16f, 14) * 0.6f + FireRow.Noise(p.x / 16f, p.y / 16f + seed * 0.37f, 60) * 0.4f;

    /// <summary>A colour laid on the ground as thick as said: 0 at its edge, all of it from 1 on, and torn by noise only between the two.</summary>
    internal static Color Frayed(Color colour, Vector2 p, float inside, float most)
    {
        inside = Mathf.Clamp01(inside);
        colour.a = most * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inside + (Grain(p, 9) - 0.5f) * 5f * inside * (1f - inside)));
        return colour;
    }

    /// <summary>The ground that is drawn at a place, which between the points of the height field is not where the field says.</summary>
    public static bool DrawnGround(Vector3 near, out Vector3 at)
    {
        foreach (var hit in Physics.RaycastAll(near + Vector3.up * 3f, Vector3.down, 6f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider.name == "Ground") { at = hit.point; return true; }
        at = near;
        return false;
    }

    /// <summary>
    /// Something worn or strewn on the ground, painted into one picture over an area of the map (world x, z): a mesh of one-metre cells
    /// 3 cm above the ground that is drawn, only where the picture shows anything. Drawn with the solid things but after the ground,
    /// so what stands in it hides it, and water and smoke lie over it.
    /// </summary>
    internal static GameObject OnTheGround(Site site, Transform root, string name, string file, Rect area, float perMetre, System.Func<Vector2, Color> paint)
    {
        int wide = Mathf.CeilToInt(area.width), deep = Mathf.CeilToInt(area.height);
        int w = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(area.width * perMetre)), h = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(area.height * perMetre));
        var shown = new bool[wide, deep];
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                var c = paint(new Vector2(area.xMin + u * area.width, area.yMin + v * area.height));
                tex.SetPixel(x, y, c);
                if (c.a > 0f) shown[(int)(u * wide), (int)(v * deep)] = true;
            }

        List<Vector3> points = new List<Vector3>(), ups = new List<Vector3>();
        var uvs = new List<Vector2>();
        var corners = new List<int>();
        var known = new Dictionary<(int, int), int>();
        int missing = 0;
        int Corner(int x, int y)
        {
            if (known.TryGetValue((x, y), out int i)) return i;
            var uv = new Vector2((float)x / wide, (float)y / deep);
            if (!DrawnGround(site.On(area.min + Vector2.Scale(uv, area.size)), out var at)) missing++;
            points.Add(at + Vector3.up * 0.03f);
            ups.Add(Vector3.up);
            uvs.Add(uv);
            return known[(x, y)] = points.Count - 1;
        }
        for (int y = 0; y < deep; y++)
            for (int x = 0; x < wide; x++)
                if (shown[x, y]) corners.AddRange(new[] { Corner(x, y), Corner(x, y + 1), Corner(x + 1, y), Corner(x + 1, y), Corner(x, y + 1), Corner(x + 1, y + 1) });

        string path = site.plan.folder + "/" + file + "_Ground.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetNormals(ups);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(corners, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var m = FireRow.Painted(file + "Ground", tex, "Bayanihan/Charred");
        m.shaderKeywords = new[] { "_SURFACE_TYPE_TRANSPARENT" };
        m.SetOverrideTag("RenderType", "");
        m.SetFloat("_Smoothness", 0.06f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest - 10;          // before the burnt houses, whose soot is see-through too
        EditorUtility.SetDirty(m);

        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        site.notes.Add((missing > 0 ? "!! " : "") + name + ": " + corners.Count / 3 + " triangles" + (missing > 0 ? ", and no drawn ground under " + missing + " corners" : ""));
        return go;
    }

    /// <summary>A house's own material with ash and soot on it. One copy each, so the rows still draw together.</summary>
    static Material Sooted(Material own, string folder)
    {
        string path = folder + "/Ash_" + own.name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(own), path);
        else { m.shader = own.shader; m.CopyPropertiesFromMaterial(own); }
        if (AssetDatabase.GetAssetPath(own) == RowBuilder.SharedMaterialPath && own.GetTexture("_BaseMap") is Texture2D palette) m.SetTexture("_BaseMap", AshPalette(palette, folder + "/Ash_Palette.png"));
        // shortcut: a street model has one drawing for walls and roof, so it only goes duller all over; paint its texture if that shows.
        else m.SetColor("_BaseColor", own.GetColor("_BaseColor") * new Color(0.8f, 0.78f, 0.76f));
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>The packs' palette after an evening of falling ash: its roof sheets go grey, all else a little dull.</summary>
    static Texture2D AshPalette(Texture2D from, string path)
    {
        // It is inside a model, where it cannot be read: drawn into a target, it can.
        var target = RenderTexture.GetTemporary(from.width, from.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var before = RenderTexture.active;
        Graphics.Blit(from, target);
        RenderTexture.active = target;
        var copy = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);

        var p = copy.GetPixels();
        var ash = new Color(0.66f, 0.635f, 0.6f);
        for (int i = 0; i < p.Length; i++)
        {
            bool roof = i / from.width * 8 / from.height == 1;          // the second of its eight rows, from below
            var c = Color.Lerp(p[i], ash, roof ? 0.45f : 0.14f) * (roof ? 0.92f : 0.9f);
            p[i] = new Color(c.r, c.g, c.b, p[i].a);
        }
        copy.SetPixels(p);
        File.WriteAllBytes(path, copy.EncodeToPNG());
        Object.DestroyImmediate(copy);
        AssetDatabase.ImportAsset(path);
        var import = (TextureImporter)AssetImporter.GetAtPath(path);
        import.filterMode = from.filterMode;
        import.wrapMode = from.wrapMode;
        import.mipmapEnabled = from.mipmapCount > 1;
        import.textureCompression = TextureImporterCompression.Uncompressed;
        import.npotScale = TextureImporterNPOTScale.None;
        import.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
