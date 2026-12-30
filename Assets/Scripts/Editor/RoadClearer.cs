using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Clears the carriageways of the finished Mabuhay map (the very last step of its build, and Bayanihan > Roads > Clear the
/// Carriageways on its own): ground, plinths and other streets' concrete that come up through a road are pressed down under it,
/// and the corners of plain blocks that stand on a road are moved to the back of its sidewalk. It changes the map's saved
/// meshes, not the scene, so the earthquake map has it too. <see cref="MapCheck"/> says what is left.
/// </summary>
public static class RoadClearer
{
    const float Under = 0.03f;          // how far below the road what came through it ends up
    const int Passes = 12;

    [MenuItem("Bayanihan/Roads/Clear the Carriageways", false, 61)]
    public static void FromMenu() => Debug.Log(Clear(SceneManager.GetActiveScene(), MabuhayGameplayBuilder.EnsureSettings()));

    public static string Clear(Scene scene, BarangayMockSettings settings)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        if (root == null || root.transform.Find(MapGroups.Roads) == null) return "Carriageways: no finished map in the open scene.";
        var layout = settings.Layout;
        var region = settings.Region(layout);
        var streets = layout.roads.Where(r => !string.IsNullOrEmpty(r.name) && r.points.Count > 1 && r.points.Any(region.Contains)).ToList();
        float Half(MapRoad r) => settings.library.roadWidths.For(r.roadClass) * 0.5f;

        int blocks = Blocks(root.transform, layout, streets, Half);
        int pressed = 0;
        for (int pass = 0; pass < Passes; pass++)
        {
            int now = Press(root.transform, layout, region, streets, Half);
            pressed += now;
            if (now == 0) break;
        }
        AssetDatabase.SaveAssets();
        return "Carriageways: " + pressed + " points of the ground pressed under a road, " + blocks + " corners of blocks moved off one.";
    }

    static Vector3Int Key(Vector3 world) => Vector3Int.RoundToInt(world * 200f);

    static IEnumerable<(MapRoad road, Vector2 p, Vector2 along)> Points(BarangayLayout layout, Rect region, List<MapRoad> streets, float step)
    {
        foreach (var road in streets)
            foreach (var (p, along) in MapCheck.Walk(road.points, step))
                if (region.Contains(p) && OutputAssetImporter.ProtectedZone(layout, p) == null) yield return (road, p, along);
    }

    /// <summary>One look along every street. Each triangle found over a road has its corners lowered; the same corner in a neighbouring tile goes with it.</summary>
    static int Press(Transform root, BarangayLayout layout, Rect region, List<MapRoad> streets, System.Func<MapRoad, float> half)
    {
        Physics.SyncTransforms();
        var roads = root.Find(MapGroups.Roads);
        var lower = new Dictionary<(string kind, Vector3Int at), float>();
        foreach (var (road, p, along) in Points(layout, region, streets, 0.5f))
            for (float side = -1f; side <= 1f; side += 0.1f)
            {
                Vector3 at = root.TransformPoint(new Vector3(p.x, 0f, p.y) + new Vector3(-along.y, 0f, along.x) * (side * half(road) * 0.8f));
                float y = MapCheck.Down(at, roads, out string cover, out var hit);
                if (cover != null && MapCheck.IsMedian(road, side * half(road) * 0.8f, cover)) continue;
                if (cover == null || float.IsNaN(y) || hit.point.y > y + 1f || !Lowered(hit.collider.name) || !(hit.collider is MeshCollider c)) continue;
                var tri = c.sharedMesh.triangles;
                var v = c.sharedMesh.vertices;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 corner = c.transform.TransformPoint(v[tri[hit.triangleIndex * 3 + i]]);
                    if (Protected(root, layout, corner)) continue;
                    var key = (c.name, Key(corner));
                    float by = hit.point.y - y + Under;
                    if (!lower.TryGetValue(key, out float so) || so < by) lower[key] = by;
                }
            }
        if (lower.Count == 0) return 0;
        foreach (var f in root.GetComponentsInChildren<MeshFilter>().Where(f => Lowered(f.name) && f.sharedMesh != null))
            Move(f, w => lower.TryGetValue((f.name, Key(w)), out float by) ? w + Vector3.down * by : w);
        return lower.Count;
    }

    /// <summary>A triangle over the road outside can still have a corner in there: that corner stays.</summary>
    static bool Protected(Transform root, BarangayLayout layout, Vector3 world)
    {
        Vector3 l = root.InverseTransformPoint(world);
        return OutputAssetImporter.ProtectedZone(layout, new Vector2(l.x, l.z)) != null;
    }

    static bool Lowered(string name) => name == "Ground" || name == "Foundations" || name == "road_concrete" || name == "road_sidewalk";

    /// <summary>Blocks that reach over a road: each of their corners inside it goes straight out to the back of the sidewalk.</summary>
    static int Blocks(Transform root, BarangayLayout layout, List<MapRoad> streets, System.Func<MapRoad, float> half)
    {
        Physics.SyncTransforms();
        var parts = root.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("block_buildings") && f.sharedMesh != null).ToList();
        // The walls and the roof of a building are apart, and it can be cut between two tiles: what shares a corner is one building.
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        Vector2Int Flat(Vector3 w) => new Vector2Int(Mathf.RoundToInt(w.x * 50f), Mathf.RoundToInt(w.z * 50f));
        Vector2Int Find(Vector2Int a) { while (parent.TryGetValue(a, out var b) && b != a) a = b; return a; }
        var wanted = new HashSet<Vector2Int>();
        foreach (var f in parts)
        {
            var v = f.sharedMesh.vertices.Select(x => Flat(f.transform.TransformPoint(x))).ToArray();
            var tri = f.sharedMesh.triangles;
            for (int i = 0; i < tri.Length; i++) if (!parent.ContainsKey(v[tri[i]])) parent[v[tri[i]]] = v[tri[i]];
            for (int i = 0; i < tri.Length; i += 3) for (int k = 1; k < 3; k++) parent[Find(v[tri[i + k]])] = Find(v[tri[i]]);
        }
        foreach (var (road, p, along) in Points(layout, new Rect(-5000f, -5000f, 10000f, 10000f), streets, 1f))
            for (float side = -1f; side <= 1f; side += 0.25f)
            {
                Vector3 at = root.TransformPoint(new Vector3(p.x, 0f, p.y) + new Vector3(-along.y, 0f, along.x) * (side * half(road) * 0.75f));
                foreach (var h in Physics.RaycastAll(at + Vector3.up * 40f, Vector3.down, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (h.collider is MeshCollider c && c.name.StartsWith("block_buildings"))
                        wanted.Add(Find(Flat(c.transform.TransformPoint(c.sharedMesh.vertices[c.sharedMesh.triangles[h.triangleIndex * 3]]))));
            }
        if (wanted.Count == 0) return 0;

        var moved = new HashSet<Vector2Int>();
        foreach (var f in parts)
            Move(f, w =>
            {
                if (!wanted.Contains(Find(Flat(w))) || Protected(root, layout, w)) return w;
                Vector3 l = root.InverseTransformPoint(w);
                var p = new Vector2(l.x, l.z);
                // Off one street can be onto another: a few times round.
                for (int i = 0; i < 6; i++)
                    foreach (var road in streets)
                    {
                        float room = half(road) + 0.4f, away = MapGeometry.DistanceToPolyline(road.points, p, out Vector2 on);
                        if (away < room && away > 0.01f) p = on + (p - on) / away * room;
                    }
                if ((p - new Vector2(l.x, l.z)).sqrMagnitude < 1e-6f) return w;
                moved.Add(Flat(w));
                return root.TransformPoint(new Vector3(p.x, l.y, p.y));
            });
        return moved.Count;
    }

    static void Move(MeshFilter f, System.Func<Vector3, Vector3> to)
    {
        var mesh = f.sharedMesh;
        var v = mesh.vertices;
        bool any = false;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 was = f.transform.TransformPoint(v[i]), now = to(was);
            if (now == was) continue;
            v[i] = f.transform.InverseTransformPoint(now);
            any = true;
        }
        if (!any) return;
        mesh.vertices = v;
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        // The collider reads its mesh again only when it is given it again.
        foreach (var c in f.GetComponents<MeshCollider>()) { var its = c.sharedMesh; c.sharedMesh = null; c.sharedMesh = its; }
    }
}
