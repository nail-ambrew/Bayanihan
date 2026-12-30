using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The other rescuer. Walks with the player on the NavMesh, takes the front of the stretcher, and rides along in the vehicles.
/// Never in the way: left far behind and out of sight, they turn up nearby.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class Partner : MonoBehaviour
{
    public string characterId = "C22";
    public float walkSpeed = 2.2f, runSpeed = 5f;
    [Tooltip("Further behind than this and off the screen, they are moved up (metres).")]
    public float leash = 25f;

    public CharacterAnimator Animator { get; private set; }
    /// <summary>The stretcher they hold the front of, or null. Whoever set it moves them.</summary>
    public StretcherProp Carrying { get; set; }
    public RescueVehicle Vehicle { get; private set; }
    /// <summary>Where they stay for now, beside a load they are to block, instead of going along. Null = with the player.</summary>
    public Vector3? Post { get; set; }
    /// <summary>Down on one knee at their post, hands on the work.</summary>
    public bool AtWork { get; set; }

    NavMeshAgent agent;
    readonly List<Renderer> body = new List<Renderer>();
    bool hidden;
    float nextPlanAt, boardAt;
    Vector3 last;
    float shown;
    /// <summary>How fast they go over the ground, smoothed (m/s).</summary>
    public float Speed => shown;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.radius = 0.28f;
        agent.height = 1.7f;
        agent.acceleration = 14f;
        agent.angularSpeed = 500f;
        agent.stoppingDistance = 0.4f;
        agent.avoidancePriority = 60;
    }

    void Start()
    {
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.FindFor(characterId) ?? library.RandomRescuer() : null;
        if (entry != null) Animator = CharacterRig.Spawn(entry, transform, CharacterPose.Idle);
        if (Animator != null && Animator.ForwardSign() < 0f) Animator.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        last = transform.position;
    }

    void Update()
    {
        var player = FootRescuer.Instance;
        if (player == null) return;
        if (Vehicle != null && Vehicle != player.Vehicle) GetOut();
        if (Vehicle == null && Carrying == null)
        {
            if (!agent.enabled) StandAt(transform.position);
            if (Post.HasValue) StayAt(Post.Value);
            else if (player.IsMounted) Board(player.Vehicle); else Follow(player);
        }
        else if (agent.enabled) agent.enabled = false;
        Pose();
    }

    void StayAt(Vector3 post)
    {
        boardAt = 0f;
        float away = Vector3.Distance(post, transform.position);
        if (away > leash && !OnScreen()) { Appear(post); return; }
        if (Time.time < nextPlanAt || !agent.isOnNavMesh) return;
        nextPlanAt = Time.time + 0.3f;
        agent.speed = away > 4f ? runSpeed : walkSpeed;
        if (away > 0.7f) agent.SetDestination(post);
    }

    /// <summary>Not drawn when the camera is right behind them, or their back would fill the screen.</summary>
    void LateUpdate()
    {
        var cam = Camera.main;
        if (Animator == null || cam == null) return;
        bool clear = (cam.transform.position - transform.position - Vector3.up * Mathf.Clamp(cam.transform.position.y - transform.position.y, 0f, 1.7f)).sqrMagnitude > 0.85f * 0.85f;
        if (clear && !hidden) return;
        hidden = !clear;
        // Asked for anew each time: a mask put on later has to go with the face.
        Animator.GetComponentsInChildren(true, body);
        foreach (var r in body) r.enabled = clear;
    }

    void Follow(FootRescuer player)
    {
        boardAt = 0f;
        Vector3 to = player.transform.position - transform.position;
        float away = to.magnitude;
        Vector3 ahead = Vector3.ProjectOnPlane(player.LookDirection, Vector3.up).normalized;
        if (away > leash && !OnScreen()) { Appear(player.transform.position - ahead * 5f); return; }
        if (Time.time < nextPlanAt || !agent.isOnNavMesh) return;
        nextPlanAt = Time.time + 0.25f;
        if (LandMission.Instance != null && (LandMission.Instance.AllCover || LandMission.Instance.Listening.Active)) { agent.ResetPath(); return; }
        agent.speed = away > 6f ? runSpeed : away > 3.5f ? Mathf.Max(walkSpeed, player.Speed + 0.4f) : walkSpeed;
        // At the player's shoulder, never between them and what they look at.
        bool inTheWay = Vector3.Dot(to, ahead) < -0.8f * away;
        Vector3 side = Vector3.Cross(Vector3.up, ahead);
        if (Vector3.Dot(to, side) > 0f) side = -side;
        if (away > 2.8f || (inTheWay && player.Speed < 0.3f)) agent.SetDestination(player.transform.position + side * 1.5f - ahead * 0.5f);
        else if (away < 1.1f && player.Speed > 0.5f) agent.SetDestination(transform.position + Vector3.Cross(Vector3.up, to).normalized * 1.2f);     // step aside
        else if (player.Speed < 0.3f) agent.ResetPath();
    }

    /// <summary>To the vehicle and in; if that takes long, they are simply in.</summary>
    void Board(RescueVehicle vehicle)
    {
        if (boardAt <= 0f) boardAt = Time.time + 3f;
        if (agent.isOnNavMesh && Time.time >= nextPlanAt)
        {
            nextPlanAt = Time.time + 0.3f;
            agent.speed = runSpeed;
            agent.SetDestination(vehicle.transform.position);
        }
        if (vehicle.DistanceTo(transform.position) > 1.6f && Time.time < boardAt) return;
        if (Time.time < boardAt - 2.4f) return;
        Vehicle = vehicle;
        agent.enabled = false;
        // The tractor has one seat: there the partner is out of sight until the driver gets out.
        bool sits = vehicle.partnerSeat != null;
        transform.SetParent(sits ? vehicle.partnerSeat : vehicle.transform, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        if (Animator != null) Animator.gameObject.SetActive(sits);
    }

    void GetOut()
    {
        var from = Vehicle;
        Vehicle = null;
        if (Animator != null) Animator.gameObject.SetActive(true);
        transform.SetParent(null, true);
        Vector3 at = from.ExitPoint(1);
        transform.rotation = Quaternion.Euler(0f, from.transform.eulerAngles.y, 0f);
        StandAt(at);
    }

    /// <summary>On their feet at the nearest walkable spot.</summary>
    public void StandAt(Vector3 at)
    {
        agent.enabled = false;
        // Close by first: the nearest spot within 6 m may be a roof.
        if (NavMesh.SamplePosition(at, out var hit, 1.5f, NavMesh.AllAreas)
            || (FootRescuer.Instance != null && !FootRescuer.Instance.IsMounted && NavMesh.SamplePosition(FootRescuer.Instance.transform.position, out hit, 1.5f, NavMesh.AllAreas))
            || NavMesh.SamplePosition(at, out hit, 6f, NavMesh.AllAreas)) at = hit.position;
        transform.position = at;
        agent.enabled = true;
        last = at;
    }

    /// <summary>Beside the crew at once, for a job that takes two.</summary>
    public void Appear(Vector3 near) => StandAt(near);

    bool OnScreen()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up);
        return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    void Pose()
    {
        if (Animator == null) return;
        float speed = Time.deltaTime > 0f ? Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude / Time.deltaTime : 0f;
        last = transform.position;
        shown = Mathf.Lerp(shown, Mathf.Min(speed, 8f), 1f - Mathf.Exp(-12f * Time.deltaTime));
        var o = Animator.Overlays & ~(PoseOverlay.Seated | PoseOverlay.Run | PoseOverlay.Carry | PoseOverlay.Limp | PoseOverlay.Kneel | PoseOverlay.Cover | PoseOverlay.FistUp | PoseOverlay.Crouch);
        bool covers = Vehicle == null && LandMission.Instance != null && LandMission.Instance.AllCover;
        bool kneels = covers || AtWork && Vehicle == null && Carrying == null && shown < 0.4f;
        bool low = Vehicle == null && !kneels && FireGround.IsSmoky(transform.position);
        if (Vehicle != null)
        {
            Animator.Play(CharacterPose.Idle);
            o |= PoseOverlay.Seated;
        }
        else
        {
            Animator.Play(shown > 0.2f ? CharacterPose.Walk : CharacterPose.Idle);
            Animator.SpeedScale = shown > 0.2f ? Mathf.Clamp(shown / Animator.Entry.WalkPace, 0.7f, 2.8f) : 1f;
            if (low) o |= PoseOverlay.Crouch; else if (shown > 3f) o |= PoseOverlay.Run;
            if (LandMission.Instance != null && LandMission.Instance.Listening.Active && !kneels) o |= PoseOverlay.FistUp;       // everybody quiet
            if (kneels) o |= covers ? PoseOverlay.Cover : PoseOverlay.Kneel;
            else if (Aftershock.Shaking && Carrying == null) o |= PoseOverlay.Limp;
        }
        Animator.Overlays = o;
        Animator.transform.localPosition = Vector3.down * (Vehicle != null ? CharacterPoses.SeatDrop(Animator) : kneels ? (covers ? CharacterPoses.CoverDrop(Animator) : CharacterPoses.KneelDrop(Animator)) : low ? CharacterPoses.CrouchDrop(Animator) : 0f);
        if (Carrying != null) Carrying.Hold(Animator, 1);
    }
}
