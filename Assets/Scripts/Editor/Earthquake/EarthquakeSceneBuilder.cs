using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes the scene of Earthquake Mission 1 out of the finished flood map: Bayanihan > Earthquake > Build Mission 1 Scene. It
/// opens MabuhayGameplay, saves it as MabuhayEarthquake before it changes anything, takes the flood out, drops what is too
/// far away to be seen, plants the ground the flood used to hide, and puts the mission's places along the two streets
/// (<see cref="QuakeRoute"/>). Building it again gives the same scene. The flood's scene is only ever read.
/// </summary>
public static class EarthquakeSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Maps/MabuhayEarthquake.unity";
    public const string Folder = "Assets/Generated/MabuhayEarthquake";
    public const string NavMeshPath = Folder + "/NavMesh.asset";
    public const string PlacesName = "Quake Places", AnchorsName = "Mission Anchors";

    /// <summary>Houses, plants and props further than this from the route are left out (metres); the dust hides where they end.</summary>
    const float Keep = 190f, KeepSmall = 110f;
    /// <summary>The ground is planted again this far from the route, and the player is held inside it.</summary>
    const float Planted = 85f;

    // The flood mission's own things. The camera, the lights, the volume and the manager stay.
    static readonly string[] FloodRoots =
        { "Boat", "Hazards", "Posts", "Mission Anchors", "Water", "FloodCurrent", "Typhoon", "Player", "EvaCen", "EvaCen Landing", "CinemachineCamera", "World Edge", "Residents" };

    [MenuItem("Bayanihan/Earthquake/Build Mission 1 Scene")]
    static void BuildMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("EarthquakeSceneBuilder: " + BuildAndSave());
    }

    [MenuItem("Bayanihan/Earthquake/Build Mission 1 Scene", true)]
    static bool BuildValidate() => !Application.isPlaying;

    /// <summary>What the builder's steps share.</summary>
    public sealed class Site
    {
        public Scene scene;
        public BarangayMockSettings settings;
        public BarangayLayout layout;
        public MapHeightField heights;
        public Transform map;
        internal MabuhayLevelBuilder.Street bagumbayan, mapalad;
        internal MabuhayLevelBuilder.HallPose hall;
        public readonly List<string> notes = new List<string>();

        /// <summary>The ground's height at a place on the map (world x, z).</summary>
        public float Ground(Vector2 p) => settings.groundHeight + (heights != null ? heights.Sample(p) : 0f);
        public Vector3 On(Vector2 p) => new Vector3(p.x, Ground(p), p.y);
        internal MabuhayLevelBuilder.Street StreetOf(QuakeRoute.Spot q) => q.mapalad ? mapalad : bagumbayan;
        public Vector2 Flat(QuakeRoute.Spot q) => StreetOf(q).At(q.s, q.side);

        /// <summary>A spot in the world, standing on the ground and facing the way it says.</summary>
        public void Place(Transform t, QuakeRoute.Spot q)
        {
            var street = StreetOf(q);
            // Towards the middle of the street from its own side; a spot in the middle counts as on the south side.
            Vector2 towards = MapGeometry.Left(street.Tangent(q.s)) * (q.side > 0f ? -1f : 1f);
            t.position = On(Flat(q));
            t.rotation = Quaternion.Euler(0f, MapGeometry.Heading(towards) - q.turn * (q.side > 0f ? -1f : 1f), 0f);
        }

        /// <summary>Metres to the nearest point of the mission's route.</summary>
        public float FromRoute(Vector2 p)
        {
            bagumbayan.Project(p, out float a);
            float m = Mathf.Clamp(mapalad.Project(p, out _), 150f, 262f);
            return Mathf.Min(a, Vector2.Distance(p, mapalad.At(m)));
        }

        public bool Protected(Vector2 p) => OutputAssetImporter.ProtectedZone(layout, p) != null;
    }

    /// <summary>Builds the scene and saves it. No dialogs. The answer says what was done, or why nothing was.</summary>
    public static string BuildAndSave()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) return "Cannot build: scene '" + SceneManager.GetSceneAt(i).name + "' has unsaved changes. Save or discard them first.";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MabuhayGameplayBuilder.ScenePath) == null) return "Cannot build: there is no " + MabuhayGameplayBuilder.ScenePath + ".";

        var mission = EarthquakeMissionBuilder.Build();
        var scene = EditorSceneManager.OpenScene(MabuhayGameplayBuilder.ScenePath, OpenSceneMode.Single);
        // Under its own name before anything is changed: from here on nothing can be saved over the flood's scene.
        if (!EditorSceneManager.SaveScene(scene, ScenePath) || scene.path != ScenePath) return "Cannot build: could not save " + ScenePath + ".";
        mission = AssetDatabase.LoadAssetAtPath<MissionDefinition>(EarthquakeMissionBuilder.AssetPath);     // opening a scene unloads assets
        PlaceholderBaker.EnsureFolder(Folder);

        var site = Survey(scene);
        if (site == null) return "Cannot build: the map or its streets are missing from " + MabuhayGameplayBuilder.ScenePath + ".";

        Drain(site);
        Thin(site);
        Mark(site);
        AssignMission(mission);
        if (VehicleImporter.Prefab("Tractor") == null) VehicleImporter.ImportAll();
        Edge(site);
        Physics.SyncTransforms();
        Plant(site);
        QuakeStaging.Stage(site);
        QuakeStreet.Dress(site);
        QuakeRuins.Place(site);
        Physics.SyncTransforms();
        CheckClear(site);
        site.notes.Add(MapFinisher.BakeNavMesh(site.map.gameObject, NavMeshPath, null));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings();
        return string.Join("\n", site.notes) + "\n" + ScenePath + ": " + (new System.IO.FileInfo(ScenePath).Length / 1048576f).ToString("0.0") + " MB.";
    }

    internal static Site Survey(Scene scene)
    {
        var settings = MabuhayGameplayBuilder.EnsureSettings();
        var map = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        var layout = settings.Layout;
        var bagumbayan = MabuhayLevelBuilder.FindStreet(layout, MabuhayLevelBuilder.BagumbayanId, "Bagumbayan");
        var mapalad = MabuhayLevelBuilder.FindStreet(layout, MabuhayLevelBuilder.MapaladId, "Mapalad");
        if (map == null || bagumbayan == null || mapalad == null) return null;
        var plan = BarangayMockPlanner.Plan(layout, settings.Region(layout), settings.library);
        return new Site
        {
            scene = scene, settings = settings, layout = layout, map = map.transform, bagumbayan = bagumbayan, mapalad = mapalad,
            hall = MabuhayLevelBuilder.FindHall(layout, plan, bagumbayan),
            heights = AssetDatabase.LoadAssetAtPath<MapHeightField>(settings.generatedFolder + "/" + TerrainBuilder.FieldName)
        };
    }

    // ------------------------------------------------------------------ taking away

    /// <summary>The flood, the storm, the boat, and what only makes sense round them.</summary>
    static void Drain(Site site)
    {
        foreach (var root in site.scene.GetRootGameObjects())
            if (FloodRoots.Contains(root.name)) Object.DestroyImmediate(root);
        foreach (var path in new[] { "Foliage/Levee", "Props/Levee barriers" })
        {
            var t = site.map.Find(path);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        // Roof sheets, buckets and the like that were set down afloat.
        int afloat = 0;
        foreach (var f in site.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Buoyancy>(true)).Select(b => b.gameObject).Distinct().ToList())
        {
            Object.DestroyImmediate(f);
            afloat++;
        }
        // The flood hid the court; what it and the flagpoles wore under there was only the map's marker colour, which here is kept for people.
        string court = Folder + "/Court.mat";
        var worn = AssetDatabase.LoadAssetAtPath<Material>(court);
        if (worn == null) AssetDatabase.CreateAsset(worn = new Material(Shader.Find("Bayanihan/Surface")), court);
        worn.SetColor("_BaseColor", new Color32(0x9A, 0x94, 0x88, 0xFF));
        EditorUtility.SetDirty(worn);
        foreach (var r in site.map.GetComponentsInChildren<MeshRenderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.name is "Mock_Block_ff801a" or "Mock_Block_ff8c1a") r.sharedMaterial = worn;
        site.notes.Add("The flood, the storm and the boat are out" + (afloat > 0 ? ", with " + afloat + " floating things." : "."));
    }

    /// <summary>Drops what is too far from the route to be seen through the dust. Landmarks and everything in the protected areas stay.</summary>
    static void Thin(Site site)
    {
        int houses = 0, small = 0;
        void Sift(Transform group, float keep, ref int gone)
        {
            if (group == null) return;
            foreach (var t in group.Cast<Transform>().ToList())
            {
                var at = new Vector2(t.position.x, t.position.z);
                if (site.FromRoute(at) <= keep || site.Protected(at)) continue;
                Object.DestroyImmediate(t.gameObject);
                gone++;
            }
        }

        foreach (var name in new[] { MapGroups.Residential, MapGroups.Commercial })
        {
            var g = site.map.Find(name);
            // Only the houses of the rows are single objects at their own place; the merged blocks sit at the origin.
            if (g == null) continue;
            foreach (var t in g.Cast<Transform>().Where(t => t.name.StartsWith("House ")).ToList())
            {
                var at = new Vector2(t.position.x, t.position.z);
                if (site.FromRoute(at) <= Keep || site.Protected(at)) continue;
                Object.DestroyImmediate(t.gameObject);
                houses++;
            }
        }
        var foliage = site.map.Find(FoliageBuilder.GroupName);
        if (foliage != null)
            foreach (var tile in foliage.Cast<Transform>().Where(t => t.name.StartsWith("Tile ")).ToList())
            {
                Sift(tile, Keep, ref small);
                if (tile.childCount == 0) Object.DestroyImmediate(tile.gameObject);
            }
        foreach (var field in foliage != null ? foliage.GetComponentsInChildren<InstancedFoliage>(true) : new InstancedFoliage[0])
            field.plants.RemoveAll(p => site.FromRoute(new Vector2(p.position.x, p.position.z)) > Keep);
        var props = site.map.Find(PropBuilder.GroupName);
        if (props != null) foreach (var g in props.Cast<Transform>().ToList()) Sift(g, KeepSmall, ref small);
        site.notes.Add(houses + " far houses and " + small + " far trees and props left out.");
    }

    // ------------------------------------------------------------------ the mission's places

    static void Mark(Site site)
    {
        var anchors = new GameObject(AnchorsName).transform;
        foreach (var (id, spot) in QuakeRoute.Residents.Select(k => (k.Key, k.Value)))
            site.Place(New("Anchor_" + id, anchors), spot);
        var places = new GameObject(PlacesName).transform;
        foreach (var (name, spot) in QuakeRoute.Places.Select(k => (k.Key, k.Value)))
            site.Place(New(name, places), spot);

        var air = new GameObject("Quake Atmosphere").AddComponent<QuakeAtmosphere>();
        air.look = LightLook.Load("Earthquake");
        site.notes.Add(QuakeRoute.Residents.Count + " residents and " + QuakeRoute.Places.Count + " places marked. The hall faces " +
                       MapGeometry.Heading(site.hall.front).ToString("0") + " degrees; its front is at " + site.bagumbayan.Project(site.hall.FrontCentre, out float gap).ToString("0.0") +
                       " m along Bagumbayan, " + gap.ToString("0.0") + " m from the middle of the street.");
    }

    internal static Transform New(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    /// <summary>Says where something stands on a place that has to be free. A resident behind an obstacle has it in front of them, not on them.</summary>
    static void CheckClear(Site site)
    {
        CheckRoad(site);
        foreach (var (name, spot) in QuakeRoute.Residents.Concat(QuakeRoute.Places.Where(p => p.Key.StartsWith("Start") || p.Key.StartsWith("Place"))).Concat(QuakeRoute.Set.Where(p => p.Key.EndsWith("_Out"))).Select(p => (p.Key, p.Value)))
        {
            Vector3 at = site.On(site.Flat(spot));
            foreach (var c in Physics.OverlapCapsule(at + Vector3.up * 0.6f, at + Vector3.up * 1.5f, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (c.GetComponent<CharacterController>() == null) { site.notes.Add("!! " + name + " stands in " + c.transform.root.name + "/" + (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name); break; }
        }
    }

    /// <summary>A lane as wide as the tractor has to be free all along the road, but for the tree and what drives.</summary>
    static void CheckRoad(Site site)
    {
        var road = Object.FindFirstObjectByType<LandMission>().road;
        // Between the points too: a line that is clear where it is marked can still cut a corner.
        for (int i = 0; i < road.Length * 2 - 1; i++)
        {
            Vector3 from = road[i / 2], to = road[Mathf.Min(i / 2 + 1, road.Length - 1)], at = i % 2 == 0 ? from : (from + to) * 0.5f;
            Vector3 along = to != from ? (to - from).normalized : (from - road[i / 2 - 1]).normalized, left = Vector3.Cross(along, Vector3.up);
            string what = null;
            foreach (float side in new[] { 0f, 1.3f, -1.3f })
            {
                var hit = Physics.OverlapBox(at + left * side + Vector3.up * 1.4f, new Vector3(1.6f, 0.95f, 1.5f), Quaternion.LookRotation(along), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .FirstOrDefault(c => c.GetComponentInParent<RescueVehicle>() == null && c.GetComponentInParent<LiftTarget>() == null && !(c is CharacterController));
                if (hit == null) { what = null; break; }
                what = hit.transform.parent != null ? hit.transform.parent.name + "/" + hit.name : hit.name;
            }
            if (what != null) site.notes.Add("!! the road is blocked at " + at + " by " + what);
        }
        // Vehicles stop for people, so nobody may stand where they have to drive. People have no collider: they are measured.
        var people = Object.FindObjectsByType<Neighbour>(FindObjectsSortMode.None).Select(n => ("a neighbour", new Vector2(n.transform.position.x, n.transform.position.z)))
            .Concat(QuakeRoute.Residents.Select(r => (r.Key, site.Flat(r.Value))));
        foreach (var (who, at) in people)
        {
            float away = Enumerable.Range(0, road.Length - 1).Min(i => HandleUtility.DistancePointToLineSegment(at, new Vector2(road[i].x, road[i].z), new Vector2(road[i + 1].x, road[i + 1].z)));
            if (away < 2.4f) site.notes.Add("!! " + who + " stands in the vehicles' way at " + at + ", " + away.ToString("0.0") + " m from the middle of the road");
        }
    }

    static void AssignMission(MissionDefinition mission)
    {
        var builder = Object.FindFirstObjectByType<MissionBuilder>();
        builder.mission = mission;
        EditorUtility.SetDirty(builder);
    }

    /// <summary>
    /// Flat ground from the end of the map to the horizon, where the levee was, and walls nobody sees well outside the route, so
    /// the player cannot walk out of the part of the map that is kept.
    /// </summary>
    static void Edge(Site site)
    {
        var root = new GameObject("World Edge").transform;
        var inner = MabuhayLevelBuilder.EdgeAreaWorld(site.settings, site.layout);
        var outer = Rect.MinMaxRect(inner.xMin - 700f, inner.yMin - 700f, inner.xMax + 700f, inner.yMax + 700f);
        var b = new MapGeometry.MeshBuffers();
        float y = site.settings.groundHeight - 0.05f;
        MabuhayLevelBuilder.Ring(b, inner, y, outer, y, 0.05f);
        string path = Folder + "/Far_Ground.asset";
        AssetDatabase.DeleteAsset(path);
        var mesh = b.ToMesh("Far ground");
        AssetDatabase.CreateAsset(mesh, path);
        var land = new GameObject("Far ground", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        land.transform.SetParent(root, false);
        land.GetComponent<MeshFilter>().sharedMesh = mesh;
        land.GetComponent<MeshCollider>().sharedMesh = mesh;
        var r = land.GetComponent<MeshRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Placeholders/Mock_Ground.mat");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        land.AddComponent<NavMeshModifier>().ignoreFromBuild = true;      // nobody walks out there

        var hold = PlayArea(site);
        void Wall(string name, Vector2 centre, Vector2 size)
        {
            var w = New(name, root).gameObject;
            w.layer = 2;                        // Ignore Raycast: the camera and the eyes see through it
            w.transform.position = new Vector3(centre.x, 10f, centre.y);
            w.AddComponent<BoxCollider>().size = new Vector3(size.x, 60f, size.y);
        }
        Wall("Limit west", new Vector2(hold.xMin, hold.center.y), new Vector2(2f, hold.height));
        Wall("Limit east", new Vector2(hold.xMax, hold.center.y), new Vector2(2f, hold.height));
        Wall("Limit south", new Vector2(hold.center.x, hold.yMin), new Vector2(hold.width, 2f));
        Wall("Limit north", new Vector2(hold.center.x, hold.yMax), new Vector2(hold.width, 2f));
    }

    /// <summary>The part of the map the mission is played in, on the ground (world x, z).</summary>
    static Rect PlayArea(Site site)
    {
        var points = new List<Vector2>();
        for (float s = 0f; s <= site.bagumbayan.Length; s += 5f) points.Add(site.bagumbayan.At(s));
        for (float s = 150f; s <= 262f; s += 5f) points.Add(site.mapalad.At(s));
        var r = MapGeometry.BoundsOf(points);
        return Rect.MinMaxRect(r.xMin - Planted, r.yMin - Planted, r.xMax + Planted, r.yMax + Planted);
    }

    /// <summary>
    /// The builder of the flood's map left the plants out wherever the flood hid the ground, which in a dry barangay is most of it.
    /// The ground round the route is planted again for dry land. What grew in the protected areas and outside that part is put back as it was.
    /// </summary>
    static void Plant(Site site)
    {
        var area = PlayArea(site);
        var kept = new List<(Vector4 at, float height, float size)>();
        var old = site.map.Find(FoliageBuilder.GroupName + "/" + GreeneryBuilder.FieldName);
        var field = old != null ? old.GetComponent<GrassField>() : null;
        if (field != null)
            for (int i = 0; i < field.instances.Count; i++)
            {
                var p = new Vector2(field.instances[i].x, field.instances[i].y);
                if ((!area.Contains(p) && site.FromRoute(p) < KeepSmall) || (area.Contains(p) && site.Protected(p)))
                    kept.Add((field.instances[i], field.heights[i], field.sizes[i]));
            }

        site.notes.Add(GreeneryBuilder.Build(site.scene, site.settings, area, p => site.Protected(p) || Trodden(site, p), 1.8f));

        field = site.map.Find(FoliageBuilder.GroupName + "/" + GreeneryBuilder.FieldName).GetComponent<GrassField>();
        foreach (var (at, height, size) in kept)
        {
            field.instances.Add(at);
            field.heights.Add(height);
            field.sizes.Add(size);
        }
        EditorUtility.SetDirty(field);
        site.notes.Add(kept.Count + " plants of the flood's map kept where they were.");
    }

    /// <summary>Where the camps stand and people come and go: no tall grass through the tents.</summary>
    static bool Trodden(Site site, Vector2 p) =>
        new[] { ("Place_Medical", 9f), ("Start", 5f), ("Place_Field", 12f) }.Any(c => (site.Flat(QuakeRoute.Places[c.Item1]) - p).sqrMagnitude < c.Item2 * c.Item2);

    /// <summary>The scene has to be in Build Settings to be loaded by name.</summary>
    static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath && s.enabled)) return;
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
