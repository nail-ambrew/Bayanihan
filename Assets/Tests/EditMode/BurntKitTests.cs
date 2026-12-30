using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The burnt houses of Fire Mission 1: the kit's prefabs, and how they stand in the saved scene. Needs Bayanihan > Fire > Build Burnt
/// Kit, and then Build Mission 1 Scene.
/// </summary>
public class BurntKitTests
{
    static List<BurntKitBuilder.Burnt> Kit()
    {
        var kit = BurntKitBuilder.All();
        Assert.IsNotEmpty(kit, "run Bayanihan > Fire > Build Burnt Kit");
        return kit;
    }

    static int Triangles(GameObject g, string child)
    {
        var t = g.transform.Find(child);
        return t == null ? 0 : t.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
    }

    [Test]
    public void There_are_enough_different_ones()
    {
        var kit = Kit();
        Assert.AreEqual(kit.Count, kit.Select(k => k.prefab).Distinct().Count(), "two of the list have the same name");
        Assert.GreaterOrEqual(kit.Count, 12);
        foreach (int grade in new[] { 2, 3, 4 }) Assert.GreaterOrEqual(kit.Count(k => k.grade == grade), 4, "grade " + grade);
    }

    [Test]
    public void Each_is_inside_the_budget_and_not_drawn_from_far_off()
    {
        foreach (var k in Kit())
        {
            bool street = OutputAssetImporter.IsFromOutput(k.source);
            Assert.LessOrEqual(Triangles(k.prefab, "House"), street ? BurntKitBuilder.StreetTriangles : BurntKitBuilder.RowTriangles, k.prefab.name);
            Assert.LessOrEqual(Triangles(k.prefab, "Rubble"), BurntKitBuilder.LooseTriangles, k.prefab.name + ", what lies in it");
            var lods = k.prefab.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(RowBuilder.CullBelowScreenHeight, lods.Last().screenRelativeTransitionHeight, 1e-4f, k.prefab.name);
            Assert.AreEqual(k.grade == 2 ? 1 : 2, lods.Length, k.prefab.name + ": what lies loose goes first");
        }
    }

    [Test]
    public void What_burned_shares_one_material_and_the_rest_is_the_houses_own()
    {
        var charred = AssetDatabase.LoadAssetAtPath<Material>(BurntKitBuilder.CharredPath);
        Assert.IsNotNull(charred);
        Assert.AreEqual("Bayanihan/Charred", charred.shader.name, "the one that keeps its place in the drawing order");
        Assert.Less(charred.renderQueue, 2500, "with the solid things: soot must not be sorted among the smoke");
        foreach (var k in Kit())
        {
            var used = k.prefab.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Distinct().ToList();
            CollectionAssert.Contains(used, charred, k.prefab.name);
            CollectionAssert.DoesNotContain(used, null, k.prefab.name);
            if (k.grade == 4) Assert.AreEqual(1, used.Count, k.prefab.name + " is burnt all over");
            Assert.LessOrEqual(used.Count, 1 + k.source.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Distinct().Count(), k.prefab.name);
        }
    }

    [Test]
    public void Each_is_solid_where_it_is_drawn()
    {
        foreach (var k in Kit())
            foreach (var f in k.prefab.GetComponentsInChildren<MeshFilter>())
            {
                var c = f.GetComponent<MeshCollider>();
                Assert.IsNotNull(c, k.prefab.name + "/" + f.name);
                Assert.AreSame(f.sharedMesh, c.sharedMesh, k.prefab.name + "/" + f.name);
            }
    }

    [Test]
    public void A_burnt_out_one_says_where_it_still_smokes()
    {
        foreach (var k in Kit().Where(k => k.grade == 4))
        {
            var s = k.prefab.transform.Find("Smoulder");
            Assert.IsNotNull(s, k.prefab.name);
            var b = k.prefab.transform.Find("House").GetComponent<MeshFilter>().sharedMesh.bounds;
            b.Expand(0.1f);
            Assert.IsTrue(b.Contains(s.localPosition), k.prefab.name + ": inside the house");
        }
    }

    [Test]
    public void In_the_scene_the_fire_tells_one_story()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == FireHouses.RootName);
            Assert.IsNotNull(root, "run Bayanihan > Fire > Build Mission 1 Scene");
            var layout = Resources.Load<BarangayLayout>("Layouts/MabuhayCarmona");
            Assert.IsNotNull(layout);
            var kit = Kit();
            var stands = new List<(Transform at, BurntKitBuilder.Burnt kind)>();
            foreach (Transform t in root.transform)
            {
                foreach (var b in t.GetComponentsInChildren<Renderer>().Select(r => r.bounds))
                    foreach (var p in new[] { new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.max.z), new Vector2(b.max.x, b.min.z), new Vector2(b.center.x, b.center.z) })
                        Assert.IsNull(OutputAssetImporter.ProtectedZone(layout, p), t.name + " stands on protected ground");
                var source = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                var kind = kit.FirstOrDefault(k => k.prefab == source);
                if (kind != null) stands.Add((t, kind));
                else if (t.name != FireHouses.AshName) Assert.AreEqual(FireHouses.BeyondName, t.name, "only the house beyond the row is whole");
            }
            Assert.AreEqual(1, root.transform.Cast<Transform>().Count(t => t.name == FireHouses.BeyondName), "the house beyond the row");

            foreach (var (grade, least, most, _) in FireHouses.Grades)
                Assert.That(stands.Count(s => s.kind.grade == grade), Is.InRange(least, most), "grade " + grade);
            Assert.GreaterOrEqual(stands.Select(s => s.kind.prefab).Distinct().Count(), 12, "different ones");
            for (int i = 0; i < stands.Count; i++)
                for (int j = 0; j < i; j++)
                    if (stands[i].kind.prefab == stands[j].kind.prefab)
                        Assert.Greater(Vector3.Distance(stands[i].at.position, stands[j].at.position), FireHouses.Apart, stands[i].at.name + " twice");

            var sooted = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).Count(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("Ash_")));
            Assert.Greater(sooted, 50, "ash on the houses round about");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void Ash_and_footpath_lie_on_the_ground_that_is_drawn()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            var layout = Resources.Load<BarangayLayout>("Layouts/MabuhayCarmona");
            foreach (var (name, most) in new[] { (FireHouses.AshName, 6000), (FireStreet.PathName, 500) })
            {
                var laid = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>()).FirstOrDefault(f => f.name == name);
                Assert.IsNotNull(laid, name + ": run Bayanihan > Fire > Build Mission 1 Scene");
                Assert.LessOrEqual(laid.sharedMesh.triangles.Length / 3, most, name);
                Assert.IsNull(laid.GetComponent<Collider>(), name + " is only paint");
                Assert.Less(laid.GetComponent<MeshRenderer>().sharedMaterial.renderQueue, 2500, name + ": under the water marks and the smoke");
                foreach (var v in laid.sharedMesh.vertices)
                {
                    Vector3 p = laid.transform.TransformPoint(v);
                    Assert.IsTrue(FireHouses.DrawnGround(p, out var ground), name + ": no ground under " + p);
                    Assert.AreEqual(0.03f, p.y - ground.y, 0.01f, name + " at " + p);
                    Assert.IsNull(OutputAssetImporter.ProtectedZone(layout, new Vector2(p.x, p.z)), name + " on protected ground at " + p);
                }
            }
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    static Texture2D Picture(Renderer r)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(r.sharedMaterial.GetTexture("_BaseMap"))));
        return t;
    }

    [Test]
    public void Footpath_is_bare_and_leads_to_the_registration_table()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            var all = scene.GetRootGameObjects();
            var path = all.SelectMany(g => g.GetComponentsInChildren<MeshFilter>()).First(f => f.name == FireStreet.PathName);
            var picture = Picture(path.GetComponent<Renderer>());
            // Where the picture lies on the map, from two corners far apart in it.
            Vector3[] points = path.sharedMesh.vertices;
            Vector2[] uv = path.sharedMesh.uv;
            int[] order = Enumerable.Range(0, uv.Length).ToArray();
            (float from, float size) Span(System.Func<int, float> at, System.Func<int, float> on)
            {
                int a = order.OrderBy(at).First(), b = order.OrderBy(at).Last();
                float size = (on(b) - on(a)) / (at(b) - at(a));
                return (on(a) - at(a) * size, size);
            }
            var (x0, wide) = Span(i => uv[i].x, i => points[i].x);
            var (z0, deep) = Span(i => uv[i].y, i => points[i].z);
            var earth = new List<Vector2>();
            for (int y = 0; y < picture.height; y += 2)
                for (int x = 0; x < picture.width; x += 2)
                    if (picture.GetPixel(x, y).a > 0.8f) earth.Add(new Vector2(x0 + (x + 0.5f) / picture.width * wide, z0 + (y + 0.5f) / picture.height * deep));
            Assert.IsNotEmpty(earth);

            var desk = all.SelectMany(g => g.GetComponentsInChildren<Transform>()).First(t => t.name == "Desk").position;
            Assert.Less(earth.Min(p => (p - new Vector2(desk.x, desk.z)).magnitude), 1f, "from the path to the table");
            var field = all.SelectMany(g => g.GetComponentsInChildren<GrassField>()).First(f => f.name == GreeneryBuilder.FieldName);
            var near = new Rect(x0 - 3f, z0 - 3f, wide + 6f, deep + 6f);
            for (int i = 0; i < field.Count; i++)
            {
                var at = new Vector2(field.instances[i].x, field.instances[i].y);
                // Bare to 0.8 m from the middle; the uneven edge of the earth may lie 0.4 m further out.
                if (near.Contains(at)) Assert.Greater(earth.Min(p => (p - at).magnitude), FireStreet.HalfWide(field, i) - 0.4f, "a plant on the path at " + at);
            }
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void Soot_has_no_hard_edge_and_is_on_the_white_house_too()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            var units = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FireUnit>()).ToList();
            Assert.AreEqual(4, units.Count);
            var picture = Picture(units[0].soot[0]);
            foreach (var u in units)
            {
                Assert.AreEqual(1, u.soot.Length, u.title);
                Assert.AreSame(units[0].soot[0].sharedMaterial, u.soot[0].sharedMaterial, u.title);
                var mesh = u.soot[0].GetComponent<MeshFilter>().sharedMesh;
                Vector3[] points = mesh.vertices, facing = mesh.normals;
                Vector2[] uv = mesh.uv;
                foreach (var side in Enumerable.Range(0, points.Length).GroupBy(i => Vector3Int.RoundToInt(facing[i])))
                    foreach (int i in new[] { side.OrderBy(i => points[i].x + points[i].z).First(), side.OrderBy(i => points[i].x + points[i].z).Last() })
                        for (float y = 0f; y < 1f; y += 0.02f) Assert.Less(picture.GetPixelBilinear(uv[i].x, y).a, 0.1f, u.title + ": soot ends in a line at " + points[i]);
            }
            var white = units.Single(u => u.title == "white house");
            Assert.AreEqual(8, white.soot[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, "a tongue over each of its four openings");
            foreach (var o in white.openings) Assert.Less(Mathf.Max(Mathf.Abs(o.at.x), Mathf.Abs(o.at.z)), 3.6f, "its openings are in its own walls, not in the row's");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
}
