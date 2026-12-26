using UnityEngine;

/// <summary>Poses that can be layered over whatever clip a character is playing.</summary>
[System.Flags]
public enum PoseOverlay
{
    None = 0,
    Seated = 1,         // legs bent to sit; the upper body keeps its idle motion
    WaveForHelp = 2,    // right arm up and waving
    HoldTiller = 4,     // right hand on the outboard's tiller (CharacterAnimator.HandTarget)
    Limp = 8,           // head and shoulders slumped: hurt or exhausted
    HeadLook = 16,      // head turns towards CharacterAnimator.LookTarget
    HoldOn = 32,        // both hands on a pole, a ring or a line (CharacterAnimator.LeftHandPoint / RightHandPoint)
    Clutch = 64,        // both hands held in at the chest, holding something small (a photo): the arms fold in
    Hug = 128,          // both arms around somebody, at CharacterAnimator.LookTarget's height, head bowed
    ShoutCall = 256,    // an arm up and the chin lifted: calling out across the water
    Kneel = 512,        // down on one knee, leaning in over somebody or something on the ground
    Carry = 1024,       // arms down at the sides, hands closed on the poles of a stretcher
    Support = 2048,     // an arm round somebody walking alongside, or round the one who holds them up (LookTarget: their shoulders)
    Run = 4096,         // leaning into it, elbows bent
    FastBreath = 8192,  // the chest and shoulders rise and fall quickly: breathing too fast
    Cover = 16384,      // down on both knees, curled forward, arms over the head
    FistUp = 32768,     // one fist held high: everybody quiet
    Crouch = 65536,     // knees and back bent, going low under smoke
    HandToFace = 131072 // the left hand over nose and mouth: a cloth against the smoke, or a cough (CharacterAnimator.HandToFaceWeight, Cough)
}

/// <summary>Somebody has this person by the hand: which one, where (the wrist, in the world), and how far it is there yet (0..1).</summary>
public struct HandHeld
{
    public bool right;
    public Vector3 at;
    public float weight;
}

/// <summary>
/// The model ships with four clips - idle, walk, float, swim - and a rescue needs more than that: people sit in
/// the boat, wave at it, slump when they are hurt, steer it. These are built by turning the model's own bones
/// after each clip sample, so no new animation assets are needed and they blend with whatever is playing.
///
/// The rig rests with every bone at identity: spine up +Y, arms out along X (right arm +X), legs down -Y.
/// So a rotation about X swings a limb forwards/backwards, and about Z raises or lowers an arm.
/// </summary>
public static class CharacterPoses
{
    public static void Apply(CharacterAnimator a)
    {
        var overlays = a.Overlays;
        if (overlays == PoseOverlay.None && a.HeldHand == null) return;

        float facing = a.ForwardSign();

        if ((overlays & PoseOverlay.Seated) != 0) Seated(a, facing);
        if ((overlays & PoseOverlay.Kneel) != 0) Kneel(a, facing);
        if ((overlays & PoseOverlay.Run) != 0) Run(a, facing);
        if ((overlays & PoseOverlay.Crouch) != 0) Crouch(a, facing);
        if ((overlays & PoseOverlay.Limp) != 0) Limp(a, facing);
        if ((overlays & PoseOverlay.FastBreath) != 0) FastBreath(a, facing);
        if ((overlays & PoseOverlay.WaveForHelp) != 0) Wave(a);
        if ((overlays & PoseOverlay.HoldTiller) != 0) Tiller(a, facing);
        if ((overlays & PoseOverlay.HoldOn) != 0) HoldOn(a, facing);
        if ((overlays & PoseOverlay.Carry) != 0) Carry(a, facing);
        if ((overlays & PoseOverlay.Support) != 0) Support(a, facing);
        if ((overlays & PoseOverlay.Clutch) != 0) Clutch(a, facing);
        if ((overlays & PoseOverlay.Hug) != 0) Hug(a, facing);
        if ((overlays & PoseOverlay.ShoutCall) != 0) ShoutCall(a, facing);
        if ((overlays & PoseOverlay.HeadLook) != 0) HeadLook(a, facing);
        if ((overlays & PoseOverlay.HandToFace) != 0) HandToFace(a, facing);
        if (a.HeldHand.HasValue) HoldHand(a, facing, a.HeldHand.Value);
        if ((overlays & PoseOverlay.FistUp) != 0) FistUp(a, facing);
        if ((overlays & PoseOverlay.Cover) != 0) Cover(a, facing);
    }

    /// <summary>On both knees, sitting back on the heels, back rounded, head tucked under both arms. Lowered by <see cref="CoverDrop"/>.</summary>
    static void Cover(CharacterAnimator a, float facing)
    {
        foreach (var side in new[] { "L", "R" })
        {
            Set(a.Bone("Thigh" + side), Quaternion.Euler(-66f * facing, 0f, 0f));
            Set(a.Bone("Shin" + side), Quaternion.Euler(154f * facing, 0f, 0f));
        }
        Turn(a.Bone("Spine"), Quaternion.Euler(52f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(22f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(18f * facing, 0f, 0f));
        var head = a.Bone("Head");
        if (head == null) return;
        // Hands on the back of the head, elbows out.
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing, at = head.position + Vector3.up * 0.2f + forward * 0.06f;
        ReachBoth(a, at + right * 0.07f, at - right * 0.07f, forward * 0.6f + Vector3.down * 0.2f);
    }

    /// <summary>The walk with bent knees and a bent back, the head up to see. Lowered by <see cref="CrouchDrop"/>.</summary>
    static void Crouch(CharacterAnimator a, float facing)
    {
        var thigh = Quaternion.Euler(-CrouchThigh * facing, 0f, 0f);
        var shin = Quaternion.Euler(CrouchShin * facing, 0f, 0f);
        var foot = Quaternion.Euler(-20f * facing, 0f, 0f);         // the toes down, not in the ground
        Turn(a.Bone("ThighL"), thigh);
        Turn(a.Bone("ThighR"), thigh);
        Turn(a.Bone("ShinL"), shin);
        Turn(a.Bone("ShinR"), shin);
        Turn(a.Bone("FootL"), foot);
        Turn(a.Bone("FootR"), foot);
        Turn(a.Bone("Spine"), Quaternion.Euler(46f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(-34f * facing, 0f, 0f));
        // The arms hang from a bent back, so they are swung forward again, and the elbows bend: hands low in front, feeling the way.
        Swing(a.Bone("UpperArmL"), -68f * facing);
        Swing(a.Bone("UpperArmR"), -68f * facing);
        Turn(a.Bone("ForearmL"), Quaternion.Euler(0f, 48f * facing, 0f));
        Turn(a.Bone("ForearmR"), Quaternion.Euler(0f, -48f * facing, 0f));
    }

    const float CrouchThigh = 62f, CrouchShin = 98f;

    /// <summary>How far somebody has to be lowered for their feet to stay on the ground when they crouch (metres).</summary>
    public static float CrouchDrop(CharacterAnimator a)
    {
        var knee = a.Bone("ShinR"); var foot = a.Bone("FootR");
        if (knee == null || foot == null) return 0.35f;
        // How much each half of the leg loses in height once it is turned, less what the raised heels give back.
        float facing = a.ForwardSign();
        Vector3 upper = knee.localPosition, lower = foot.localPosition;
        return (Quaternion.Euler(-CrouchThigh * facing, 0f, 0f) * upper - upper).y + (Quaternion.Euler((CrouchShin - CrouchThigh) * facing, 0f, 0f) * lower - lower).y
               - 0.078f * (upper.magnitude + lower.magnitude);
    }

    /// <summary>
    /// The mouth from the Head bone, the same on all 30 people of the library: their heads are all but the same size. The player's
    /// own rescuer has a smaller one (<see cref="FireWear"/>).
    /// </summary>
    public static readonly Vector3 MouthAt = new Vector3(0f, 0.095f, 0.155f);

    /// <summary>
    /// The left hand comes up from the side and lies over nose and mouth. The right one stays free for a wave or a cane. A cough
    /// also bends the back and the neck.
    /// </summary>
    static void HandToFace(CharacterAnimator a, float facing)
    {
        if (a.Cough > 0f)
        {
            Turn(a.Bone("Spine"), Quaternion.Euler(16f * a.Cough * facing, 0f, 0f));
            Turn(a.Bone("Neck"), Quaternion.Euler(12f * a.Cough * facing, 0f, 0f));
        }
        var head = a.Bone("Head"); var upper = a.Bone("UpperArmL"); var fore = a.Bone("ForearmL"); var hand = a.Bone("HandL");
        if (head == null || upper == null || fore == null || hand == null) return;
        // The wrist stops short of the mouth, because the hand goes on from it. A child's arm and hand are shorter.
        float arm = ArmLength(upper, fore, hand);
        Vector3 forward = head.forward * facing, right = head.right * facing;
        Vector3 wrist = head.position + right * MouthAt.x + head.up * MouthAt.y + forward * MouthAt.z + (forward * 0.1f - right * 0.165f - head.up * 0.115f) * arm;
        Reach(upper, fore, hand, Vector3.Lerp(hand.position, wrist, a.HandToFaceWeight), -a.transform.up * 0.7f - a.transform.right * facing);
    }

    /// <summary>One arm down and out to a hand that is held. The other goes on with whatever it was doing.</summary>
    static void HoldHand(CharacterAnimator a, float facing, HandHeld held)
    {
        var upper = a.Bone(held.right ? "UpperArmR" : "UpperArmL"); var fore = a.Bone(held.right ? "ForearmR" : "ForearmL"); var hand = a.Bone(held.right ? "HandR" : "HandL");
        if (upper == null || fore == null || hand == null) return;
        Reach(upper, fore, hand, Vector3.Lerp(hand.position, held.at, held.weight), Vector3.down * 0.5f - a.transform.forward * facing);
    }

    /// <summary>Shoulder to wrist (metres).</summary>
    public static float ArmLength(Transform upper, Transform fore, Transform hand) => Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);

    /// <summary>The right arm straight up, still.</summary>
    static void FistUp(CharacterAnimator a, float facing)
    {
        var upper = a.Bone("UpperArmR"); var fore = a.Bone("ForearmR"); var hand = a.Bone("HandR");
        if (upper == null || fore == null || hand == null) return;
        Vector3 right = a.transform.right * facing;
        Reach(upper, fore, hand, upper.position + Vector3.up * 0.9f + right * 0.05f, right);
    }

    /// <summary>
    /// Down on the right knee, left foot forward, bent over what is in front. The legs fold about the hips, so whoever wears it
    /// has to be lowered by <see cref="KneelDrop"/>.
    /// </summary>
    static void Kneel(CharacterAnimator a, float facing)
    {
        Set(a.Bone("ThighL"), Quaternion.Euler(-88f * facing, 0f, 0f));
        Set(a.Bone("ShinL"), Quaternion.Euler(88f * facing, 0f, 0f));
        Set(a.Bone("ThighR"), Quaternion.Euler(2f * facing, 0f, 0f));
        Set(a.Bone("ShinR"), Quaternion.Euler(92f * facing, 0f, 0f));
        Turn(a.Bone("Spine"), Quaternion.Euler(28f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(16f * facing, 0f, 0f));
        // Hands working on the ground in front, one after the other.
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing;
        Vector3 at = a.transform.position + forward * 0.55f + Vector3.up * 0.62f;
        float work = Mathf.Sin(Time.time * 5f) * 0.05f;
        ReachBoth(a, at + right * 0.13f + Vector3.up * work, at - right * 0.13f - Vector3.up * work, Vector3.down);
    }

    /// <summary>How far a kneeling person has to be lowered for the knee to touch the ground: the height of a knee (metres).</summary>
    public static float KneelDrop(CharacterAnimator a)
    {
        var knee = a.Bone("ShinR"); var foot = a.Bone("FootR");
        return knee != null && foot != null ? Vector3.Distance(knee.position, foot.position) : 0.4f;
    }

    /// <summary>The same for somebody taking cover, whose hips come down nearly to the heels (metres).</summary>
    public static float CoverDrop(CharacterAnimator a)
    {
        var hip = a.Bone("ThighR"); var knee = a.Bone("ShinR");
        return KneelDrop(a) + (hip != null && knee != null ? Vector3.Distance(hip.position, knee.position) * 0.59f : 0.2f);
    }

    /// <summary>How far somebody has to be lowered to sit with their hips on the cushion they were put at, not their feet (metres).</summary>
    public static float SeatDrop(CharacterAnimator a)
    {
        var hips = a.Bone("Hips");
        return hips != null ? a.transform.InverseTransformPoint(hips.position).y * a.transform.localScale.y - 0.09f : 0.75f;     // 9 cm of hip above the cushion, as in the boat
    }

    /// <summary>The walk, faster, reads as a run once the body leans into it and the elbows come up.</summary>
    static void Run(CharacterAnimator a, float facing)
    {
        Turn(a.Bone("Spine"), Quaternion.Euler(12f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(-8f * facing, 0f, 0f));
        Turn(a.Bone("ForearmL"), Quaternion.Euler(-70f * facing, 0f, 0f));
        Turn(a.Bone("ForearmR"), Quaternion.Euler(-70f * facing, 0f, 0f));
    }

    /// <summary>Both arms straight down, a hand on each pole.</summary>
    static void Carry(CharacterAnimator a, float facing) =>
        ReachBoth(a, a.RightHandPoint, a.LeftHandPoint, -a.transform.forward * facing);

    /// <summary>One arm round the shoulders of whoever is beside them, on whichever side that is, and leaning a little to them.</summary>
    static void Support(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        bool onTheRight = Vector3.Dot(a.LookTarget - a.transform.position, right) > 0f;
        string side = onTheRight ? "R" : "L";
        var upper = a.Bone("UpperArm" + side); var fore = a.Bone("Forearm" + side); var hand = a.Bone("Hand" + side);
        if (upper != null && fore != null && hand != null)
            Reach(upper, fore, hand, a.LookTarget - a.transform.forward * (0.1f * facing) + right * (onTheRight ? 0.12f : -0.12f), Vector3.down - a.transform.forward * facing);
    }

    /// <summary>Forearms folded in across the chest, shoulders a little rounded: somebody holding something precious.</summary>
    static void Clutch(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        var chest = a.Bone("Spine");
        // Point the hands reach for: in front of the chest, close together. With no spine bone, fall back to a fixed pose.
        if (chest != null)
        {
            Vector3 centre = chest.position + a.transform.forward * (0.22f * facing) + Vector3.up * 0.05f;
            ReachBoth(a, centre + right * 0.07f, centre - right * 0.07f, Vector3.down);
        }
        Turn(a.Bone("Spine"), Quaternion.Euler(6f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(10f * facing, 0f, 0f));
    }

    /// <summary>
    /// Both arms around somebody standing in front, whose head is at LookTarget: hands meet behind their shoulders,
    /// the head rests down beside theirs.
    /// </summary>
    static void Hug(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        Vector3 around = a.LookTarget - a.transform.forward * (0.1f * facing) + Vector3.down * 0.25f;
        ReachBoth(a, around + right * 0.2f, around - right * 0.2f, Vector3.down);
        Turn(a.Bone("Spine"), Quaternion.Euler(10f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(14f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(10f * facing, 0f, 12f));
    }

    /// <summary>Right arm up and out, chin lifted, left hand cupped near the mouth. A steady call, not a wave.</summary>
    static void ShoutCall(CharacterAnimator a, float facing)
    {
        Set(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 62f));
        Set(a.Bone("ForearmR"), Quaternion.Euler(0f, 0f, 14f));
        Turn(a.Bone("Neck"), Quaternion.Euler(-14f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(-12f * facing, 0f, 0f));
        var head = a.Bone("Head");
        if (head != null)
        {
            Vector3 mouth = head.position + a.transform.forward * (0.12f * facing) + Vector3.down * 0.06f;
            var upperL = a.Bone("UpperArmL"); var foreL = a.Bone("ForearmL"); var handL = a.Bone("HandL");
            if (upperL != null && foreL != null && handL != null)
                Reach(upperL, foreL, handL, mouth, Vector3.down - a.transform.right * (0.4f * facing));
        }
    }

    /// <summary>Solves both arms to two world points, elbows hanging down and in.</summary>
    static void ReachBoth(CharacterAnimator a, Vector3 rightTarget, Vector3 leftTarget, Vector3 elbowHint)
    {
        var upperR = a.Bone("UpperArmR"); var foreR = a.Bone("ForearmR"); var handR = a.Bone("HandR");
        var upperL = a.Bone("UpperArmL"); var foreL = a.Bone("ForearmL"); var handL = a.Bone("HandL");
        if (upperR != null && foreR != null && handR != null) Reach(upperR, foreR, handR, rightTarget, elbowHint);
        if (upperL != null && foreL != null && handL != null) Reach(upperL, foreL, handL, leftTarget, elbowHint);
    }

    /// <summary>Both hands on whatever they are holding. Applied after Limp, so a hurt person still keeps hold.</summary>
    static void HoldOn(CharacterAnimator a, float facing)
    {
        var upperR = a.Bone("UpperArmR"); var foreR = a.Bone("ForearmR"); var handR = a.Bone("HandR");
        var upperL = a.Bone("UpperArmL"); var foreL = a.Bone("ForearmL"); var handL = a.Bone("HandL");

        Vector3 right = a.transform.right * facing;
        if (upperR != null && foreR != null && handR != null)
            Reach(upperR, foreR, handR, a.RightHandPoint, Vector3.down + right * 0.35f);
        if (upperL != null && foreL != null && handL != null)
            Reach(upperL, foreL, handL, a.LeftHandPoint, Vector3.down - right * 0.35f);
    }

    /// <summary>Thighs forward, then knees back down so the shins hang instead of sticking out.</summary>
    static void Seated(CharacterAnimator a, float facing)
    {
        var thigh = Quaternion.Euler(-a.SeatedThighBend * facing, 0f, 0f);
        var shin = Quaternion.Euler(a.SeatedShinBend * facing, 0f, 0f);
        Turn(a.Bone("ThighL"), thigh);
        Turn(a.Bone("ThighR"), thigh);
        Turn(a.Bone("ShinL"), shin);
        Turn(a.Bone("ShinR"), shin);
    }

    /// <summary>Head down, shoulders rounded.</summary>
    static void Limp(CharacterAnimator a, float facing)
    {
        Turn(a.Bone("Spine"), Quaternion.Euler(8f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(18f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(14f * facing, 0f, 6f));
    }

    /// <summary>The back arches and the shoulders lift with each breath, about fifty a minute: quick enough to see beside an idle's slow one.</summary>
    static void FastBreath(CharacterAnimator a, float facing)
    {
        float breath = Mathf.Sin(Time.time * 5.2f);
        Turn(a.Bone("Spine"), Quaternion.Euler(-5f * breath * facing, 0f, 0f));
        Turn(a.Bone("Chest"), Quaternion.Euler(-4f * breath * facing, 0f, 0f));
        Turn(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 5f * breath));
        Turn(a.Bone("UpperArmL"), Quaternion.Euler(0f, 0f, -5f * breath));
    }

    /// <summary>Right arm straight up, waving from the elbow. Replaces whatever the clip had that arm doing.</summary>
    static void Wave(CharacterAnimator a)
    {
        float t = Time.time * 7f + a.GetInstanceID() * 0.37f;      // everybody waves out of step
        Set(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 72f + Mathf.Sin(t) * 10f));
        Set(a.Bone("ForearmR"), Quaternion.Euler(0f, 0f, 22f + Mathf.Sin(t + 0.6f) * 28f));
    }

    /// <summary>
    /// Right hand on the tiller. The arm is solved to reach the grip wherever the helmsman happens to sit, so the
    /// hand follows the tiller as it swings with the steering. With no tiller to hold, the arm just hangs back by
    /// the hip.
    /// </summary>
    static void Tiller(CharacterAnimator a, float facing)
    {
        var upper = a.Bone("UpperArmR");
        var fore = a.Bone("ForearmR");
        var hand = a.Bone("HandR");

        if (a.HandTarget != null && upper != null && fore != null && hand != null)
        {
            // The elbow hangs down and a little out, the way it does with a hand resting on a tiller.
            Vector3 elbowHint = Vector3.down + a.transform.right * (0.35f * facing);
            Reach(upper, fore, hand, a.HandTarget.position, elbowHint);
            return;
        }

        Set(upper, Quaternion.Euler(0f, 55f * facing, -48f));
        Set(fore, Quaternion.Euler(0f, 18f * facing, 0f));
    }

    /// <summary>
    /// Two-bone reach: bends the arm so the hand lands on <paramref name="target"/>, or as near as the arm can get,
    /// with the elbow pushed towards <paramref name="elbowHint"/>.
    /// </summary>
    internal static void Reach(Transform upper, Transform fore, Transform hand, Vector3 target, Vector3 elbowHint)
    {
        Vector3 shoulder = upper.position, elbow = fore.position, wrist = hand.position;
        float a = (elbow - shoulder).magnitude;      // upper arm
        float b = (wrist - elbow).magnitude;         // forearm
        Vector3 toTarget = target - shoulder;
        if (a < 1e-4f || b < 1e-4f || toTarget.sqrMagnitude < 1e-6f) return;

        // Out of reach is a straight arm pointing at the target; closer than the bend allows is a folded one.
        float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.005f);
        Vector3 along = toTarget.normalized;

        // Law of cosines: how far along the shoulder-to-target line the elbow sits, and how far off it.
        float x = (a * a - b * b + d * d) / (2f * d);
        float y = Mathf.Sqrt(Mathf.Max(a * a - x * x, 0f));
        Vector3 bend = Vector3.ProjectOnPlane(elbowHint, along);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down, along);
        bend.Normalize();

        Vector3 newElbow = shoulder + along * x + bend * y;
        Vector3 newWrist = shoulder + along * d;

        upper.rotation = Quaternion.FromToRotation(elbow - shoulder, newElbow - shoulder) * upper.rotation;
        fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, newWrist - fore.position) * fore.rotation;
    }

    /// <summary>Turns the head to face a point, as far as a neck comfortably goes.</summary>
    static void HeadLook(CharacterAnimator a, float facing)
    {
        Vector3 local = a.transform.InverseTransformPoint(a.LookTarget);
        float yaw = Mathf.Atan2(local.x * facing, local.z * facing) * Mathf.Rad2Deg;
        yaw = Mathf.Clamp(yaw, -70f, 70f);
        var half = Quaternion.Euler(0f, yaw * 0.5f, 0f);
        Turn(a.Bone("Neck"), half);
        Turn(a.Bone("Head"), half);
    }

    static void Turn(Transform bone, Quaternion by)
    {
        if (bone != null) bone.localRotation = bone.localRotation * by;
    }

    /// <summary>Forwards or backwards from the shoulder or the hip, whatever way the limb already points.</summary>
    static void Swing(Transform bone, float degrees)
    {
        if (bone != null) bone.localRotation = Quaternion.Euler(degrees, 0f, 0f) * bone.localRotation;
    }

    static void Set(Transform bone, Quaternion to)
    {
        if (bone != null) bone.localRotation = to;
    }
}
