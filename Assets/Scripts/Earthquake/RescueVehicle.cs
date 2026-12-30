using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One of the three rescue vehicles: a simple, forgiving machine. It keeps itself upright and on the ground (four rays, the
/// body leans with what they find), goes where it is steered, stops for people, and is parked solid whenever nobody drives it.
/// The hose is <see cref="FireHose"/> and the digger's arm <see cref="LiftArm"/>, beside this on the fire truck and the tractor.
/// The prefabs are made by VehicleImporter.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class RescueVehicle : MonoBehaviour
{
    public VehicleKind kind = VehicleKind.Ambulance;
    [Tooltip("As the prompts call it.")]
    public string displayName = "ambulance";

    [Header("Driving")]
    public float topSpeed = 9f;
    [Tooltip("Top speed on broken road (RoughRoad).")]
    public float roughSpeed = 9f;
    public float reverseSpeed = 4f;
    public float acceleration = 5f, braking = 11f;
    [Tooltip("Axle to axle (metres) and the most the front wheels turn (degrees): together they give the turning circle.")]
    public float wheelBase = 3.1f, maxSteer = 40f;
    [Tooltip("Tracks: turns where it stands, this fast (degrees per second). 0 = it has wheels.")]
    public float spinRate;
    [Tooltip("How many patients it takes.")]
    public int capacity;

    [Header("Parts (set by the importer)")]
    public BoxCollider hull;
    [Tooltip("Everything drawn: it leans with the ground while the colliders stay level.")]
    public Transform chassis;
    public Transform driverSeat, partnerSeat;
    [Tooltip("Where the driver's hands are: the middle of the steering wheel or the levers.")]
    public Transform wheelPoint;
    public Transform[] wheels = new Transform[0], steered = new Transform[0];
    public float wheelRadius = 0.35f;
    [Tooltip("The rear doors, or empty. They swing out while a patient is loaded.")]
    public Transform[] rearDoors = new Transform[0];
    public Renderer[] lightBars = new Renderer[0];
    public Renderer[] tracks = new Renderer[0];

    [Header("Camera")]
    public float cameraDistance = 8.5f, cameraHeight = 2.6f;

    /// <summary>Every vehicle in the scene.</summary>
    public static readonly List<RescueVehicle> All = new List<RescueVehicle>();

    /// <summary>The patients on board (the ambulance).</summary>
    public readonly List<LandCase> Patients = new List<LandCase>();
    public bool IsDriven { get; private set; }
    /// <summary>Speed over the ground (m/s).</summary>
    public float Speed => IsDriven ? new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude : 0f;
    public bool IsStopped => Speed < 0.6f;
    /// <summary>The hose is running or the arm is moving: the camera stays where the player points it.</summary>
    public bool IsWorking { get; set; }
    public bool IsFull => Patients.Count >= capacity;
    /// <summary>Knocks hard enough to count against a clean run.</summary>
    public int HardStrikes { get; private set; }
    /// <summary>It has been trying to move for a while and cannot: the player is offered a reset.</summary>
    public bool IsWedged { get; private set; }
    public bool HeadlightsOn { get; private set; }
    /// <summary>A hose is out: it stays where it is until that has been taken in.</summary>
    public bool Tied { get; set; }
    /// <summary>Somebody is standing in the way, and it will not go on.</summary>
    public bool HeldForPeople { get; private set; }
    public Vector3 WheelPoint => wheelPoint != null ? wheelPoint.position : transform.position + transform.up * 1.4f + transform.forward;
    public Vector3 CameraPivot => transform.position + Vector3.up * cameraHeight;
    /// <summary>Behind it, on the ground: where patients are loaded and unloaded.</summary>
    public Vector3 RearPoint => transform.TransformPoint(new Vector3(hull.center.x, 0f, hull.center.z - hull.size.z * 0.5f - 0.9f));
    public FireHose Hose { get; private set; }
    public LiftArm Arm { get; private set; }

    const float WedgedAfter = 8f, ShufflingAfter = 30f, ShufflingIn = 10f, StrikeSpeed = 3.5f;

    Rigidbody rb;
    NavMeshObstacle carve;
    Light[] beams;
    float forwardSpeed, steer, spin, doorsUntil, doorAngle, tryingFor, shufflingFor, nextStrikeAt, nextBlinkAt, blinkUntil, trackRoll;
    Vector3 triedFrom, shufflesFrom, home;
    Quaternion homeFacing, lean = Quaternion.identity;
    MaterialPropertyBlock block;
    AudioSource engine, siren;
    float sirenLeft;
    int blinkSide;

    static readonly int Emission = Shader.PropertyToID("_EmissionColor"), MapOffset = Shader.PropertyToID("_BaseMap_ST");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.isKinematic = true;
        Hose = GetComponent<FireHose>();
        Arm = GetComponent<LiftArm>();
        carve = gameObject.AddComponent<NavMeshObstacle>();
        carve.shape = NavMeshObstacleShape.Box;
        carve.center = new Vector3(hull.center.x, 1f, hull.center.z);
        carve.size = new Vector3(hull.size.x, 2f, hull.size.z);
        carve.carving = true;
        home = transform.position;
        homeFacing = transform.rotation;
        block = new MaterialPropertyBlock();
    }

    void Start()
    {
        engine = QuakeSounds.Loop(kind == VehicleKind.Tractor ? QuakeSound.EngineTractor : kind == VehicleKind.FireTruck ? QuakeSound.EngineTruck : QuakeSound.EngineAmbulance, transform);
        siren = kind == VehicleKind.Tractor ? null : QuakeSounds.Loop(QuakeSound.Siren, transform);
        // On its own four wheels from the start: parked half over a kerb, some of them would hang in the air.
        if (Corners(out float y, out var slope)) { lean = slope; transform.position = new Vector3(transform.position.x, y, transform.position.z); }
    }

    // ------------------------------------------------------------------ in and out
    /// <summary>Metres from a point on the ground to the nearest side of it.</summary>
    public float DistanceTo(Vector3 p)
    {
        Vector3 local = transform.InverseTransformPoint(p) - hull.center;
        float dx = Mathf.Max(0f, Mathf.Abs(local.x) - hull.size.x * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(local.z) - hull.size.z * 0.5f);
        return new Vector2(dx, dz).magnitude;
    }

    public void Enter(FootRescuer driver)
    {
        IsDriven = true;
        carve.enabled = false;
        rb.isKinematic = false;
        forwardSpeed = 0f;
        ForgetWedge();
        sirenLeft = 5f;
        driver.Mount(this, driverSeat);
    }

    /// <summary>The driver gets out beside it, on whichever side there is room. False (and nothing happens) if it is still moving.</summary>
    public bool Exit(FootRescuer driver)
    {
        if (!IsStopped) return false;
        driver.Dismount(ExitPoint(0));
        Park();
        return true;
    }

    /// <summary>Stands it still and solid, as when nobody has touched it.</summary>
    void Park()
    {
        IsDriven = false;
        IsWorking = false;
        if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        rb.isKinematic = true;
        carve.enabled = true;
        ForgetWedge();
    }

    /// <summary>
    /// A clear place to stand beside it: the driver's side first, then the other, then behind and in front.
    /// <paramref name="skip"/> leaves out that many (the partner takes the next one).
    /// </summary>
    public Vector3 ExitPoint(int skip)
    {
        float x = hull.size.x * 0.5f + 0.75f, z = driverSeat != null ? transform.InverseTransformPoint(driverSeat.position).z : 0f;
        float back = hull.center.z - hull.size.z * 0.5f - 0.9f, front = hull.center.z + hull.size.z * 0.5f + 0.9f;
        var spots = new[] { new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(-x, 0f, 0f), new Vector3(x, 0f, 0f), new Vector3(0f, 0f, back), new Vector3(0f, 0f, front), new Vector3(-x, 0f, back), new Vector3(x, 0f, back) };
        foreach (var spot in spots)
        {
            Vector3 at = transform.TransformPoint(spot);
            if (!Ground(at, out float y, out _)) continue;
            at.y = y + 0.05f;
            if (Mathf.Abs(y - transform.position.y) > 1f) continue;
            if (Physics.CheckCapsule(at + Vector3.up * 0.55f, at + Vector3.up * 1.5f, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            // Not through a wall that stands close beside it.
            if (Physics.Linecast(transform.TransformPoint(new Vector3(0f, 1.6f, spot.z)), at + Vector3.up * 1.2f, out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && wall.collider.attachedRigidbody != rb) continue;
            if (skip-- > 0) continue;
            return at;
        }
        return NavMesh.SamplePosition(transform.position, out var near, 8f, NavMesh.AllAreas) ? near.position : transform.TransformPoint(spots[0]);
    }

    // ------------------------------------------------------------------ driving
    void FixedUpdate()
    {
        if (!IsDriven) return;
        float dt = Time.fixedDeltaTime;
        Vector2 stick = InputHelper.Move();
        bool still = Tied || Aftershock.Shaking || (Arm != null && Arm.IsLifting);
        if (still) stick = Vector2.zero;

        // Tracks turn on the spot; wheels only as they roll.
        steer = Mathf.MoveTowards(steer, stick.x * maxSteer / (1f + Mathf.Abs(forwardSpeed) * 0.09f), 130f * dt);
        bool rough = RoughRoad.IsAt(transform.position);
        float top = rough ? Mathf.Min(topSpeed, roughSpeed) : topSpeed;
        float want = stick.y >= 0f ? stick.y * top : stick.y * reverseSpeed;
        // Steering alone creeps it forward, so a thumb pushed sideways still turns a wheeled vehicle round.
        if (spinRate <= 0f && Mathf.Abs(stick.y) < 0.25f && Mathf.Abs(stick.x) > 0.4f) want = 2f * (forwardSpeed < -0.3f ? -1f : 1f);

        // It stops for people by itself: nobody can be run over.
        HeldForPeople = false;
        if (Mathf.Abs(want) > 0.05f && SomebodyInTheWay(Mathf.Sign(want))) { want = 0f; HeldForPeople = true; }

        // What it really does, not what it was told: against a wall the speed is gone.
        float going = Vector3.Dot(rb.linearVelocity, transform.forward);
        forwardSpeed = Mathf.Abs(going) < Mathf.Abs(forwardSpeed) * 0.5f ? going : forwardSpeed;
        bool slowing = still || HeldForPeople || Mathf.Abs(want) < Mathf.Abs(forwardSpeed) || want * forwardSpeed < 0f;
        forwardSpeed = Mathf.MoveTowards(forwardSpeed, want, (slowing ? braking : acceleration) * dt);

        float turn = spinRate > 0f ? stick.x * spinRate * Mathf.Deg2Rad * (stick.y < -0.2f ? -1f : 1f)
                                   : forwardSpeed / wheelBase * Mathf.Tan(steer * Mathf.Deg2Rad);
        rb.angularVelocity = Vector3.up * turn;

        // The ground under four corners holds it up; with none there it falls.
        float vertical = rb.linearVelocity.y - 18f * dt;
        if (Corners(out float height, out Quaternion slope))
        {
            float off = height - transform.position.y;
            if (off > -0.35f) vertical = Mathf.Clamp(off * 9f, -4f, 5f);
            lean = Quaternion.Slerp(lean, slope, 1f - Mathf.Exp(-8f * dt));
        }
        rb.linearVelocity = transform.forward * forwardSpeed + Vector3.up * vertical;
        if (transform.position.y < home.y - 12f) PutBack();

        if (rough && Mathf.Abs(forwardSpeed) > 1.5f) QuakeFx.Dust(RearPoint, 0.5f * Mathf.Abs(forwardSpeed) / topSpeed);
        WatchForWedging(stick, dt);
    }

    /// <summary>The nearest ground under a point near the vehicle, not counting the vehicle itself or anything loose.</summary>
    bool Ground(Vector3 at, out float y, out Vector3 normal)
    {
        y = 0f; normal = Vector3.up;
        float best = float.NegativeInfinity;
        int n = Physics.RaycastNonAlloc(new Vector3(at.x, transform.position.y + 1.1f, at.z), Vector3.down, hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider.attachedRigidbody != null || hits[i].collider is CharacterController || hits[i].point.y <= best) continue;
            best = y = hits[i].point.y;
            normal = hits[i].normal;
        }
        return best > float.NegativeInfinity;
    }

    static readonly RaycastHit[] hits = new RaycastHit[12];
    static readonly Collider[] touching = new Collider[16];

    bool Corners(out float height, out Quaternion slope)
    {
        float x = hull.size.x * 0.4f, z = hull.size.z * 0.36f, cz = hull.center.z;
        height = 0f;
        slope = lean;
        int found = 0;
        var y = new Vector4(float.NaN, float.NaN, float.NaN, float.NaN);
        for (int i = 0; i < 4; i++)
        {
            if (!Ground(transform.TransformPoint(new Vector3(i % 2 == 0 ? -x : x, 0f, cz + (i < 2 ? z : -z))), out float at, out _)) continue;
            y[i] = at;
            height += at;
            found++;
        }
        if (found == 0) return false;
        height /= found;
        if (found == 4)
        {
            float pitch = Mathf.Atan2((y[2] + y[3] - y[0] - y[1]) * 0.5f, z * 2f) * Mathf.Rad2Deg, roll = Mathf.Atan2((y[1] + y[3] - y[0] - y[2]) * 0.5f, x * 2f) * Mathf.Rad2Deg;
            slope = Quaternion.Euler(Mathf.Clamp(pitch, -14f, 14f), 0f, Mathf.Clamp(roll, -10f, 10f));
        }
        return true;
    }

    bool SomebodyInTheWay(float direction)
    {
        float half = hull.size.x * 0.5f + 0.35f, nose = hull.size.z * 0.5f, reach = 1.2f + Mathf.Abs(forwardSpeed) * 0.55f;
        bool Ahead(Vector3 p)
        {
            Vector3 local = transform.InverseTransformPoint(p) - hull.center;
            float along = local.z * direction - nose;
            return Mathf.Abs(local.x) < half && along > -0.6f && along < reach && Mathf.Abs(p.y - transform.position.y) < 1.5f;
        }
        foreach (var c in LandCase.All) if (c.IsOnTheStreet && Ahead(c.transform.position)) { c.MakeWay(transform); return true; }
        foreach (var n in Neighbour.All) if (Ahead(n.transform.position)) { n.MakeWay(transform); return true; }
        return false;
    }

    // ------------------------------------------------------------------ knocks, and getting stuck
    void OnCollisionEnter(Collision c)
    {
        if (!IsDriven || Time.time < nextStrikeAt) return;
        Vector3 v = Vector3.ProjectOnPlane(c.relativeVelocity, Vector3.up);
        if (v.magnitude < StrikeSpeed || c.GetContact(0).normal.y > 0.7f) return;
        nextStrikeAt = Time.time + 1.5f;
        HardStrikes++;
        QuakeSounds.At(QuakeSound.Thud, c.GetContact(0).point, 0.7f);
        QuakeFx.Puff(c.GetContact(0).point, 0.6f);
        Aftershock.Jolt(0.12f);
        if (LandMission.Instance != null) LandMission.Instance.SetStatus("Careful! That was a hard knock.", 2f);
    }

    /// <summary>A piece of debris came down on it.</summary>
    public void HitByDebris(Vector3 at) => QuakeSounds.At(QuakeSound.Thud, at, 0.6f);

    void WatchForWedging(Vector2 stick, float dt)
    {
        // Going back and forth in one place and never getting out of it is being stuck too.
        if ((transform.position - shufflesFrom).sqrMagnitude > ShufflingIn * ShufflingIn) { shufflesFrom = transform.position; shufflingFor = 0f; }
        else if (stick.sqrMagnitude >= 0.1f && !IsWorking) shufflingFor += dt;
        // A tracked vehicle turning on the spot is not stuck. One between a pole and somebody who stands there is.
        if (stick.sqrMagnitude < 0.1f || Mathf.Abs(rb.angularVelocity.y) > 0.25f || (transform.position - triedFrom).sqrMagnitude > 1.2f * 1.2f)
        {
            if (stick.sqrMagnitude >= 0.1f || (transform.position - triedFrom).sqrMagnitude > 1.5f * 1.5f) ClearWedge();
            return;                 // letting go of the stick does not take the offer away
        }
        tryingFor += dt;
        if (tryingFor >= WedgedAfter) IsWedged = true;
    }

    void ClearWedge()
    {
        IsWedged = shufflingFor >= ShufflingAfter;
        tryingFor = 0f;
        triedFrom = transform.position;
    }

    /// <summary>Somebody new drives, or it stands somewhere else: nothing counts any more.</summary>
    void ForgetWedge()
    {
        shufflingFor = 0f;
        shufflesFrom = transform.position;
        ClearWedge();
    }

    /// <summary>Puts it back on the nearest clear stretch of road, pointing the way it was nearest to pointing.</summary>
    public void PutBack()
    {
        var road = LandMission.Instance != null ? LandMission.Instance.road : null;
        Vector3 best = home;
        Quaternion facing = homeFacing;
        float nearest = float.MaxValue;
        for (int i = 0; road != null && i + 1 < road.Length; i++)
        {
            Vector3 way = road[i + 1] - road[i];
            way.y = 0f;
            if (way.sqrMagnitude > 100f || way.sqrMagnitude < 0.01f) continue;      // the gap between two streets
            float d = (road[i] - transform.position).sqrMagnitude;
            if (d >= nearest) continue;
            var turned = Quaternion.LookRotation(Vector3.Dot(way, transform.forward) >= 0f ? way : -way);
            Vector3 half = new Vector3(hull.size.x * 0.5f + 0.15f, hull.size.y * 0.5f - 0.1f, hull.size.z * 0.5f + 0.3f);
            int n = Physics.OverlapBoxNonAlloc(road[i] + turned * hull.center + Vector3.up * 0.25f, half, touching, turned, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool clear = true;
            for (int k = 0; k < n && clear; k++) clear = touching[k].attachedRigidbody == rb;
            if (!clear) continue;
            nearest = d;
            best = road[i];
            facing = turned;
        }
        rb.position = best + Vector3.up * 0.1f;
        rb.rotation = facing;
        transform.SetPositionAndRotation(rb.position, facing);
        if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        forwardSpeed = 0f;
        ForgetWedge();
    }

    // ------------------------------------------------------------------ what it looks and sounds like
    /// <summary>Opens the rear doors for this long.</summary>
    public void OpenDoors(float seconds) => doorsUntil = Mathf.Max(doorsUntil, Time.time + seconds);

    public void ToggleHeadlights()
    {
        HeadlightsOn = !HeadlightsOn;
        if (beams == null)
        {
            beams = new Light[1];
            var go = new GameObject("Headlights");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1f, hull.center.z + hull.size.z * 0.5f);
            go.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            beams[0] = go.AddComponent<Light>();
            beams[0].type = LightType.Spot;
            beams[0].range = 32f;
            beams[0].spotAngle = 70f;
            beams[0].intensity = 14f;
            beams[0].color = new Color(1f, 0.95f, 0.82f);
        }
        beams[0].enabled = HeadlightsOn;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (chassis != null) chassis.localRotation = lean * Quaternion.AngleAxis(0f, Vector3.up);
        spin += forwardSpeed * (IsDriven ? 1f : 0f) * dt / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg;
        foreach (var w in wheels) if (w != null) w.localRotation = Quaternion.Euler(spin % 360f, 0f, 0f);
        foreach (var s in steered) if (s != null) s.localRotation = Quaternion.Euler(0f, steer, 0f);
        doorAngle = Mathf.MoveTowards(doorAngle, Time.time < doorsUntil ? 105f : 0f, 300f * dt);
        for (int i = 0; i < rearDoors.Length; i++) if (rearDoors[i] != null) rearDoors[i].localRotation = Quaternion.Euler(0f, i == 0 ? doorAngle : -doorAngle, 0f);

        Blink();
        // Under the report time stands still with the driver at the wheel: nothing drones on there.
        bool heard = IsDriven && !(RescueManager.Instance != null && RescueManager.Instance.GameOver);
        if (engine != null) QuakeSounds.Set(engine, heard ? 0.16f + 0.16f * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / topSpeed) : 0f, 0.75f + 0.5f * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / topSpeed));
        if (IsDriven) sirenLeft -= dt;
        if (siren != null) QuakeSounds.Set(siren, heard ? 0.22f * Mathf.Clamp01(sirenLeft) : 0f, 1f);
    }

    /// <summary>
    /// The light bar blinks one side then the other while it is driven. Every blink asks FlashLimiter, so all the vehicles
    /// together stay under three a second; with Reduce Motion it says no, and the bar is lit steadily.
    /// </summary>
    void Blink()
    {
        if (lightBars.Length == 0) return;
        if (IsDriven && Time.time >= nextBlinkAt)
        {
            nextBlinkAt = Time.time + 0.55f;
            if (FlashLimiter.Allow()) { blinkUntil = Time.time + 0.3f; blinkSide = 1 - blinkSide; }
        }
        for (int i = 0; i < lightBars.Length; i++)
        {
            if (lightBars[i] == null) continue;
            bool lit = IsDriven && (GameSettings.ReduceMotion || (Time.time < blinkUntil && i % 2 == blinkSide));
            Color c = i % 2 == 0 ? new Color(1f, 0.05f, 0.04f) : new Color(0.1f, 0.25f, 1f);
            block.SetColor(Emission, c * (lit ? (GameSettings.ReduceMotion ? 1.2f : 3f) : 0.12f));
            lightBars[i].SetPropertyBlock(block);
        }
    }
}
