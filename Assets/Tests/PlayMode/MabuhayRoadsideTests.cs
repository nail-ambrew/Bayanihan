#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The walls, kerbs and lines along Mabuhay's streets (RoadsideBuilder): a street has something along both sides, nothing of
/// it stands in the way, and WalterMart and Macaria Business Center get none.
/// </summary>
public class MabuhayRoadsideTests
{
    BarangayLayout layout;
    PlaceholderLibrary library;
    MapHeightField field;
    Transform roadside;

    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        layout = BarangayLayout.LoadShipped();
        T Only<T>() where T : Object => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:" + typeof(T).Name)[0]));
        library = Only<PlaceholderLibrary>();
        field = AssetDatabase.LoadAssetAtPath<MapHeightField>("Assets/Generated/MabuhayGameplay/MabuhayHeights.asset");
        roadside = GameObject.Find("BarangayMock").transform.Find(MapGroups.Roads + "/Roadside");
        Assert.IsNotNull(roadside, "the roads have been dressed");
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    List<List<Vector2>> Protected() => new[] { "r10749166", "r10977833", "r10749164" }
        .SelectMany(id => layout.areas.Where(a => a.osmId == id).Select(a => a.outline).Concat(layout.landmarks.Where(l => l.id == id).Select(l => l.footprint)))
        .Where(r => r != null && r.Count >= 3).ToList();

    Vector3 At(Vector2 p, float above) => new Vector3(p.x, GameObject.Find("BarangayMock").transform.position.y + field.Sample(p) + above, p.y);

    /// <summary>Every 3 m along every street: the middle, the way across, and half the width.</summary>
    IEnumerable<(Vector2 at, Vector2 across, float half, MapRoad road)> Streets()
    {
        foreach (var road in layout.roads.Where(r => r.roadClass >= RoadClass.Service && r.points.Count > 1))
            for (int i = 1; i < road.points.Count; i++)
            {
                Vector2 a = road.points[i - 1], b = road.points[i];
                for (float s = 1.5f; s < Vector2.Distance(a, b); s += 3f)
                {
                    var p = Vector2.MoveTowards(a, b, s);
                    if (layout.focusArea.Contains(p)) yield return (p, MapGeometry.Left((b - a).normalized), library.roadWidths.For(road.roadClass) * 0.5f, road);
                }
            }
    }

    [UnityTest]
    public IEnumerator A_street_has_a_building_or_a_wall_along_it()
    {
        var kept = Protected().Concat(layout.landmarks.Where(l => l.footprint != null && l.footprint.Count >= 3).Select(l => l.footprint)).ToList();
        bool Owned(Vector2 p) => kept.Any(r => MapGeometry.Contains(r, p) || MapGeometry.DistanceToPolyline(r, p, out _) < 10f);
        var keep = new[] { "Boat", "EvaCen", "EvaCen Landing" }.Select(GameObject.Find).Where(g => g != null).Select(g => new Vector2(g.transform.position.x, g.transform.position.z)).ToList();
        int closed = 0;
        var open = new List<Vector2>();
        foreach (var (at, across, half, road) in Streets())
            foreach (float side in new[] { 1f, -1f })
            {
                Vector2 outward = across * side, edge = at + outward * half;
                if (Owned(edge) || keep.Any(k => Vector2.Distance(k, edge) < 15f)) continue;
                if (layout.roads.Any(r => r != road && r.points.Count > 1 && MapGeometry.DistanceToPolyline(r.points, edge + outward, out _) < library.roadWidths.For(r.roadClass) * 0.5f + 2f)) continue;
                if (Physics.Raycast(At(edge - outward * 0.5f, 1f), new Vector3(outward.x, 0f, outward.y), 5f, ~0, QueryTriggerInteraction.Ignore)) closed++;
                else open.Add(edge);
            }
        float share = closed / (float)(closed + open.Count);
        Debug.Log("[roadside] " + share.ToString("P1") + " of " + (closed + open.Count) + " points closed; open at " + string.Join(" ", open.Take(40)));
        Assert.Greater(closed, 500);
        Assert.Greater(share, 0.93f, "open at " + string.Join(" ", open.Take(20)));
        yield return null;
    }

    [UnityTest]
    public IEnumerator Nothing_of_it_stands_in_a_street()
    {
        var blocked = new List<string>();
        foreach (var (at, across, half, road) in Streets())
        {
            float reach = half - 0.6f;
            Vector3 from = At(at - across * reach, 1f), to = At(at + across * reach, 1f);
            foreach (var (a, b) in new[] { (from, to), (to, from) })
                if (Physics.RaycastAll(a, b - a, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore).Any(h => h.collider.transform.IsChildOf(roadside)))
                    blocked.Add(road.name + " " + at);
        }
        Assert.IsEmpty(blocked);
        yield return null;
    }

    [UnityTest]
    public IEnumerator WalterMart_and_Macaria_get_none_of_it()
    {
        var rings = Protected();
        Assert.IsNotEmpty(rings);
        foreach (var f in roadside.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath("Assets/Generated/MabuhayGameplay/Roadside_Meshes.asset").OfType<Mesh>().First(m => m.name == f.name);
            Assert.IsFalse(mesh.vertices.Any(v => rings.Any(r => MapGeometry.Contains(r, new Vector2(v.x, v.z)))), f.name + " reaches into a protected zone");
        }
        yield return null;
    }
}
#endif
