using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Somebody of the barangay who is safe: watching from the side, sitting on a mat at the field, working at the desk, or
/// clearing rubble by hand. They look at the player going by. They are nobody's case, and have no marker.
/// </summary>
public class Neighbour : MonoBehaviour
{
    public string characterId = "";
    [Tooltip("Sitting on the ground or a chair.")]
    public bool sits;
    [Tooltip("Bent over a heap, working with their hands.")]
    public bool works;
    [Tooltip("Waves the crew in (the marshal, the volunteers).")]
    public bool waves;

    public static readonly List<Neighbour> All = new List<Neighbour>();

    public CharacterAnimator Animator { get; private set; }
    /// <summary>Busy carrying somebody in: whoever moves them now sets their pose.</summary>
    public bool Working { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    void Start()
    {
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.Find(characterId) ?? library.RandomCivilian() : null;
        if (entry == null) return;
        Animator = CharacterRig.Spawn(entry, transform, CharacterPose.Idle);
        if (Animator == null) return;
        Animator.animateWithinDistance = 40f;
        GameplayQuality.DropFarOff(Animator.gameObject, 0.006f);
        Animator.speedRange = new Vector2(0.8f, 1.1f);
        if (Animator.ForwardSign() < 0f) Animator.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        if (sits) Animator.Overlays |= PoseOverlay.Seated;
        if (works)
        {
            Animator.Overlays |= PoseOverlay.Kneel;
            Animator.transform.localPosition = Vector3.down * CharacterPoses.KneelDrop(Animator);
        }
    }

    void Update()
    {
        if (Animator == null || Working || works || FootRescuer.Instance == null) return;
        Vector3 eye = FootRescuer.Instance.EyePoint;
        float away = (eye - transform.position).sqrMagnitude;
        bool looks = away < 14f * 14f;
        if (looks) { Animator.LookTarget = eye; Animator.Overlays |= PoseOverlay.HeadLook; }
        else Animator.Overlays &= ~PoseOverlay.HeadLook;
        bool wave = waves && looks && LandMission.Instance != null && LandMission.Instance.HasSomebodyFor(transform.position);
        if (wave) Animator.Overlays |= PoseOverlay.WaveForHelp;
        else Animator.Overlays &= ~PoseOverlay.WaveForHelp;
    }
}
