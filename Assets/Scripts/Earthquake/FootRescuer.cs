using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The player on land: a rescuer on foot, and the camera behind them. Walks and runs with the stick or WASD the way the camera
/// looks, climbs steps, slides off steep rubble, and rides in a <see cref="RescueVehicle"/>, when the same camera follows that.
/// What E does is not here but in <see cref="LandMission"/>. The look speed, smoothing, FIELD OF VIEW and the way the camera
/// keeps out of walls are the swimmer's (PlayerRescuer).
/// </summary>
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(CharacterController))]
public class FootRescuer : MonoBehaviour
{
    [Header("Moving")]
    public float walkSpeed = 2f;
    [Tooltip("A full push of the joystick, or the keys.")]
    public float runSpeed = 4.5f;
    [Tooltip("How far the joystick is pushed before a walk becomes a run (0..1).")]
    [Range(0f, 1f)] public float runFrom = 0.8f;
    public float acceleration = 16f;
    public float turnSpeed = 600f;
    [Tooltip("With somebody leaning on them, or an end of the stretcher in their hands (m/s).")]
    public float supportSpeed = 1.7f, carrySpeed = 2.2f;
    [Tooltip("While the ground shakes (m/s).")]
    public float braceSpeed = 0.8f;

    [Header("Camera")]
    public float eyeHeight = 1.55f;
    public float cameraDistance = 4.4f, minCameraDistance = 2f, maxCameraDistance = 9f;
    [Tooltip("Degrees per pixel of mouse movement.")]
    public float lookSensitivity = 0.18f;
    public Vector2 pitchRange = new Vector2(-55f, 80f);
    [Range(0f, 0.3f)] public float lookSmoothing = 0.05f;
    public float fieldOfView = 65f;
    public float clearance = 0.25f;
    [Tooltip("In a vehicle: seconds after the look is let go of before the camera swings back behind it, and how fast it does (degrees per second).")]
    public float recenterDelay = 1.5f, recenterSpeed = 110f;

    public string characterId = "C24";
    public bool lockCursor = true;

    /// <summary>The one in the scene, or null (the flood has none).</summary>
    public static FootRescuer Instance { get; private set; }

    /// <summary>The vehicle they are driving, or null.</summary>
    public RescueVehicle Vehicle { get; private set; }
    public bool IsMounted => Vehicle != null;
    public CharacterAnimator Animator { get; private set; }
    /// <summary>How fast they are going over the ground (m/s).</summary>
    public float Speed => new Vector2(velocity.x, velocity.z).magnitude;
    public bool IsStumbling => Time.time < stumbleUntil;
    /// <summary>Head height, for looking and for being looked at.</summary>
    public Vector3 EyePoint => IsMounted ? Vehicle.transform.position + Vector3.up * 1.8f : transform.position + Vector3.up * 1.5f;
    /// <summary>The way they face, flat.</summary>
    public Vector3 Facing => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
    /// <summary>The way the camera looks.</summary>
    public Vector3 LookDirection => Quaternion.Euler(camPitch, camYaw, 0f) * Vector3.forward;
    public Transform CameraTransform => pov != null ? pov.transform : null;

    /// <summary>Inside a house: the camera comes in close behind the shoulder. Set by whoever knows the rooms.</summary>
    public bool Indoors { get; set; }
    /// <summary>Bent low under smoke, and the camera with them, so that they see under it.</summary>
    public bool Crouches { get; set; }
    /// <summary>They turn to where the camera looks, and the stick on HOSE swings the aim: they have a nozzle in their hands.</summary>
    public bool Aims { get; set; }
    /// <summary>Where their hands are, on whatever they hold just now. Set every frame by that; forgotten the next.</summary>
    public (Vector3 left, Vector3 right)? Hands { get; set; }
    /// <summary>What they hold is tied to a place, and goes no further from it than this. Null = nothing.</summary>
    public (Vector3 to, float reach)? Leash { get; set; }
    /// <summary>They have to turn back: they walk there by themselves and then the player has them again. Null = not.</summary>
    public Vector3? WalksBackTo { get; set; }

    /// <summary>Held still for a moment: doing something with their hands.</summary>
    public bool Busy { get; set; }
    /// <summary>Down on the ground with their arms over their head, until the shaking stops or the player lets go.</summary>
    public bool Covers { get; set; }
    /// <summary>Calling out, an arm up.</summary>
    public bool Calls { get; set; }
    /// <summary>Down on one knee over something at <see cref="WorkAt"/>.</summary>
    public bool Kneeling { get; set; }
    public Vector3 WorkAt { get; set; }
    /// <summary>The camera comes in a little and round to the side, so that the rescuer's back, or the tractor, does not hide what is being done. It stays where it is with Reduce Motion.</summary>
    public bool LooksClose { get; private set; }

    /// <param name="at">Somebody the rescuer kneels by; or, at the wheel, the load on the arm.</param>
    public void LookCloseAt(Vector3 at)
    {
        closeEye = IsMounted ? at + Vector3.up * 0.4f : (transform.position + at) * 0.5f + Vector3.up * 1.05f;
        closeDistance = IsMounted ? 6.5f : cameraDistance * CloseUp;
        LooksClose = !GameSettings.ReduceMotion;
        // As little round as gives it room; if nowhere does, to where there is most.
        float facing = MapGeometry.Heading(new Vector2(at.x - transform.position.x, at.z - transform.position.z));
        float most = 0f, best = CloseAngles[0];
        foreach (float side in CloseAngles)
        {
            float room = Behind(closeEye, Quaternion.Euler(18f, facing + side, 0f) * Vector3.back, closeDistance);
            if (room <= most + 0.01f) continue;
            most = room;
            best = side;
        }
        swing = Mathf.DeltaAngle(camYaw, facing + best);
    }

    public void LookAway() => LooksClose = false;

    /// <summary>How far round the camera may go (degrees), the best first; and how much nearer.</summary>
    static readonly float[] CloseAngles = { 48f, -48f, 80f, -80f, 115f, -115f, 150f, -150f };
    const float CloseUp = 0.72f;
    Vector3 closeEye;
    float swing, closeDistance;
    /// <summary>The most they can do with what they are carrying (m/s). Set every frame by whatever they carry; forgotten the next.</summary>
    public float SpeedLimit { get; set; } = float.MaxValue;

    CharacterController body;
    CinemachineCamera pov;
    Transform camRig;
    Vector3 velocity, lastGood;
    float yaw, camYaw, camPitch, shownDistance, fall, stumbleUntil, lastLookAt, kneel, nextStepAt, close, indoors, crouch, backBy;
    Renderer[] skin;
    Vector2 smoothedLook;
    bool wantCursor;

    // Statics do not survive a script reload in Play mode; OnEnable runs again afterwards and Awake does not.
    void OnEnable() => Instance = this;

    void OnDisable() { if (Instance == this) Instance = null; }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        body.radius = 0.32f;
        body.height = 1.7f;
        body.center = Vector3.up * 0.87f;
        body.stepOffset = 0.45f;            // the rubble at the way out of a fallen house is up to 0.41 m high
        body.slopeLimit = 48f;
        body.skinWidth = 0.04f;
        yaw = camYaw = transform.eulerAngles.y;
        camPitch = 14f;
        lastGood = transform.position;
        BuildCamera();
    }

    void Start()
    {
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.FindFor(characterId) ?? library.RandomRescuer() : null;
        if (entry != null) Animator = CharacterRig.Spawn(entry, transform, CharacterPose.Idle);
        if (Animator == null) Debug.LogWarning("FootRescuer: the character failed to spawn. Run Bayanihan > Rebuild Character Library.", this);
        else
        {
            Animator.animateWithinDistance = 0f;
            var skin = CharacterSkin.Load();         // null with the new model, which brings her as she is
            if (skin != null) skin.ApplyTo(Animator);
        }
        Cursor(true);
    }

    void BuildCamera()
    {
        // Root level: as a child of the rescuer it would swing every time they turned.
        camRig = new GameObject("FootCamera").transform;
        var go = new GameObject("Camera");
        go.transform.SetParent(camRig, false);
        pov = go.AddComponent<CinemachineCamera>();
        pov.Lens.FieldOfView = fieldOfView;
        pov.Lens.NearClipPlane = 0.08f;
        pov.Priority = 20;
        PlaceCamera();
    }

    void OnDestroy()
    {
        if (camRig != null) Destroy(camRig.gameObject);
        Cursor(false);
    }

    void Cursor(bool locked)
    {
        wantCursor = locked;
        if (!lockCursor) return;
        bool now = locked && !InputHelper.GameplayLocked && !InputHelper.TouchActive;
        UnityEngine.Cursor.lockState = now ? CursorLockMode.Locked : CursorLockMode.None;
        UnityEngine.Cursor.visible = !now;
    }

    // ------------------------------------------------------------------ each frame
    void Update()
    {
        bool wanted = wantCursor && !InputHelper.GameplayLocked && !InputHelper.TouchActive;
        if (lockCursor && (UnityEngine.Cursor.lockState == CursorLockMode.Locked) != wanted) Cursor(wantCursor);

        pov.Lens.FieldOfView = fieldOfView + GameSettings.FieldOfView - GameSettings.DefaultFieldOfView;
        Look();
        if (IsMounted) velocity = Vector3.zero;
        else Walk(Time.deltaTime);
        Pose(Time.deltaTime);
        SpeedLimit = float.MaxValue;
    }

    void LateUpdate() => PlaceCamera();

    void Look()
    {
        Vector2 d = InputHelper.GameplayLocked ? Vector2.zero : InputHelper.LookDelta();
        float k = lookSmoothing <= 0f ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / lookSmoothing);
        smoothedLook = Vector2.Lerp(smoothedLook, d, k);
        if (smoothedLook.sqrMagnitude < 1e-6f) smoothedLook = Vector2.zero;
        if (smoothedLook != Vector2.zero || TouchInput.LookHeld) lastLookAt = Time.time;
        camYaw += smoothedLook.x * lookSensitivity;
        camPitch = Mathf.Clamp(camPitch - smoothedLook.y * lookSensitivity, pitchRange.x, pitchRange.y);
        if (!InputHelper.GameplayLocked) cameraDistance = Mathf.Clamp(cameraDistance - InputHelper.ZoomDelta(), minCameraDistance, maxCameraDistance);

        // The HOSE button is a stick too: the thumb that holds it swings the aim.
        if ((Aims || IsMounted && Vehicle.Hose != null && Vehicle.Hose.IsSpraying) && TouchInput.Aim != Vector2.zero)
        {
            camYaw += TouchInput.Aim.x * 60f * Time.deltaTime;
            camPitch = Mathf.Clamp(camPitch - TouchInput.Aim.y * 35f * Time.deltaTime, pitchRange.x, pitchRange.y);
            lastLookAt = Time.time;
        }

        // Behind the vehicle again once the player has stopped looking round, the way the boat's camera does it.
        if (IsMounted && Time.time > lastLookAt + recenterDelay && Vehicle.Speed > 0.5f && !Vehicle.IsWorking)
        {
            float t = recenterSpeed * Mathf.Clamp01(Vehicle.Speed / 4f) * Time.deltaTime;
            camYaw = Mathf.MoveTowardsAngle(camYaw, Vehicle.transform.eulerAngles.y, t);
            camPitch = Mathf.MoveTowards(camPitch, 16f, t * 0.3f);
        }
    }

    void Walk(float dt)
    {
        if (dt <= 0f) return;
        Vector2 stick = IsStumbling || Busy ? Vector2.zero : InputHelper.Move();
        float push = Mathf.Clamp01(stick.magnitude);
        Vector3 way = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(stick.x, 0f, stick.y);
        float top = push >= runFrom ? runSpeed : Mathf.Lerp(0f, walkSpeed, push / runFrom);
        if (Aftershock.Shaking) top = Mathf.Min(top, braceSpeed);
        top = Mathf.Min(top, SpeedLimit);
        Vector3 wish = push > 0.01f ? way.normalized * top : Vector3.zero;
        if (WalksBackTo.HasValue) wish = Back();

        Vector3 flat = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), wish, acceleration * dt);
        if (Leash.HasValue)
        {
            // At the end of the hose: along the circle, but no further out.
            Vector3 from = Vector3.ProjectOnPlane(transform.position - Leash.Value.to, Vector3.up);
            if (from.magnitude > Leash.Value.reach && Vector3.Dot(flat, from) > 0f) flat = Vector3.ProjectOnPlane(flat, from.normalized);
        }
        if (Aims) yaw = Mathf.MoveTowardsAngle(yaw, camYaw, turnSpeed * dt);
        else if (wish.sqrMagnitude > 0.01f)
            yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg, turnSpeed * dt);
        else if ((Kneeling || Busy) && (WorkAt - transform.position).sqrMagnitude > 0.04f)
            yaw = Mathf.MoveTowardsAngle(yaw, MapGeometry.Heading(new Vector2(WorkAt.x - transform.position.x, WorkAt.z - transform.position.z)), turnSpeed * dt);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        fall = body.isGrounded ? -2f : fall - 18f * dt;
        // Too steep to stand on: down it, whatever the stick says, so rubble can be brushed against but not perched on.
        // Asked of the ground straight below, not of what is touched: the edge of a kerb is touched at a slant too.
        Vector3 slide = Vector3.zero;
        if (body.isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out var below, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && below.collider != body && below.normal.y < Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad) && !IsStep(below))
            slide = new Vector3(below.normal.x, 0f, below.normal.z).normalized * 2.5f;
        velocity = flat;
        body.Move((flat + slide + Vector3.up * fall) * dt);
        KeepOnTheMap();

        if (body.isGrounded && Speed > 0.5f && Time.time >= nextStepAt)
        {
            nextStepAt = Time.time + Mathf.Lerp(0.55f, 0.3f, Speed / runSpeed);
            QuakeSounds.At(QuakeSound.Step, transform.position, 0.35f);
        }
    }

    /// <summary>The slanted side of a kerb: flat ground is one step up from here. It must not push back somebody who walks slowly.</summary>
    bool IsStep(RaycastHit side)
    {
        Vector3 up = new Vector3(-side.normal.x, 0f, -side.normal.z).normalized * 0.3f;
        return Physics.Raycast(side.point + up + Vector3.up * (body.stepOffset + 0.05f), Vector3.down, out var top, body.stepOffset + 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
               && top.normal.y > 0.9f;
    }

    /// <summary>The next step of the way back. It ends there, or after a few seconds whatever happens.</summary>
    Vector3 Back()
    {
        if (backBy <= 0f) backBy = Time.time + 8f;
        Vector3 to = Vector3.ProjectOnPlane(WalksBackTo.Value - transform.position, Vector3.up);
        if (to.magnitude < 0.4f || Time.time > backBy) { WalksBackTo = null; backBy = 0f; return Vector3.zero; }
        var path = new NavMeshPath();
        if (NavMesh.SamplePosition(transform.position, out var here, 1.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(WalksBackTo.Value, out var there, 2f, NavMesh.AllAreas)
            && NavMesh.CalculatePath(here.position, there.position, NavMesh.AllAreas, path) && path.corners.Length > 2)
            foreach (var c in path.corners)
            {
                Vector3 next = Vector3.ProjectOnPlane(c - transform.position, Vector3.up);
                if (next.magnitude > 0.35f) { to = next; break; }
            }
        return to.normalized * 2.4f;
    }

    /// <summary>Whatever happens, nobody is lost under the ground: back to the last place they stood.</summary>
    void KeepOnTheMap()
    {
        if (body.isGrounded && NavMesh.SamplePosition(transform.position, out var at, 0.6f, NavMesh.AllAreas)) lastGood = at.position;
        if (transform.position.y < lastGood.y - 4f) Teleport(lastGood, yaw);
    }

    /// <summary>Puts them somewhere at once, with the camera behind them.</summary>
    public void Teleport(Vector3 to, float facing)
    {
        bool was = body.enabled;
        body.enabled = false;
        transform.SetPositionAndRotation(to, Quaternion.Euler(0f, facing, 0f));
        body.enabled = was;
        yaw = camYaw = facing;
        fall = 0f;
        velocity = Vector3.zero;
        lastGood = to;
        shownDistance = 0f;
        PlaceCamera();
    }

    /// <summary>Knocked off their stride: they stop dead for a moment. Nobody is hurt.</summary>
    public void Stumble(float seconds, Vector3 push = default)
    {
        stumbleUntil = Time.time + seconds;
        velocity = Vector3.zero;
        if (!IsMounted && push != Vector3.zero) StartCoroutine(Pushed(push, 0.35f));
    }

    /// <summary>If something now stands where they stood, they are moved to the nearest clear ground.</summary>
    public void StepClear()
    {
        Vector3 feet = transform.position + Vector3.up * 0.55f;
        bool inside = false;
        foreach (var c in Physics.OverlapCapsule(feet, feet + Vector3.up * 0.8f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            inside |= c != body;
        if (inside && NavMesh.SamplePosition(transform.position, out var near, 8f, NavMesh.AllAreas)) Teleport(near.position, yaw);
    }

    System.Collections.IEnumerator Pushed(Vector3 by, float seconds)
    {
        for (float t = 0f; t < seconds && !IsMounted; t += Time.deltaTime)
        {
            body.Move((by / seconds + Vector3.down) * Time.deltaTime);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ in and out of a vehicle
    /// <summary>Into the driver's seat. The vehicle calls this; see <see cref="RescueVehicle.Enter"/>.</summary>
    public void Mount(RescueVehicle vehicle, Transform seat)
    {
        Vehicle = vehicle;
        body.enabled = false;
        velocity = Vector3.zero;
        transform.SetParent(seat, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        camYaw = vehicle.transform.eulerAngles.y;
        camPitch = 16f;
        shownDistance = 0f;
    }

    /// <summary>Out again, standing at <paramref name="at"/>.</summary>
    public void Dismount(Vector3 at)
    {
        transform.SetParent(null, true);
        float facing = Vehicle != null ? Vehicle.transform.eulerAngles.y : yaw;
        Vehicle = null;
        float keepYaw = camYaw;
        body.enabled = true;
        Teleport(at, facing);
        camYaw = keepYaw;
    }

    // ------------------------------------------------------------------ what it looks like
    void Pose(float dt)
    {
        if (Animator == null) return;
        bool covers = Covers && !IsMounted, kneeling = (Kneeling || covers) && !IsMounted;
        kneel = Mathf.MoveTowards(kneel, kneeling ? 1f : 0f, dt * 5f);
        var o = Animator.Overlays & ~(PoseOverlay.Seated | PoseOverlay.HoldOn | PoseOverlay.Kneel | PoseOverlay.Run | PoseOverlay.Limp | PoseOverlay.Cover | PoseOverlay.ShoutCall | PoseOverlay.Crouch);
        bool low = Crouches && !IsMounted && !kneeling;
        if (IsMounted)
        {
            Animator.Play(CharacterPose.Idle);
            o |= PoseOverlay.Seated | PoseOverlay.HoldOn;
            Vector3 wheel = Vehicle.WheelPoint;
            Animator.LeftHandPoint = wheel - Vehicle.transform.right * 0.17f;
            Animator.RightHandPoint = wheel + Vehicle.transform.right * 0.17f;
        }
        else
        {
            float v = Speed;
            Animator.Play(v > 0.15f && !kneeling ? CharacterPose.Walk : CharacterPose.Idle);
            Animator.SpeedScale = v > 0.15f ? Mathf.Clamp(v / Animator.Entry.WalkPace, 0.7f, 2.6f) : 1f;
            if (low) o |= PoseOverlay.Crouch; else if (v > 3f) o |= PoseOverlay.Run;
            if (Calls) o |= PoseOverlay.ShoutCall;
            if (kneel > 0.5f) o |= covers ? PoseOverlay.Cover : PoseOverlay.Kneel;
            if (IsStumbling || (Aftershock.Shaking && !kneeling)) o |= PoseOverlay.Limp;       // bent over, bracing
            if (Hands.HasValue && kneel <= 0.5f) { o |= PoseOverlay.HoldOn; Animator.LeftHandPoint = Hands.Value.left; Animator.RightHandPoint = Hands.Value.right; }
            Hands = null;
        }
        Animator.Overlays = o;
        Animator.transform.localPosition = Vector3.down * (IsMounted ? CharacterPoses.SeatDrop(Animator) : kneel > 0.5f ? (covers ? CharacterPoses.CoverDrop(Animator) : CharacterPoses.KneelDrop(Animator)) : low ? CharacterPoses.CrouchDrop(Animator) : 0f);
        // The model may face the other way along its own axis than the rescuer goes.
        Animator.transform.localRotation = Animator.ForwardSign() < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
    }

    // ------------------------------------------------------------------ the camera
    static readonly RaycastHit[] hits = new RaycastHit[24];

    void PlaceCamera()
    {
        if (camRig == null) return;
        Vector3 eye = IsMounted ? Vehicle.CameraPivot : transform.position + Vector3.up * eyeHeight;
        Quaternion look = Quaternion.Euler(camPitch, camYaw, 0f);
        close = Mathf.MoveTowards(close, LooksClose ? 1f : 0f, Time.deltaTime * 1.5f);
        if (close > 0f)
        {
            float k = Mathf.SmoothStep(0f, 1f, close);
            eye = Vector3.Lerp(eye, closeEye, k);
            look = Quaternion.Euler(Mathf.Lerp(camPitch, Mathf.Max(camPitch, 18f), k), camYaw + swing * k, 0f);
        }
        float wanted = Mathf.Lerp(IsMounted ? Vehicle.cameraDistance * (cameraDistance / 4.4f) : cameraDistance, closeDistance, close);
        // Indoors at the shoulder; under smoke low enough to see feet and bed legs, whichever way they look.
        indoors = Mathf.MoveTowards(indoors, Indoors && !IsMounted ? 1f : 0f, Time.deltaTime * 2.5f);
        crouch = Mathf.MoveTowards(crouch, Crouches && !IsMounted ? 1f : 0f, Time.deltaTime * 2.5f);
        if (indoors > 0f)
        {
            wanted = Mathf.Lerp(wanted, IndoorDistance, Mathf.SmoothStep(0f, 1f, indoors) * (1f - close));
            float over = Mathf.Sin(camPitch * Mathf.Deg2Rad) * wanted;
            float low = transform.position.y + Mathf.Clamp(1.02f - Mathf.Max(0f, over), 0.3f, 0.86f);
            eye.y = Mathf.Lerp(eye.y, low, Mathf.SmoothStep(0f, 1f, crouch) * (1f - close));
            Vector3 aside = look * Vector3.right * (0.32f * indoors * (1f - close));
            eye += aside.normalized * Mathf.Max(0f, Behind(eye, aside.normalized, 0.32f, 0.15f, 0f) * indoors * (1f - close));
        }
        // Where there are rooms and an alley to go into, it may come right up to their back rather than into a wall.
        bool tight = FireGround.Instance != null;
        float room = Behind(eye, look * Vector3.back, wanted, tight ? 0.12f : clearance, tight ? 0.05f : 0.4f);
        ShowSelf(IsMounted || room > 0.75f);
        // Pull in at once (a wall must never come between), ease back out.
        shownDistance = shownDistance <= 0f || room < shownDistance ? room : Mathf.MoveTowards(shownDistance, room, 6f * Time.deltaTime);
        camRig.SetPositionAndRotation(eye, look);
        pov.transform.localPosition = Aftershock.CameraShake + Vector3.back * shownDistance;
    }

    /// <summary>How far back the camera can go before it touches something fixed. Anything with a body (vehicles, people, loose pieces) is not in the way.</summary>
    float Behind(Vector3 eye, Vector3 back, float wanted) => Behind(eye, back, wanted, clearance);

    /// <summary>In the smallest corner of a room their own back would fill the screen: then only their shadow is left.</summary>
    void ShowSelf(bool on)
    {
        if (Animator == null) return;
        if (skin == null) skin = Animator.GetComponentsInChildren<Renderer>(true);
        if (skin.Length == 0 || skin[0] == null) return;
        var how = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        if (skin[0].shadowCastingMode != how && (!on || selfHidden)) foreach (var r in skin) if (r != null) r.shadowCastingMode = how;
        selfHidden = !on;
    }

    bool selfHidden;
    /// <summary>The camera is so close that their body is not drawn: what they wear must not be either.</summary>
    public bool SelfHidden => selfHidden;
    /// <summary>How far behind the shoulder the camera stands in a room (metres).</summary>
    const float IndoorDistance = 1.7f;
    const float SmallBall = 0.06f;

    float Behind(Vector3 eye, Vector3 back, float wanted, float clearance, float least = 0.4f)
    {
        // Layer 2 is window bars and hot doorways: solid to the camera as it is to people.
        int mask = (Physics.DefaultRaycastLayers | (indoors > 0f ? 1 << 2 : 0)) & ~(1 << FloatingDebris.Layer);
        float best = wanted;
        bool touches = false;
        // A burnt shack's sheets are single skins, and the camera may come at one from behind.
        bool both = Physics.queriesHitBackfaces;
        if (FireGround.Instance != null) Physics.queriesHitBackfaces = true;
        int n = Physics.SphereCastNonAlloc(eye, clearance, back, hits, wanted, mask, QueryTriggerInteraction.Ignore);
        Physics.queriesHitBackfaces = both;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider.attachedRigidbody != null || hits[i].collider == body) continue;
            if (hits[i].distance > 0f) best = Mathf.Min(best, hits[i].distance);
            // Their head is so near a wall that the ball starts inside it, and says nothing of how far off it is.
            else if (FireGround.Instance != null) { touches = true; if (hits[i].collider.Raycast(new Ray(eye, back), out var wall, wanted)) best = Mathf.Min(best, wall.distance - clearance); }
        }
        // Along that wall a thin line slips past sills and pipes: a smaller ball does not.
        if (touches && clearance > SmallBall) best = Mathf.Min(best, Behind(eye, back, best, SmallBall, least));
        return Mathf.Max(least, best);
    }
}
