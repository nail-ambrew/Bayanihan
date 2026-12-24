using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Walks every street of the open Mabuhay map and looks for faults a player would meet: a hole in the road, ground or a
/// building coming up through it, nowhere to pass, a step no vehicle takes, and, over the whole map, parts with no mesh or no
/// material and houses that hang in the air or are buried. Bayanihan > Roads > Check the Map; it changes nothing;
/// <see cref="RoadClearer"/> puts most of it right.
/// </summary>
public static class MapCheck
{
    /// <summary>One fault: what it is, on which street, and where (world x, z).</summary>
    public readonly struct Fault
    {
        public readonly string what, where;
        public readonly Vector2 at;
        public Fault(string what, string where, Vector2 at) { this.what = what; this.where = where; this.at = at; }
        public override string ToString() => what + " - " + where + " (" + at.x.ToString("0") + ", " + at.y.ToString("0") + ")";
    }

    const float Step = 1f, Apart = 12f;

    [MenuItem("Bayanihan/Roads/Check the Map", false, 60)]
    public static void FromMenu()
    {
        var faults = Run(SceneManager.GetActiveScene());
        Debug.Log(faults == null ? "MapCheck: no Mabuhay map in the open scene." : "MapCheck: " + faults.Count + " faults.\n" + string.Join("\n", faults));
    }

    /// <summary>The faults of the open map, or null if it has none to check.</summary>
    public static List<Fault> Run(Scene scene)
    {
        var info = scene.GetRootGameObjects().Select(g => g.GetComponent<BarangayMockInfo>()).FirstOrDefault(i => i != null);
        if (info == null || info.settings == null || info.settings.Layout == null) return null;
        Physics.SyncTransforms();
        var faults = new List<Fault>();
        Streets(info, faults);
        Parts(info.transform, faults);
        return faults;
    }

    static void Streets(BarangayMockInfo info, List<Fault> faults)
    {
        var root = info.transform;
        var layout = info.settings.Layout;
        Rect region = info.settings.Region(layout);
        region = Rect.MinMaxRect(region.xMin + 8f, region.yMin + 8f, region.xMax - 8f, region.yMax - 8f);
        var roads = root.Find(MapGroups.Roads);
        foreach (var road in layout.roads)
        {
            // Streets with a name: the paths across a schoolyard or a car park are not driven.
            if (string.IsNullOrEmpty(road.name) || road.points.Count < 2) continue;
            float half = Mathf.Min(info.settings.library.roadWidths.For(road.roadClass) * 0.5f, 3.5f);
            float last = float.NaN;
            foreach (var (p, along) in Walk(road.points))
            {
                if (!region.Contains(p) || OutputAssetImporter.ProtectedZone(layout, p) != null) { last = float.NaN; continue; }
                Vector3 at = root.TransformPoint(new Vector3(p.x, 0f, p.y)), on = new Vector3(along.x, 0f, along.y), left = new Vector3(-along.y, 0f, along.x);
                void Note(string what)
                {
                    if (faults.Any(f => f.what == what && (f.at - p).sqrMagnitude < Apart * Apart)) return;
                    faults.Add(new Fault(what, road.name + " " + road.osmId, p));
                }

                float y = float.NaN;
                foreach (float side in new[] { 0f, half * 0.3f, -half * 0.3f, half * 0.6f, -half * 0.6f })
                {
                    var road1 = Down(at + left * side, roads, out string cover, out _);
                    if (cover != null && IsMedian(road, side, cover)) cover = null;
                    if (float.IsNaN(road1)) { Note(cover == null ? "nothing underfoot" : "no road, but " + cover); continue; }
                    if (side == 0f) y = road1;
                    if (cover != null) Note(cover + " over the road");
                }
                if (float.IsNaN(y)) { last = float.NaN; continue; }
                if (!float.IsNaN(last) && Mathf.Abs(y - last) > 0.45f) Note("a step of " + Mathf.Abs(y - last).ToString("0.0") + " m");
                last = y;

                // A car's width, down the middle or to either side.
                Collider wall = null;
                foreach (float side in new[] { 0f, half * 0.4f, -half * 0.4f })
                {
                    wall = Physics.OverlapBox(at + left * side + Vector3.up * (y - at.y + 1.3f), new Vector3(1.1f, 0.8f, 1f), Quaternion.LookRotation(on), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .FirstOrDefault(c => c.attachedRigidbody == null && c.transform.IsChildOf(root) && !Ground(c));
                    if (wall == null) break;
                }
                if (wall != null) Note("blocked by " + Named(wall.transform, root));
            }
        }
    }

    internal static IEnumerable<(Vector2 p, Vector2 along)> Walk(List<Vector2> line, float step = Step)
    {
        for (int i = 0; i + 1 < line.Count; i++)
        {
            float length = Vector2.Distance(line[i], line[i + 1]);
            if (length < 0.01f) continue;
            Vector2 along = (line[i + 1] - line[i]) / length;
            for (float s = Mathf.Min(1f, length * 0.5f); s < length; s += step) yield return (line[i] + along * s, along);
        }
    }

    static bool Ground(Collider c) => c.name.StartsWith("Ground") || c.name.StartsWith("Terrain") || c.transform.parent != null && c.transform.parent.name == "Ground";

    /// <summary>The strip of concrete down the middle of a highway belongs there.</summary>
    internal static bool IsMedian(MapRoad road, float side, string cover) => road.roadClass >= RoadClass.Trunk && Mathf.Abs(side) < 2.5f && cover.StartsWith("Roads/");

    /// <summary>
    /// The height of the road here (the asphalt, a bridge's deck or, on a lane of concrete, that), and what lies over it: the
    /// ground, a plinth, a building or another street's concrete. NaN if there is no road.
    /// </summary>
    internal static float Down(Vector3 at, Transform roads, out string cover, out RaycastHit over)
    {
        cover = null;
        over = default;
        float top = float.NaN;
        foreach (var h in Physics.RaycastAll(at + Vector3.up * 30f, Vector3.down, 45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
        {
            if (h.collider.attachedRigidbody != null) continue;
            var t = h.collider.transform;
            if (t.root != roads.root || t.name.StartsWith("Water")) continue;           // the flood, and what a mission put there
            if (!t.IsChildOf(roads))
            {
                // A parked jeepney only matters where it leaves no room, which is looked at apart; a landmark's eaves may reach out.
                string name = Named(t, roads.parent);
                if (cover == null && float.IsNaN(top) && !name.StartsWith("Foliage") && !name.StartsWith("Props") && !name.StartsWith("Landmarks")) { cover = name; over = h; }
                continue;
            }
            // Poles, wires, signs and walls are looked for beside the road, not under it.
            if (h.normal.y < 0.6f || !t.name.StartsWith("road_") && !t.name.Contains("Asphalt") && !t.name.Contains("Deck")) continue;
            if (float.IsNaN(top))
            {
                top = h.point.y;
                if (t.name != "road_concrete" && t.name != "road_sidewalk") break;
                if (cover == null) over = h;
                continue;
            }
            // Under the concrete there is asphalt a hand down: the concrete is a patch on somebody else's street.
            if (cover == null && top - h.point.y < 0.12f && (t.name == "road_asphalt" || t.name.Contains("Asphalt"))) { cover = "Roads/" + over.collider.name; top = h.point.y; }
            break;
        }
        if (cover != null && !float.IsNaN(top) && over.point.y < top + 0.003f) cover = null;
        return top;
    }

    internal static string Named(Transform t, Transform root)
    {
        string group = "";
        for (var p = t; p != null && p != root; p = p.parent) group = p.name;
        return group + "/" + t.name;
    }

    static void Parts(Transform root, List<Fault> faults)
    {
        void Note(string what, Transform t) => faults.Add(new Fault(what, Named(t, root), new Vector2(t.position.x, t.position.z)));
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) { Note("no mesh", r.transform); continue; }
            if (r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => m == null || m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalErrorShader"))) Note("no material", r.transform);
        }
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) Note("a missing script", t);
        foreach (var c in root.GetComponentsInChildren<MeshCollider>()) if (c.sharedMesh == null) Note("a collider with no mesh", c.transform);

        // A house stands on the ground or on its plinth at one corner at least, and its front is not under it.
        var solid = root.Find(MapGroups.Terrain);
        var stood = new Dictionary<Vector2Int, Transform>();
        foreach (var house in MapGroups.Houses(root))
        {
            var rs = house.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float ground = float.NaN;
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 5f, b.center.z), Vector3.down, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.IsChildOf(solid) && !(h.point.y < ground)) ground = h.point.y;
            if (float.IsNaN(ground)) Note("a house over nothing", house);
            else if (b.min.y > ground + 0.4f) Note("a house in the air by " + (b.min.y - ground).ToString("0.0") + " m", house);
            else if (b.max.y < ground + 1.2f) Note("a house under the ground", house);
            var cell = Vector2Int.RoundToInt(new Vector2(house.position.x, house.position.z));
            if (stood.TryGetValue(cell, out var twin) && (twin.position - house.position).sqrMagnitude < 0.09f) Note("two houses in one place", house);
            stood[cell] = house;
        }
    }
}
