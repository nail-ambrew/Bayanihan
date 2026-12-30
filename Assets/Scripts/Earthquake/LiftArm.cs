using UnityEngine;

/// <summary>
/// The tractor's arm. The player drives up and holds LIFT; the arm does the rest by itself: it swings round, reaches down,
/// takes the piece up and sets it at the side. Letting go puts it back. During the aftershock whatever is in the air stays there.
/// </summary>
[RequireComponent(typeof(RescueVehicle))]
public class LiftArm : MonoBehaviour
{
    [Header("Parts (set by the importer)")]
    [Tooltip("The house that turns on the tracks.")]
    public Transform upper;
    public Transform boom, stick, bucket;
    [Tooltip("Where a load hangs on the bucket.")]
    public Transform grip;
    public float reach = 8f;

    /// <summary>What LIFT would move now, or null.</summary>
    public LiftTarget Target { get; private set; }
    public bool IsLifting => Target != null && !Target.Cleared && (Target.Progress > 0f || Target.Rise > 0f || Target.SettingBlock);
    /// <summary>The arm stays on a load that has blocks under it already, for the next step.</summary>
    bool HasHold => IsLifting || (Target != null && !Target.Cleared && Target.Blocks > 0);
    /// <summary>0..1.</summary>
    public float Progress => Target == null ? 0f : Target.InSteps ? Target.Blocks / (float)LiftTarget.Steps : Target.Progress;

    /// <summary>The load in reach that goes up in steps and may be lifted now, for the bar; or null.</summary>
    public LiftTarget Stepping => Target != null && Target.InSteps && !Target.Cleared && !Target.Blocked(out _) ? Target : null;

    RescueVehicle vehicle;
    float boomLength, stickLength, boomRest, stickRest, bucketRest, gripDrop, yaw;
    Vector3 restGrip, hand;     // the grip's place in the upper body's space, folded; and where it is now
    AudioSource pump;
    LineRenderer frame;
    bool looking;

    void Awake()
    {
        vehicle = GetComponent<RescueVehicle>();
        Vector3 b = Local(boom.position), s = Local(stick.position), k = Local(bucket.position);
        boomLength = Flat(s - b).magnitude;
        stickLength = Flat(k - s).magnitude;
        boomRest = Angle(s - b);
        stickRest = Angle(k - s);
        bucketRest = 0f;
        restGrip = k;
        hand = k;
        gripDrop = Mathf.Max(0.3f, k.y - Local(grip.position).y);
    }

    void Start()
    {
        pump = QuakeSounds.Loop(QuakeSound.Hydraulic, transform);
        var go = new GameObject("Lift frame");
        frame = go.AddComponent<LineRenderer>();
        frame.loop = true;
        frame.positionCount = 24;
        frame.widthMultiplier = 0.08f;
        frame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        frame.sharedMaterial = ProceduralArt.Unlit(Color.white);
        frame.sharedMaterial.renderQueue = 3010;
        frame.enabled = false;
    }

    void OnDestroy()
    {
        if (frame == null) return;
        Destroy(frame.sharedMaterial);
        Destroy(frame.gameObject);
    }

    Vector3 Local(Vector3 world) => upper.InverseTransformPoint(world);
    static Vector2 Flat(Vector3 v) => new Vector2(v.z, v.y);        // the arm moves in the plane of forward and up
    static float Angle(Vector3 v) => Mathf.Atan2(v.y, v.z) * Mathf.Rad2Deg;

    /// <summary>What LIFT says now: what to do, or why it cannot. Null = nothing in reach.</summary>
    public string Prompt(out bool warning)
    {
        warning = false;
        if (Target == null)
        {
            var near = vehicle.IsDriven && !vehicle.IsStopped ? Nearest() : null;
            return near != null ? "Stop here to lift the " + near.what : null;
        }
        if (Target.Blocked(out string why)) { warning = true; return why; }
        if (Aftershock.Shaking) { warning = true; return "No lifting while the ground shakes"; }
        if (Target.InSteps)
            return Target.SettingBlock ? "Hold it there"
                 : Target.InMark ? "Let go now!"
                 : "Hold " + InputHelper.Key("T", "LIFT") + ", let go in the green (" + (Target.Blocks + 1) + " of " + LiftTarget.Steps + ")";
        return "Hold " + InputHelper.Key("T", "LIFT") + " to lift the " + Target.what;
    }

    void Update()
    {
        if (!IsLifting) Target = vehicle.IsDriven && vehicle.IsStopped ? Nearest() : null;

        bool held = vehicle.IsDriven && InputHelper.ThrowHeld() && !InputHelper.GameplayLocked;
        bool moving = false;
        if (Target != null && !Aftershock.Shaking)
        {
            bool can = !Target.Blocked(out _);
            if (Target.InSteps && can)
            {
                LandMission.Instance?.Teach("A little at a time: let go in the green, and a block goes under it.", 5f);
                moving = Target.Step(held);
            }
            float step = Time.deltaTime / Target.seconds;
            float want = held && can && !Target.InSteps ? 1f : 0f;
            float p = Mathf.MoveTowards(Target.Progress, want, held ? step : step * 2f);
            if (!Mathf.Approximately(p, Target.Progress)) { moving = true; Target.MoveTo(p); }
        }
        vehicle.IsWorking = IsLifting;
        // From the side, so the gap and the blocks can be seen from the seat.
        bool look = vehicle.IsDriven && Target != null && Target.InSteps && HasHold;
        if (look != looking && FootRescuer.Instance != null)
        {
            looking = look;
            if (look) FootRescuer.Instance.LookCloseAt(Target.GrabPoint); else FootRescuer.Instance.LookAway();
        }
        QuakeSounds.Set(pump, moving ? 0.4f : 0f, 1f);

        // The hand goes to the piece while a lift is on, and folds away again after it.
        Vector3 goal = restGrip;
        float turn = 0f;
        if (HasHold)
        {
            Vector3 at = (Target.InSteps ? Target.GrabPoint : Target.GripAt(Target.Progress)) + Vector3.up * gripDrop;
            Vector3 fromBase = transform.InverseTransformPoint(at) - transform.InverseTransformPoint(upper.position);
            turn = Mathf.Atan2(fromBase.x, fromBase.z) * Mathf.Rad2Deg;
            Quaternion will = transform.rotation * Quaternion.Euler(0f, turn, 0f);
            goal = Quaternion.Inverse(will) * (at - upper.position);
        }
        float speed = HasHold ? 1f - Mathf.Exp(-9f * Time.deltaTime) : 1f - Mathf.Exp(-2.5f * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, turn, speed);
        hand = Vector3.Lerp(hand, goal, speed);
        Pose();
        Frame();
    }

    LiftTarget Nearest()
    {
        LiftTarget best = null;
        float nearest = reach;
        foreach (var o in Obstacle.All)
        {
            if (!(o is LiftTarget t) || t.Cleared || !t.Known) continue;
            float d = Vector3.ProjectOnPlane(t.GrabPoint - upper.position, Vector3.up).magnitude;
            if (d < nearest) { nearest = d; best = t; }
        }
        return best;
    }

    /// <summary>Two links to a point: the boom and the stick, the bucket hanging level under them.</summary>
    void Pose()
    {
        upper.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pivot = Local(boom.position);
        Vector2 to = Flat(hand - pivot);
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(boomLength - stickLength) + 0.05f, boomLength + stickLength - 0.05f);
        float line = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        float atBoom = Mathf.Acos(Mathf.Clamp((boomLength * boomLength + d * d - stickLength * stickLength) / (2f * boomLength * d), -1f, 1f)) * Mathf.Rad2Deg;
        float atStick = Mathf.Acos(Mathf.Clamp((boomLength * boomLength + stickLength * stickLength - d * d) / (2f * boomLength * stickLength), -1f, 1f)) * Mathf.Rad2Deg;
        float boomAngle = line + atBoom, stickAngle = boomAngle - 180f + atStick;
        // Turning about +X lowers what points forward, so the signs are the other way round.
        float boomTurn = -(boomAngle - boomRest), stickTurn = -(stickAngle - stickRest) - boomTurn;
        boom.localRotation = Quaternion.Euler(boomTurn, 0f, 0f);
        stick.localRotation = Quaternion.Euler(stickTurn, 0f, 0f);
        bucket.localRotation = Quaternion.Euler(bucketRest - boomTurn - stickTurn, 0f, 0f);
    }

    /// <summary>A ring round the piece: green when LIFT will take it, amber when something has to be done first.</summary>
    void Frame()
    {
        bool show = Target != null && !Target.Cleared && !HasHold;
        frame.enabled = show;
        if (!show) return;
        bool ready = !Target.Blocked(out _) && !Aftershock.Shaking;
        frame.sharedMaterial.color = ready ? UiTheme.Green : UiTheme.Warning;
        Vector3 c = Target.GrabPoint + Vector3.up * 0.25f;
        for (int i = 0; i < frame.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / frame.positionCount;
            frame.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.1f);
        }
    }
}
