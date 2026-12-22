using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stands the placed assets from the output folder (<see cref="OutputAssetImporter"/>, role placed) at the spots their
/// asset.json gives, under BarangayMock/Placed Assets. Runs right after the rows, so the row units in the way are taken out
/// before the level, the plants and the terrain are laid round what is here.
/// </summary>
public static class PlacedAssetBuilder
{
    public const string GroupName = "Placed Assets";

    public static string Build(Scene scene, BarangayMockSettings settings)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BarangayMock");
        if (root == null) return "Placed assets: no map.";
        var group = new GameObject(GroupName).transform;
        group.SetParent(root.transform, false);
        var rows = root.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(RowBuilder.NamePrefix)).ToList();
        int placed = 0, cleared = 0;
        foreach (var id in OutputAssetImporter.Imported())
        {
            var info = OutputAssetImporter.InfoOf(id);
            var prefab = OutputAssetImporter.PrefabOf(id);
            if (info.role != "placed" || prefab == null) continue;
            var size = PlaceholderLibrary.Measure(prefab);
            float reach = Mathf.Max(size.x, size.z) * 0.5f;
            foreach (var spot in info.spots)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                go.name = "Placed " + id;
                go.transform.localPosition = new Vector3(spot.x, 0f, spot.y);
                go.transform.localRotation = Quaternion.Euler(0f, spot.facing, 0f);
                if (settings.colliders) BarangayMockBuilder.SolidWhereDrawn(go, BarangayMockBuilder.SlipperySurface());
                placed++;
                foreach (var unit in rows.Where(u => u != null && Distance(u, go.transform.position) < reach).ToList())
                {
                    Object.DestroyImmediate(unit.gameObject);
                    cleared++;
                }
            }
        }
        return "Placed assets: " + placed + ", with " + cleared + " row units taken out to make room.";
    }

    /// <summary>How far a point is from a row unit's footprint, in metres (0 inside it).</summary>
    static float Distance(Transform unit, Vector3 world)
    {
        var solid = unit.GetComponentInChildren<MeshCollider>();
        if (solid == null || solid.sharedMesh == null) return float.MaxValue;
        var b = solid.sharedMesh.bounds;
        var nearest = b.ClosestPoint(solid.transform.InverseTransformPoint(world));
        var d = solid.transform.TransformPoint(nearest) - world;
        return new Vector2(d.x, d.z).magnitude;
    }
}
