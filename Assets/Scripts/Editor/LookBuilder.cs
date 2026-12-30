using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the parts of the look that are data: the noise texture, the light looks, the sky material, and which shader each
/// world material uses. Safe to run again at any time. The importers call <see cref="Dress"/> on what they make, so
/// re-importing models keeps the look. What it should look like: Docs/ART_BIBLE.md.
/// </summary>
public static class LookBuilder
{
    const string Looks = "Assets/Art/Resources/Looks";
    public const string NoisePath = "Assets/Art/Textures/WeatherNoise.png";
    static readonly string[] MaterialFolders = { "Assets/Materials", "Assets/Generated/Props/Materials", "Assets/3D Models/From Output" };

    [MenuItem("Bayanihan/Look/Build", false, 60)]
    public static void BuildFromMenu() => Debug.Log("LookBuilder: " + Build());

    public static string Build()
    {
        PlaceholderBaker.EnsureFolder(Looks);
        PlaceholderBaker.EnsureFolder(Path.GetDirectoryName(NoisePath));
        var noise = Noise();

        Look("Clear", 1f, "FFF1DC", 38f, "3F7FB5", "C9DDE3", "FFFFFF", "A9B6C2", 0.35f, "FFE6B3", 0.35f, "C3D4DB", "8FA9BD", "8A949A", "5C5A50", 0.15f);
        Look("Flood", 0.95f, "FFC48A", 19f, "35414F", "8E9BA4", "B4BABF", "404B57", 0.84f, "FFB068", 0.85f, "7E8E99", "6B7F93", "5F6B77", "453F38", 0.9f);
        Look("Storm", 0.5f, "DDBB98", 25f, "262F39", "68757F", "77838C", "2C353F", 0.95f, "B98A60", 0.6f, "5F6D78", "56677A", "4C5763", "35332F", 1f);
        Look("Dusk", 0.9f, "FF9A5C", 10f, "3C3C66", "F29A66", "F7A987", "544666", 0.5f, "FF8A40", 0.95f, "B98676", "6A688E", "7E6A72", "41383A", 0.2f);
        Look("Fire", 0.92f, "FFE3C2", 34f, "6F93B4", "C4BAAC", "D6CCC0", "7E756E", 0.5f, "F0C596", 0.5f, "A8A198", "8B98A4", "837D76", "544C45", 0f);      // by day: a pale sun through brown smoke, blue at the edges
        Look("Earthquake", 1f, "FFDDB4", 26f, "727C84", "CBBBA0", "D2CCC0", "74716E", 0.68f, "EBC089", 0.55f, "B3A793", "888D92", "827C72", "544D44", 0f);

        var sky = AssetDatabase.LoadAssetAtPath<Material>(Looks + "/Sky.mat");
        if (sky == null) AssetDatabase.CreateAsset(sky = new Material(Shader.Find("Bayanihan/Sky")), Looks + "/Sky.mat");
        sky.SetTexture("_NoiseMap", noise);
        EditorUtility.SetDirty(sky);

        var person = AssetDatabase.LoadAssetAtPath<Material>(Looks + "/Person.mat");       // the template for PeopleLook
        if (person == null) AssetDatabase.CreateAsset(person = new Material(Shader.Find("Bayanihan/Surface")), Looks + "/Person.mat");
        person.EnableKeyword("_BAYANIHAN_PERSON");
        EditorUtility.SetDirty(person);

        int dressed = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Material", MaterialFolders).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".mat")))
            if (Dress(AssetDatabase.LoadAssetAtPath<Material>(path))) dressed++;
        Flood(AssetDatabase.LoadAssetAtPath<Material>(MabuhayGameplayBuilder.MurkyWaterPath));
        Flood(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Water 1.mat"));      // Manila's
        AssetDatabase.SaveAssets();
        return dressed + " materials dressed, 6 looks, the sky and the flood.";
    }

    // ------------------------------------------------------------------ materials

    /// <summary>
    /// Gives a URP Lit world material the weather shader it should have. The WalterMart and Macaria buildings and the grey
    /// placeholders that stand in for them keep Lit: those two areas get the new light and nothing else.
    /// </summary>
    public static bool Dress(Material m)
    {
        if (m == null) return false;
        string path = AssetDatabase.GetAssetPath(m), name = m.name;
        if (path.Contains("WalterMart") || path.Contains("Macaria") || path.Contains("/Placeholders/")) return false;
        string from = m.shader.name;

        if (from == "Shader Graphs/glTF-pbrMetallicRoughness")          // the row houses' shared palette
        {
            var map = m.GetTexture("baseColorTexture");
            var colour = m.GetColor("baseColorFactor");
            float smooth = 1f - m.GetFloat("roughnessFactor"), metal = m.GetFloat("metallicFactor");
            m.shader = Shader.Find("Bayanihan/Surface");
            m.shaderKeywords = Array.Empty<string>();
            m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.renderQueue = -1;
        }
        else if (from.StartsWith("Universal Render Pipeline/") && !from.EndsWith("Unlit") || from.StartsWith("Bayanihan/S") || from == "Bayanihan/Foliage")
        {
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;       // glass keeps Lit
            bool plant = IsLeaf(name);
            m.shader = Shader.Find(plant ? "Bayanihan/Foliage" : "Bayanihan/Surface");
            if (plant) m.SetColor("_BaseColor", Muted(m.GetColor("_BaseColor")));
        }
        else return false;
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return true;
    }

    /// <summary>A model file's own material as a project asset with the weather shader.</summary>
    public static Material Wet(Material from, string folder)
    {
        PlaceholderBaker.EnsureFolder(folder);
        string path = folder + "/" + System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(from)) + "_" + from.name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(from), path);
        else { m.shader = from.shader; m.CopyPropertiesFromMaterial(from); }
        Dress(m);
        if (from.name == "Asphalt") m.SetColor("_BaseColor", new Color32(0x4A, 0x4B, 0x4C, 0xFF));     // the art bible's road: the kit's own is nearly black when wet
        if (from.name.Contains("plant")) m.SetColor("_BaseColor", Muted(m.GetColor("_BaseColor")));
        return m;
    }

    static bool IsLeaf(string name)
    {
        if (name.StartsWith("Prop_")) return name.StartsWith("Prop_foliage") || name.StartsWith("Prop_frond");
        if (!name.StartsWith("M_")) return false;
        return new[] { "Leaf", "Fern", "Grass", "Vine", "Taro", "BananaUnder", "BananaDry", "Plume" }.Any(name.Contains);
    }

    /// <summary>Caps how loud a green is, so residents and hazards stay the brightest things. Running it twice changes nothing more.</summary>
    public static Color Muted(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        if (h < 0.18f || h > 0.45f) return c;           // straw, bark and flowers stay as they are
        return Color.HSVToRGB(Mathf.Min(h, 0.265f), Mathf.Min(s, 0.47f), Mathf.Min(v, 0.55f));
    }

    /// <summary>The muddy flood's own settings, the same on every map.</summary>
    public static void Flood(Material m)
    {
        if (m == null) return;
        m.shader = Shader.Find("Bayanihan/FloodWater");
        m.shaderKeywords = Array.Empty<string>();
        m.SetTexture("_NoiseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath));
        m.SetColor("_BaseColor", Hex("745737", 0.78f));
        m.SetColor("_DeepColor", Hex("5A4226", 0.97f));
        m.SetColor("_FoamColor", Hex("CFC6B0", 0.85f));
        m.SetFloat("_DepthFade", 1.4f);
        m.SetFloat("_FoamWidth", 0.3f);
        m.SetFloat("_FoamNoise", 1.6f);
        m.SetFloat("_RippleScale", 0.9f);
        m.SetFloat("_RippleStrength", 0.26f);
        m.SetFloat("_RainRings", 0.8f);
        m.SetFloat("_Smoothness", 0.8f);
        m.SetFloat("_Reflection", 0.6f);
        m.SetFloat("_Surface", 1f);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }

    // ------------------------------------------------------------------ the map's stand-ins

    [MenuItem("Bayanihan/Look/Dress Open Map", false, 61)]
    public static void DressMapFromMenu() => Debug.Log("LookBuilder: " + DressMap());

    /// <summary>
    /// In the open map: shopfronts on the plain blocks that stand in for buildings, and flags for the slab-like evacuation
    /// banners. Nothing is moved, and nothing in or near a protected zone is touched.
    /// </summary>
    public static string DressMap()
    {
        var layout = AssetDatabase.LoadAssetAtPath<BarangayLayout>(BarangayLayoutBuilder.AssetPath);
        var root = GameObject.Find("BarangayMock");
        if (layout == null || root == null) return "no map in the open scene.";
        var streets = root.transform.Find(MapGroups.Roads);
        int fronts = 0, flags = 0, wet = 0;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            // Roads and vehicles come with their model file's own material, which knows nothing of the rain.
            var own = r.sharedMaterials;
            bool street = streets != null && r.transform.IsChildOf(streets);        // a street is one surface: no dry stretch beside a protected lot
            if (own.Any(FromModel) && (street || OutputAssetImporter.ProtectedZone(layout, new Vector2(r.bounds.center.x, r.bounds.center.z)) == null))
            {
                r.sharedMaterials = own.Select(m => FromModel(m) ? Wet(m, "Assets/Art/Materials/Kit") : m).ToArray();
                EditorUtility.SetDirty(r);
                wet++;
            }
            if (r.name.StartsWith("block_buildings_"))
            {
                var at = filter.sharedMesh.vertices.Select(v => r.transform.TransformPoint(v));
                if (at.Any(v => OutputAssetImporter.ProtectedZone(layout, new Vector2(v.x, v.z)) != null)) continue;
                r.sharedMaterial = Shopfront(r.name.Substring("block_buildings_".Length));
                EditorUtility.SetDirty(r);
                fronts++;
            }
            else if (r.name.StartsWith("banner_landmarks_"))
            {
                var mesh = filter.sharedMesh;
                var into = new MapGeometry.MeshBuffers();
                foreach (var site in layout.landmarks.Where(l => l.IsEvacuationSite))
                {
                    var pole = mesh.vertices.Where(v => Vector2.Distance(new Vector2(v.x, v.z), site.position) < 0.5f).Select(v => v.y).ToList();
                    if (pole.Count == 0) continue;
                    int first = into.VertexCount;
                    BarangayMockBuilder.Flag(site.position, pole.Max() - pole.Min(), into);
                    for (int i = first; i < into.VertexCount; i++) into.vertices[i] += Vector3.up * pole.Min();
                    flags++;
                }
                if (into.VertexCount == 0) continue;
                mesh.Clear();
                mesh.SetVertices(into.vertices);
                mesh.SetNormals(into.normals);
                mesh.SetUVs(0, into.uv);
                mesh.SetTriangles(into.triangles, 0);
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
            }
        }
        int cut = ClearFronts(root.transform, layout);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        return fronts + " shopfronts, " + flags + " flags, " + wet + " road and vehicle parts, " + cut + " patches of grass cut before a building's front.";
    }

    /// <summary>
    /// Cuts the grass on the strip between a street and a building close behind it, where it hid the shopfronts and hung
    /// over the road. Done here, after the map is finished, so no other plant moves.
    /// </summary>
    static int ClearFronts(Transform root, BarangayLayout layout)
    {
        var lib = AssetDatabase.LoadAssetAtPath<PlaceholderLibrary>(PlaceholderBaker.LibraryPath);
        var flora = FoliageBuilder.LoadLibrary();
        if (lib == null || flora == null) return 0;
        const float Near = 4f;          // wider leaves bare ground (MabuhayGroundTests)
        var tall = new HashSet<GameObject>(flora.species.Where(s => s.group == FoliageGroup.TallGrass).Select(s => s.prefab));
        var houses = MapGroups.Houses(root).Select(h => h.GetComponentInChildren<MeshRenderer>()).Where(r => r != null)
                              .Select(r => { var b = r.bounds; b.Expand(new Vector3(Near * 2f, 100f, Near * 2f)); return b; }).ToList();
        bool Fronts(Vector3 p)
        {
            var at = new Vector2(p.x, p.z);
            return houses.Any(b => b.Contains(p)) &&
                   layout.roads.Any(r => MapGeometry.DistanceToPolyline(r.points, at, out _) <= lib.roadWidths.For(r.roadClass) * 0.5f + Near) &&
                   OutputAssetImporter.ProtectedZone(layout, at) == null;
        }
        int cut = 0;
        foreach (var field in root.GetComponentsInChildren<InstancedFoliage>(true))
        {
            cut += field.plants.RemoveAll(p => tall.Contains(field.species[p.species].prefab) && Fronts(p.position));
            EditorUtility.SetDirty(field);
        }
        foreach (var field in root.GetComponentsInChildren<GrassField>(true))
        {
            if (field.name == GreeneryBuilder.FieldName) continue;      // has only low plants there
            bool sloped = field.heights.Count == field.instances.Count;
            for (int i = field.instances.Count - 1; i >= 0; i--)
            {
                if (!Fronts(new Vector3(field.instances[i].x, 0f, field.instances[i].y))) continue;
                field.instances.RemoveAt(i);
                if (sloped) field.heights.RemoveAt(i);
                cut++;
            }
            EditorUtility.SetDirty(field);
        }
        return cut;
    }

    /// <summary>Still on a model file's own material. People keep theirs: they must stay brighter than the scenery.</summary>
    static bool FromModel(Material m)
    {
        if (m == null || !m.shader.name.StartsWith("Shader Graphs/glTF")) return false;
        string path = AssetDatabase.GetAssetPath(m);
        return path.EndsWith(".glb") && !path.Contains("filipino-assembly");
    }

    static Material Shopfront(string hex)
    {
        PlaceholderBaker.EnsureFolder("Assets/Art/Materials");
        string path = "Assets/Art/Materials/Shopfront_" + hex + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Surface")), path);
        m.SetColor("_BaseColor", Hex(hex));
        m.SetFloat("_Smoothness", 0.1f);
        m.EnableKeyword("_BAYANIHAN_FACADE");
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ data

    static void Look(string name, float sunIntensity, string sun, float sunHeight, string top, string horizon, string cloudLit, string cloudDark, float cover,
                     string glow, float haze, string fog, string ambientSky, string ambientSide, string ambientGround, float wet)
    {
        string path = Looks + "/" + name + ".asset";
        var l = AssetDatabase.LoadAssetAtPath<LightLook>(path);
        if (l == null) AssetDatabase.CreateAsset(l = ScriptableObject.CreateInstance<LightLook>(), path);
        l.sunIntensity = sunIntensity; l.sun = Hex(sun); l.sunHeight = sunHeight; l.haze = haze; l.skyTop = Hex(top); l.skyHorizon = Hex(horizon);
        l.cloudLit = Hex(cloudLit); l.cloudDark = Hex(cloudDark); l.cloudCover = cover; l.sunGlow = Hex(glow); l.fog = Hex(fog);
        l.ambientSky = Hex(ambientSky); l.ambientSide = Hex(ambientSide); l.ambientGround = Hex(ambientGround); l.wet = wet;
        EditorUtility.SetDirty(l);
    }

    static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        c.a = alpha;
        return c;
    }

    // ------------------------------------------------------------------ noise

    const int Size = 256;

    /// <summary>One tiling texture for everything: r clouds, gb the slope of small waves, a foam bubbles.</summary>
    static Texture2D Noise()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        if (existing != null) return existing;

        var cloud = Layers(4, 5, 11);
        var wave = Layers(8, 4, 57);
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = wave[y * Size + (x + 1) % Size] - wave[y * Size + (x + Size - 1) % Size];
                float dy = wave[(y + 1) % Size * Size + x] - wave[(y + Size - 1) % Size * Size + x];
                pixels[y * Size + x] = new Color(cloud[y * Size + x], Mathf.Clamp01(0.5f + dx * 5f), Mathf.Clamp01(0.5f + dy * 5f), Bubbles(x, y));
            }
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
        tex.SetPixels(pixels);
        File.WriteAllBytes(NoisePath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(NoisePath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
        ti.sRGBTexture = false;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
    }

    static float Cell(int x, int y, int seed)
    {
        uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
        n = (n ^ (n >> 13)) * 1274126177u;
        return ((n ^ (n >> 16)) & 0xffff) / 65535f;
    }

    /// <summary>Smooth noise in octaves, stretched to 0..1, that wraps at the edges.</summary>
    static float[] Layers(int cells, int octaves, int seed)
    {
        var v = new float[Size * Size];
        float weight = 1f;
        for (int o = 0; o < octaves; o++, cells *= 2, weight *= 0.5f)
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float fx = (float)x / Size * cells, fy = (float)y / Size * cells;
                    int ix = (int)fx, iy = (int)fy;
                    float ux = Mathf.SmoothStep(0f, 1f, fx - ix), uy = Mathf.SmoothStep(0f, 1f, fy - iy);
                    float C(int a, int b) => Cell((ix + a) % cells, (iy + b) % cells, seed + o);
                    v[y * Size + x] += weight * Mathf.Lerp(Mathf.Lerp(C(0, 0), C(1, 0), ux), Mathf.Lerp(C(0, 1), C(1, 1), ux), uy);
                }
        float min = v.Min(), max = v.Max();
        for (int i = 0; i < v.Length; i++) v[i] = (v[i] - min) / (max - min);
        return v;
    }

    /// <summary>1 on the walls between bubbles, 0 inside them.</summary>
    static float Bubbles(int x, int y)
    {
        const int cells = 12;
        float fx = (float)x / Size * cells, fy = (float)y / Size * cells, first = 9f, second = 9f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = (int)fx + i, cy = (int)fy + j, wx = (cx + cells) % cells, wy = (cy + cells) % cells;
                float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx + Cell(wx, wy, 5), cy + Cell(wx, wy, 6)));
                if (d < first) { second = first; first = d; } else if (d < second) second = d;
            }
        return 1f - Mathf.Clamp01((second - first) * 2.2f);
    }
}
