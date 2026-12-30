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
/// far away to be seen, plants the ground the flood used to hide, and puts the mission's places along its streets
/// (<see cref="QuakeRoute"/>). Building it again gives the same scene. The flood's scene is only ever read. The steps that any
/// mission on land needs take what they work on from a <see cref="Plan"/>: the fire's scene is built with them too.
/// </summary>
public static class EarthquakeSceneBuilder
{
    /// <summary>What a mission on land gives the shared steps: its streets, its places and where its files go.</summary>
    public sealed class Plan
    {
        public string scenePath, folder;
        public Dictionary<QuakeRoute.Way, string[]> roads;
        /// <summary>From where to where along a street of this length the mission is played.</summary>
        public System.Func<QuakeRoute.Way, float, (float from, float to)> used;
        public Dictionary<string, QuakeRoute.Spot> residents, places, set;
        /// <summary>Ground to be cleared of houses, walls and plants.</summary>
        public (QuakeRoute.Way way, float from, float to, float near, float far)[] lots;
        /// <summary>Places where people come and go, and how far round them no tall grass grows.</summary>
        public (string place, float radius)[] trodden;
        /// <summary>Residents who are inside a house that nobody else goes into: no fault if they stand in it.</summary>
        public string[] indoors = new string[0];
    }

    /// <summary>Where the scene being built keeps the meshes and materials made for it.</summary>
    public static string Folder { get; private set; } = QuakeRoute.Plan.folder;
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
        public Plan plan;
        public BarangayMockSettings settings;
        public BarangayLayout layout;
        public MapHeightField heights;
        public Transform map;
        public Dictionary<QuakeRoute.Way, MabuhayLevelBuilder.Street> streets;
        public readonly List<string> notes = new List<string>();

        /// <summary>The ground's height at a place on the map (world x, z).</summary>
        public float Ground(Vector2 p) => settings.groundHeight + (heights != null ? heights.Sample(p) : 0f);
        public Vector3 On(Vector2 p) => new Vector3(p.x, Ground(p), p.y);
        internal MabuhayLevelBuilder.Street StreetOf(QuakeRoute.Spot q) => streets[q.way];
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

        /// <summary>Onto what is underfoot: the road and the sidewalks lie above the ground a place is on, and people sank into them.</summary>
        public void StepUp(Transform t)
        {
            foreach (var hit in Physics.RaycastAll(t.position + Vector3.up * 0.6f, Vector3.down, 1.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.transform.IsChildOf(t)) continue;       // solid things lifted themselves onto their own top
                if (hit.normal.y > 0.7f) t.position = hit.point;
                return;
            }
        }

        /// <summary>
        /// A parked vehicle onto its four wheels, leaning as the road and the kerb do. The flood hid that they stand level, with some
        /// wheels in the road.
        /// </summary>
        public void OnWheels(Transform car)
        {
            car.rotation = Quaternion.Euler(0f, car.eulerAngles.y, 0f);
            var turn = car.rotation;
            car.rotation = Quaternion.identity;
            var b = BoundsOf(car);
            b.center -= car.position;
            car.rotation = turn;
            // Left and right at the back, then at the front.
            var ground = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 wheel = car.position + turn * new Vector3(b.center.x + (i % 2 * 2 - 1) * b.extents.x * 0.75f, 0f, b.center.z + (i / 2 * 2 - 1) * b.extents.z * 0.6f);
                var under = Physics.RaycastAll(wheel + Vector3.up * 1.5f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(h => !h.transform.IsChildOf(car) && h.normal.y > 0.7f).ToList();
                if (under.Count == 0) return;
                ground[i] = under.OrderBy(h => h.distance).First().point;
            }
            Vector3 ahead = ground[2] + ground[3] - ground[0] - ground[1], right = ground[1] + ground[3] - ground[0] - ground[2];
            car.rotation = Quaternion.LookRotation(ahead, Vector3.Cross(ahead, right));
            car.position = (ground[0] + ground[1] + ground[2] + ground[3]) * 0.25f - car.rotation * new Vector3(b.center.x, b.min.y, b.center.z);
            if (PrefabUtility.IsPartOfPrefabInstance(car)) PrefabUtility.RecordPrefabInstancePropertyModifications(car);
        }

        /// <summary>Metres to the nearest point of the mission's route.</summary>
        public float FromRoute(Vector2 p)
        {
            float nearest = float.MaxValue;
            foreach (var (way, street) in streets)
            {
                var (from, to) = plan.used(way, street.Length);
                nearest = Mathf.Min(nearest, Vector2.Distance(p, street.At(Mathf.Clamp(street.Project(p, out _), from, to))));
            }
            return nearest;
        }

        public bool Protected(Vector2 p) => OutputAssetImporter.ProtectedZone(layout, p) != null;

        /// <summary>
        /// The map's props on a house and against it, as <see cref="RowBuilder"/> finds them (and what is as near on the house next to
        /// it): whoever takes the house away has to see to them.
        /// </summary>
        internal List<Transform> HeldUp(Transform house)
        {
            var b = BoundsOf(house);
            b.Expand(new Vector3(1.6f, 2f, 1.6f));
            return map.Find(PropBuilder.GroupName) is Transform props
                ? props.Cast<Transform>().SelectMany(g => g.Cast<Transform>()).Where(t => b.Contains(t.position)).ToList() : new List<Transform>();
        }
    }

    /// <summary>The box round all that is drawn of it, along the world's axes.</summary>
    internal static Bounds BoundsOf(Transform t)
    {
        var r = t.GetComponentsInChildren<Renderer>();
        var b = r.Length > 0 ? r[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (var x in r) b.Encapsulate(x.bounds);
        return b;
    }

    /// <summary>Builds the scene and saves it. No dialogs. The answer says what was done, or why nothing was.</summary>
    public static string BuildAndSave()
    {
        EarthquakeMissionBuilder.Build();
        var site = Begin(QuakeRoute.Plan, out string why);
        if (site == null) return why;

        Drain(site);
        Thin(site);
        Clear(site);
        Kerbs(site);
        Mark(site);
        new GameObject("Quake Atmosphere").AddComponent<QuakeAtmosphere>().look = LightLook.Load("Earthquake");
        AssignMission(EarthquakeMissionBuilder.AssetPath);
        if (VehicleImporter.Prefab("Tractor") == null) VehicleImporter.ImportAll();
        Edge(site);
        Physics.SyncTransforms();
        Plant(site);
        QuakeStaging.Stage(site);
        QuakeStreet.Dress(site);
        QuakeRuins.Place(site);
        Settle(site);
        MarkOpenGround(site);
        return Finish(site);
    }

    /// <summary>Opens the flood's map and saves it under the plan's own name. Null, and why, if that cannot be done.</summary>
    internal static Site Begin(Plan plan, out string why)
    {
        why = null;
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) { why = "Cannot build: scene '" + SceneManager.GetSceneAt(i).name + "' has unsaved changes. Save or discard them first."; return null; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MabuhayGameplayBuilder.ScenePath) == null) { why = "Cannot build: there is no " + MabuhayGameplayBuilder.ScenePath + "."; return null; }

        var scene = EditorSceneManager.OpenScene(MabuhayGameplayBuilder.ScenePath, OpenSceneMode.Single);
        // Under its own name before anything is changed: from here on nothing can be saved over the flood's scene.
        if (!EditorSceneManager.SaveScene(scene, plan.scenePath) || scene.path != plan.scenePath) { why = "Cannot build: could not save " + plan.scenePath + "."; return null; }
        Folder = plan.folder;
        PlaceholderBaker.EnsureFolder(Folder);
        QuakeProps.Begin();
        var site = Survey(scene, plan);
        if (site == null) why = "Cannot build: the map or its streets are missing from " + MabuhayGameplayBuilder.ScenePath + ".";
        return site;
    }

    /// <summary>Once everything stands: people onto what is underfoot, the checks, and the ground they can walk on.</summary>
    internal static void Settle(Site site)
    {
        Physics.SyncTransforms();
        foreach (var n in Object.FindObjectsByType<Neighbour>(FindObjectsSortMode.None)) site.StepUp(n.transform);
        CheckClear(site);
        site.notes.Add(MapFinisher.BakeNavMesh(site.map.gameObject, Folder + "/NavMesh.asset", null));
    }

    /// <summary>Saves the scene, and says what was done.</summary>
    internal static string Finish(Site site)
    {
        EditorSceneManager.MarkSceneDirty(site.scene);
        EditorSceneManager.SaveScene(site.scene);
        AddToBuildSettings(site.plan.scenePath);
        return string.Join("\n", site.notes) + "\n" + site.plan.scenePath + ": " + (new System.IO.FileInfo(site.plan.scenePath).Length / 1048576f).ToString("0.0") + " MB.";
    }

    static Site Survey(Scene scene, Plan plan)
    {
        var settings = MabuhayGameplayBuilder.EnsureSettings();
        var map = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        var layout = settings.Layout;
        var streets = plan.roads.ToDictionary(r => r.Key, r => Line(layout, r.Value));
        if (map == null || streets.Values.Any(s => s == null)) return null;
        return new Site
        {
            scene = scene, plan = plan, settings = settings, layout = layout, map = map.transform, streets = streets,
            heights = AssetDatabase.LoadAssetAtPath<MapHeightField>(settings.generatedFolder + "/" + TerrainBuilder.FieldName)
        };
    }

    /// <summary>Roads of the map joined end to end into one line. Null if one is missing or they do not meet.</summary>
    static MabuhayLevelBuilder.Street Line(BarangayLayout layout, string[] ids)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < ids.Length; i++)
        {
            var road = layout.roads.FirstOrDefault(r => r.osmId == ids[i].TrimStart('-'));
            if (road == null) { Debug.LogWarning("EarthquakeSceneBuilder: the map has no road " + ids[i] + "."); return null; }
            var next = new List<Vector2>(road.points);
            if (ids[i][0] == '-') next.Reverse();
            if (points.Count > 0)
            {
                Vector2 end = points[points.Count - 1];
                if ((next[next.Count - 1] - end).sqrMagnitude < (next[0] - end).sqrMagnitude) next.Reverse();
                // A road can meet the last one somewhere along its length: the part before that is not on the way.
                int at = next.FindIndex(p => (p - end).sqrMagnitude < 1f);
                if (at < 0) { Debug.LogWarning("EarthquakeSceneBuilder: road " + ids[i] + " does not meet " + ids[i - 1] + "."); return null; }
                next.RemoveRange(0, at + 1);
            }
            points.AddRange(next);
        }
        return new MabuhayLevelBuilder.Street(new MapRoad { name = string.Join("+", ids), points = points });
    }

    // ------------------------------------------------------------------ taking away

    /// <summary>The flood, the storm, the boat, and what only makes sense round them.</summary>
    internal static void Drain(Site site)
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
        var worn = Plain("Court", new Color32(0x9A, 0x94, 0x88, 0xFF));
        // So it did the creek, which was still the map's blue: the art bible's muddy water.
        var creek = Plain("Creek", new Color32(0x74, 0x57, 0x37, 0xFF));
        foreach (var r in site.map.GetComponentsInChildren<MeshRenderer>(true))
            if (r.sharedMaterial != null && r.sharedMaterial.name is "Mock_Block_ff801a" or "Mock_Block_ff8c1a") r.sharedMaterial = worn;
            else if (r.sharedMaterial != null && r.sharedMaterial.name == "Mock_Water") r.sharedMaterial = creek;
        site.notes.Add("The flood, the storm and the boat are out" + (afloat > 0 ? ", with " + afloat + " floating things." : "."));
    }

    /// <summary>One flat colour as a material of this scene's own.</summary>
    internal static Material Plain(string name, Color32 colour)
    {
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Bayanihan/Surface")), path);
        m.SetColor("_BaseColor", colour);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// The raised sidewalks are only drawn on the flood map, where they lie under water. Here people walk on them, and the parked
    /// jeepneys are seen down to their wheels.
    /// </summary>
    internal static void Kerbs(Site site)
    {
        foreach (var f in site.map.GetComponentsInChildren<MeshFilter>(true))
            if (f.name.StartsWith("Sidewalks ") && f.GetComponent<Collider>() == null) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        Physics.SyncTransforms();
        if (site.map.Find(PropBuilder.GroupName + "/Jeepneys") is Transform parked)
            foreach (Transform car in parked)
                if (!site.Protected(new Vector2(car.position.x, car.position.z))) site.OnWheels(car);
        Physics.SyncTransforms();
    }

    /// <summary>Drops what is too far from the route to be seen through the dust. Landmarks and everything in the protected areas stay.</summary>
    internal static void Thin(Site site)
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

    internal static void Mark(Site site)
    {
        var anchors = new GameObject(AnchorsName).transform;
        foreach (var (id, spot) in site.plan.residents.Select(k => (k.Key, k.Value)))
        {
            var anchor = New("Anchor_" + id, anchors);
            site.Place(anchor, spot);
            site.StepUp(anchor);
        }
        var places = new GameObject(PlacesName).transform;
        foreach (var (name, spot) in site.plan.places.Select(k => (k.Key, k.Value)))
            site.Place(New(name, places), spot);

        site.notes.Add(site.plan.residents.Count + " residents and " + site.plan.places.Count + " places marked.");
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
        foreach (var (name, spot) in site.plan.residents.Concat(site.plan.places.Where(p => p.Key.StartsWith("Start") || p.Key.StartsWith("Place"))).Concat(site.plan.set.Where(p => p.Key.EndsWith("_Out"))).Select(p => (p.Key, p.Value)))
        {
            Vector3 at = site.On(site.Flat(spot));
            foreach (var c in Physics.OverlapCapsule(at + Vector3.up * 0.6f, at + Vector3.up * 1.5f, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                // Dodong is the one who does lie under his obstacle.
                if (c.GetComponent<CharacterController>() == null && !(name == "dodong" && c.transform.root.name == "Obstacles") && !site.plan.indoors.Contains(name)) { site.notes.Add("!! " + name + " stands in " + c.transform.root.name + "/" + (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name); break; }
        }
    }

    /// <summary>
    /// Every few metres along the streets, a place where nothing can fall on somebody who gets down there; and from everywhere on the
    /// route, and beside everybody who waits, one has to be near enough to walk to between the warning and the shaking.
    /// </summary>
    static void MarkOpenGround(Site site)
    {
        var mission = Object.FindFirstObjectByType<LandMission>();
        var open = new List<Vector3>();
        var why = new Dictionary<string, int>();
        foreach (var at in mission.road.Concat(QuakeRoute.AlsoOpen.Select(o => site.On(site.Flat(o)))))
            foreach (var aside in new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                string near = OpenGround.TooNear(at + aside * 1.2f);
                if (near != null) { if (aside == Vector3.zero) why[near] = why.TryGetValue(near, out int n) ? n + 1 : 1; continue; }
                open.Add(at + aside * 1.2f);
                break;
            }
        mission.openGround = open.ToArray();
        EditorUtility.SetDirty(mission);
        float worst = 0f;
        foreach (var (name, at) in mission.road.Select((p, i) => ("the road at " + i, p)).Concat(QuakeRoute.Residents.Select(r => (r.Key, Outside(r.Key, site.On(site.Flat(r.Value)))))))
        {
            bool found = OpenGround.Nearest(open, at, out _, out float metres);
            if (found) worst = Mathf.Max(worst, metres);
            if (!found || metres > OpenGround.Reach) site.notes.Add("!! no open ground near " + name + " " + at + (found ? ": the nearest is " + metres.ToString("0.0") + " m away" : ""));
        }
        site.notes.Add("Open ground: " + open.Count + " places for " + mission.road.Length + " points of road, never more than " + worst.ToString("0.0") + " m away on foot. Most often in the way: "
                       + string.Join(", ", why.OrderByDescending(w => w.Value).Take(6).Select(w => w.Key + " " + w.Value)));
    }

    /// <summary>Where the crew meets somebody: at the door they come out of, if they are shut in.</summary>
    static Vector3 Outside(string who, Vector3 at)
    {
        var held = Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None).FirstOrDefault(o => o.holds.Contains(who) && o.comeOutTo != null);
        return held != null ? held.comeOutTo.position : at;
    }

    /// <summary>A lane as wide as the tractor has to be free all along the road, but for the tree and what drives.</summary>
    static void CheckRoad(Site site)
    {
        var road = Object.FindFirstObjectByType<LandMission>().road;
        // Between the points too: a line that is clear where it is marked can still cut a corner.
        for (int i = 0; i < road.Length * 2 - 1; i++)
        {
            Vector3 from = road[i / 2], to = road[Mathf.Min(i / 2 + 1, road.Length - 1)], at = i % 2 == 0 ? from : (from + to) * 0.5f;
            if ((to - from).sqrMagnitude > 36f) { to = from; if (i % 2 == 1) continue; }        // from the end of one street to the start of the next
            Vector3 along = to != from ? (to - from).normalized : (from - road[i / 2 - 1]).normalized, left = Vector3.Cross(along, Vector3.up);
            string what = null;
            foreach (float side in new[] { 0f, 1.3f, -1.3f })
            {
                var hit = Physics.OverlapBox(at + left * side + Vector3.up * 1.4f, new Vector3(1.6f, 0.95f, 1.5f), Quaternion.LookRotation(along), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .FirstOrDefault(c => c.GetComponentInParent<RescueVehicle>() == null && c.GetComponentInParent<LiftTarget>() == null && !(c is CharacterController)
                                      && !c.name.StartsWith("Sidewalks "));      // on a slope the kerb reaches this box, but vehicles drive over kerbs
                if (hit == null) { what = null; break; }
                what = hit.transform.parent != null ? hit.transform.parent.name + "/" + hit.name : hit.name;
            }
            if (what != null) site.notes.Add("!! the road is blocked at " + at + " by " + what);
        }
        // Vehicles stop for people, so nobody may stand where they have to drive. People have no collider: they are measured.
        var people = Object.FindObjectsByType<Neighbour>(FindObjectsSortMode.None).Select(n => ("a neighbour", new Vector2(n.transform.position.x, n.transform.position.z)))
            .Concat(site.plan.residents.Select(r => (r.Key, site.Flat(r.Value))));
        foreach (var (who, at) in people)
        {
            float away = Enumerable.Range(0, road.Length - 1).Where(i => (road[i + 1] - road[i]).sqrMagnitude < 36f).Min(i => HandleUtility.DistancePointToLineSegment(at, new Vector2(road[i].x, road[i].z), new Vector2(road[i + 1].x, road[i + 1].z)));
            if (away < 2.4f) site.notes.Add("!! " + who + " stands in the vehicles' way at " + at + ", " + away.ToString("0.0") + " m from the middle of the road");
        }
    }

    internal static void AssignMission(string path)
    {
        var builder = Object.FindFirstObjectByType<MissionBuilder>();
        builder.mission = AssetDatabase.LoadAssetAtPath<MissionDefinition>(path);
        EditorUtility.SetDirty(builder);
    }

    /// <summary>
    /// Flat ground from the end of the map to the horizon, where the levee was, and walls nobody sees well outside the route, so
    /// the player cannot walk out of the part of the map that is kept.
    /// </summary>
    internal static void Edge(Site site)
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
        foreach (var (way, street) in site.streets)
        {
            var (from, to) = site.plan.used(way, street.Length);
            for (float s = from; s <= to; s += 5f) points.Add(street.At(s));
        }
        var r = MapGeometry.BoundsOf(points);
        return Rect.MinMaxRect(r.xMin - Planted, r.yMin - Planted, r.xMax + Planted, r.yMax + Planted);
    }

    /// <summary>Takes the houses, walls and plants off the lots the mission stands on. The walls are one mesh a tile: a copy is cut.</summary>
    internal static void Clear(Site site)
    {
        bool InLot(Vector2 p, float grow)
        {
            foreach (var lot in site.plan.lots)
            {
                var street = site.streets[lot.way];
                float middle = (lot.from + lot.to) * 0.5f;
                Vector2 d = p - street.At(middle), along = street.Tangent(middle);
                float s = Vector2.Dot(d, along), side = Vector2.Dot(d, MapGeometry.Left(along));
                if (Mathf.Abs(s) < (lot.to - lot.from) * 0.5f + grow && side > Mathf.Min(lot.near, lot.far) - grow && side < Mathf.Max(lot.near, lot.far) + grow) return true;
            }
            return false;
        }

        int gone = 0;
        List<Vector2> taken = new List<Vector2>(), stand = new List<Vector2>();       // the middles of the houses
        var loose = new List<Transform>();
        foreach (var name in new[] { MapGroups.Residential, MapGroups.Commercial })
            if (site.map.Find(name) is Transform g) loose.AddRange(g.Cast<Transform>().Where(t => t.name.StartsWith("House ")));
        if (site.map.Find(FoliageBuilder.GroupName) is Transform foliage) loose.AddRange(foliage.Cast<Transform>().Where(t => t.name.StartsWith("Tile ")).SelectMany(t => t.Cast<Transform>()));
        if (site.map.Find(PropBuilder.GroupName) is Transform props) loose.AddRange(props.Cast<Transform>().SelectMany(t => t.Cast<Transform>()));
        foreach (var t in loose)
        {
            // A house by its middle: its own origin can be at its front.
            var r = t.GetComponentsInChildren<Renderer>();
            if (r.Length == 0) continue;
            var b = r[0].bounds;
            foreach (var x in r) b.Encapsulate(x.bounds);
            var at = new Vector2(b.center.x, b.center.z);
            bool takes = InLot(at, 0f) && !site.Protected(at);
            if (t.name.StartsWith("House ")) (takes ? taken : stand).Add(at);
            if (!takes) continue;
            Object.DestroyImmediate(t.gameObject);
            gone++;
        }

        // Of two houses side by side, one taken and one not, each plinth goes with its own. (The strip of the aftershock's wall takes no
        // house: there the plinth is cut on purpose.)
        bool StillStoodOn(Vector2 p)
        {
            float Nearest(List<Vector2> houses) => houses.Count > 0 ? houses.Min(h => (h - p).magnitude) : float.MaxValue;
            float own = Nearest(stand), other = Nearest(taken);
            return own < 6f && own < other && other < 15f;
        }

        Mesh Cut(Mesh from, Transform on, string name, float grow, bool plinth)
        {
            var v = from.vertices;
            var world = v.Select(p => on.TransformPoint(p)).ToArray();
            var mesh = Object.Instantiate(from);
            int before = 0, after = 0;
            for (int i = 0; i < from.subMeshCount; i++)
            {
                var tri = from.GetTriangles(i);
                var keep = new List<int>();
                for (int k = 0; k < tri.Length; k += 3)
                {
                    Vector3 m = (world[tri[k]] + world[tri[k + 1]] + world[tri[k + 2]]) / 3f;
                    var p = new Vector2(m.x, m.z);
                    if (!InLot(p, grow) || plinth && StillStoodOn(p)) keep.AddRange(new[] { tri[k], tri[k + 1], tri[k + 2] });
                }
                before += tri.Length;
                after += keep.Count;
                mesh.SetTriangles(keep, i, false);
            }
            if (after == before) { Object.DestroyImmediate(mesh); return from; }
            mesh.name = name;
            string path = Folder + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // The walls beside the streets, and the plinths the houses stood on.
        var walls = site.map.Find(MapGroups.Roads + "/" + RoadsideBuilder.GroupName);
        var plinths = site.map.Find(MapGroups.Foundations);
        var merged = new List<MeshFilter>();
        if (walls != null) merged.AddRange(walls.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Walls ")));
        if (plinths != null) merged.AddRange(plinths.GetComponentsInChildren<MeshFilter>());
        for (int i = 0; i < merged.Count; i++)
        {
            var t = merged[i];
            string name = "Cut_" + i + "_" + t.name.Replace(' ', '_').Replace(',', '_');
            // A plinth is two large triangles, so it goes whole.
            bool plinth = plinths != null && t.transform.IsChildOf(plinths);
            float grow = plinth ? 2.5f : 0.2f;
            t.sharedMesh = Cut(t.sharedMesh, t.transform, name, grow, plinth);
            foreach (var c in t.GetComponents<MeshCollider>()) c.sharedMesh = Cut(c.sharedMesh, t.transform, name + "_Solid", grow, plinth);
        }
        site.notes.Add(gone + " houses, plants and props taken off the mission's lots.");
    }

    /// <summary>
    /// The builder of the flood's map left the plants out wherever the flood hid the ground, which in a dry barangay is most of it.
    /// The ground round the route is planted again for dry land. What grew in the protected areas and outside that part is put back as it was.
    /// </summary>
    internal static void Plant(Site site)
    {
        var area = PlayArea(site);
        var kept = new List<(Vector4 at, float height, float size)>();
        var old = site.map.Find(FoliageBuilder.GroupName + "/" + GreeneryBuilder.FieldName);
        var field = old != null ? old.GetComponent<GrassField>() : null;
        if (field != null)
            for (int i = 0; i < field.instances.Count; i++)
            {
                var p = new Vector2(field.instances[i].x, field.instances[i].y);
                if ((!area.Contains(p) && site.FromRoute(p) < KeepSmall) || (area.Contains(p) && (site.Protected(p) || site.FromRoute(p) > Planted)))
                    kept.Add((field.instances[i], field.heights[i], field.sizes[i]));
            }

        site.notes.Add(GreeneryBuilder.Build(site.scene, site.settings, area, p => site.Protected(p) || site.FromRoute(p) > Planted || Trodden(site, p), 1.8f));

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
        site.plan.trodden.Any(c => (site.Flat(site.plan.places[c.place]) - p).sqrMagnitude < c.radius * c.radius);

    /// <summary>The scene has to be in Build Settings to be loaded by name.</summary>
    static void AddToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path && s.enabled)) return;
        scenes.RemoveAll(s => s.path == path);
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
