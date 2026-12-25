using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one aftershock: a warning eight seconds before, time enough to get to open ground, ten seconds of shaking in which every vehicle stands still, what it
/// brings down (<see cref="Crumble"/>, prepared by the builder), and the dust that thins out after it. It runs on mission time,
/// so the pause menu, the intro hold and the end of the mission all hold or cancel it. It is also the one place that decides
/// how much the camera shakes: never with Reduce Motion.
/// </summary>
[DefaultExecutionOrder(-40)]
public class Aftershock : MonoBehaviour
{
    public const float WarningSeconds = 8f, DustSeconds = 20f;

    [Tooltip("How far the camera moves at the height of it (metres).")]
    public float shake = 0.11f;

    static Aftershock instance;
    static float jolt;

    /// <summary>The ground is shaking: vehicles stand, the tractor holds what it holds, the rescuer braces.</summary>
    public static bool Shaking => instance != null && instance.phase == Phase.Shaking;
    /// <summary>From the warning until it stops: the time to take cover.</summary>
    public static bool CoverTime => Warning || Shaking;
    public static bool Warning => instance != null && instance.phase == Phase.Warning;
    public static bool IsOver => instance != null && instance.phase == Phase.After;
    /// <summary>0..1: how hard it shakes right now. For wires and signs that swing, which they do with Reduce Motion too.</summary>
    public static float Strength => instance != null ? instance.strength : 0f;
    /// <summary>How far the camera is off its place this frame.</summary>
    public static Vector3 CameraShake => instance != null ? instance.offset : Vector3.zero;
    /// <summary>Seconds of shaking left.</summary>
    public static float SecondsLeft => instance != null && Shaking ? Mathf.Max(0f, instance.At + instance.Lasts - instance.Now) : 0f;

    enum Phase { Before, Warning, Shaking, After }
    Phase phase;
    float strength, nextRattle;
    Vector3 offset;
    readonly List<Crumble> events = new List<Crumble>();

    float At => MissionDefinition.Current.aftershockAt;
    float Lasts => MissionDefinition.Current.aftershockSeconds;
    float Now => RescueManager.Instance != null ? RescueManager.Instance.Elapsed : 0f;

    void OnEnable() => instance = this;
    void OnDisable() { if (instance == this) instance = null; }

    void Start()
    {
        jolt = 0f;
        events.AddRange(FindObjectsByType<Crumble>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
    }

    /// <summary>A knock to the camera (0..1): a hard strike, a slab set down.</summary>
    public static void Jolt(float amount) => jolt = Mathf.Max(jolt, amount);

    void Update()
    {
        var mission = RescueManager.Instance;
        if (mission == null || CutsceneHold.Active) return;
        float now = Now;
        if (mission.GameOver)
        {
            if (phase != Phase.After) phase = Phase.After;     // the mission ended first: it is called off
        }
        else if (At > 0f)
        {
            if (phase == Phase.Before && now >= At - WarningSeconds) Warn();
            if (phase == Phase.Warning && now >= At) Begin();
            if (phase == Phase.Shaking)
            {
                float t = (now - At) / Mathf.Max(0.1f, Lasts);
                foreach (var e in events) if (e != null && !e.Started && t >= e.at01) e.Begin();
                if (now >= At + Lasts) End();
                else if (now >= nextRattle)
                {
                    nextRattle = now + 1.6f;
                    QuakeSounds.At(QuakeSound.Trickle, Ears, 0.5f);         // phones cannot play the rumble's low end
                }
            }
        }

        strength = phase != Phase.Shaking ? Mathf.MoveTowards(strength, phase == Phase.Warning ? 0.15f : 0f, Time.deltaTime * 0.6f)
                                          : Mathf.MoveTowards(strength, now > At + Lasts - 2f ? 0.35f : 1f, Time.deltaTime);
        jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 0.5f);
        float size = GameSettings.ReduceMotion ? 0f : shake * strength + 0.25f * jolt;
        float n = Time.time * 7f;
        offset = size <= 0f ? Vector3.zero
            : new Vector3(Mathf.PerlinNoise(n, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f, 0f) * (2f * size);
    }

    Vector3 Ears => FootRescuer.Instance != null ? FootRescuer.Instance.EyePoint : transform.position;

    void Warn()
    {
        phase = Phase.Warning;
        QuakeSounds.At(QuakeSound.Foreshock, Ears, 0.8f);
        QuakeSounds.At(QuakeSound.Birds, Ears + Vector3.up * 8f, 0.6f);
        QuakeSounds.At(QuakeSound.Dogs, Ears + Vector3.right * 14f, 0.6f);
        QuakeAir.Birds();
        if (LandMission.Instance != null) LandMission.Instance.Radio("Aftershock! Get to open ground!", 4f);
    }

    void Begin()
    {
        phase = Phase.Shaking;
        QuakeSounds.At(QuakeSound.Rumble, Ears, 1f, 200f);
        if (QuakeAtmosphere.Instance != null) QuakeAtmosphere.Instance.Raise(0.45f, DustSeconds + Lasts);
    }

    void End()
    {
        phase = Phase.After;
        foreach (var e in events) if (e != null && !e.Started) e.Begin();
        if (QuakeAtmosphere.Instance != null) QuakeAtmosphere.Instance.Raise(0.8f, DustSeconds);
        if (LandMission.Instance != null) LandMission.Instance.Radio(ClosedStreet.Instance != null ? "It has stopped. Rubble closes " + ClosedStreet.Instance.street + " to vehicles. Go round." : "It has stopped. Watch for cracked walls. Carry on.", 6f);
    }
}
