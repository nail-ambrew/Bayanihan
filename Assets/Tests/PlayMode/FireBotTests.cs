using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>Fire Mission 1 from the station to the report, by <see cref="FireBot"/>.</summary>
public class FireBotTests
{
    [UnitySetUp]
    public IEnumerator Load() => FireMissionTests.LoadFire(RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar);

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        TouchInput.Reset();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    [UnityTest]
    [Explicit("Plays the whole mission in real time, up to nine minutes: run it by name, alone, with the Game view showing.")]
    [Timeout(900000)]
    public IEnumerator The_bot_saves_all_ten_with_45_seconds_to_spare()
    {
        string folder = Path.Combine(Application.dataPath, "..", "Temp", "FireBot");
        Directory.CreateDirectory(folder);
        var bot = new FireBot { onLog = l => Debug.Log("[fire] " + l), onMoment = name => Shot(folder, name) };
        try { yield return bot.PlayMission(); }
        finally { bot.Stop(); File.WriteAllLines(Path.Combine(folder, "log.txt"), QuakeBot.Transcript); }
        var m = RescueManager.Instance;
        string log = string.Join("\n", QuakeBot.Transcript);
        Assert.AreEqual(10, m.Evacuated, log);
        Assert.LessOrEqual(m.Roster.Records.Max(r => r.registeredAt), m.timeLimit - 45f, log);

        yield return WaitUntil(() => m.ReportVisible, 45f, "the report\n" + log);
        log += "\n" + m.Report;
        var safety = m.Safety();
        Debug.Log("[fire] hit by falling pieces: " + safety.DebrisHits + "\n" + m.Report);
        // A falling piece is luck, and the bot does not look up: it is logged. The rest would be the bot's own doing.
        Assert.AreEqual(0, safety.Shocks, "shocks\n" + log);
        Assert.AreEqual(0, safety.VehicleStrikes, "hard knocks with a vehicle\n" + log);
        Assert.AreEqual(safety.DebrisHits, safety.Incidents, "marks against a clean run\n" + log);
        Assert.IsTrue(FireGround.Instance.HydrantUsed, log);
        Assert.AreEqual(3, FireGround.Instance.Saved, "homes saved\n" + log);
    }

    static IEnumerator Shot(string folder, string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null;
        yield return null;
    }
}
