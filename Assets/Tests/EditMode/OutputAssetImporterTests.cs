using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The rules an asset from the asset creator's output folder has to pass before it goes on the Mabuhay map: what it may be,
/// how heavy and how big it may be, and the places that are kept as they are.
/// </summary>
public class OutputAssetImporterTests
{
    static BarangayLayout Layout => BarangayLayout.LoadShipped();
    static PlaceholderLibrary Library => AssetDatabase.LoadAssetAtPath<PlaceholderLibrary>("Assets/Settings/Maps/PlaceholderLibrary.asset");

    static string Role(string role, string landmark = "") =>
        OutputAssetImporter.RoleProblem(new OutputAssetImporter.Info { role = role, landmark = landmark }, Layout, out _);

    static string Spot(float x, float y) => OutputAssetImporter.SpotProblem(
        new OutputAssetImporter.Info { role = "placed", spots = new List<OutputAssetImporter.Spot> { new OutputAssetImporter.Spot { x = x, y = y } } },
        Layout, Library, new Bounds(Vector3.up, new Vector3(2f, 2f, 4f)));

    static OutputAssetImporter.Measured House(int triangles = 900, int meshes = 1, int materials = 1, float width = 5f, float height = 3f) =>
        new OutputAssetImporter.Measured { triangles = triangles, meshes = meshes, materials = materials, bounds = new Bounds(new Vector3(0f, height / 2f, 0f), new Vector3(width, height, 6f)) };

    static string Model(string role, OutputAssetImporter.Measured m) => OutputAssetImporter.ModelProblem(new OutputAssetImporter.Info { role = role }, m);

    [Test]
    public void A_landmark_is_found_by_its_name_or_its_id()
    {
        Assert.IsNull(Role("landmark", "mabuhay elementary school"));
        Assert.IsNull(Role("landmark", "w671986825"), "the court beside the hall has no name, only an id");
        StringAssert.Contains("no landmark called", Role("landmark", "City of Nowhere"));
        StringAssert.Contains("no known position", Role("landmark", "Carmona Evacuation Center (DPWH)"));
        StringAssert.Contains("role is", Role("castle"));
    }

    [Test]
    public void A_building_with_a_model_of_its_own_replaces_its_plain_block()
    {
        const string id = "w671986824";
        string Building(string b) => OutputAssetImporter.RoleProblem(new OutputAssetImporter.Info { role = "building", building = b }, Layout, out _);
        Assert.IsNull(Building(id));
        StringAssert.Contains("no building", Building("w1"));
        StringAssert.Contains("kept exactly as it is", Building("w730170313"), "McDonald's is in Macaria Business Center");

        var lib = Object.Instantiate(Library);
        var model = new GameObject("Hall");
        try
        {
            lib.namedLandmarks.RemoveAll(n => n.name == id);
            Assert.AreEqual(PlacementKind.Block, BarangayMockPlanner.Plan(Layout, Layout.focusArea, lib).placements.Single(p => p.sourceId == id).kind);
            lib.namedLandmarks.Insert(0, new NamedLandmark { name = id, lotFill = 1f, model = new PlaceholderModel { name = "Hall", prefab = model, size = new Vector3(29f, 8f, 15.5f) } });
            var p = BarangayMockPlanner.Plan(Layout, Layout.focusArea, lib).placements.Single(x => x.sourceId == id);
            Assert.AreEqual(PlacementKind.Model, p.kind);
            Assert.AreEqual(model, p.prefab);
            Assert.AreEqual(58f * 31f, p.modelSize.x * p.scale.x * p.modelSize.z * p.scale.z, 90f, "it fills the building's outline");
        }
        finally { Object.DestroyImmediate(lib); Object.DestroyImmediate(model); }
    }

    [Test]
    public void Protected_places_and_the_mission_streets_are_refused()
    {
        StringAssert.Contains("kept exactly as it is", Role("landmark", "Mercury Drug"), "the owner has not opened it");
        foreach (var id in OutputAssetImporter.OpenInsideProtected) Assert.IsNull(Role("landmark", id), id + " was opened by the owner");
        Assert.AreEqual(6, OutputAssetImporter.OpenInsideProtected.Length, "only the owner adds to this");
        StringAssert.Contains("kept exactly as it is", Spot(52f, 178f), "inside Macaria Business Center");
        var bagumbayan = Layout.roads.First(r => r.osmId == MabuhayLevelBuilder.BagumbayanId).points;
        var middle = (bagumbayan[0] + bagumbayan[1]) * 0.5f;
        StringAssert.Contains("mission street", Spot(middle.x, middle.y));
        StringAssert.Contains("outside the map", Spot(2000f, 0f));
    }

    [Test]
    public void A_house_of_the_rows_is_one_light_house_sized_mesh()
    {
        Assert.IsNull(Model("residential", House()));
        StringAssert.Contains("triangles", Model("residential", House(triangles: OutputAssetImporter.RowTriangles + 1)));
        StringAssert.Contains("one mesh", Model("commercial", House(meshes: 2)));
        StringAssert.Contains("one material", Model("commercial", House(materials: 2)));
        StringAssert.Contains("footprint", Model("residential", House(width: 14f)));
        StringAssert.Contains("high", Model("residential", House(height: 14f)));
        Assert.IsNull(Model("landmark", House(triangles: 9000, meshes: 4, materials: 3, width: 30f, height: 14f)), "a landmark may be bigger and have moving parts");
    }

    [Test]
    public void A_model_stands_on_the_ground_with_its_origin_in_the_middle()
    {
        var floating = House(); floating.bounds.center += Vector3.up;
        StringAssert.Contains("not on the ground", Model("landmark", floating));
        var aside = House(); aside.bounds.center += Vector3.right * 3f;
        StringAssert.Contains("middle of its footprint", Model("landmark", aside));
    }

    [Test]
    public void Names_become_safe_ones() => Assert.AreEqual("Sari_Sari_Store_2", OutputAssetImporter.Id("Sari-Sari Store (2)"));
}
