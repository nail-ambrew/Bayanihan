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

    /// <summary>The grass is gone where a house burned: one mesh of soft dark patches on the ground, drawn at once.</summary>
    static void AshOnTheGround(Site site, Transform root, List<Vector2> under)
    {
        const int Cells = 6, Size = 128;
        const float Half = 5.2f;
        List<Vector3> points = new List<Vector3>(), ups = new List<Vector3>();
        var uvs = new List<Vector2>();
        var corners = new List<int>();
        for (int n = 0; n < under.Count; n++)
        {
            // Each turned another way, so the same picture does not show.
            var turn = Quaternion.Euler(0f, 0f, n * 77f);
            int first = points.Count;
            for (int z = 0; z <= Cells; z++)
                for (int x = 0; x <= Cells; x++)
                {
                    var uv = new Vector2(x, z) / Cells;
                    Vector2 at = under[n] + (Vector2)(turn * ((uv - Vector2.one * 0.5f) * 2f * Half));
                    // The overlapping ones not in one plane, or they would flicker.
                    points.Add(site.On(at) + Vector3.up * (0.03f + n * 0.002f));
                    ups.Add(Vector3.up);
                    uvs.Add(uv);
                    if (x == Cells || z == Cells) continue;
                    int c = first + z * (Cells + 1) + x;
                    corners.AddRange(new[] { c, c + Cells + 1, c + 1, c + 1, c + Cells + 1, c + Cells + 2 });
                }
        }
        string path = site.plan.folder + "/Ash_Ground.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetNormals(ups);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(corners, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size, away = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                float n = FireRow.Noise(u, v, 6) * 0.6f + FireRow.Noise(u, v, 22) * 0.4f;
                float dark = Mathf.Lerp(0.09f, 0.2f, FireRow.Noise(u, v, 30));
                tex.SetPixel(x, y, new Color(dark * 1.08f, dark, dark * 0.92f, Mathf.Clamp01((0.92f - away + (n - 0.5f) * 0.7f) * 2.6f) * 0.9f * Mathf.Clamp01((1f - away) * 8f)));
            }
        var m = FireRow.Painted("AshGround", tex, "Universal Render Pipeline/Simple Lit");
        FireRow.SeeThrough(m);

        var go = new GameObject(AshName, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
