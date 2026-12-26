using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>The effects of Fire Mission 1: how much of them there is on Low, what they follow, and that they stay out of other missions.</summary>
public class FireEffectsTests
{
    int quality;

    [SetUp]
    public void Remember() => quality = GameSettings.Quality;

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        GameSettings.Quality = quality;
        GameplayQuality.Apply();
        GameSettings.ReduceMotion = false;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    static int Seen(string shader) => Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == shader);

    [UnityTest]
    public IEnumerator Low_shows_four_flames_and_no_shimmer_and_Reduce_Motion_takes_the_shimmer_away()
    {
        GameSettings.Quality = 0;
        GameplayQuality.Apply();
        yield return FireMissionTests.LoadFire();
        foreach (var u in FireGround.Instance.units) u.Ignite(1f);
        yield return WaitSeconds(1f);
        Assert.LessOrEqual(Seen("Bayanihan/Flame"), 4);
        Assert.Zero(Seen("Bayanihan/Shimmer"));
        GameSettings.Quality = 2;
        GameplayQuality.Apply();
        yield return WaitSeconds(1f);
        Assert.Greater(Seen("Bayanihan/Flame"), 4, "every opening burns on High");
        GameSettings.ReduceMotion = true;
        yield return WaitSeconds(0.2f);
        Assert.Zero(Seen("Bayanihan/Shimmer"));
        Assert.Greater(Seen("Bayanihan/Flame"), 4, "the fire itself stays");
    }

    [UnityTest]
    public IEnumerator Water_leaves_a_puddle_and_the_smoke_thins_once_the_fire_is_out()
    {
        yield return FireMissionTests.LoadFire();
        var air = FireAtmosphere.Instance;
        Assert.IsNotNull(air.wet, "FireStaging gives the atmosphere its wet material");
        float blaze = air.Blaze;
        Assert.Greater(blaze, 0.5f);
        Vector3 road = FootRescuer.Instance.transform.position + FootRescuer.Instance.transform.forward * 2f + Vector3.up;
        Assert.IsTrue(Physics.Raycast(road, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
        for (int i = 0; i < 10; i++) { WetGround.At(hit.point, hit.normal, 0.05f); WetGround.Mist(hit.point, Vector3.down * 4f); yield return null; }
        Assert.AreEqual(1, WetGround.Wet, "one place, one puddle");
        Assert.AreEqual(1, Seen("Bayanihan/WetPatch"));
        foreach (var u in FireGround.Instance.units) u.Douse(60f);
        foreach (var u in FireGround.Instance.units) u.Douse(60f);
        yield return WaitSeconds(3f);
        Assert.Less(air.Blaze, blaze - 0.15f);
    }

    [UnityTest]
    public IEnumerator The_earthquake_gets_none_of_it()
    {
        yield return LoadEarthquake();
        WetGround.At(Vector3.zero, Vector3.up, 1f);
        WetGround.Mist(Vector3.zero, Vector3.down);
        yield return null;
        Assert.IsNull(Object.FindFirstObjectByType<WetGround>());
        Assert.IsNull(Object.FindFirstObjectByType<FireAir>());
    }

    static IEnumerator LoadEarthquake()
    {
        Application.runInBackground = true;
        MapChoice.Select(MapChoice.QuakeId);
        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MapChoice.QuakeScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        yield return null;
    }
}
