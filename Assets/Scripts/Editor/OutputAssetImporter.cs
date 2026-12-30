using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Brings the models made with the 3D Asset Creator into the project and onto the Barangay Mabuhay map. Its output folder
/// is reached through <c>Source Assets/Asset Output</c> (a link to it, or a real folder). Each asset there is one folder:
/// <c>Unity/&lt;name&gt;.fbx</c>, <c>Unity/Textures</c>, and an <c>asset.json</c> that says what it is on the map.
///
/// New and changed assets are checked, copied to <see cref="Folder"/>, given their materials and a prefab, and entered in
/// the placeholder library the map is built from. Nothing is placed by hand: the next build of the map uses them. An asset
/// that breaks a rule is refused with the reason, and the project is left as it was.
/// </summary>
public static class OutputAssetImporter
{
    /// <summary>The asset creator's output, from the Unity project's folder.</summary>
    public const string SourceFolder = "../Source Assets/Asset Output";
    public const string ReportPath = "../Source Assets/Asset_Output_Report.md";
    public const string Folder = "Assets/3D Models/From Output";
    const string CheckFolder = Folder + "/_Check";

    /// <summary>A house or shop of the rows is drawn many times over, so it is held to what the BAY_ packs weigh.</summary>
    public const int RowTriangles = 1500;
    public const int MostTriangles = 15000;

    /// <summary>
    /// Landmarks inside a protected zone (<see cref="InfillBuilder.Protected"/>) that the project's owner has said may be
    /// given a new model, by layout id. Only the owner adds to this.
    /// </summary>
    public static readonly string[] OpenInsideProtected =
    {
        // Opened by the owner on 23 Dec 2026, for their models only; everything around them stays as it is.
        "r10749166",        // WalterMart
        "r10749165",        // Carmona Hospital and Medical Center
        "r10749163",        // Metrobank
        "n12062160000",     // Dali
        "n10083073824",     // LTO Carmona District Office
        "w774679226",       // Water tank
    };

    /// <summary>One place to stand an asset: metres east (x) and north (y) of the barangay hall, and the compass bearing its front faces.</summary>
    [Serializable]
    public class Spot { public float x, y, facing; }

    /// <summary>What an asset is on the map: its <c>asset.json</c>.</summary>
    [Serializable]
    public class Info
    {
        /// <summary>residential, commercial, landmark, building, placed, or none (in the project but off the map).</summary>
        public string role = "";
        /// <summary>For a landmark: its name or id in the layout.</summary>
        public string landmark = "";
        /// <summary>For an ordinary building with a model of its own: its id in the layout.</summary>
        public string building = "";
        /// <summary>For a placed asset: where it stands. Empty = imported, not placed.</summary>
        public List<Spot> spots = new List<Spot>();
    }

    /// <summary>What was measured on a model.</summary>
    public struct Measured
    {
        public int triangles, meshes, materials;
        public bool rigged;
        public Bounds bounds;
    }

    // ------------------------------------------------------------------ menu and command line

    [MenuItem("Bayanihan/Asset Output/Import New And Changed", false, 60)]
    static void ImportMenu() => Debug.Log("OutputAssetImporter: " + ImportAll());

    [MenuItem("Bayanihan/Asset Output/Import And Rebuild Mabuhay", false, 61)]
    static void ImportAndRebuildMenu()
    {
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log("OutputAssetImporter: " + ImportAndRebuild());
    }

    [MenuItem("Bayanihan/Asset Output/Import New And Changed", true)]
    [MenuItem("Bayanihan/Asset Output/Import And Rebuild Mabuhay", true)]
    static bool NotPlaying() => !Application.isPlaying;

    /// <summary>For <c>-batchmode -executeMethod</c> with the Editor closed. Exits 1 if the map could not be built.</summary>
    public static void ImportAndRebuildFromCommandLine()
    {
        string result = ImportAndRebuild();
        Debug.Log("OutputAssetImporter: " + result);
        if (result.Contains("Cannot build")) EditorApplication.Exit(1);
    }

    /// <summary>Imports, rebuilds the Mabuhay gameplay scene, and writes the map sheet of the result.</summary>
    public static string ImportAndRebuild()
    {
        string imported = ImportAll();
        string built = MabuhayGameplayBuilder.BuildAndSave(false);
        if (built.StartsWith("Cannot build")) return imported + "\n" + built;
        string sheet = MapSheet.Write();
        // The intro film keeps where its people stand on the map, so it is made again on the new one.
        string intro = IntroCutsceneBuilder.Build();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(MabuhayGameplayBuilder.ScenePath);
        return imported + "\n" + built + "\n" + sheet + "\n" + intro;
    }

    // ------------------------------------------------------------------ importing

    /// <summary>Imports what is new or changed, and writes one line for each asset to <see cref="ReportPath"/>.</summary>
    public static string ImportAll()
    {
        string source = Full(SourceFolder);
        if (!Directory.Exists(source)) return "There is no " + SourceFolder + ". Link it to the asset creator's output folder.";
        var lib = AssetDatabase.LoadAssetAtPath<PlaceholderLibrary>(PlaceholderBaker.LibraryPath);
        var layout = BarangayLayout.LoadShipped();
        if (lib == null || layout == null) return "There is no placeholder library or layout yet.";

        var lines = new List<string>();
        var seen = new HashSet<string>();
        foreach (var dir in Directory.GetDirectories(source).OrderBy(d => d, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(dir);
            if (name.StartsWith(".")) continue;
            string id = Id(name), line;
            if (!seen.Add(id)) line = "refused: another asset's name also becomes " + id;
            else
                try { line = ImportOne(dir, name, id, lib, layout); }
                catch (Exception e) { line = "failed: " + e.Message; Debug.LogException(e); }
            lines.Add("| " + name + " | " + line + " |");
        }
        foreach (var id in Imported().Where(i => !seen.Contains(i)))
            lines.Add("| " + id + " | left as it is: no longer in the output folder. Give it the role none there to take it off the map |");

        AssetDatabase.DeleteAsset(CheckFolder);
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        string report = "# Asset output report\n\nWritten by Bayanihan > Asset Output > Import New And Changed.\n\n| Asset | Result |\n|---|---|\n" + string.Join("\n", lines) + "\n";
        File.WriteAllText(Full(ReportPath), report);
        return report;
    }

    static string ImportOne(string dir, string name, string id, PlaceholderLibrary lib, BarangayLayout layout)
    {
        string jsonFrom = dir + "/asset.json", fbxFrom = dir + "/Unity/" + name + ".fbx", texturesFrom = dir + "/Unity/Textures";
        if (!File.Exists(jsonFrom)) return "skipped: it has no asset.json, so nothing says what it is on the map";
        if (!File.Exists(fbxFrom)) return "skipped: it has no Unity/" + name + ".fbx yet";
        var info = JsonUtility.FromJson<Info>(File.ReadAllText(jsonFrom));

        string to = Folder + "/" + id, fbx = to + "/" + id + ".fbx", prefabPath = to + "/" + id + ".prefab";
        var files = new Dictionary<string, string> { [fbx] = fbxFrom, [to + "/asset.json"] = jsonFrom };
        if (Directory.Exists(texturesFrom))
            foreach (var t in Directory.GetFiles(texturesFrom, "*.png")) files[to + "/Textures/" + Path.GetFileName(t)] = t;
        var stale = Directory.Exists(Full(to + "/Textures"))
            ? Directory.GetFiles(Full(to + "/Textures"), "*.png").Select(t => to + "/Textures/" + Path.GetFileName(t)).Where(t => !files.ContainsKey(t)).ToList()
            : new List<string>();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string Refused(string why) => "refused: " + why + (prefab != null ? " (the version imported before stays)" : "");
        string problem = RoleProblem(info, layout, out var landmark);
        if (problem != null) return Refused(problem);
        bool same = stale.Count == 0 && files.All(f => Same(f.Value, Full(f.Key)));
        if (same && prefab != null && (Registered(lib, prefab) || !NeedsLibrary(info))) return "unchanged (" + info.role + ")";

        // The model is looked at in a folder of its own first, so one that is refused changes nothing in the project.
        PlaceholderBaker.EnsureFolder(CheckFolder);
        string check = CheckFolder + "/" + id + ".fbx";
        File.Copy(fbxFrom, Full(check), true);
        AssetDatabase.ImportAsset(check, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(check);
        if (model == null) return Refused("Unity cannot read the FBX");
        var m = Measure(model, check);
        problem = info.role == "none" ? null : ModelProblem(info, m) ?? SpotProblem(info, layout, lib, m.bounds);
        if (problem != null) return Refused(problem);

        PlaceholderBaker.EnsureFolder(to + "/Textures");
        PlaceholderBaker.EnsureFolder(to + "/Materials");
        foreach (var t in stale) AssetDatabase.DeleteAsset(t);
        foreach (var f in files)
        {
            File.Copy(f.Value, Full(f.Key), true);
            AssetDatabase.ImportAsset(f.Key, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }
        foreach (var t in files.Keys.Where(k => k.EndsWith(".png"))) SetUpTexture(t, IsRow(info));
        SetUpModel(fbx, m, MakeMaterials(check, to));

        if (prefab == null)
        {
            // A variant of the model: it follows the FBX when that changes, and keeps what is added to it (lights, scripts).
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            try { prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        Register(lib, id, info, landmark, prefab, m);
        string what = info.role == "landmark" ? "landmark: " + landmark.Label : info.role == "building" ? "building " + info.building : info.role == "placed" ? "placed at " + info.spots.Count + " spot(s)" : info.role;
        return "imported (" + what + ", " + m.triangles + " triangles, " + m.bounds.size.x.ToString("0.0") + " x " + m.bounds.size.z.ToString("0.0") + " m, " + m.bounds.size.y.ToString("0.0") + " m high)";
    }

    // ------------------------------------------------------------------ the rules

    static bool IsRow(Info info) => info.role == "residential" || info.role == "commercial";
    static bool NeedsLibrary(Info info) => IsRow(info) || info.role == "landmark" || info.role == "building";

    /// <summary>Why an asset cannot have the role its asset.json gives it, or null if it can.</summary>
    public static string RoleProblem(Info info, BarangayLayout layout, out MapLandmark landmark)
    {
        landmark = null;
        if (info == null) return "its asset.json is empty";
        if (IsRow(info) || info.role == "placed" || info.role == "none") return null;
        if (info.role == "building")
        {
            var b = layout.buildings.FirstOrDefault(x => x.osmId == info.building);
            if (b == null) return "the layout has no building '" + info.building + "'";
            var at = MapGeometry.Centroid(MapGeometry.CounterClockwise(b.outline));
            if (!layout.focusArea.Contains(at)) return "building " + b.osmId + " is outside the part of the barangay the map covers";
            var host = layout.landmarks.FirstOrDefault(x => x.positionKnown && MapGeometry.Contains(b.outline, x.position));
            if (host != null) return "building " + b.osmId + " is " + host.Label + "; give it the role landmark";
            string kept = ProtectedZone(layout, at);
            return kept == null ? null : "building " + b.osmId + " stands inside " + kept + ", which is kept exactly as it is";
        }
        if (info.role != "landmark") return "its role is '" + info.role + "'; use residential, commercial, landmark, building, placed or none";

        var l = landmark = layout.landmarks.FirstOrDefault(x => x.id == info.landmark || (x.name.Length > 0 && string.Equals(x.name, info.landmark, StringComparison.OrdinalIgnoreCase)));
        if (l == null) return "the layout has no landmark called '" + info.landmark + "'";
        if (!l.positionKnown) return l.Label + " has no known position yet; add its lat and lon to Docs/Maps/mabuhay-overrides.json first";
        if (!layout.focusArea.Contains(l.position)) return l.Label + " is outside the part of the barangay the map covers";
        string zone = ProtectedZone(layout, l.position);
        if (zone != null && !OpenInsideProtected.Contains(l.id)) return l.Label + " stands inside " + zone + ", which is kept exactly as it is";
        return null;
    }

    /// <summary>Why a model does not suit its role, or null if it does.</summary>
    public static string ModelProblem(Info info, Measured m)
    {
        if (m.meshes == 0) return "the FBX has no mesh";
        int most = IsRow(info) ? RowTriangles : MostTriangles;
        if (m.triangles > most) return m.triangles + " triangles; a " + info.role + " asset may have " + most;
        var s = m.bounds.size;
        if (Mathf.Abs(m.bounds.min.y) > 0.1f) return "its base is at " + m.bounds.min.y.ToString("0.00") + " m, not on the ground";
        if (Mathf.Abs(m.bounds.center.x) > Mathf.Max(0.5f, s.x * 0.1f) || Mathf.Abs(m.bounds.center.z) > Mathf.Max(0.5f, s.z * 0.1f))
            return "its origin is not in the middle of its footprint";
        if (!IsRow(info)) return null;
        if (m.rigged || m.meshes != 1) return "a house or shop of the rows must be one mesh with no moving parts (" + m.meshes + " meshes)";
        if (m.materials != 1) return "a house or shop of the rows must have one material, it has " + m.materials;
        if (s.x < 3f || s.x > 9f || s.z < 3f || s.z > 11f) return "its footprint is " + s.x.ToString("0.0") + " x " + s.z.ToString("0.0") + " m; the rows take 3-9 m wide and 3-11 m deep";
        if (s.y < 2f || s.y > RowBuilder.TallestAllowed) return "it is " + s.y.ToString("0.0") + " m high; the rows take 2-" + RowBuilder.TallestAllowed + " m";
        return null;
    }

    /// <summary>Why a placed asset cannot stand at one of its spots, or null if it can stand at them all.</summary>
    public static string SpotProblem(Info info, BarangayLayout layout, PlaceholderLibrary lib, Bounds b)
    {
        if (info.role != "placed") return null;
        foreach (var spot in info.spots)
        {
            string at = "its spot at " + spot.x.ToString("0.#") + ", " + spot.y.ToString("0.#");
            var turn = Quaternion.Euler(0f, spot.facing, 0f);
            foreach (var c in new[] { Vector2.zero, new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, -1), new Vector2(-1, 1) })
            {
                var o = turn * new Vector3(b.center.x + c.x * b.extents.x, 0f, b.center.z + c.y * b.extents.z);
                var p = new Vector2(spot.x + o.x, spot.y + o.z);
                if (!layout.focusArea.Contains(p)) return at + " is outside the map";
                string zone = ProtectedZone(layout, p);
                if (zone != null) return at + " is inside " + zone + ", which is kept exactly as it is";
                foreach (var r in layout.roads)
                    if ((r.osmId == MabuhayLevelBuilder.BagumbayanId || r.osmId == MabuhayLevelBuilder.MapaladId) && r.points.Count > 1 &&
                        MapGeometry.DistanceToPolyline(r.points, p, out _) < lib.roadWidths.For(r.roadClass) * 0.5f + 0.5f)
                        return at + " is on " + r.name + ", a mission street, which is kept clear";
            }
        }
        return null;
    }

    /// <summary>The protected zone a point is in (with its 5 m buffer), or null.</summary>
    public static string ProtectedZone(BarangayLayout layout, Vector2 p)
    {
        foreach (var (name, ids) in InfillBuilder.Protected)
            foreach (var ring in layout.areas.Where(a => ids.Contains(a.osmId)).Select(a => a.outline)
                                       .Concat(layout.landmarks.Where(l => ids.Contains(l.id)).Select(l => l.footprint))
                                       .Where(r => r != null && r.Count >= 3))
                if (MapGeometry.Contains(ring, p) ||
                    MapGeometry.DistanceToPolyline(new List<Vector2>(ring) { ring[0] }, p, out _) <= RowBuilder.ProtectedBuffer) return name;
        return null;
    }

    // ------------------------------------------------------------------ the project's side

    /// <summary>True for a prefab that came from the output folder: it has its own textures, so it keeps its own material.</summary>
    public static bool IsFromOutput(GameObject prefab) => prefab != null && AssetDatabase.GetAssetPath(prefab).StartsWith(Folder + "/");

    /// <summary>The ids of the assets that have been imported.</summary>
    public static IEnumerable<string> Imported() =>
        AssetDatabase.IsValidFolder(Folder) ? AssetDatabase.GetSubFolders(Folder).Select(Path.GetFileName).Where(n => !n.StartsWith("_")) : new string[0];

    /// <summary>An imported asset's role, from the copy of its asset.json kept with it, so a build needs no output folder.</summary>
    public static Info InfoOf(string id)
    {
        string path = Full(Folder + "/" + id + "/asset.json");
        return File.Exists(path) ? JsonUtility.FromJson<Info>(File.ReadAllText(path)) : new Info();
    }

    public static GameObject PrefabOf(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + id + "/" + id + ".prefab");

    static bool Registered(PlaceholderLibrary lib, GameObject prefab) =>
        lib.houses.Any(h => h.prefab == prefab) || lib.namedLandmarks.Any(n => n.model.prefab == prefab);

    static void Register(PlaceholderLibrary lib, string id, Info info, MapLandmark landmark, GameObject prefab, Measured m)
    {
        lib.houses.RemoveAll(h => h.prefab == prefab);
        lib.namedLandmarks.RemoveAll(n => n.model.prefab == prefab);
        if (IsRow(info))
        {
            // The rows, the sorting and the tests know the packs by these names: BAY_F_ shops, BAY_I_ homes. The word after
            // is the family, and some families are special (F_Corner goes only on corners), so these have one of their own.
            bool shop = info.role == "commercial";
            int storeys = m.bounds.size.y <= RowBuilder.OneStoreyMax ? 1 : m.bounds.size.y <= RowBuilder.TwoStoreyMax ? 2 : 3;
            lib.houses.Add(new HouseVariant
            {
                name = (shop ? "BAY_F_Out_" : "BAY_I_Out_") + id, prefab = prefab, size = m.bounds.size, storeys = storeys,
                use = shop ? HouseUse.Commercial : HouseUse.Residential,
                type = storeys == 3 ? HouseType.ThreeStorey : storeys == 2 ? HouseType.TwoStorey : HouseType.Shop
            });
        }
        else if (info.role == "building")
        {
            // The outline is the building itself, not a lot round it, so the model fills all of it.
            lib.namedLandmarks.Insert(0, new NamedLandmark { name = info.building, lotFill = 1f, model = new PlaceholderModel { name = id, prefab = prefab, size = m.bounds.size } });
        }
        else if (info.role == "landmark")
        {
            // Put before the landmark's old entry, which stays: take the new one out and the old model is back. It keeps the
            // old model's name, which the tests look for.
            var old = lib.namedLandmarks.FirstOrDefault(n => n.Matches(landmark));
            lib.namedLandmarks.Insert(0, new NamedLandmark
            {
                name = landmark.name, osmTag = landmark.name.Length > 0 ? "" : landmark.osmTag,
                model = new PlaceholderModel { name = old != null ? old.model.name : "LM_" + id, prefab = prefab, size = m.bounds.size }
            });
        }
    }

    static Measured Measure(GameObject model, string path)
    {
        var m = new Measured { rigged = AssetDatabase.LoadAllAssetsAtPath(path).Any(a => a is AnimationClip && !a.name.StartsWith("__")) };
        var materials = new HashSet<Material>();
        bool any = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            m.rigged |= r is SkinnedMeshRenderer;
            m.meshes++;
            for (int i = 0; i < mesh.subMeshCount; i++) m.triangles += (int)(mesh.GetIndexCount(i) / 3);
            foreach (var mat in r.sharedMaterials) if (mat != null) materials.Add(mat);
            if (!any) { m.bounds = r.bounds; any = true; } else m.bounds.Encapsulate(r.bounds);
        }
        m.materials = materials.Count;
        return m;
    }

    static void SetUpTexture(string path, bool row)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        bool normal = path.EndsWith("_Normal.png"), mask = path.EndsWith("_Mask.png");
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = !normal && !mask;
        // A row house's bumps and gloss are kept at half size: there are three maps a house and a phone holds them all at once.
        ti.maxTextureSize = !row ? 2048 : normal || mask ? 256 : 512;
        ti.SaveAndReimport();
    }

    /// <summary>One URP material for each in the FBX, with the maps named after it: BaseColor, Normal, Mask and Emission.</summary>
    static Dictionary<string, Material> MakeMaterials(string checkedFbx, string to)
    {
        var made = new Dictionary<string, Material>();
        foreach (var from in AssetDatabase.LoadAllAssetsAtPath(checkedFbx).OfType<Material>())
        {
            string path = to + "/Materials/" + from.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) AssetDatabase.CreateAsset(mat = new Material(from), path);
            else { mat.shader = from.shader; mat.CopyPropertiesFromMaterial(from); }
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>(to + "/Textures/" + from.name + "_" + kind + ".png");
            void Use(string property, Texture2D map, string keyword)
            {
                mat.SetTexture(property, map);
                if (keyword != null && map != null) mat.EnableKeyword(keyword);
            }

            var colour = Map("BaseColor");
            Use("_BaseMap", colour, null);
            if (colour != null) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, mat.GetColor("_BaseColor").a));
            Use("_BumpMap", Map("Normal"), "_NORMALMAP");
            var mask = Map("Mask");
            Use("_MetallicGlossMap", mask, "_METALLICSPECGLOSSMAP");
            Use("_OcclusionMap", mask, "_OCCLUSIONMAP");
            if (mask != null) mat.SetFloat("_Smoothness", 1f);        // it multiplies the map's smoothness
            var glow = Map("Emission");
            Use("_EmissionMap", glow, "_EMISSION");
            if (glow != null) { mat.SetColor("_EmissionColor", Color.white); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            mat.enableInstancing = true;
            LookBuilder.Dress(mat);
            EditorUtility.SetDirty(mat);
            made[from.name] = mat;
        }
        return made;
    }

    static void SetUpModel(string fbx, Measured m, Dictionary<string, Material> materials)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.importCameras = mi.importLights = false;
        mi.animationType = m.rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        if (m.rigged) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;      // gives the prefab its Animator
        mi.generateMeshLods = m.triangles > 3000;
        foreach (var pair in materials) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        mi.SaveAndReimport();
    }

    // ------------------------------------------------------------------ files

    /// <summary>An asset's name as the project uses it: letters, digits and single underscores.</summary>
    public static string Id(string name) => Regex.Replace(name, "[^A-Za-z0-9]+", "_").Trim('_');

    static string Full(string projectPath) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", projectPath));

    static bool Same(string a, string b) =>
        File.Exists(b) && new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
}
