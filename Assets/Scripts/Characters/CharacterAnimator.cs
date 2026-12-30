using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays one of a character's clips by sampling it directly, so it works no matter how the model was
/// imported (Animator, legacy Animation, controller or none). Added by CharacterRig.Spawn.
///
/// Callers only say Idle or Walk. Somebody whose stride is known then walks or runs at the pace they really go over the
/// ground, so their feet do not slide; stands now this way and now that; and talks with their hands while Talking is on.
/// Without a stride (the old model) the clip that was asked for plays at SpeedScale.
///
/// On top of the sampled clip it does what the clips cannot:
/// - cross-fades from the old pose into the new clip, so changing state never snaps the body;
/// - leans into a turn, glances about, and puts each foot on the ground it stands over (a kerb, a slope);
/// - applies pose overlays (seated legs, a raised arm waving for help...) after every sample - see CharacterPoses;
/// - reports where the waterline belongs for the current pose, so somebody treading water is wet to the
///   shoulders and somebody swimming lies along the surface, whatever their height.
/// </summary>
public class CharacterAnimator : MonoBehaviour
{
    [Tooltip("Each person gets a random speed in this range and a random start time so nobody moves in sync.")]
    public Vector2 speedRange = new Vector2(0.9f, 1.1f);
    [Tooltip("Whoever stands further than this from the Main Camera keeps still; who walks there is posed a few times a second (0 = posed every frame, however far).")]
    public float animateWithinDistance = 80f;
    [Tooltip("Seconds a change of clip takes to blend in.")]
    public float crossFade = 0.25f;

    public CharacterEntry Entry { get; private set; }
    public CharacterPose Pose { get; private set; }
    /// <summary>The character node itself (C07_Teen_NavyHoodie), for bone lookups and facing.</summary>
    public Transform Character { get; private set; }
    /// <summary>False freezes the pose where it is.</summary>
    public bool Playing { get; set; } = true;

    /// <summary>Poses layered over the clip after every sample. Combine freely.</summary>
    public PoseOverlay Overlays { get; set; }
    /// <summary>World point the head turns towards while the HeadLook overlay is on.</summary>
    public Vector3 LookTarget { get; set; }
    /// <summary>Where the right hand goes while the HoldTiller overlay is on (the tiller's grip). Null = a relaxed arm.</summary>
    public Transform HandTarget { get; set; }
    /// <summary>World points the two hands go to while the HoldOn overlay is on: a pole, a ring, a rope.</summary>
    public Vector3 LeftHandPoint { get; set; }
    public Vector3 RightHandPoint { get; set; }
    /// <summary>HandToFace overlay: how far the hand has come up (0..1), and how deep they are bent in a cough (0 = only holding it there).</summary>
    public float HandToFaceWeight { get; set; } = 1f;
    public float Cough { get; set; }
    /// <summary>One hand held by somebody else, or null. It needs no overlay, and the other arm stays free.</summary>
    public HandHeld? HeldHand { get; set; }
    /// <summary>Seated overlay: how far the thighs swing up, and the knees bend back, in degrees.</summary>
    public float SeatedThighBend { get; set; } = 85f;
    public float SeatedShinBend { get; set; } = 80f;
    /// <summary>Seated overlay: how far the legs are turned to the right (degrees), while the upper body looks on ahead: on the side of a boat.</summary>
    public float SeatedTurn { get; set; }
    /// <summary>What carries them while they sit or lie. It only shows with the Seated overlay, or lying down.</summary>
    public RestsOn Rest { get; set; }
    /// <summary>Lying on their back: how far the back is raised, on a stretcher with a head rest (degrees).</summary>
    public float BackRaised { get; set; }
    /// <summary>Multiplies playback speed (an exhausted or injured person moves slowly).</summary>
    public float SpeedScale { get; set; } = 1f;
    /// <summary>They are speaking to somebody: while they stand, their hands and head go with it.</summary>
    public bool Talking { get; set; }
    /// <summary>The run is a clip of its own, so the Run overlay has nothing to add.</summary>
    public bool HasRun => KnowsStride && Entry.run != null;

    /// <summary>
    /// Hides the head (the Head bone is shrunk to nothing) so a first-person camera set at the face does not look out
    /// through the person's own helmet. Only the head moves: the body, arms and the rest of the pose are untouched.
    /// </summary>
    public bool HeadHidden { get; private set; }

    /// <summary>
    /// Height above this object's origin where the water surface belongs for the current pose, eased so that it
    /// follows a cross-fade. Whoever floats this character lowers it by this much.
    /// </summary>
    public float Waterline { get; private set; }

    Transform animRoot;
    AnimationClip clip;
    float time, speed = 1f;
    Camera cam;

    Transform[] bones;
    Vector3 headScale = Vector3.one;
    Vector3[] fadeFromPosition;
    Quaternion[] fadeFromRotation;
    float fadeLeft, fadeLength;

    readonly Dictionary<string, Transform> boneCache = new Dictionary<string, Transform>();
    readonly float[] waterlineForPose = new float[4];
    readonly bool[] waterlineKnown = new bool[4];
    float waterlineTarget;
    float? crouchDrop;

    // Overlays that decide where the legs are: whoever wears one neither shifts their weight nor feels for the ground.
    const PoseOverlay Legs = PoseOverlay.Seated | PoseOverlay.Kneel | PoseOverlay.Cover | PoseOverlay.Crouch;
    // Overlays that need the body to stay where the plain idle has it.
    const PoseOverlay Steady = Legs | PoseOverlay.HoldTiller | PoseOverlay.HoldOn | PoseOverlay.Carry | PoseOverlay.Support | PoseOverlay.Hug | PoseOverlay.Clutch;
    // Overlays that already turn the head.
    const PoseOverlay Head = Legs & ~PoseOverlay.Seated | PoseOverlay.HeadLook | PoseOverlay.Limp | PoseOverlay.Hug | PoseOverlay.Clutch | PoseOverlay.ShoutCall | PoseOverlay.HandToFace;

    /// <summary>Metres from the camera, as a 60 degree lens sees them, beyond which people are posed FarRate times a second.</summary>
    const float FarFrom = 25f, FarRate = 15f;
    /// <summary>Beyond animateWithinDistance: whoever walks, or is still coming to a stop, is posed this many times a second. Eight of them cost what one near person does.</summary>
    const float FurthestRate = 8f;
    const float FeetWithin = 12f, StepHeight = 0.22f;
    const int NoGround = 1 << 2 | 1 << 4 | 1 << 5 | 1 << 8 | 1 << 30;       // Ignore Raycast, Water, UI, Debris, the packing stage

    bool frozen;                        // by Freeze: exactly that moment of that clip
    float pending;                      // time not posed yet
    PoseOverlay posed;                  // the overlays that show now
    float phase, gait, run;             // where in the stride, how much of it shows (0 = standing), and how much of that is the run
    float pace, turning;                // metres and degrees a second over the ground, smoothed
    Vector3 lastPosition, lastForward;
    AnimationClip stand;                // the way of standing now: Entry.idle, idleB or talk
    bool easy;
    float shiftIn;
    float glance, glanceIn, glanceYaw, glancePitch;
    bool glancing;
    float footL, footR;                 // how far the ground is above or below the body's own, under each foot
    float cameraDistance = float.MaxValue;
    Vector3[] mixPosition, mixPosition2;
    Quaternion[] mixRotation, mixRotation2;

    bool KnowsStride => Entry != null && Entry.stride > 0f && Entry.walk != null && Entry.walk.length > 0f;
    bool OnLand => KnowsStride && !frozen && (Pose == CharacterPose.Idle || Pose == CharacterPose.Walk);

    public void Bind(CharacterEntry entry, Transform animationRoot)
    {
        Entry = entry;
        animRoot = animationRoot;
        Character = CharacterRig.FindDeep(transform, entry.nodeName);
        speed = Random.Range(speedRange.x, speedRange.y);

        // Every joint under the character, but not the skinned mesh node: these are what a clip moves.
        var list = new List<Transform>();
        if (Character != null)
        {
            foreach (var t in Character.GetComponentsInChildren<Transform>(true))
                if (t != Character && t.GetComponent<SkinnedMeshRenderer>() == null) list.Add(t);
        }
        bones = list.ToArray();
        var head = Bone("Head");
        if (head != null) headScale = head.localScale;
        fadeFromPosition = new Vector3[bones.Length];
        fadeFromRotation = new Quaternion[bones.Length];
        mixPosition = new Vector3[bones.Length];
        mixPosition2 = new Vector3[bones.Length];
        mixRotation = new Quaternion[bones.Length];
        mixRotation2 = new Quaternion[bones.Length];

        stand = entry.idle;
        shiftIn = Random.Range(3f, 14f);
        glanceIn = Random.Range(2f, 12f);
        pending = Random.value / FarRate;               // a far crowd is not posed all in the same frame
        lastPosition = transform.position;
        lastForward = transform.forward;
    }

    /// <summary>Switch state. Keeps a random phase so a crowd in the same pose doesn't move as one.</summary>
    public void Play(CharacterPose pose)
    {
        var next = Entry != null ? Entry.Clip(pose) : null;
        if (next == clip && !frozen) { Pose = pose; Playing = true; return; }

        bool hadPose = clip != null, wasOnLand = OnLand;
        bool toLand = KnowsStride && (pose == CharacterPose.Idle || pose == CharacterPose.Walk);
        // Between standing and walking the stride grows and shrinks by itself (Step): there is nothing to fade.
        bool sameGround = hadPose && wasOnLand && toLand;
        if (hadPose && !sameGround) BeginFade(crossFade);

        Pose = pose;
        frozen = false;
        clip = next;
        if (!sameGround)
        {
            time = clip != null ? Random.value * clip.length : 0f;
            gait = 0f;
            stand = Entry != null ? Entry.idle : null;
        }
        Playing = true;

        MeasureWaterline(pose);
        waterlineTarget = waterlineForPose[(int)pose];
        if (!hadPose) Waterline = waterlineTarget;      // first pose: nothing to ease from

        Refresh();
    }

    /// <summary>Pose once and stop, leaving the skeleton where it lands.</summary>
    public void Freeze(CharacterPose pose, float atTime = 0f)
    {
        Pose = pose;
        clip = Entry != null ? Entry.Clip(pose) : null;
        time = atTime;
        fadeLeft = 0f;
        frozen = true;
        Refresh();
        Playing = false;
    }

    /// <summary>Down on the ground with the legs out in front: on a mat. Nobody has to lower them for it.</summary>
    public void SitOnGround()
    {
        Rest = RestsOn.Ground;
        Overlays |= PoseOverlay.Seated;
    }

    /// <summary>Re-pose right now (sample, blend, overlays) without waiting for the next Update.</summary>
    public void Refresh() => Compose(0f);

    void Compose(float dt)
    {
        Sample();
        ApplyFade(dt);
        if (OnLand)
        {
            Lean();
            PlantFeet(dt);
            Glance();
        }
        CharacterPoses.Apply(this);     // only ever straight after a sample, so overlays never pile up
        posed = Overlays;
        ApplyHeadVisibility();
    }

    /// <summary>Hides or shows the head now. See HeadHidden.</summary>
    public void SetHeadHidden(bool hidden)
    {
        HeadHidden = hidden;
        ApplyHeadVisibility();
    }

    void ApplyHeadVisibility()
    {
        var head = Bone("Head");
        if (head == null) return;
        head.localScale = HeadHidden ? Vector3.zero : headScale;
    }

    public Transform Bone(string suffix)
    {
        if (Entry == null) return null;
        // A joint this skeleton has not got is remembered as null: the old model lacks a few that poses ask for every frame.
        if (boneCache.TryGetValue(suffix, out var cached) && (cached is null || cached != null)) return cached;

        var found = CharacterRig.FindDeep(Character != null ? Character : transform, Entry.Bone(suffix));
        boneCache[suffix] = found;
        return found;
    }

    /// <summary>+1 or -1: which way this person faces along their local Z. Set model-wide on the library -
    /// the old trick of reading it off a foot bone is unreliable (a heel offset looks like a backwards foot).</summary>
    public float ForwardSign()
    {
        var library = CharacterLibrary.Instance;
        return library != null && library.forwardSign < 0f ? -1f : 1f;
    }

    void Update()
    {
        Waterline = Mathf.MoveTowards(Waterline, waterlineTarget, 1.5f * Time.deltaTime);

        if (!Playing || clip == null || clip.length <= 0f) return;

        if (cam == null) cam = Camera.main;
        if (cam != null) Pass(Time.deltaTime, Vector3.Distance(cam.transform.position, transform.position), cam.fieldOfView);
        else Advance(Time.deltaTime);
    }

    /// <summary>One frame, seen from this far by a lens of this many degrees: poses, or lets it wait. Update does it; a test can.</summary>
    public void Pass(float dt, float away, float lens = 60f)
    {
        cameraDistance = away;
        pending += dt;
        // Whoever changes an overlay has raised or lowered the body to go with it already, so that shows at once, at any distance.
        if (animateWithinDistance > 0f && posed == Overlays)
        {
            bool beyond = away > animateWithinDistance;
            if (beyond && Pose != CharacterPose.Walk && gait <= 0f && fadeLeft <= 0f) { pending = 0f; lastPosition = transform.position; lastForward = transform.forward; return; }
            // Sampling a clip is what a person costs. A long lens brings somebody far off near again.
            float rate = beyond ? FurthestRate : away * lens > FarFrom * 60f ? FarRate : 0f;
            if (rate > 0f && pending < 1f / rate) return;
        }
        dt = pending;
        pending = 0f;
        Advance(dt);
    }

    /// <summary>Goes on by this much time, and poses. Update does it; a test can.</summary>
    public void Advance(float dt)
    {
        time += dt * speed * SpeedScale;
        if (OnLand) Step(dt);
        Compose(dt);
    }

    void Sample()
    {
        if (animRoot == null) return;
        if (!OnLand) { SampleClip(clip, time); return; }

        float walks = gait, runs = Entry.run != null ? run : 0f;
        if (walks < 0.999f)
        {
            SampleClip(stand, time);
            if (walks < 0.001f) return;
            Keep(mixPosition, mixRotation);
        }
        // The left heel comes down at the start of both, so the same phase of the two goes together.
        if (runs < 0.999f)
        {
            SampleClip(Entry.walk, phase * Entry.walk.length);
            if (runs > 0.001f) Keep(mixPosition2, mixRotation2);
        }
        if (runs > 0.001f)
        {
            SampleClip(Entry.run, phase * Entry.run.length);
            if (runs < 0.999f) PullTowards(mixPosition2, mixRotation2, 1f - runs);
        }
        if (walks < 0.999f) PullTowards(mixPosition, mixRotation, 1f - walks);
    }

    void SampleClip(AnimationClip which, float at)
    {
        if (which != null && which.length > 0f) which.SampleAnimation(animRoot.gameObject, Mathf.Repeat(at, which.length));
    }

    void Keep(Vector3[] positions, Quaternion[] rotations)
    {
        for (int i = 0; i < bones.Length; i++) bones[i].GetLocalPositionAndRotation(out positions[i], out rotations[i]);
    }

    /// <summary>Moves the skeleton this much of the way (0..1) to a pose that was kept.</summary>
    void PullTowards(Vector3[] positions, Quaternion[] rotations, float weight)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].GetLocalPositionAndRotation(out var p, out var q);
            bones[i].SetLocalPositionAndRotation(Vector3.Lerp(p, positions[i], weight), Quaternion.Slerp(q, rotations[i], weight));
        }
    }

    // ------------------------------------------------------------------ on land
    /// <summary>The time between two poses: how fast they really go, and with that the stride; and what somebody who stands does.</summary>
    void Step(float dt)
    {
        if (dt <= 0f) return;
        Vector3 forward = transform.forward * ForwardSign(), moved = Vector3.ProjectOnPlane(transform.position - lastPosition, Vector3.up);
        float now = moved.magnitude / dt;
        // Faster than anybody runs, or after a long gap: they were put somewhere else.
        if (now < 12f && dt < 0.5f)
        {
            pace = Mathf.Lerp(pace, now, 1f - Mathf.Exp(-10f * dt));
            turning = Mathf.Lerp(turning, Mathf.Clamp(Vector3.SignedAngle(lastForward, transform.forward, Vector3.up) / dt, -240f, 240f), 1f - Mathf.Exp(-6f * dt));
        }
        lastPosition = transform.position;
        lastForward = transform.forward;

        float size = transform.lossyScale.y, walkPace = Entry.WalkPace * size, runPace = Entry.RunPace * size;
        // Slower than their own walk they take shorter steps, not only slower ones. Told to walk but going nowhere, they stand.
        float want = Pose == CharacterPose.Walk && pace > 0.1f ? Mathf.Clamp(pace / walkPace, 0.55f, 1f) : 0f;
        if (gait <= 0f && want > 0f)
        {
            phase = Random.value < 0.5f ? 0.3f : 0.8f;                                  // off from where one foot passes the other
            float hurry = fadeLeft > crossFade ? crossFade / fadeLeft : 1f;             // no time to finish shifting their weight
            fadeLeft *= hurry;
            fadeLength *= hurry;
        }
        gait = Mathf.MoveTowards(gait, want, dt / 0.25f);
        run = Mathf.MoveTowards(run, runPace > 0f ? Mathf.InverseLerp(1.35f * walkPace, 0.85f * runPace, pace) : 0f, dt / 0.3f);
        float stride = Mathf.Lerp(Entry.stride, Entry.runStride, run) * size * (want > 0f ? want : 0.55f);
        float length = Mathf.Lerp(Entry.walk.length, Entry.run != null ? Entry.run.length : 0f, run);
        float rate = Mathf.Min(pace / stride, 1.8f / Mathf.Max(length, 0.1f));          // legs only go so fast
        phase = Mathf.Repeat(phase + (Vector3.Dot(moved, forward) < 0f ? -rate : rate) * dt, 1f);

        bool still = (Overlays & Steady) == 0 && transform.up.y > 0.9f;
        shiftIn -= dt;
        if (shiftIn <= 0f) { easy = !easy; shiftIn = Random.Range(7f, 18f); }
        var way = !still ? Entry.idle : Talking && Entry.talk != null ? Entry.talk : easy && Entry.idleB != null ? Entry.idleB : Entry.idle;
        if (way != stand && (gait <= 0f || gait >= 1f))
        {
            // Told to hold on to something, they do it now; otherwise they take their time. In full stride nobody sees it.
            if (gait <= 0f) BeginFade(still ? 0.8f : crossFade);
            time = way == Entry.idle ? Random.value * way.length : 0f;
            stand = way;
        }

        bool free = (Overlays & Head) == 0 && transform.up.y > 0.9f && stand == Entry.idle;            // the other two look about by themselves
        glanceIn -= dt;
        if (!free) glancing = false;
        else if (glanceIn <= 0f)
        {
            glancing = !glancing;
            glanceIn = glancing ? Random.Range(1f, 2.4f) : Random.Range(5f, 14f);
            if (glancing) { glanceYaw = Random.Range(16f, 40f) * (Random.value < 0.5f ? -1f : 1f); glancePitch = Random.Range(-4f, 9f); }
        }
        glance = Mathf.MoveTowards(glance, glancing ? 1f : 0f, dt / 0.45f);
    }

    /// <summary>Into the turn, by what their speed and the bend ask for, up to 7 degrees.</summary>
    void Lean()
    {
        var hips = Bone("Hips");
        if (hips == null || gait <= 0f || (Overlays & Legs) != 0) return;
        float lean = Mathf.Clamp(Mathf.Atan(pace * turning * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg * 0.8f, -7f, 7f) * gait;
        hips.rotation = Quaternion.AngleAxis(-lean, transform.forward * ForwardSign()) * hips.rotation;
    }

    /// <summary>A look to one side now and then, half with the neck and half with the head.</summary>
    void Glance()
    {
        if (glance <= 0f) return;
        float much = Mathf.SmoothStep(0f, 1f, glance) * (gait > 0f ? 0.3f : 0.5f);
        var half = Quaternion.Euler(glancePitch * much * ForwardSign(), glanceYaw * much, 0f);
        CharacterPoses.Turn(Bone("Neck"), half);
        CharacterPoses.Turn(Bone("Head"), half);
    }

    /// <summary>
    /// Kerbs and slopes: each foot goes up or down to the ground under it, and the hips go with the lower one. Only near the camera,
    /// not on LOW, and not in or near the water, where people stand on boats.
    /// </summary>
    void PlantFeet(float dt)
    {
        bool feels = cameraDistance < FeetWithin && (Overlays & Legs) == 0 && transform.up.y > 0.99f && GameSettings.Quality > 0;
        Vector3 at = transform.position;
        if (feels && WaterSurface.Instance != null && WaterSurface.Instance.GetHeight(at) > at.y - 0.5f) feels = false;
        if (!feels && footL == 0f && footR == 0f) return;

        Transform hips = Bone("Hips"), left = Bone("FootL"), right = Bone("FootR"), kneeL = Bone("ShinL"), kneeR = Bone("ShinR"), thighL = Bone("ThighL"), thighR = Bone("ThighR");
        if (hips == null || left == null || right == null || kneeL == null || kneeR == null || thighL == null || thighR == null) return;
        left.GetPositionAndRotation(out var leftAt, out var leftTurn);
        right.GetPositionAndRotation(out var rightAt, out var rightTurn);
        float ease = 1f - Mathf.Exp(-14f * dt);
        footL = Mathf.Lerp(footL, feels ? GroundUnder(leftAt, at.y) : 0f, ease);
        footR = Mathf.Lerp(footR, feels ? GroundUnder(rightAt, at.y) : 0f, ease);
        if (Mathf.Abs(footL) < 0.004f && Mathf.Abs(footR) < 0.004f)
        {
            if (!feels) footL = footR = 0f;
            return;
        }
        hips.position += Vector3.up * Mathf.Min(footL, footR);
        Vector3 forward = transform.forward * ForwardSign();
        CharacterPoses.Reach(thighL, kneeL, left, leftAt + Vector3.up * footL, forward);
        CharacterPoses.Reach(thighR, kneeR, right, rightAt + Vector3.up * footR, forward);
        left.rotation = leftTurn;
        right.rotation = rightTurn;
    }

    /// <summary>How far the ground under a foot is above or below the body's own height. 0 where there is no ground to step on.</summary>
    float GroundUnder(Vector3 foot, float height)
    {
        var from = new Vector3(foot.x, height + 0.4f, foot.z);
        if (!Physics.Raycast(from, Vector3.down, out var hit, 0.4f + StepHeight, ~NoGround, QueryTriggerInteraction.Ignore)) return 0f;
        // Not a vehicle, a boat or a person, and nothing too high or too steep to stand on.
        if (hit.rigidbody != null || hit.collider is CharacterController || hit.normal.y < 0.7f || hit.point.y > height + StepHeight) return 0f;
        return hit.point.y - height;
    }

    // ------------------------------------------------------------------ cross-fade
    void BeginFade(float seconds)
    {
        if (seconds <= 0f || bones == null) return;
        // Without the overlays: they are put on again over the fade.
        Sample();
        ApplyFade(0f);
        Keep(fadeFromPosition, fadeFromRotation);
        fadeLength = fadeLeft = seconds;
    }

    /// <summary>Pulls the freshly sampled pose back towards the pose the body was in when the clip changed.</summary>
    void ApplyFade(float dt)
    {
        if (fadeLeft <= 0f) return;
        fadeLeft -= dt;
        if (fadeLeft > 0f) PullTowards(fadeFromPosition, fadeFromRotation, Mathf.SmoothStep(0f, 1f, fadeLeft / fadeLength));
    }

    /// <summary>How far the toes come up when these legs crouch: how much the body has to be lowered (metres). Measured once, on the idle.</summary>
    internal float CrouchDrop()
    {
        if (crouchDrop.HasValue) return crouchDrop.Value;
        var toe = Bone("ToeR");
        SampleClip(Entry.idle, 0f);
        float stood = toe.position.y;
        CharacterPoses.CrouchLegs(this, ForwardSign());
        crouchDrop = toe.position.y - stood;
        Refresh();
        return crouchDrop.Value;
    }

    // ------------------------------------------------------------------ waterline
    /// <summary>
    /// Works out, once per pose, how high up the body the water should come: the chest for somebody upright in
    /// the water, the hips for somebody lying along it. Measured off the skeleton, so a child and a tall adult
    /// both end up wet to the same part of the body.
    /// </summary>
    void MeasureWaterline(CharacterPose pose)
    {
        int i = (int)pose;
        if (waterlineKnown[i]) return;
        waterlineKnown[i] = true;
        waterlineForPose[i] = 0f;

        if (pose != CharacterPose.Float && pose != CharacterPose.Swim) return;
        var poseClip = Entry != null ? Entry.Clip(pose) : null;
        var joint = Bone(pose == CharacterPose.Swim ? "Hips" : "Chest");
        if (poseClip == null || joint == null || animRoot == null) return;

        poseClip.SampleAnimation(animRoot.gameObject, 0f);
        waterlineForPose[i] = transform.InverseTransformPoint(joint.position).y + (pose == CharacterPose.Swim ? 0.05f : 0.08f);
    }
}
