using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Sound files a phone can hold in memory, and warnings loud enough to be heard.</summary>
public class SoundSettingsTests
{
    [TestCase("Assets/Audio/Weather/Rain Loop.mp3")]
    [TestCase("Assets/Audio/Weather/Wind Loop.mp3")]
    public void The_long_weather_loops_are_streamed_in_mono(string path)
    {
        var import = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.AreEqual(AudioClipLoadType.Streaming, import.defaultSampleSettings.loadType, "unpacked, the rain alone takes 149 MB");
        Assert.IsTrue(import.forceToMono);
    }

    [Test]
    public void The_creak_that_warns_of_a_falling_wall_can_be_heard()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Cutscenes/Intro/Audio/Sfx_Creak.wav");
        clip.LoadAudioData();
        var samples = new float[clip.samples * clip.channels];
        Assert.IsTrue(clip.GetData(samples, 0));
        Assert.That(samples.Max(Mathf.Abs), Is.InRange(0.4f, 0.99f), "as loud as the other sounds, and not clipped");
    }
}
