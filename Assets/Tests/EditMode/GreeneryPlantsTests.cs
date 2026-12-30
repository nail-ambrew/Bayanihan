using NUnit.Framework;
using UnityEngine;

/// <summary>The recipes of the greenery: every plant in its three versions, each lighter than the one before, within its size.</summary>
public class GreeneryPlantsTests
{
    [Test]
    public void Every_plant_has_three_versions_each_lighter_and_of_its_size([NUnit.Framework.Range(0, 38)] int kind)
    {
        Assert.AreEqual(39, GreeneryPlants.All.Length, "the range above covers them all");
        var plant = GreeneryPlants.All[kind];
        int last = int.MaxValue;
        for (int detail = 0; detail < 3; detail++)
        {
            var mesh = GreeneryPlants.Make(kind, detail);
            int triangles = mesh.triangles.Length / 3;
            Assert.Greater(triangles, 0, plant.name);
            Assert.LessOrEqual(triangles, new[] { 1600, 600, 300 }[detail], plant.name + " " + detail);
            Assert.LessOrEqual(triangles, last, plant.name + " " + detail);
            last = triangles;
            if (detail == 0 && plant.use != GreenUse.WallTop)
            {
                Assert.Greater(mesh.bounds.min.y, -0.1f, plant.name + " stands on the ground");
                Assert.That(mesh.bounds.max.y, Is.InRange(plant.height * 0.6f, plant.height * 1.35f), plant.name);
            }
            foreach (var n in mesh.normals) Assert.AreEqual(1f, n.magnitude, 0.01f, plant.name);
            Object.DestroyImmediate(mesh);
        }
    }
}
