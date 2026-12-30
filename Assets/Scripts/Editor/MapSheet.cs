using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Writes down what the built Barangay Mabuhay map really has on it, to <see cref="OutFolder"/>: a list of every landmark,
/// street and large plain block and where it is (Mabuhay_Layout.md), a plan coloured by use (Mabuhay_Layout.svg), the map
/// seen from above, and a photograph of each asset from the output folder where it stands. Read before changing the map and
/// compared afterwards, so a change is judged by how it looks and not only by whether it built.
/// </summary>
public static class MapSheet
{
    public const string OutFolder = "../Source Assets/Map Layout";

    [MenuItem("Bayanihan/Asset Output/Write Map Sheet", false, 62)]
    static void WriteMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("MapSheet: " + Write());
    }

    [MenuItem("Bayanihan/Asset Output/Write Map Sheet", true)]
    static bool NotPlaying() => !Application.isPlaying;

    /// <summary>For <c>-batchmode -executeMethod</c> (without -nographics: it takes photographs).</summary>
    public static void WriteFromCommandLine() => Debug.Log("MapSheet: " + Write());

    public static string Write()
    {
        if (SceneManager.GetActiveScene().path != MabuhayGameplayBuilder.ScenePath) EditorSceneManager.OpenScene(MabuhayGameplayBuilder.ScenePath);
        var root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        if (root == null) return "The map has not been built yet.";
        var settings = AssetDatabase.LoadAssetAtPath<BarangayMockSettings>(MabuhayGameplayBuilder.SettingsPath);
        var layout = settings.Layout;
        settings.library.MeasureAll();
        var region = settings.Region(layout);
        var plan = BarangayMockPlanner.Plan(layout, region, settings.library);
        var houses = MapGroups.Houses(root.transform);

        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutFolder));
        Directory.CreateDirectory(folder + "/Assets");
        File.WriteAllText(folder + "/Mabuhay_Layout.svg", Plan(layout, region, settings.library, plan, houses));
        var onMap = Photographs(root.transform, region, folder);
        File.WriteAllText(folder + "/Mabuhay_Layout.md", Sheet(layout, region, settings.library, plan, houses, onMap));
        return "Map sheet written to " + OutFolder + ".";
    }

    /// <summary>How much of its lot a landmark's model covers (the library's own default).</summary>
    static readonly float LotFill = new NamedLandmark().lotFill;

    static bool IsShop(Transform house) => house.parent.name == MapGroups.Commercial;
    static string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ the list

    static string Sheet(BarangayLayout layout, Rect region, PlaceholderLibrary lib, MockPlan plan, List<Transform> houses, Dictionary<string, int> onMap)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Barangay Mabuhay: what is on the map now\n");
        sb.AppendLine("Written by Bayanihan > Asset Output > Write Map Sheet from the built scene. Do not edit: it is replaced on every build.\n");
        sb.AppendLine("Positions are metres east (x) and north (y) of Mabuhay Barangay Hall, which is (0, 0). The map covers x " + N(region.xMin) + " to " + N(region.xMax) +
                      ", y " + N(region.yMin) + " to " + N(region.yMax) + ". Map data © OpenStreetMap contributors (" + layout.snapshotDate + ").\n");
        sb.AppendLine("![Plan by use](Mabuhay_Layout.svg)\n\n![From above](Mabuhay_From_Above.png)\n");

        sb.AppendLine("## Landmarks\n\nA landmark's model is scaled up to fill its lot, so one made at the size below stands at its real size, and a smaller one is stretched.\n\n| Landmark | Id | Kind | x, y | Drawn as | Make its model (wide x deep) | New model allowed |\n|---|---|---|---|---|---|---|");
        foreach (var l in layout.landmarks.Where(l => !l.positionKnown || region.Contains(l.position)).OrderBy(l => l.positionKnown ? 0 : 1).ThenBy(l => l.Label))
        {
            var model = plan.placements.FirstOrDefault(p => p.sourceId == l.id && p.kind == PlacementKind.Model);
            var prefab = model != null ? model.prefab : null;
            string drawn = !l.positionKnown ? "not on the map: no known position"
                         : prefab != null ? (OutputAssetImporter.IsFromOutput(prefab) ? "**" + prefab.name + "** (asset output)" : prefab.name)
                         : plan.placements.Any(p => p.sourceId == l.id && (p.kind == PlacementKind.Block || p.kind == PlacementKind.Court)) ? "plain block or court" : "a sign only";
            if (model != null && model.scale.x > 1.25f) drawn += ", stretched " + N(model.scale.x) + " times";
            string size = plan.lots.TryGetValue(l.id, out var lot) ? N(lot.x * LotFill) + " x " + N(lot.y * LotFill) + " m" : l.positionKnown ? "its real size" : "";
            var info = new OutputAssetImporter.Info { role = "landmark", landmark = l.id };
            string why = OutputAssetImporter.RoleProblem(info, layout, out _);
            sb.AppendLine("| " + l.Label + " | " + l.id + " | " + l.category + " | " + (l.positionKnown ? N(l.position.x) + ", " + N(l.position.y) : "unknown") + " | " + drawn + " | " + size + " | " +
                          (why == null ? "yes" : l.positionKnown ? "no: protected" : "needs a position first") + " |");
        }

        sb.AppendLine("\n## Streets\n\nShops line the main roads (tertiary and bigger); homes line everything else and fill the blocks behind. Counted by the nearest street.\n");
        sb.AppendLine("| Street | Class | Length on the map | Shops | Homes |\n|---|---|---|---|---|");
        string Name(MapRoad r) => string.IsNullOrEmpty(r.name) ? "(unnamed " + r.roadClass.ToString().ToLowerInvariant() + ")" : r.name;
        var roads = layout.roads.Where(r => r.points.Count > 1 && MapGeometry.ClipPolyline(r.points, region).Count > 0).ToList();
        var shops = new Dictionary<string, int>(); var homes = new Dictionary<string, int>();
        foreach (var h in houses)
        {
            var at = new Vector2(h.position.x, h.position.z);
            string street = Name(roads.OrderBy(r => MapGeometry.DistanceToPolyline(r.points, at, out _) - lib.roadWidths.For(r.roadClass) * 0.5f).First());
            var count = IsShop(h) ? shops : homes;
            count[street] = count.TryGetValue(street, out int n) ? n + 1 : 1;
        }
        foreach (var g in roads.GroupBy(Name).OrderByDescending(g => g.Max(r => (int)r.roadClass)).ThenBy(g => g.Key))
        {
            float length = 0f;
            foreach (var r in g) foreach (var piece in MapGeometry.ClipPolyline(r.points, region)) for (int i = 1; i < piece.Count; i++) length += Vector2.Distance(piece[i - 1], piece[i]);
            if (length < 1f && !shops.ContainsKey(g.Key) && !homes.ContainsKey(g.Key)) continue;
            bool mission = g.Any(r => r.osmId == MabuhayLevelBuilder.BagumbayanId || r.osmId == MabuhayLevelBuilder.MapaladId);
            sb.AppendLine("| " + g.Key + (mission ? " (mission street: keep clear)" : "") + " | " + g.Max(r => r.roadClass) + " | " + Mathf.RoundToInt(length) + " m | " +
                          shops.GetValueOrDefault(g.Key) + " | " + homes.GetValueOrDefault(g.Key) + " |");
        }
        sb.AppendLine("| **All** | | | **" + shops.Values.Sum() + "** | **" + homes.Values.Sum() + "** |");

        sb.AppendLine("\n## Large plain blocks\n\nStill plain boxes of the real outline, over 300 m². An asset with the role building takes the place of one; made at this size (wide along its street x deep) it is not stretched.\n");
        sb.AppendLine("| Building | Name | Kind | x, y | Make its model (wide x deep) | New model allowed |\n|---|---|---|---|---|---|");
        foreach (var (b, r) in plan.placements.Where(p => p.kind == PlacementKind.Block && p.category == LandmarkCategory.Other)
                                   .Select(p => layout.buildings.FirstOrDefault(b => b.osmId == p.sourceId)).Where(b => b != null && MapGeometry.SignedArea(MapGeometry.CounterClockwise(b.outline)) > 300f)
                                   .Select(b => (b, MapGeometry.MinimumRectangle(b.outline))).OrderByDescending(x => x.Item2.sizeU * x.Item2.sizeV))
            sb.AppendLine("| " + b.osmId + " | " + b.name + " | " + b.kind + " | " + N(r.centre.x) + ", " + N(r.centre.y) + " | " + N(plan.lots[b.osmId].x) + " x " + N(plan.lots[b.osmId].y) + " m | " +
                          (OutputAssetImporter.ProtectedZone(layout, r.centre) == null ? "yes" : "no: protected") + " |");

        sb.AppendLine("\n## Assets from the output folder\n\n| Asset | Role | Times on the map |\n|---|---|---|");
        foreach (var id in OutputAssetImporter.Imported()) sb.AppendLine("| " + id + " | " + OutputAssetImporter.InfoOf(id).role + " | " + onMap.GetValueOrDefault(id) + " |");
        if (!OutputAssetImporter.Imported().Any()) sb.AppendLine("| none yet | | |");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ the plan by use

    static string Plan(BarangayLayout layout, Rect region, PlaceholderLibrary lib, MockPlan plan, List<Transform> houses)
    {
        const float K = 2f, Side = 420f;                 // pixels a metre, and the legend's width
        float w = region.width * K, h = region.height * K;
        var sb = new StringBuilder();
        string X(float x) => N((x - region.xMin) * K);
        string Y(float y) => N((region.yMax - y) * K);
        void Shape(IEnumerable<Vector2> ring, string fill, string more = "") =>
            sb.Append("<path d=\"M").Append(string.Join("L", ring.Select(p => X(p.x) + " " + Y(p.y)))).Append("Z\" fill=\"").Append(fill).Append("\" ").Append(more).AppendLine("/>");
        string Safe(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;");

        sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 " + N(w + Side) + " " + N(h) + "\" font-family=\"Helvetica, Arial, sans-serif\">");
        sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"#ffffff\"/><clipPath id=\"m\"><rect width=\"" + N(w) + "\" height=\"" + N(h) + "\"/></clipPath><g clip-path=\"url(#m)\">");
        sb.AppendLine("<rect width=\"" + N(w) + "\" height=\"" + N(h) + "\" fill=\"#eef2e6\"/>");
        foreach (var (_, ids) in InfillBuilder.Protected)
            foreach (var a in layout.areas.Where(a => ids.Contains(a.osmId))) Shape(a.outline, "#f3d9dc", "stroke=\"#b4536a\" stroke-width=\"2\" stroke-dasharray=\"10 6\"");
        foreach (var r in layout.waterways) Line(r.points, "#7fb2dd", lib.WaterWidth(r.kind));
        foreach (var r in layout.roads.OrderBy(r => (int)r.roadClass))
        {
            bool mission = r.osmId == MabuhayLevelBuilder.BagumbayanId || r.osmId == MabuhayLevelBuilder.MapaladId;
            Line(r.points, mission ? "#e0b000" : r.roadClass >= RoadClass.Tertiary ? "#6f6f76" : "#b9b9bd", lib.roadWidths.For(r.roadClass));
        }
        void Line(List<Vector2> points, string colour, float metres) =>
            sb.Append("<polyline points=\"").Append(string.Join(" ", points.Select(p => X(p.x) + "," + Y(p.y)))).Append("\" fill=\"none\" stroke=\"").Append(colour)
              .Append("\" stroke-width=\"").Append(N(metres * K)).AppendLine("\"/>");

        foreach (var house in houses)
        {
            var filter = house.GetComponentInChildren<MeshFilter>();
            var b = filter.sharedMesh.bounds;
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }
                .Select(c => filter.transform.TransformPoint(b.center + new Vector3(c.x * b.extents.x, 0f, c.y * b.extents.z))).Select(p => new Vector2(p.x, p.z));
            Shape(corners, IsShop(house) ? "#e8833a" : "#5b8fc7");
        }
        foreach (var p in plan.placements.Where(p => p.kind == PlacementKind.Block && p.outline != null)) Shape(p.outline, p.category == LandmarkCategory.Other ? "#a59f94" : "#c2354f");
        foreach (var p in plan.placements.Where(p => p.kind == PlacementKind.Court && p.outline != null)) Shape(p.outline, "#c2354f");
        foreach (var p in plan.placements.Where(p => p.kind == PlacementKind.Model))
        {
            var turn = Quaternion.Euler(0f, p.yaw, 0f);
            Shape(new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) }.Select(c =>
            {
                var o = turn * new Vector3(c.x * p.modelSize.x * p.scale.x * 0.5f, 0f, c.y * p.modelSize.z * p.scale.z * 0.5f);
                return p.position + new Vector2(o.x, o.z);
            }), p.category == LandmarkCategory.Other && layout.landmarks.All(l => l.id != p.sourceId) ? "#3a9a57" : "#c2354f");
        }
        foreach (var id in OutputAssetImporter.Imported())
            foreach (var spot in OutputAssetImporter.InfoOf(id).spots)
                sb.AppendLine("<circle cx=\"" + X(spot.x) + "\" cy=\"" + Y(spot.y) + "\" r=\"9\" fill=\"#3a9a57\" stroke=\"#fff\" stroke-width=\"2\"/>");
        sb.AppendLine("</g>");

        // Numbers on the map, names beside it, so no name covers another.
        var marks = layout.landmarks.Where(l => l.positionKnown && region.Contains(l.position)).OrderByDescending(l => l.position.y).ToList();
        for (int i = 0; i < marks.Count; i++)
        {
            string cx = X(marks[i].position.x), cy = Y(marks[i].position.y);
            sb.AppendLine("<circle cx=\"" + cx + "\" cy=\"" + cy + "\" r=\"15\" fill=\"#fff\" stroke=\"#7c1830\" stroke-width=\"3\"/><text x=\"" + cx + "\" y=\"" + N((region.yMax - marks[i].position.y) * K + 6f) +
                          "\" font-size=\"17\" font-weight=\"bold\" text-anchor=\"middle\" fill=\"#7c1830\">" + (i + 1) + "</text>");
        }
        float at = 46f;
        void Text(string s, float size, string more = "") { sb.AppendLine("<text x=\"" + N(w + 24f) + "\" y=\"" + N(at) + "\" font-size=\"" + N(size) + "\" " + more + " fill=\"#222\">" + Safe(s) + "</text>"); at += size * 1.5f; }
        void Key(string colour, string s) { sb.AppendLine("<rect x=\"" + N(w + 24f) + "\" y=\"" + N(at - 15f) + "\" width=\"20\" height=\"18\" fill=\"" + colour + "\"/><text x=\"" + N(w + 54f) + "\" y=\"" + N(at) + "\" font-size=\"19\" fill=\"#222\">" + Safe(s) + "</text>"); at += 30f; }
        Text("Barangay Mabuhay", 32f, "font-weight=\"bold\""); Text("The game map by use. North is up.", 18f); at += 12f;
        Key("#5b8fc7", "Homes (" + houses.Count(t => !IsShop(t)) + ")"); Key("#e8833a", "Shops (" + houses.Count(IsShop) + ")");
        Key("#c2354f", "Landmarks"); Key("#a59f94", "Plain blocks"); Key("#3a9a57", "Buildings and things from the asset output");
        Key("#6f6f76", "Main roads"); Key("#b9b9bd", "Side streets and paths"); Key("#e0b000", "Mission streets: keep clear"); Key("#f3d9dc", "Protected: do not change"); Key("#7fb2dd", "Creeks");
        at += 18f; Text("Landmarks", 24f, "font-weight=\"bold\"");
        for (int i = 0; i < marks.Count; i++) Text((i + 1) + ". " + marks[i].Label, 19f);
        at += 18f; sb.AppendLine("<rect x=\"" + N(w + 24f) + "\" y=\"" + N(at) + "\" width=\"" + N(100f * K) + "\" height=\"6\" fill=\"#222\"/>"); at += 30f; Text("100 m", 18f);
        Text("© OpenStreetMap contributors", 16f);
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ the photographs

    /// <summary>Takes the map from above and each output asset where it first stands. Returns how many of each there are.</summary>
    static Dictionary<string, int> Photographs(Transform root, Rect region, string folder)
    {
        var count = new Dictionary<string, int>();
        bool fog = RenderSettings.fog;
        float detail = QualitySettings.lodBias;
        RenderSettings.fog = false;                      // the storm's haze hides the ground from this high up,
        QualitySettings.lodBias = 1000f;                 // and the houses are left out of the picture that far away
        // From straight above the flood only mirrors the sky, and the streets are what the picture is for.
        var flood = Object.FindObjectsByType<WaterSurface>(FindObjectsSortMode.None).SelectMany(w => w.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
        var holder = new GameObject("Map sheet camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = holder.AddComponent<Camera>();
        try
        {
            foreach (var r in flood) r.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = region.height * 0.5f;
            camera.nearClipPlane = 1f; camera.farClipPlane = 400f;
            holder.transform.SetPositionAndRotation(new Vector3(region.center.x, 200f, region.center.y), Quaternion.Euler(90f, 0f, 0f));
            Shoot(camera, Mathf.RoundToInt(2000f * region.width / region.height), 2000, folder + "/Mabuhay_From_Above.png");

            foreach (var r in flood) r.enabled = true;
            camera.orthographic = false;
            camera.fieldOfView = 50f; camera.nearClipPlane = 0.3f;
            foreach (var old in Directory.GetFiles(folder + "/Assets", "*.png")) File.Delete(old);
            var all = root.GetComponentsInChildren<Transform>().Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToList();
            foreach (var id in OutputAssetImporter.Imported())
            {
                var prefab = OutputAssetImporter.PrefabOf(id);
                var here = all.Where(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == prefab).ToList();
                count[id] = here.Count;
                if (here.Count == 0) continue;
                var rs = here[0].GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var from = b.center + (here[0].forward + here[0].right * 0.5f).normalized * (b.extents.magnitude * 2.6f) + Vector3.up * b.extents.magnitude;
                holder.transform.SetPositionAndRotation(from, Quaternion.LookRotation(b.center - from));
                Shoot(camera, 1280, 720, folder + "/Assets/" + id + ".png");
            }
        }
        finally { foreach (var r in flood) r.enabled = true; RenderSettings.fog = fog; QualitySettings.lodBias = detail; Object.DestroyImmediate(holder); }
        return count;
    }

    static void Shoot(Camera camera, int w, int h, string path)
    {
        var target = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var before = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(w, h, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        File.WriteAllBytes(path, picture.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(picture);
    }
}
