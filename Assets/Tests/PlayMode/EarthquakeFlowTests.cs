using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Button = UnityEngine.UI.Button;
using static GameplayTestHelpers;

/// <summary>From picking Earthquake Mission 1 to its scene, and back to the flood: PLAY remembers which mission was picked.</summary>
public class EarthquakeFlowTests
{
    [UnitySetUp]
    public IEnumerator Start_clean()
    {
        Application.runInBackground = true;
        Time.timeScale = 1f;
        MapChoice.Reset();
        LoadoutState.Clear();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        // The flood's film has just begun when the last test ends.
        IntroFlow.Disarm();
        CutsceneHold.Release();
        ScreenFade.Clear();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    /// <summary>What picking a mission card and NEXT does, without the menu's film.</summary>
    static IEnumerator Pick(string category, int mission)
    {
        UiKit.EnsureEventSystem();
        var safe = UiKit.NewCanvas("PlaySelectionTest", 0, out var canvas);
        var selection = PlaySelection.Open(safe, () => { });
        yield return null;
        void Tap(string name) => canvas.GetComponentsInChildren<RectTransform>(true).Last(r => r.name == name).GetComponentInChildren<Button>().onClick.Invoke();
        Tap("Button_NEXT");
        yield return null;
        Tap("Card_" + category);
        yield return null;
        Tap("Button_NEXT");
        yield return null;
        Tap("Card_MISSION " + mission);
        yield return null;
        Assert.AreEqual("Mission", selection.Current);
        Tap("Button_NEXT");
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneFlow.Loadout && !SceneFlow.IsLoading, 20f, "the loadout");
        yield return null;
    }

    static string[] Cards() => Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Select(t => t.text).ToArray();

    [UnityTest]
    public IEnumerator Earthquake_then_flood_each_get_their_own_loadout()
    {
        yield return Pick("EARTHQUAKE", 1);
        Assert.IsTrue(MissionDefinition.Current.onLand);
        foreach (var item in new[] { "Stretcher", "Wedge", "Wrench", "Radio", "Flashlight" }) CollectionAssert.Contains(Cards(), item);
        foreach (var item in new[] { "Floatie", "Raincoat", "Rope" }) CollectionAssert.DoesNotContain(Cards(), item);
        Assert.IsNull(GameObject.Find("Map_" + MapChoice.MabuhayId), "it has one map, so there is no map to pick");

        yield return Pick("FLOOD", 1);
        Assert.IsFalse(MissionDefinition.Current.onLand);
        Assert.AreEqual(MapChoice.MabuhayId, MapChoice.Selected.id);
        CollectionAssert.DoesNotContain(Cards(), "Stretcher");
        CollectionAssert.Contains(Cards(), "Raincoat");
        Assert.IsNotNull(GameObject.Find("Map_" + MapChoice.ManilaId));
    }

    [UnityTest]
    public IEnumerator Fire_gets_its_five_items_and_the_earthquake_keeps_its_six()
    {
        yield return Pick("FIRE", 1);
        Assert.AreEqual(MapChoice.FireId, MapChoice.Selected.id);
        Assert.IsTrue(MissionDefinition.Current.onLand);
        foreach (var item in new[] { "Mask", "Crowbar", "Radio", "Flashlight" }) CollectionAssert.Contains(Cards(), item);
        foreach (var item in new[] { "Stretcher", "Wedge", "Wrench", "Floatie", "Rope" }) CollectionAssert.DoesNotContain(Cards(), item);

        yield return Pick("EARTHQUAKE", 1);
        foreach (var item in new[] { "Mask", "Crowbar" }) CollectionAssert.DoesNotContain(Cards(), item);
        CollectionAssert.Contains(Cards(), "Stretcher");
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Launch_opens_the_street_and_the_flood_still_opens_the_flood()
    {
        yield return Pick("EARTHQUAKE", 1);
        yield return Launch(MapChoice.QuakeScene);
        Assert.IsNotNull(FootRescuer.Instance);
        Assert.AreEqual(4, LoadoutState.Selected.Count);
        Assert.AreEqual(1080f, RescueManager.Instance.timeLimit);
        Assert.IsNull(IntroCutscene.Current, "the flood's film does not play here");

        // Trying again starts it again from nothing.
        var first = RescueManager.Instance;
        yield return WaitSeconds(1.5f);
        SceneFlow.Reload();
        yield return WaitUntil(() => RescueManager.Instance != null && RescueManager.Instance != first && !SceneFlow.IsLoading, 60f, "the mission to start again");
        Assert.AreEqual(MapChoice.QuakeScene, SceneManager.GetActiveScene().name);
        Assert.Less(RescueManager.Instance.Elapsed, 1.5f);
        Assert.IsFalse(Aftershock.IsOver);

        yield return Pick("FLOOD", 1);
        yield return Launch(MapChoice.MabuhayScene);
        Assert.IsNotNull(Object.FindFirstObjectByType<SimpleBoat>());
        Assert.IsNull(LandMission.Instance);
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Launch_opens_the_fire()
    {
        yield return Pick("FIRE", 1);
        yield return Launch(MapChoice.FireScene);
        Assert.IsNotNull(FootRescuer.Instance);
        Assert.AreEqual(4, LoadoutState.Selected.Count);
        Assert.AreEqual(480f, RescueManager.Instance.timeLimit);
        Assert.IsNull(IntroCutscene.Current, "the flood's film does not play here");
    }

    static IEnumerator Launch(string scene)
    {
        foreach (var name in new[] { "Button_RECOMMENDED_PACK", "Button_LAUNCH" })
        {
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Last(b => b.name == name).onClick.Invoke();
            yield return null;
        }
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == scene && !SceneFlow.IsLoading, 60f, scene);
        yield return null;
    }
}
