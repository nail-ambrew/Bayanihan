using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

/// <summary>The COLOR setting changes the scene's own picture and leaves the missions' filters over it alone.</summary>
public class ColorGradeTests
{
    GameObject made;

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        ColorGrade.Override = null;
        if (made != null) Object.Destroy(made);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Changing_the_colours_leaves_the_fire_and_earthquake_filters_alone()
    {
        made = new GameObject("Filters");
        new GameObject("Fire").AddComponent<FireFilter>().transform.SetParent(made.transform, false);
        new GameObject("Quake").AddComponent<QuakeFilter>().transform.SetParent(made.transform, false);
        yield return null;
        var filters = made.GetComponentsInChildren<Volume>();
        Assert.GreaterOrEqual(filters.Length, 6, "both filters are up");
        string Read() => string.Join(" ", filters.Select(v => v.profile.TryGet<ColorAdjustments>(out var c)
            ? v.name + " " + c.saturation.value + " " + c.contrast.value + " " + c.postExposure.value : v.name));
        string before = Read();

        var own = new GameObject("The scene's own").AddComponent<Volume>();
        own.transform.SetParent(made.transform, false);
        own.isGlobal = true;
        own.profile.Add<ColorAdjustments>();
        ColorGrade.Override = 1;        // VIBRANT, without saving it
        ColorGrade.ApplyToScene();

        Assert.IsTrue(own.profile.TryGet<ColorAdjustments>(out var colour));
        Assert.Greater(colour.saturation.value, 20f, "the scene's own picture changes");
        Assert.AreEqual(before, Read(), "the filters do not");
    }
}
