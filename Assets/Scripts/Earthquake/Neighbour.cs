using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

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

    bool covering;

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

    // ------------------------------------------------------------------ on their feet

    NavMeshAgent agent;
    Vector3 home, last, asideTo;
    Quaternion facing;
    Vector3? goal;
    float pace, shown, asideUntil, homeAt = -1f;
    bool atHome = true;

    /// <summary>Waves the crew over, because there is something they can do.</summary>
    public bool Beckons { get; set; }
    /// <summary>On one knee, working with their hands at this place. Null = not.</summary>
    public Vector3? WorksAt { get; set; }
    /// <summary>They are where they were told to go.</summary>
    public bool Arrived => goal == null;
    /// <summary>While both hands are full: how far to the side a vehicle wants them (metres).</summary>
    public Vector3 Aside => Time.time < asideUntil ? asideTo : Vector3.zero;

    /// <summary>Walks there. May be called again and again with a new place.</summary>
    public void GoTo(Vector3 at, float speed)
    {
        if (Working || Time.time < asideUntil) return;
        Head(at, speed);
        homeAt = -1f;
    }

    void Head(Vector3 at, float speed)
    {
        if (atHome) { atHome = false; home = transform.position; facing = transform.rotation; }
        if (agent == null)
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1.6f;
            agent.acceleration = 10f;
            agent.angularSpeed = 420f;
            agent.avoidancePriority = 60;
        }
        if (!agent.enabled) agent.enabled = true;
        goal = NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas) ? hit.position : at;
        pace = speed;
        agent.speed = speed;
        if (agent.isOnNavMesh) agent.SetDestination(goal.Value);
    }

    /// <summary>Stays where they are.</summary>
    public void Stop()
    {
        goal = null;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
    }

    /// <summary>Back to where they stood at first.</summary>
    public void GoHome() { if (!atHome) { asideUntil = 0f; Head(home, 2.2f); homeAt = 0f; } }

    /// <summary>From now on, this is their place.</summary>
    public void Settle() { Stop(); atHome = true; if (agent != null) agent.enabled = false; }

    /// <summary>Both hands free again.</summary>
    public void PutDown()
    {
        Working = false;
        Cover(false);
        if (Animator == null) return;
        Animator.Overlays &= ~PoseOverlay.Carry;
        Animator.Play(CharacterPose.Idle);
        last = transform.position;
    }

    /// <summary>A vehicle has stopped for them: they step to the side they are nearest to, and come back after it.</summary>
    public void MakeWay(Transform vehicle)
    {
        if (sits || works || Time.time < asideUntil) return;
        float side = Vector3.Dot(transform.position - vehicle.position, vehicle.right) >= 0f ? 1f : -1f;
        asideTo = vehicle.right * (side * 2.6f);
        if (!Working)
        {
            var before = goal;
            Head(transform.position + asideTo, 2.4f);
            // Whoever was only standing there goes back by themselves; others are told again where to go.
            homeAt = before == null || homeAt >= 0f ? Time.time + 6f : -1f;
        }
        asideUntil = Time.time + 3f;
    }

    /// <summary>Down with the arms over the head, or up again.</summary>
    public void Cover(bool on)
    {
        if (on == covering || Animator == null) return;
        covering = on;
        if (on) Animator.Overlays = (Animator.Overlays | PoseOverlay.Cover) & ~(PoseOverlay.Carry | PoseOverlay.WaveForHelp); else Animator.Overlays &= ~PoseOverlay.Cover;
        Animator.transform.localPosition = Vector3.down * (on ? CharacterPoses.CoverDrop(Animator) : 0f);
    }

    void Walk()
    {
        if (atHome || agent == null) return;
        // Whoever carries is placed by the job, not by their own legs.
        if (Working) { if (agent.enabled) agent.enabled = false; goal = null; return; }
        if (homeAt > 0f && Time.time > homeAt) { homeAt = 0f; Head(home, 1.6f); }
        if (agent.isOnNavMesh) agent.isStopped = covering;
        if (goal.HasValue && new Vector2(transform.position.x - goal.Value.x, transform.position.z - goal.Value.z).magnitude < 0.35f)
        {
            goal = null;
            if (homeAt == 0f)
            {
                homeAt = -1f;
                atHome = true;
                agent.enabled = false;
                transform.SetPositionAndRotation(home, facing);
            }
        }
        if (Time.deltaTime <= 0f) return;
        float speed = Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude / Time.deltaTime;
        last = transform.position;
        shown = atHome ? 0f : Mathf.Lerp(shown, Mathf.Min(speed, 6f), 1f - Mathf.Exp(-10f * Time.deltaTime));
        bool walks = shown > 0.2f;
        Animator.Play(walks ? CharacterPose.Walk : CharacterPose.Idle);
        Animator.SpeedScale = walks ? Mathf.Clamp(shown / 1.5f, 0.6f, 2f) : 1f;
    }

    bool kneels;

    void Kneel()
    {
        bool down = WorksAt.HasValue && !covering;
        if (down != kneels)
        {
            kneels = down;
            if (down) Animator.Overlays |= PoseOverlay.Kneel; else Animator.Overlays &= ~PoseOverlay.Kneel;
            if (!covering) Animator.transform.localPosition = Vector3.down * (down ? CharacterPoses.KneelDrop(Animator) : 0f);
        }
        if (!down) return;
        Vector3 to = Vector3.ProjectOnPlane(WorksAt.Value - transform.position, Vector3.up);
        if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-8f * Time.deltaTime));
    }

    void Update()
    {
        if (Animator == null || works || FootRescuer.Instance == null) return;
        Walk();
        if (Working) return;
        if (!sits) Cover(Aftershock.Shaking);
        Kneel();
        if (covering) return;
        Vector3 eye = FootRescuer.Instance.EyePoint;
        float away = (eye - transform.position).sqrMagnitude;
        bool looks = away < 14f * 14f && goal == null && !kneels;
        if (looks) { Animator.LookTarget = eye; Animator.Overlays |= PoseOverlay.HeadLook; }
        else Animator.Overlays &= ~PoseOverlay.HeadLook;
        bool wave = goal == null && !kneels && (Beckons || (waves && looks && LandMission.Instance != null && !LandMission.Instance.Listening.Active && LandMission.Instance.HasSomebodyFor(transform.position)));
        if (wave) Animator.Overlays |= PoseOverlay.WaveForHelp;
        else Animator.Overlays &= ~PoseOverlay.WaveForHelp;
    }
}
