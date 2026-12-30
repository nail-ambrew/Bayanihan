using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The sounds of an earthquake mission, by what makes them.</summary>
public enum QuakeSound
{
    Step, Thud, EngineAmbulance, EngineTruck, EngineTractor, Siren, Hose, Fire, Steam, Hydraulic,
    Rumble, Foreshock, Debris, Trickle, Spark, Wind, Birds, Collapse, Creak, Dogs, PowerOut,
    BlockIn, Slip, KnockWood, KnockMetal, KnockConcrete,
    // the fire missions
    FireFar, Crackle, RoofSheet, Bucket, Whistle, Crowd, Cough, MaskBreath, Crowbar, DoorGives, TankHiss, Crying
}

/// <summary>
/// Plays the mission's sounds through the SFX group of the mixer. The clips are on the component, which the scene builder
/// fills, so only this scene loads them. Without it (a test scene) everything is silent and nothing breaks.
/// </summary>
public class QuakeSounds : MonoBehaviour
{
    [Serializable]
    public class Entry { public QuakeSound sound; public AudioClip[] clips; }

    public List<Entry> entries = new List<Entry>();

    static QuakeSounds instance;
    readonly AudioSource[] shots = new AudioSource[8];
    AudioSource wind, steps;

    void OnEnable() => instance = this;
    void OnDisable() { if (instance == this) instance = null; }

    void Awake()
    {
        for (int i = 0; i < shots.Length; i++) shots[i] = Source("Shot " + i, transform);
        steps = Source("Steps", transform);
    }

    void Start()
    {
        CutsceneAudio.ApplyVolumes();           // every source here follows the sliders through the mixer only
        wind = Loop(QuakeSound.Wind, transform);
        if (wind == null) return;
        wind.spatialBlend = 0f;
        Set(wind, 0.10f, 1f);
    }

    /// <summary>The wind drops while the crew listens for an answer.</summary>
    public static void Hush(bool on) { if (instance != null) Set(instance.wind, on ? 0.015f : 0.10f, 1f); }

    static AudioSource Source(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 4f;
        s.maxDistance = 60f;
        s.dopplerLevel = 0f;
        s.outputAudioMixerGroup = CutsceneAudio.Group(CutsceneAudio.Bus.Sfx);
        return s;
    }

    AudioClip Clip(QuakeSound sound)
    {
        foreach (var e in entries)
            if (e.sound == sound && e.clips != null && e.clips.Length > 0) return e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
        return null;
    }

    /// <summary>Plays it once, at a place in the world.</summary>
    public static void At(QuakeSound sound, Vector3 at, float volume, float reach = 60f)
    {
        if (instance == null) return;
        var clip = instance.Clip(sound);
        if (clip == null) return;
        // Steps come several a second: on a source of their own they never cut a long sound short.
        var s = sound == QuakeSound.Step ? instance.steps : instance.FreeShot();
        s.transform.position = at;
        s.maxDistance = reach;
        s.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        s.clip = clip;
        s.volume = volume;
        s.Play();
    }

    /// <summary>A source with nothing to play, or the one that is nearest its end.</summary>
    AudioSource FreeShot()
    {
        AudioSource best = null;
        float least = float.MaxValue;
        foreach (var s in shots)
        {
            if (!s.isPlaying) return s;
            float left = (s.clip.length - s.time) / s.pitch;
            if (left < least) { least = left; best = s; }
        }
        return best;
    }

    /// <summary>A source that loops this sound on <paramref name="on"/>, silent until <see cref="Set"/>. Null if there is no clip.</summary>
    public static AudioSource Loop(QuakeSound sound, Transform on)
    {
        var clip = instance != null ? instance.Clip(sound) : null;
        if (clip == null) return null;
        var s = Source(sound.ToString(), on);
        s.clip = clip;
        s.loop = true;
        s.volume = 0f;
        return s;
    }

    /// <summary>Volume and pitch of a loop. It only plays while it can be heard.</summary>
    public static void Set(AudioSource loop, float volume, float pitch)
    {
        if (loop == null) return;
        loop.volume = volume;
        loop.pitch = pitch;
        if (volume > 0.001f && !loop.isPlaying) loop.Play();
        else if (volume <= 0.001f && loop.isPlaying) loop.Stop();
    }
}
