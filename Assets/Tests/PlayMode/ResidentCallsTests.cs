using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;
using static MabuhayTestHelpers;

/// <summary>
/// A resident calls out once, in their own voice, the moment the crew spots them, with the line as a subtitle when
/// Subtitles is on (ResidentCalls). The kids and the elders have no voice yet and stay silent.
/// </summary>
public class ResidentCallsTests
{
    bool subtitlesWere;

    [UnitySetUp]
    public IEnumerator Load()
    {
        subtitlesWere = GameSettings.Subtitles;
        GameSettings.Subtitles = true;
        yield return LoadMabuhay();
        Assert.IsNotNull(ResidentCalls.Instance, "nobody is listening for residents being spotted");
        yield return Quiet();
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        GameSettings.Subtitles = subtitlesWere;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    /// <summary>Waits until whoever was spotted from the start has had their say.</summary>
    static IEnumerator Quiet()
    {
        float until = Time.unscaledTime + 30f;
        yield return null;
        while ((ResidentCalls.Instance.Speaking != null || CutsceneHold.Active) && Time.unscaledTime < until) yield return null;
        yield return WaitSeconds(0.5f);     // and anyone queued behind them
        while (ResidentCalls.Instance.Speaking != null && Time.unscaledTime < until) yield return null;
        Assert.IsNull(ResidentCalls.Instance.Speaking, "the residents spotted from the start are still calling after 30 s");
    }

    /// <summary>A resident not yet spotted.</summary>
    static Survivor Unspotted(params string[] ids)
    {
        foreach (var id in ids)
        {
            var s = Resident(id);
            if (s != null && !s.Discovered) return s;
        }
        Assert.Inconclusive("everyone asked for (" + string.Join(", ", ids) + ") was spotted from the start");
        return null;
    }

    [UnityTest]
    public IEnumerator An_adult_spotted_calls_out_with_a_subtitle_once()
    {
        var s = Unspotted("lito", "rosa", "celia", "ben");
        s.Discovered = true;
        yield return null;
        yield return null;

        var calls = ResidentCalls.Instance;
        Assert.AreEqual(s.DisplayName, calls.Speaking, "the resident spotted does not call out");
        Assert.IsNotNull(calls.SubtitleShown, "Subtitles is on, but the call has none");
        StringAssert.StartsWith(s.DisplayName.Split(' ')[0] + ":", calls.SubtitleShown, "the subtitle says who is calling");

        // Done, and not again: they are heard once.
        yield return Quiet();
        Assert.IsNull(calls.SubtitleShown, "the subtitle is left up after the call");
        s.Discovered = true;
        yield return WaitSeconds(0.3f);
        Assert.IsNull(calls.Speaking, s.DisplayName + " called out a second time");
    }

    [UnityTest]
    public IEnumerator A_resident_card_keeps_clear_of_the_subtitle()
    {
        var s = Unspotted("lito", "rosa", "celia", "ben");
        // Right in front of the camera, and kept in sight: the lookout no longer decides who is seen.
        Object.FindFirstObjectByType<BoatTools>().enabled = false;
        foreach (var other in Survivor.All) other.InView = false;
        s.transform.position = Camera.main.transform.position + Camera.main.transform.forward * 12f;
        s.InView = s.Discovered = true;
        yield return null;
        yield return null;
        var card = GameObject.Find("GameHud/SafeArea/Markers/ResidentCard");
        Assert.IsNotNull(card, "a resident in front of the camera has no card");
        var subtitle = GameObject.Find("ResidentCallSubtitles/SafeArea/Subtitle").transform;
        var home = subtitle.position;                   // it outlives the scene
        subtitle.position = ((RectTransform)card.transform).TransformPoint(((RectTransform)card.transform).rect.center);
        yield return null;
        yield return null;
        var written = OnScreen(subtitle);
        subtitle.position = home;
        Assert.IsNotNull(ResidentCalls.Instance.SubtitleShown, "the subtitle went before the card could be checked");
        Assert.IsTrue(card.activeInHierarchy, "the card went");
        Assert.IsFalse(OnScreen(card.transform).Overlaps(written), "the subtitle covers the card");
    }

    static Rect OnScreen(Transform t)
    {
        var c = new Vector3[4];
        ((RectTransform)t).GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    [UnityTest]
    public IEnumerator A_teen_is_voiced_too()
    {
        var s = Unspotted("jun", "tessa");
        s.Discovered = true;
        yield return null;
        yield return null;
        Assert.AreEqual(s.DisplayName, ResidentCalls.Instance.Speaking);
    }

    [UnityTest]
    public IEnumerator Kids_and_elders_stay_silent()
    {
        foreach (var id in new[] { "joy", "migo", "nena", "ador" })
        {
            var s = Resident(id);
            if (s == null || s.Discovered) continue;
            s.Discovered = true;
            yield return WaitSeconds(0.2f);
            Assert.IsNull(ResidentCalls.Instance.Speaking, s.DisplayName + " has no voice of their age yet but called out");
            Assert.IsNull(ResidentCalls.Instance.SubtitleShown);
        }
    }

    [UnityTest]
    public IEnumerator With_Subtitles_off_the_call_is_heard_but_not_written()
    {
        GameSettings.Subtitles = false;
        var s = Unspotted("rosa", "lito", "celia", "ben");
        s.Discovered = true;
        yield return null;
        yield return null;
        Assert.AreEqual(s.DisplayName, ResidentCalls.Instance.Speaking);
        Assert.IsNull(ResidentCalls.Instance.SubtitleShown, "Subtitles is off, but the call is written on screen");
    }

    [UnityTest]
    public IEnumerator Nobody_calls_while_the_game_is_paused()
    {
        var s = Unspotted("celia", "rosa", "lito", "ben");
        Time.timeScale = 0f;
        s.Discovered = true;
        yield return null;
        yield return null;
        Assert.IsNull(ResidentCalls.Instance.Speaking, "a call played over the pause menu");

        Time.timeScale = 1f;
        yield return null;
        yield return null;
        Assert.AreEqual(s.DisplayName, ResidentCalls.Instance.Speaking, "the call is not heard once the game goes on");
    }
}
