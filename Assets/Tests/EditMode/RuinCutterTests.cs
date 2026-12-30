using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>The cutter behind the ruins, on a plain box of a house with a roof slab: no holes, no inside-out faces, the right materials.</summary>
public class RuinCutterTests
{
    static readonly int[] BoxTriangles = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };

    /// <summary>A closed box with flat shading, facing outward.</summary>
    static void Box(Vector3 lo, Vector3 hi, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> triangles)
    {
        var corners = Enumerable.Range(0, 8).Select(i => new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z)).ToArray();
        for (int i = 0; i < BoxTriangles.Length; i += 3)
        {
            Vector3 a = corners[BoxTriangles[i]], b = corners[BoxTriangles[i + 1]], c = corners[BoxTriangles[i + 2]];
            foreach (var p in new[] { a, b, c })
            {
                triangles.Add(v.Count);
                v.Add(p);
                n.Add(Vector3.Cross(b - a, c - a).normalized);
                uv.Add(new Vector2(p.x, p.y));
            }
        }
    }

    static void Box(RuinCutter.Shape to, Vector3 lo, Vector3 hi, Matrix4x4 m, int material)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Box(lo, hi, v, n, uv, t);
        RuinCutter.Add(to, v, n, uv, t, m, material);
    }

    static readonly Vector3 BodyLow = new Vector3(-2f, 0f, -2f), BodyHigh = new Vector3(2f, 3f, 2f), RoofLow = new Vector3(-2.2f, 3f, -2.2f), RoofHigh = new Vector3(2.2f, 3.12f, 2.2f);

    static RuinCutter.Shape House(Matrix4x4 m)
    {
        var s = new RuinCutter.Shape();
        Box(s, BodyLow, BodyHigh, m, 0);
        Box(s, RoofLow, RoofHigh, m, 1);
        RuinCutter.FindParts(s);
        RuinCutter.Line(s, RuinCutter.Rooms(s));
        return s;
    }

    static RuinCutter.Break CornerCut(int seed) =>
        RuinCutter.Break.Jagged(new Vector3(0.9f, 1f, 0.9f), new Vector3(1f, 0.5f, 1f), Vector3.up, 6f, 0.25f, new System.Random(seed));

    static IEnumerable<RuinCutter.Face> Drawn(RuinCutter.Shape s) => s.faces.Where(f => f.material >= RuinCutter.Concrete);

    static float Volume(RuinCutter.Shape s) => s.faces.Sum(f => Vector3.Dot(f.a.p, Vector3.Cross(f.b.p, f.c.p)) / 6f);

    static void FacesItsShading(RuinCutter.Shape s)
    {
        foreach (var f in Drawn(s))
            if (f.Cross.magnitude > 1e-6f) Assert.Greater(Vector3.Dot(f.Cross, f.a.n + f.b.n + f.c.n), 0f, "a triangle at " + f.Middle);
    }

    [Test]
    public void A_cut_house_keeps_the_near_side_and_faces_outward([Values(1, 2, 3, 4, 5)] int seed)
    {
        var cut = CornerCut(seed);
        var house = House(Matrix4x4.identity);
        int before = house.faces.Count;
        var left = RuinCutter.Cut(house, cut);

        Assert.AreEqual(before, house.faces.Count, "the house that was cut is left as it was");
        Assert.AreEqual(0, left.unfilled, "every cut wall has its edge");
        foreach (var f in left.faces)
            foreach (var c in new[] { f.a, f.b, f.c }) Assert.LessOrEqual(cut.Past(c.p), 0.01f, "nothing past the cut");
        FacesItsShading(left);
        CollectionAssert.AreEqual(new[] { 0, 1, RuinCutter.Concrete }, RuinCutter.Materials(left), "the house's materials first, the concrete last");
        Assert.IsNotEmpty(left.ends, "there is somewhere for bars to stick out");
    }

    [Test]
    public void The_two_halves_of_a_slab_make_the_whole([Values(1, 2, 3, 4, 5)] int seed)
    {
        var slab = new RuinCutter.Shape();
        Box(slab, RoofLow, RoofHigh, Matrix4x4.identity, 0);
        RuinCutter.FindParts(slab);
        Assert.IsTrue(slab.parts.Single().solid);
        var cut = CornerCut(seed);
        float near = Volume(RuinCutter.Cut(slab, cut)), far = Volume(RuinCutter.Cut(slab, cut.Other())), whole = Volume(slab);
        Assert.Greater(near, 0.1f);
        Assert.Greater(far, 0.1f);
        // Only closed halves that face outward add up.
        Assert.AreEqual(whole, near + far, whole * 0.002f);
    }

    [Test]
    public void No_look_into_the_broken_house_goes_through_the_back_of_a_wall([Values(1, 2, 3, 4, 5)] int seed)
    {
        var drawn = Drawn(RuinCutter.Cut(House(Matrix4x4.identity), CornerCut(seed))).ToList();
        for (float x = -1.83f; x < 1.9f; x += 0.31f)
            for (float y = 0.17f; y < 2.9f; y += 0.29f)
                foreach (var way in new[] { Vector3.back, new Vector3(-0.35f, -0.1f, -1f), new Vector3(0.3f, 0.05f, -1f) })
                {
                    Vector3 from = new Vector3(x, y, 0f) - way * 6f;
                    float nearest = float.MaxValue, facing = -1f; RuinCutter.Face hit = default;
                    foreach (var f in drawn)
                    {
                        // Where the look meets the triangle's plane, and whether that is inside the triangle.
                        Vector3 n = f.Cross;
                        float d = Vector3.Dot(n, way);
                        if (Mathf.Abs(d) < 1e-7f) continue;
                        float t = Vector3.Dot(n, f.a.p - from) / d;
                        Vector3 p = from + way * t;
                        if (t < 0f || t >= nearest || Vector3.Dot(Vector3.Cross(f.b.p - f.a.p, p - f.a.p), n) < 0f || Vector3.Dot(Vector3.Cross(f.c.p - f.b.p, p - f.b.p), n) < 0f || Vector3.Dot(Vector3.Cross(f.a.p - f.c.p, p - f.c.p), n) < 0f) continue;
                        nearest = t;
                        facing = d; hit = f;
                    }
                    if (nearest < float.MaxValue) Assert.Less(facing, 0f, $"the back of a face shows from {from} along {way}: {hit.a.p} {hit.b.p} {hit.c.p} material {hit.material} at {nearest}");
                }
    }

    [Test]
    public void A_mirrored_house_still_faces_outward()
    {
        var house = House(Matrix4x4.Translate(new Vector3(0.1f, 0f, 0f)) * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)));
        FacesItsShading(house);
        var walls = new RuinCutter.Shape();
        walls.faces.AddRange(house.faces.Where(f => f.material == 1));
        Assert.Greater(Volume(walls), 0f, "inside out");
        var left = RuinCutter.Cut(house, CornerCut(1));
        Assert.AreEqual(0, left.unfilled);
        FacesItsShading(left);
    }

    [Test]
    public void The_same_seed_breaks_the_same_way()
    {
        var one = RuinCutter.Cut(House(Matrix4x4.identity), CornerCut(7));
        var two = RuinCutter.Cut(House(Matrix4x4.identity), CornerCut(7));
        CollectionAssert.AreEqual(one.faces.Select(f => f.Middle).ToList(), two.faces.Select(f => f.Middle).ToList());
    }

    [Test]
    public void A_mesh_goes_in_and_a_mesh_comes_out()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var walls = new List<int>(); var roof = new List<int>();
        Box(BodyLow, BodyHigh, v, n, uv, walls);
        Box(RoofLow, RoofHigh, v, n, uv, roof);
        var source = new Mesh { name = "house" };
        source.SetVertices(v);
        source.SetNormals(n);
        source.SetUVs(0, uv);
        source.subMeshCount = 2;
        source.SetTriangles(walls, 0);
        source.SetTriangles(roof, 1);

        var mesh = RuinCutter.CutMesh(source, CornerCut(1), "ruin", out var materials);
        CollectionAssert.AreEqual(new[] { 0, 1, RuinCutter.Concrete }, materials);
        Assert.AreEqual(materials.Count, mesh.subMeshCount);
        for (int i = 0; i < mesh.subMeshCount; i++) Assert.Greater((int)mesh.GetIndexCount(i), 0);
        Assert.AreEqual(mesh.vertexCount, mesh.normals.Length);
        Assert.IsEmpty(mesh.uv2);
        Assert.AreEqual(24 * 3, source.vertexCount, "the source is left as it was");
        Object.DestroyImmediate(mesh);
        Object.DestroyImmediate(source);
    }
}
