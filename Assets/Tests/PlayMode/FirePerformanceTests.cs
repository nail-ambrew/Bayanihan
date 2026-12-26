using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>
/// The performance budgets of Docs/ART_BIBLE.md at the worst moment of Fire Mission 1: every home alight, both vehicles by the row,
/// the crowd there and the hose running, from the street and from every room. As in <see cref="DrawBudgetTests"/>, a run covers the
/// presets of its own build target: High on a PC target, Medium and Low on a phone's.
/// </summary>
public class FirePerformanceTests
{
    static readonly (long triangles, long calls)[] Budget = { (200_000, 600), (800_000, 2_300), (2_000_000, 3_500) };      // Low, Medium, High

    static FireGround Fire => FireGround.Instance;

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        TouchInput.Reset();
        Time.timeScale = 1f;
        GameplayQuality.Apply();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    [UnityTest, Timeout(900000)]
    public IEnumerator The_fire_stays_within_its_budgets_with_every_home_alight()
    {
        yield return FireMissionTests.LoadFire(RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar);
        yield return AtItsWorst();

        var cam = Camera.main;
        cam.GetComponent<CinemachineBrain>().enabled = false;
        var rt = cam.targetTexture = new RenderTexture(1600, 900, 24);
        // On the street at the height of the usual camera, in the rooms as low as somebody under the smoke.
        var spots = new List<(string name, Vector3 at)>();
        foreach (var c in LandCase.All) if (Fire.RoomAt(c.transform.position) == null) spots.Add((c.id, c.transform.position + Vector3.up * 3.2f));
        foreach (var name in new[] { "Best_Parking", "Place_Hall", "Start" }) spots.Add((name, GameObject.Find("Quake Places/" + name).transform.position + Vector3.up * 3.4f));
        foreach (var u in Fire.units)
            foreach (var r in u.rooms) { Vector3 p = r.area.center; p.y = 0.9f; spots.Add((u.title + ", " + r.name, u.transform.TransformPoint(p))); }

        bool pc = QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC";
        string over = "";
        foreach (int preset in pc ? new[] { 2 } : new[] { 1, 0 })
        {
            GameplayQuality.Apply(GameplayQuality.For(preset));
            long triangles = 0, calls = 0;
            string most = "", busiest = "";
            foreach (var (name, at) in spots)
            {
                // What hangs in the air follows the camera: it gets a moment to come. Nothing is put out meanwhile.
                cam.transform.SetPositionAndRotation(at, Quaternion.identity);
                Time.timeScale = 1f;
                foreach (var u in Fire.units) u.Ignite(1f);
                yield return WaitSeconds(0.8f);
                Assert.IsTrue(Fire.units.All(u => u.Burning), "every home burns");
                Time.timeScale = 0f;
                for (int yaw = 0; yaw < 360; yaw += 60)
                {
                    cam.transform.rotation = Quaternion.Euler(8f, yaw, 0f);
                    for (int i = 0; i < 3; i++) yield return null;
                    using var t = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                    using var d = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                    for (int i = 0; i < 3; i++) yield return null;
                    if (t.LastValue > triangles) { triangles = t.LastValue; most = name + " looking " + yaw; }
                    if (d.LastValue > calls) { calls = d.LastValue; busiest = name + " looking " + yaw; }
                }
            }
            string line = new[] { "Low", "Medium", "High" }[preset] + ": " + triangles + " triangles (" + most + "), " + calls + " draw calls (" + busiest + ") at worst";
            Debug.Log("[budget] MabuhayFire " + line);
            Assert.Greater(triangles, 0, "nothing was drawn");
            if (triangles > Budget[preset].triangles || calls > Budget[preset].calls) over += line + ". ";
        }
        cam.targetTexture = null;
        rt.Release();
        Assert.IsEmpty(over, "over budget");
    }

    /// <summary>The truck at the hydrant and the ambulance by the row, everything alight, and the partner on the hose.</summary>
    static IEnumerator AtItsWorst()
    {
        var me = FootRescuer.Instance;
        var row = Fire.units[0].transform;
        var park = GameObject.Find("Quake Places/Best_Parking").transform;
        var truck = QuakeBot.Vehicle(VehicleKind.FireTruck);
        EarthquakeMissionTests.Put(truck, park.position, park.forward);
        EarthquakeMissionTests.Put(QuakeBot.Vehicle(VehicleKind.Ambulance), row.TransformPoint(new Vector3(-11f, 0f, 4f)), row.right);
        yield return WaitSeconds(0.3f);
        truck.Hose.Connect();                               // the water must not run out while it is measured
        me.Teleport(truck.RearPoint, 0f);
        yield return WaitSeconds(0.3f);
        var bot = new QuakeBot();
        yield return bot.Do("take the nozzle", () => HandLine.InHand);
        me.Teleport(Fire.units[0].JobAt + row.forward * 4f, row.eulerAngles.y + 180f);
        yield return bot.Do("give your partner the nozzle", () => HandLine.Instance.Held == HandLine.Hands.Partner);
        foreach (var u in Fire.units) u.Ignite(1f);
        yield return WaitSeconds(4f);                       // the smoke fills the rooms, the partner is at his post
        Assert.IsTrue(HandLine.Instance.IsSpraying, "the hose runs\n" + string.Join("\n", QuakeBot.Transcript));
    }
}
