using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using static GameplayTestHelpers;

/// <summary>
/// The performance budgets of Docs/ART_BIBLE.md, held where the players go: from beside every resident, looking six ways.
/// A run covers the presets of its own build target: High on a PC target, Medium and Low on a phone's.
/// </summary>
public class DrawBudgetTests
{
    static readonly (long triangles, long calls)[] Budget = { (200_000, 600), (800_000, 2_300), (2_000_000, 3_500) };      // Low, Medium, High

    [UnityTest, Timeout(300000)]
    public IEnumerator Mabuhay_stays_within_its_budgets_beside_every_resident()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        yield return LookAround();
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator Manila_stays_within_its_budgets_beside_every_resident()
    {
        yield return LoadGameplay();
        yield return LookAround();
    }

    /// <summary>The earthquake's street, while the ground shakes, with the three vehicles parked by the hall.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator The_earthquake_stays_within_its_budgets_beside_every_resident_in_the_aftershock()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        EarthquakeMissionTests.JumpTo(EarthquakeMissionTests.ShakesAt + 1f);
        yield return WaitUntil(() => Aftershock.Shaking, 4f, "the shaking");
        yield return WaitSeconds(4f);
        yield return LookAround();
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        Time.timeScale = 1f;
        GameplayQuality.Apply();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    static IEnumerator LookAround()
    {
        yield return WaitSeconds(2f);
        var cam = Camera.main;
        cam.GetComponent<CinemachineBrain>().enabled = false;
        var rt = cam.targetTexture = new RenderTexture(1600, 900, 24);
        Time.timeScale = 0f;
        var spots = Object.FindObjectsByType<Survivor>(FindObjectsSortMode.None).Select(s => s.transform.position).ToArray();
        Assert.IsNotEmpty(spots);

        bool pc = QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC";
        string over = "";
        foreach (int preset in pc ? new[] { 2 } : new[] { 1, 0 })
        {
            GameplayQuality.Apply(GameplayQuality.For(preset));
            long triangles = 0, calls = 0;
            foreach (var spot in spots)
                for (int yaw = 0; yaw < 360; yaw += 60)
                {
                    cam.transform.SetPositionAndRotation(new Vector3(spot.x, 2.4f, spot.z), Quaternion.Euler(8f, yaw, 0f));
                    for (int i = 0; i < 3; i++) yield return null;         // the plants, the LODs and the water catch up
                    using var t = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                    using var d = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                    for (int i = 0; i < 3; i++) yield return null;
                    triangles = Math.Max(triangles, t.LastValue);
                    calls = Math.Max(calls, d.LastValue);
                }
            string line = new[] { "Low", "Medium", "High" }[preset] + ": " + triangles + " triangles, " + calls + " draw calls at worst";
            Debug.Log("[budget] " + cam.gameObject.scene.name + " " + line);
            Assert.Greater(triangles, 0, "nothing was drawn");
            if (triangles > Budget[preset].triangles || calls > Budget[preset].calls) over += line + ". ";
        }
        cam.targetTexture = null;
        rt.Release();
        Assert.IsEmpty(over, "over budget");
    }
}
