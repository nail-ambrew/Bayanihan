using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>The sliders reach the mixer, long sounds are heard to their end, thunder does not pile up, and nothing drones on under the report.</summary>
public class SoundTests
{
    float music, sfx;

    [SetUp]
    public void Remember() { music = GameSettings.MusicVolume; sfx = GameSettings.SfxVolume; }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        GameSettings.MusicVolume = music;
        GameSettings.SfxVolume = sfx;
        GameplayQuality.Apply();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    static float Level(string group)
    {
        Assert.IsTrue(CutsceneAssets.Current.mixer.GetFloat(group, out float db), group + " is not exposed");
        return db;
    }

    static AudioSource[] Sources => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);

    [UnityTest]
    public IEnumerator The_volume_sliders_reach_the_mixer_at_once_also_while_paused()
    {
        Time.timeScale = 0f;
        GameSettings.SfxVolume = 0.5f;
        GameSettings.MusicVolume = 0.25f;
        yield return null;
        Assert.AreEqual(-6.02f, Level(CutsceneAudio.SfxParam), 0.05f);
        Assert.AreEqual(-12.04f, Level(CutsceneAudio.MusicParam), 0.05f);
        GameSettings.SfxVolume = 0f;
        yield return null;
        Assert.AreEqual(-80f, Level(CutsceneAudio.SfxParam), 0.05f, "no sound effects at all");
    }

    [UnityTest]
    public IEnumerator Steps_never_cut_a_long_sound_short()
    {
        var rumble = AudioClip.Create("Rumble", 44100 * 12, 1, 44100, false);
        var step = AudioClip.Create("Step", 8000, 1, 44100, false);
        var sounds = new GameObject("Quake Sounds").AddComponent<QuakeSounds>();
        sounds.entries.Add(new QuakeSounds.Entry { sound = QuakeSound.Rumble, clips = new[] { rumble } });
        sounds.entries.Add(new QuakeSounds.Entry { sound = QuakeSound.Step, clips = new[] { step } });
        yield return null;
        QuakeSounds.At(QuakeSound.Rumble, Vector3.zero, 1f, 200f);
        for (int i = 0; i < 20; i++) QuakeSounds.At(QuakeSound.Step, Vector3.zero, 0.35f);
        yield return null;
        bool there = sounds.GetComponentsInChildren<AudioSource>().Any(s => s.clip == rumble);
        Object.Destroy(sounds.gameObject);
        Assert.IsTrue(there, "a step took the rumble's place");
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Nothing_drones_on_under_the_report()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio);
        LandMission.Vehicle(VehicleKind.FireTruck).Enter(FootRescuer.Instance);
        yield return null;
        yield return null;
        AudioSource[] Loops() => Sources.Where(s => s.loop && s.volume > 0f && s.clip != null &&
            (s.clip.name.StartsWith("Engine_") || s.clip.name.StartsWith("Siren_") || s.clip.name == "Fire_Crackle")).ToArray();
        Assert.GreaterOrEqual(Loops().Length, 3, "engine, siren and the kitchen fire are heard before the end");
        SetTimeLeft(0f);
        yield return WaitUntil(() => Time.timeScale == 0f, 30f, "the report");
        yield return null;
        CollectionAssert.IsEmpty(Loops().Select(s => s.clip.name));
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Thunder_is_short_and_never_more_than_two_claps_at_once()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        var weather = Object.FindFirstObjectByType<TyphoonWeather>();
        weather.autoLightning = false;
        for (int i = 0; i < 5; i++) weather.StrikeNow(0f);
        yield return WaitSeconds(1.5f);         // the flickers come first
        var claps = weather.GetComponents<AudioSource>().Where(s => s.clip != null && !s.loop).ToArray();
        Assert.That(claps.Length, Is.InRange(1, 2));
        foreach (var s in claps) Assert.Less(s.clip.length, 10f, s.clip.name);
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator The_flash_fades_while_paused_and_Low_has_less_rain()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        var weather = Object.FindFirstObjectByType<TyphoonWeather>();
        weather.autoLightning = false;
        typeof(TyphoonWeather).GetField("flash", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(weather, 1f);
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.AreEqual(0f, weather.Flash, 0.001f, "the pause froze the flash");

        var rain = weather.transform.Find("Rain").GetComponent<ParticleSystem>();
        GameplayQuality.Apply(GameplayQuality.High);
        yield return null;
        float high = rain.emission.rateOverTime.constant;
        GameplayQuality.Apply(GameplayQuality.Low);
        yield return null;
        Assert.Greater(high, 0f);
        Assert.AreEqual(high * Mathf.Lerp(0.3f, 1f, GameplayQuality.Low.foliageDensity), rain.emission.rateOverTime.constant, 1f);
    }
}
