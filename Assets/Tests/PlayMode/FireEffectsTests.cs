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
        yield return WaitSeconds(0.7f);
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
    public IEnumerator A_home_shows_soot_when_it_catches_and_loses_its_washing_when_it_burns_down()
    {
        yield return FireMissionTests.LoadFire();
        var east = FireGround.Instance.units[1];
        Assert.Zero(east.Char);
        east.Ignite(0.45f);
        Assert.GreaterOrEqual(east.Char, 0.2f);
        Assert.IsFalse(east.Lost);
        var front = east.transform.parent.Find("Row front").GetComponent<MeshFilter>();
        int Hung() => front.sharedMesh.vertices.Count(p => p.y > 1.5f && p.z > 0.5f);
        Assert.Greater(Hung(), 0);
        east.FallIn();
        Assert.Zero(Hung());
    }

    [UnityTest]
    public IEnumerator Rooms_can_be_read_while_people_may_be_in_them()
    {
        GameSettings.Quality = 0;
        GameplayQuality.Apply();
        yield return FireMissionTests.LoadFire();
        var middle = FireGround.Instance.units[0];
        var me = FootRescuer.Instance;
        Vector3 street = me.transform.position;
        middle.Douse(20f);
        var eyes = GameObject.Find("Eyes used to the dark").GetComponent<UnityEngine.Rendering.Volume>();
        Assert.Zero(eyes.weight);
        me.Teleport(middle.transform.TransformPoint(new Vector3(-0.7f, 0f, -1.2f)), 0f);
        yield return WaitSeconds(2f);
        Assert.IsNotNull(FireGround.Instance.Room);
        Assert.AreEqual(1f, eyes.weight, 0.01f, "on Low too");
        me.Teleport(street, 0f);
        yield return WaitSeconds(2f);
        Assert.Zero(eyes.weight, "daylight again in the street");

        float Lit()
        {
            var block = new MaterialPropertyBlock();
            middle.inside[0].GetPropertyBlock(block);
            return block.GetColor("_BaseColor").r;
        }
        float before = Lit();
        middle.FallIn();
        Assert.Less(Lit(), before * 0.5f, "black only once the roof is down");
    }

    [Test]
    public void The_trucks_jet_is_as_it_was()
    {
        var jet = new WaterJet(18);
        var line = GameObject.Find("Water jet").GetComponent<LineRenderer>();
        Assert.AreEqual(0.10f, line.widthCurve.Evaluate(0f), 1e-4f);
        Assert.AreEqual(0.55f, line.widthCurve.Evaluate(1f), 1e-4f);
        Assert.AreEqual(0.25f, line.endColor.a, 0.01f);
        jet.Destroy();
    }

    [UnityTest]
    public IEnumerator The_ring_round_the_live_wire_lies_on_the_ground()
    {
        yield return FireMissionTests.LoadFire();
        var disc = LiveWireZone.All.First(z => z.onLand).transform.Find("Danger disc");
        var mesh = disc.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(2, mesh.subMeshCount, "the fill and its edge");
        foreach (var p in mesh.vertices)
        {
            Vector3 at = disc.TransformPoint(p);
            if (Physics.Raycast(at + Vector3.up, Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f && hit.point.y < at.y + 0.6f)
                Assert.That(at.y - hit.point.y, Is.InRange(0.02f, 0.6f), "at " + at);
        }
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
