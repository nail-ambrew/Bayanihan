using NUnit.Framework;
using UnityEngine;

/// <summary>The drawn wreckage: each shape fits the box it floats and collides as, and faces outward.</summary>
public class DebrisMeshesTests
{
    [Test]
    public void Every_shape_fits_its_box_and_faces_outward(
        [Values(DebrisKind.Plank, DebrisKind.Crate, DebrisKind.Drum, DebrisKind.RoofSheet, DebrisKind.Log)] DebrisKind kind, [Values(0, 1, 2)] int look)
    {
        var mesh = DebrisMeshes.Make(kind, look).Finish("test");
        Vector3 half = DebrisProps.Size(kind) * 0.5f, reach = Vector3.Max(mesh.bounds.max, -mesh.bounds.min);
        for (int i = 0; i < 3; i++) Assert.LessOrEqual(reach[i], half[i] + 0.03f, "axis " + i);
        Assert.Less(mesh.triangles.Length / 3, 180, "cheap enough for a pile of them");

        // A face and its shading must point the same way, or it shows its inside.
        var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3)
            Assert.Greater(Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]), 0f, "triangle " + i / 3);
        Object.DestroyImmediate(mesh);
    }
}
