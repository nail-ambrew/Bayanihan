using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the fire sounds like as a whole: the far roar that grows with what burns, the crowd, the breath in the Maskara, a child who
/// cries, and burnt roofs that creak. Indoors everything from outside is muffled. One in the scene, beside the
/// <see cref="FireGround"/>. Four loops at most (the hot tank hisses by itself), and each plays only while the player is in reach of it.
/// </summary>
public class FireSoundscape : MonoBehaviour
{
    /// <summary>The child who lost her family in the street, and the one who hides at home.</summary>
    const string Lost = "lyka", Hides = "bimbo";
    /// <summary>How much of a sound gets through, outdoors and through a wall (Hz).</summary>
    const float Open = 22000f, Walled = 900f;

    AudioSource roar, crowd, mask, cry;
    CrowdLine line;
    LandCase lost, hides;
    readonly HashSet<LandCase> told = new HashSet<LandCase>();
    readonly List<(AudioSource source, AudioLowPassFilter filter)> muffled = new List<(AudioSource, AudioLowPassFilter)>();
    FireUnit home;
    float shut, nextCreakAt;
    int turnedBack;
    bool mustCough;

    void Start()
    {
        roar = Loop(QuakeSound.FireFar, 12f, 140f);
        crowd = Loop(QuakeSound.Crowd, 4f, 35f);
        mask = Loop(QuakeSound.MaskBreath, 4f, 60f);
        if (mask != null) mask.spatialBlend = 0f;           // it is in the player's own ears
        cry = Loop(QuakeSound.Crying, 2f, 40f);
        line = FindFirstObjectByType<CrowdLine>();
        lost = LandCase.All.Find(c => c.id == Lost);
        hides = LandCase.All.Find(c => c.id == Hides);
    }

    AudioSource Loop(QuakeSound sound, float near, float reach)
    {
        var s = QuakeSounds.Loop(sound, transform);
        if (s == null) return null;
        s.minDistance = near;
        s.maxDistance = reach;
        return s;
    }

    void OnDisable() => Quiet();

    void Quiet()
    {
        foreach (var s in new[] { roar, crowd, mask, cry }) QuakeSounds.Set(s, 0f, 1f);
        Unmuffle();
    }

    void Update()
    {
        var ground = FireGround.Instance;
        var me = FootRescuer.Instance;
        var mission = RescueManager.Instance;
        if (ground == null || me == null || mission == null || mission.GameOver || CutsceneHold.Active)
        {
            if (!silent) Quiet();
            silent = true;
            return;
        }
        silent = false;
        Vector3 ear = me.EyePoint;
        Roar(ground, ear);
        if (line != null && line.crowd.Length > 0)
        {
            Vector3 middle = Vector3.zero;
            foreach (var n in line.crowd) middle += n.transform.position / line.crowd.Length;
            Play(crowd, middle + Vector3.up * 1.5f, line.Assigned ? 0.2f : 0.32f, ear);
        }
        Play(mask, ear, LoadoutState.Has(RescueItemId.Mask) ? 0.4f * Mathf.InverseLerp(0.2f, 0.6f, ground.InSmoke) : 0f, ear);
        Cry(ground, ear);
        Cough(ground, ear);
        Creak(ground, ear);
        Muffle(ground.Room);
    }

    bool silent;

    /// <summary>A loop out of the player's reach is stopped, not only too faint to hear.</summary>
    static void Play(AudioSource s, Vector3 at, float volume, Vector3 ear)
    {
        if (s == null) return;
        s.transform.position = at;
        QuakeSounds.Set(s, (at - ear).sqrMagnitude < s.maxDistance * s.maxDistance ? volume : 0f, 1f);
    }

    /// <summary>One roar for the whole fire, from the middle of what burns. Each house crackles by itself close by.</summary>
    void Roar(FireGround ground, Vector3 ear)
    {
        float much = 0f;
        Vector3 middle = Vector3.zero;
        foreach (var u in ground.units)
        {
            float w = u.Burning ? u.Heat : u.Heat * 0.3f;
            much += w;
            middle += u.transform.TransformPoint(u.roofAt) * w;
        }
        Play(roar, much > 0f ? middle / much : ear, 0.65f * (1f - Mathf.Exp(-0.7f * much)), ear);
    }

    /// <summary>Whoever hides is only heard close by, and from the middle of the room: which corner it is, the crew has to find out.</summary>
    void Cry(FireGround ground, Vector3 ear)
    {
        if (cry == null) return;
        var room = hides != null && HidingPlaces.Conceals(Hides) ? ground.RoomAt(hides.transform.position) : null;
        if (room != null)
        {
            Vector3 middle = room.unit.transform.TransformPoint(room.area.center);
            if ((middle - ear).sqrMagnitude < 36f) { Sob(hides, middle, 0.35f, 6f, ear); return; }
        }
        if (lost != null && lost.IsUnfound) Sob(lost, lost.transform.position + Vector3.up, 0.6f, 40f, ear);
        else QuakeSounds.Set(cry, 0f, 1f);
    }

    void Sob(LandCase who, Vector3 at, float volume, float reach, Vector3 ear)
    {
        cry.maxDistance = reach;
        Play(cry, at, volume, ear);
        // In words too, once for each, and never over another message.
        if (cry.isPlaying && GameSettings.Subtitles && LandMission.Instance != null && LandMission.Instance.Status == null && told.Add(who))
            LandMission.Instance.SetStatus("(a child is crying, close by)", 3f);
    }

    /// <summary>They cough in the smoke already; this is the one when they are back in the air.</summary>
    void Cough(FireGround ground, Vector3 ear)
    {
        if (ground.TurnedBack > turnedBack) { turnedBack = ground.TurnedBack; mustCough = true; }
        if (!mustCough || ground.Room != null) return;
        mustCough = false;
        QuakeSounds.At(QuakeSound.Cough, ear, 0.6f, 20f);
    }

    /// <summary>Now and then a burnt roof gives a little.</summary>
    void Creak(FireGround ground, Vector3 ear)
    {
        if (Time.time < nextCreakAt || !ground.AnyHot) return;
        nextCreakAt = Time.time + Random.Range(4f, 10f);
        var u = ground.units[Random.Range(0, ground.units.Length)];
        Vector3 at = u.transform.TransformPoint(u.roofAt);
        if (u.Char < 0.2f || (at - ear).sqrMagnitude > 45f * 45f) return;
        QuakeSounds.At(Random.value < 0.65f ? QuakeSound.RoofSheet : QuakeSound.Creak, at, 0.5f, 45f);
    }

    // ------------------------------------------------------------------ through the walls

    /// <summary>On the loops themselves and not on the mixer's group, which also carries what is in the room with the player.</summary>
    void Muffle(FireRoom room)
    {
        if (room != null)
        {
            if (home == null)
            {
                var sfx = CutsceneAudio.Group(CutsceneAudio.Bus.Sfx);
                foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    if (s != mask && s.loop && s.outputAudioMixerGroup == sfx) muffled.Add((s, s.gameObject.AddComponent<AudioLowPassFilter>()));
            }
            home = room.unit;
        }
        if (home == null) return;
        shut = Mathf.MoveTowards(shut, room != null ? 1f : 0f, Time.deltaTime * 4f);
        if (shut <= 0f && room == null) { Unmuffle(); return; }
        foreach (var (source, filter) in muffled)
        {
            if (source == null) continue;
            filter.enabled = !IsIn(home, source.transform);
            filter.cutoffFrequency = Open * Mathf.Pow(Walled / Open, shut);
        }
    }

    static bool IsIn(FireUnit unit, Transform t) => unit.RoomAt(t.position) != null || t.GetComponentInParent<FireUnit>() == unit;

    void Unmuffle()
    {
        foreach (var (source, filter) in muffled) if (filter != null) Destroy(filter);
        muffled.Clear();
        home = null;
        shut = 0f;
    }
}
