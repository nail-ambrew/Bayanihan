using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>
/// Lights that waver, for people with photosensitive epilepsy: at most three peaks a second, steady with Reduce Motion, still
/// while paused. And two effects of the missions on land that went wrong: steam that could not be seen, debris that hung in the air.
/// </summary>
public class FlashingLightTests
{
    [SetUp]
    public void Begin()
    {
        GameSettings.ReduceMotion = false;
        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        GamePause.Clear();
        TouchInput.Reset();
        GameSettings.ReduceMotion = false;
        PlayerRescuer.StartAboardOverride = null;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    /// <summary>The most peaks there are in any one second.</summary>
    static int PeaksInASecond(List<(float at, float bright)> seen)
    {
        var peaks = new List<float>();
        for (int i = 1; i < seen.Count - 1; i++) if (seen[i].bright > seen[i - 1].bright && seen[i].bright >= seen[i + 1].bright) peaks.Add(seen[i].at);
        return peaks.Count == 0 ? 0 : peaks.Max(p => peaks.Count(q => q >= p && q < p + 1f));
    }

    static IEnumerator Watch(Light light, float seconds, List<(float at, float bright)> seen)
    {
        for (float end = Time.time + seconds; Time.time < end;) { yield return null; seen.Add((Time.time, light.intensity)); }
    }

    /// <summary>Watches a lit lamp: moving, with Reduce Motion, and paused.</summary>
    static IEnumerator IsNoFlash(Light light)
    {
        var seen = new List<(float at, float bright)>();
        yield return Watch(light, 4f, seen);
        Assert.Greater(seen.Count, 40, "too few frames to tell");
        Assert.LessOrEqual(PeaksInASecond(seen), FlashLimiter.MaxPerSecond, "peaks in one second");
        Assert.Greater(seen.Min(s => s.bright), seen.Max(s => s.bright) * 0.5f, "it never goes dark");
        Assert.Greater(seen.Max(s => s.bright) - seen.Min(s => s.bright), 0.1f, "but it does waver");

        GamePause.Pause();
        yield return null;
        float held = light.intensity;
        for (int i = 0; i < 10; i++) { yield return null; Assert.AreEqual(held, light.intensity, 1e-4f, "still while paused"); }
        GamePause.Resume();

        GameSettings.ReduceMotion = true;
        yield return null;
        seen.Clear();
        yield return Watch(light, 1f, seen);
        Assert.AreEqual(seen.Min(s => s.bright), seen.Max(s => s.bright), 1e-4f, "steady with Reduce Motion");
        Assert.Greater(seen[0].bright, 0f, "and still lit");
    }

    [Test]
    public void The_waver_has_three_peaks_a_second_at_most()
    {
        var seen = new List<(float at, float bright)>();
        for (int i = 0; i < 120 * 60; i++) seen.Add((i / 60f, FlashLimiter.Waver(i / 60f)));
        Assert.LessOrEqual(PeaksInASecond(seen), FlashLimiter.MaxPerSecond);
        Assert.That(seen.Min(s => s.bright), Is.InRange(0f, 0.2f));
        Assert.That(seen.Max(s => s.bright), Is.InRange(0.8f, 1f));
    }

    [UnityTest]
    public IEnumerator A_live_wire_wavers_and_does_not_flash()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        var zone = LiveWireZone.All.Find(z => z != null && z.IsLive);
        Assert.IsNotNull(zone, "Mabuhay has a live wire");
        yield return null;
        yield return IsNoFlash(zone.transform.Find("Glow").GetComponent<Light>());
    }

    [UnityTest]
    public IEnumerator The_menu_films_spark_light_wavers_and_does_not_flash()
    {
        var lamp = new GameObject("Spark light", typeof(Light), typeof(LightFlicker));
        yield return null;
        yield return IsNoFlash(lamp.GetComponent<Light>());
        Object.Destroy(lamp);
    }

    [UnityTest]
    public IEnumerator The_siren_stands_still_with_Reduce_Motion()
    {
        var siren = new GameObject("Siren").AddComponent<SirenLight>();
        siren.lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere).GetComponent<Renderer>();
        siren.SetOn(true);
        float Glow()
        {
            var block = new MaterialPropertyBlock();
            siren.lamp.GetPropertyBlock(block);
            return block.GetColor("_EmissionColor").r;
        }
        Quaternion from = siren.transform.rotation;
        yield return WaitSeconds(0.3f);
        Assert.Greater(Quaternion.Angle(from, siren.transform.rotation), 5f, "it turns");

        GameSettings.ReduceMotion = true;
        yield return null;
        yield return null;
        from = siren.transform.rotation;
        float glow = Glow();
        Assert.Greater(glow, 0f, "still lit");
        for (float end = Time.time + 0.4f; Time.time < end;) { yield return null; Assert.AreEqual(glow, Glow(), 1e-4f); }
        Assert.Less(Quaternion.Angle(from, siren.transform.rotation), 0.1f);
        Object.Destroy(siren.lamp.gameObject);
        Object.Destroy(siren.gameObject);
    }

    [UnityTest]
    public IEnumerator The_hot_tank_steams_where_it_can_be_seen()
    {
        yield return FireMissionTests.LoadFire();
        var tank = Object.FindFirstObjectByType<HotTank>();
        FootRescuer.Instance.Teleport(FireGround.Instance.units[0].JobAt + FireGround.Instance.units[0].transform.forward * 3f, 180f);
        yield return WaitSeconds(4f);
        var puffs = new ParticleSystem.Particle[300];
        int n = GameObject.Find("Quake Dust").GetComponent<ParticleSystem>().GetParticles(puffs);
        Assert.GreaterOrEqual(puffs.Take(n).Count(p => Vector3.ProjectOnPlane(p.position - tank.transform.position, Vector3.up).magnitude < 3f), 2, "puffs over the tank");
    }

    [UnityTest]
    public IEnumerator Debris_that_hits_somebody_ends_up_on_the_ground()
    {
        yield return FireMissionTests.LoadFire();
        var me = FootRescuer.Instance;
        var loose = Object.FindFirstObjectByType<LooseDebris>();
        Vector3 door = FireGround.Instance.units[0].JobAt + FireGround.Instance.units[0].transform.forward * 0.6f;
        me.Teleport(door, 180f);
        yield return WaitSeconds(0.3f);
        var over = loose.transform.Cast<Transform>().OrderBy(s => Vector3.ProjectOnPlane(s.position - me.transform.position, Vector3.up).magnitude).First();
        me.Teleport(new Vector3(over.position.x, me.transform.position.y, over.position.z), 0f);
        loose.Warn(over);
        yield return WaitUntil(() => LandMission.Instance.DebrisHits == 1, 4f, "it to hit them");
        yield return WaitSeconds(1.5f);
        var piece = loose.transform.parent.Cast<Transform>().Single(t => t.gameObject.activeSelf && loose.pieces.Any(p => t.name == p.name + "(Clone)"));
        Assert.Less(piece.position.y - me.transform.position.y, 0.6f, "it hangs in the air");
    }
}
