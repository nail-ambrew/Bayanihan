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

/// <summary>What somebody sits or lies on: a seat, the ground, another person's arms, or their own back.</summary>
public enum RestsOn { Seat, Ground, Arms, Back }

/// <summary>Somebody has this person by the hand: which one, where (the wrist, in the world), and how far it is there yet (0..1).</summary>
public struct HandHeld
{
    public bool right;
    public Vector3 at;
    public float weight;
}

/// <summary>
/// The model ships with a few clips - standing, walking, running, floating, swimming - and a rescue needs more than that: people sit in
/// the boat, wave at it, slump when they are hurt, steer it. These are built by turning the model's own bones
/// after each clip sample, so no new animation assets are needed and they blend with whatever is playing.
///
/// The rig rests with every bone at identity: spine up +Y, arms out along X (right arm +X), legs down -Y.
/// So a rotation about X swings a limb forwards/backwards, and about Z raises or lowers an arm.
///
/// The old model has no collar bones, toes or fingers: what is done to those does nothing on it.
/// </summary>
public static class CharacterPoses
{
    /// <summary>The names of one side's joints, put together once: poses ask for them every frame.</summary>
    class Side
    {
        public readonly string collar, upper, fore, hand, fingers, thumb, thigh, shin, foot, toe;
        /// <summary>Which way along X the arm points at rest.</summary>
        public readonly float way;

        public Side(string s, float way)
        {
            this.way = way;
            collar = "Clavicle" + s; upper = "UpperArm" + s; fore = "Forearm" + s; hand = "Hand" + s; fingers = "Fingers" + s; thumb = "Thumb" + s;
            thigh = "Thigh" + s; shin = "Shin" + s; foot = "Foot" + s; toe = "Toe" + s;
        }
    }

    static readonly Side Left = new Side("L", -1f), Right = new Side("R", 1f);
    static readonly Side[] Sides = { Left, Right };

    public static void Apply(CharacterAnimator a)
    {
        var overlays = a.Overlays;
        bool lies = a.Rest == RestsOn.Back && a.transform.up.y < 0.35f, sits = (overlays & PoseOverlay.Seated) != 0;
        if (overlays == PoseOverlay.None && a.HeldHand == null && !lies) return;

        float facing = a.ForwardSign();

        if (lies) Lying(a, facing);
        if (sits) Seated(a, facing);
        if ((overlays & PoseOverlay.Kneel) != 0) Kneel(a, facing);
        if ((overlays & PoseOverlay.Run) != 0) Run(a, facing);
        if ((overlays & PoseOverlay.Crouch) != 0) Crouch(a, facing);
        if ((overlays & PoseOverlay.Limp) != 0 && !lies && !(sits && a.Rest == RestsOn.Arms)) Limp(a, facing);      // a head that hangs forward would be lifted there
        if ((overlays & PoseOverlay.FastBreath) != 0) FastBreath(a, facing);
        if (sits) RestArms(a, facing);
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
        foreach (var side in Sides)
        {
            Set(a.Bone(side.thigh), Quaternion.Euler(-66f * facing, 0f, 0f));
            Set(a.Bone(side.shin), Quaternion.Euler(154f * facing, 0f, 0f));
            Tuck(a, side, facing);
        }
        Turn(a.Bone("Spine"), Quaternion.Euler(56f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(24f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(18f * facing, 0f, 0f));
        var head = a.Bone("Head");
        if (head == null) return;
        // Hands on the back of the head, elbows out.
        float size = Size(a);
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing, at = head.position + (head.up * 0.13f - head.forward * (0.1f * facing)) * size;
        Arm(a, Right, at + right * (0.075f * size), forward * 0.5f + Vector3.down * 0.3f + right * 0.5f, 25f);
        Arm(a, Left, at - right * (0.075f * size), forward * 0.5f + Vector3.down * 0.3f - right * 0.5f, 25f);
    }

    /// <summary>The walk with bent knees and a bent back, the head up to see. Lowered by <see cref="CrouchDrop"/>.</summary>
    static void Crouch(CharacterAnimator a, float facing)
    {
        CrouchLegs(a, facing);
        Turn(a.Bone("Spine"), Quaternion.Euler(46f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(-34f * facing, 0f, 0f));
        // The arms hang from a bent back, so they are swung forward again, and the elbows bend: hands low in front, feeling the way.
        Swing(a.Bone("UpperArmL"), -68f * facing);
        Swing(a.Bone("UpperArmR"), -68f * facing);
        Turn(a.Bone("ForearmL"), Quaternion.Euler(0f, 48f * facing, 0f));
        Turn(a.Bone("ForearmR"), Quaternion.Euler(0f, -48f * facing, 0f));
    }

    internal static void CrouchLegs(CharacterAnimator a, float facing)
    {
        var thigh = Quaternion.Euler(-CrouchThigh * facing, 0f, 0f);
        var shin = Quaternion.Euler(CrouchShin * facing, 0f, 0f);
        var foot = Quaternion.Euler((CrouchHeel - CrouchShin + CrouchThigh) * facing, 0f, 0f);         // the toes down, not in the ground
        Turn(a.Bone("ThighL"), thigh);
        Turn(a.Bone("ThighR"), thigh);
        Turn(a.Bone("ShinL"), shin);
        Turn(a.Bone("ShinR"), shin);
        Turn(a.Bone("FootL"), foot);
        Turn(a.Bone("FootR"), foot);
        // The heels are up; the toes stay flat.
        var toes = Quaternion.Euler(-CrouchHeel * facing, 0f, 0f);
        Turn(a.Bone("ToeL"), toes);
        Turn(a.Bone("ToeR"), toes);
    }

    const float CrouchThigh = 62f, CrouchShin = 98f, CrouchHeel = 16f;

    /// <summary>How far somebody has to be lowered for their feet to stay on the ground when they crouch (metres).</summary>
    public static float CrouchDrop(CharacterAnimator a)
    {
        var knee = a.Bone("ShinR"); var foot = a.Bone("FootR");
        if (knee == null || foot == null) return 0.35f;
        if (a.Bone("ToeR") != null) return a.CrouchDrop();      // whose idle bends the knees already, each by their own much
        // How much each half of the leg loses in height once it is turned, less what the raised heels give back.
        float facing = a.ForwardSign();
        Vector3 upper = knee.localPosition, lower = foot.localPosition;
        return (Quaternion.Euler(-CrouchThigh * facing, 0f, 0f) * upper - upper).y + (Quaternion.Euler((CrouchShin - CrouchThigh) * facing, 0f, 0f) * lower - lower).y
               - 0.078f * (upper.magnitude + lower.magnitude);
    }

    /// <summary>
    /// The mouth from the Head bone on the old model, whose 30 heads are all but the same size. Ask the person for theirs: <see cref="CharacterEntry.Mouth"/>.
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
        Vector3 mouth = a.Entry.Mouth, wrist = head.position + right * mouth.x + head.up * mouth.y + forward * mouth.z + (forward * 0.1f - right * 0.165f - head.up * 0.115f) * arm;
        Arm(a, Left, wrist, -a.transform.up * 0.7f - a.transform.right * facing, 18f, a.HandToFaceWeight);
    }

    /// <summary>One arm down and out to a hand that is held. The other goes on with whatever it was doing.</summary>
    static void HoldHand(CharacterAnimator a, float facing, HandHeld held)
    {
        Arm(a, held.right ? Right : Left, held.at, Vector3.down * 0.5f - a.transform.forward * facing, 38f, held.weight);
    }

    /// <summary>Shoulder to wrist (metres).</summary>
    public static float ArmLength(Transform upper, Transform fore, Transform hand) => Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);

    /// <summary>The right arm straight up, still.</summary>
    static void FistUp(CharacterAnimator a, float facing)
    {
        var upper = a.Bone("UpperArmR");
        if (upper == null) return;
        Vector3 right = a.transform.right * facing;
        Arm(a, Right, upper.position + Vector3.up * 0.9f + right * 0.05f, right, 85f);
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
        Set(a.Bone("FootL"), Quaternion.identity);
        Tuck(a, Right, facing);
        Turn(a.Bone("Spine"), Quaternion.Euler(44f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(4f * facing, 0f, 0f));
        // Hands working just above the ground in front, one after the other: at the height of somebody who lies there.
        float size = Size(a);
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing;
        Vector3 at = a.transform.position + forward * (0.6f * size) + Vector3.up * (KneelDrop(a) + 0.27f * size);
        float work = Mathf.Sin(Time.time * 5f) * 0.05f;
        Arm(a, Right, at + right * (0.12f * size) + Vector3.up * work, Vector3.down + right * 0.5f, 25f);
        Arm(a, Left, at - right * (0.12f * size) - Vector3.up * work, Vector3.down - right * 0.5f, 25f);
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
        return hips != null ? a.transform.InverseTransformPoint(hips.position).y * a.transform.localScale.y - SeatHips * Size(a) : 0.75f;
    }

    /// <summary>How tall they are against somebody of 1.7 m, whom the distances here are made for. 1 if nobody measured them.</summary>
    public static float Size(CharacterAnimator a) => a.Entry != null && a.Entry.height > 0f ? a.Entry.height / 1.7f : 1f;

    /// <summary>
    /// From the hip joint down to the seat, and from the middle of the body to the ground they lie on, for somebody of 1.7 m (metres).
    /// Measured on the skins of the 50 people: both go with how tall they are, hardly with how heavy.
    /// </summary>
    const float SeatHips = 0.09f, BackDepth = 0.133f;

    /// <summary>How far somebody who lies on their back is above what they lie on (metres).</summary>
    public static float BackLift(CharacterAnimator a) => BackDepth * Size(a);

    /// <summary>
    /// Whoever has a run of their own does it when they go that fast. For the others, the walk, faster, reads as one once the body
    /// leans into it and the elbows come up.
    /// </summary>
    static void Run(CharacterAnimator a, float facing)
    {
        if (a.HasRun) return;
        Turn(a.Bone("Spine"), Quaternion.Euler(12f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(-8f * facing, 0f, 0f));
        Turn(a.Bone("ForearmL"), Quaternion.Euler(0f, 70f * facing, 0f));
        Turn(a.Bone("ForearmR"), Quaternion.Euler(0f, -70f * facing, 0f));
    }

    /// <summary>Both arms straight down, a hand on each pole.</summary>
    static void Carry(CharacterAnimator a, float facing) =>
        ReachBoth(a, a.RightHandPoint, a.LeftHandPoint, -a.transform.forward * facing, 75f);

    /// <summary>One arm round the shoulders of whoever is beside them, on whichever side that is, and leaning a little to them.</summary>
    static void Support(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        bool onTheRight = Vector3.Dot(a.LookTarget - a.transform.position, right) > 0f;
        Side side = onTheRight ? Right : Left;
        Arm(a, side, a.LookTarget - a.transform.forward * (0.1f * facing) + right * (onTheRight ? 0.12f : -0.12f) + Vector3.down * 0.04f, Vector3.down - a.transform.forward * facing, 30f);
    }

    /// <summary>Forearms folded in across the chest, shoulders a little rounded: somebody holding something precious.</summary>
    static void Clutch(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        var chest = a.Bone("Chest") ?? a.Bone("Spine");
        float size = Size(a);
        // Point the hands reach for: in front of the chest, close together. With no spine bone, fall back to a fixed pose.
        if (chest != null)
        {
            Vector3 centre = chest.position + a.transform.forward * (0.23f * size * facing) + Vector3.up * (0.03f * size);
            ReachBoth(a, centre + right * (0.07f * size), centre - right * (0.07f * size), Vector3.down, 45f);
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
        Set(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 62f - Shrug(a, Right, 14f)));
        Set(a.Bone("ForearmR"), Quaternion.Euler(0f, 0f, 14f));
        Set(a.Bone("HandR"), Quaternion.identity);
        Close(a, Right, 8f, facing);
        Turn(a.Bone("Neck"), Quaternion.Euler(-14f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(-12f * facing, 0f, 0f));
        var head = a.Bone("Head"); var upper = a.Bone("UpperArmL"); var fore = a.Bone("ForearmL"); var hand = a.Bone("HandL");
        if (head == null || upper == null || fore == null || hand == null) return;
        // Beside the mouth and in front of it, not on the chin: the wrist stops short by a hand.
        Vector3 forward = head.forward * facing, right = head.right * facing, mouth = a.Entry.Mouth;
        Vector3 wrist = head.position + right * mouth.x + head.up * mouth.y + forward * mouth.z + (forward * 0.2f - right * 0.2f - head.up * 0.14f) * ArmLength(upper, fore, hand);
        Arm(a, Left, wrist, Vector3.down - a.transform.right * (0.8f * facing), 14f);
    }

    /// <summary>Solves both arms to two world points, elbows hanging down and in.</summary>
    static void ReachBoth(CharacterAnimator a, Vector3 rightTarget, Vector3 leftTarget, Vector3 elbowHint, float grip = 25f)
    {
        Arm(a, Right, rightTarget, elbowHint, grip);
        Arm(a, Left, leftTarget, elbowHint, grip);
    }

    /// <summary>Both hands on whatever they are holding. Applied after Limp, so a hurt person still keeps hold.</summary>
    static void HoldOn(CharacterAnimator a, float facing)
    {
        Vector3 right = a.transform.right * facing;
        Arm(a, Right, a.RightHandPoint, Vector3.down + right * 0.35f, 68f);
        Arm(a, Left, a.LeftHandPoint, Vector3.down - right * 0.35f, 68f);
    }

    /// <summary>
    /// One arm to a point in the world, whatever the clip had it doing: the collar bone goes up with a raised arm, the wrist is
    /// straight and the fingers close by <paramref name="grip"/> degrees. A weight under 1 is on the way there.
    /// </summary>
    static void Arm(CharacterAnimator a, Side side, Vector3 target, Vector3 elbowHint, float grip, float weight = 1f)
    {
        var upper = a.Bone(side.upper); var fore = a.Bone(side.fore); var hand = a.Bone(side.hand);
        if (upper == null || fore == null || hand == null) return;
        Vector3 to = Vector3.Lerp(hand.position, target, weight);
        Shrug(a, side, 24f * weight * Mathf.InverseLerp(-0.2f, 0.9f, Vector3.Dot((to - upper.position).normalized, a.transform.up)));
        Reach(upper, fore, hand, to, elbowHint);
        hand.localRotation = Quaternion.Slerp(hand.localRotation, Quaternion.identity, weight);
        if (weight > 0.5f) Close(a, side, grip, a.ForwardSign());
    }

    /// <summary>Raises the shoulder on its collar bone. Returns the degrees the upper arm need not go any more: none on the old model.</summary>
    static float Shrug(CharacterAnimator a, Side side, float degrees)
    {
        var collar = a.Bone(side.collar);
        if (collar == null) return 0f;
        Turn(collar, Quaternion.Euler(0f, 0f, side.way * degrees));
        return degrees;
    }

    /// <summary>Closes the hand: 0 is flat, 85 a fist. The palm looks down in the rest pose, and the thumb goes half as far.</summary>
    static void Close(CharacterAnimator a, Side side, float degrees, float facing)
    {
        Set(a.Bone(side.fingers), Quaternion.Euler(0f, 0f, -side.way * degrees));
        Set(a.Bone(side.thumb), Quaternion.Euler(degrees * 0.5f * facing, 0f, 0f));
    }

    /// <summary>The foot of a leg that kneels: stretched back over bent toes, so that it does not go into the ground.</summary>
    static void Tuck(CharacterAnimator a, Side side, float facing)
    {
        Set(a.Bone(side.foot), Quaternion.Euler(62f * facing, 0f, 0f));
        Set(a.Bone(side.toe), Quaternion.Euler(-35f * facing, 0f, 0f));
    }

    /// <summary>Thighs forward, then knees back down so the shins hang instead of sticking out. On the ground the legs lie out in front, in arms they hang over one of them.</summary>
    static void Seated(CharacterAnimator a, float facing)
    {
        if (a.Rest == RestsOn.Ground) { OnGround(a, facing); return; }
        if (a.Rest == RestsOn.Arms) { InArms(a, facing); return; }
        var hips = a.Bone("Hips");
        if (a.SeatedTurn != 0f && hips != null)
        {
            hips.rotation = Quaternion.AngleAxis(a.SeatedTurn, a.transform.up) * hips.rotation;
            var spine = a.Bone("Spine");
            if (spine != null) spine.rotation = Quaternion.AngleAxis(-0.7f * a.SeatedTurn, a.transform.up) * spine.rotation;
        }
        var thigh = Quaternion.Euler(-a.SeatedThighBend * facing, 0f, 0f);
        var shin = Quaternion.Euler(a.SeatedShinBend * facing, 0f, 0f);
        Turn(a.Bone("ThighL"), thigh);
        Turn(a.Bone("ThighR"), thigh);
        Turn(a.Bone("ShinL"), shin);
        Turn(a.Bone("ShinR"), shin);
    }

    /// <summary>On a mat: the hips on the ground, the legs out in front, one knee up a little. A skirt lies over the knees like this.</summary>
    static void OnGround(CharacterAnimator a, float facing)
    {
        var hips = a.Bone("Hips");
        float size = Size(a);
        if (hips != null) hips.position -= a.transform.up * (a.transform.InverseTransformPoint(hips.position).y * a.transform.lossyScale.y - 0.1f * size);
        Turn(a.Bone("Spine"), Quaternion.Euler(10f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(-6f * facing, 0f, 0f));
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing;
        foreach (var side in Sides)
        {
            var thigh = a.Bone(side.thigh); var shin = a.Bone(side.shin); var foot = a.Bone(side.foot);
            if (thigh == null || shin == null || foot == null) continue;
            // The heel is as far off the ground as it is thick.
            float leg = ArmLength(thigh, shin, foot);
            Vector3 heel = thigh.position + forward * (leg * (side == Left ? 0.965f : 0.985f)) + right * (side.way * 0.06f * size);
            heel += a.transform.up * (0.08f * size - Vector3.Dot(heel - a.transform.position, a.transform.up));
            Set(thigh, Quaternion.Euler(-90f * facing, 0f, 0f));
            Set(shin, Quaternion.identity);
            Reach(thigh, shin, foot, heel, a.transform.up);
            Set(foot, Quaternion.Euler(-4f * facing, 0f, 0f));
            Set(a.Bone(side.toe), Quaternion.identity);
        }
    }

    /// <summary>Carried: the back bent, the head falling back a little, the knees over one arm of the other person and the feet hanging.</summary>
    static void InArms(CharacterAnimator a, float facing)
    {
        Set(a.Bone("ThighL"), Quaternion.Euler(-78f * facing, 0f, 3f));
        Set(a.Bone("ThighR"), Quaternion.Euler(-71f * facing, 0f, -3f));
        Set(a.Bone("ShinL"), Quaternion.Euler(84f * facing, 0f, 0f));
        Set(a.Bone("ShinR"), Quaternion.Euler(74f * facing, 0f, 0f));
        Set(a.Bone("FootL"), Quaternion.Euler(24f * facing, 0f, 0f));
        Set(a.Bone("FootR"), Quaternion.Euler(28f * facing, 0f, 0f));
        Turn(a.Bone("Spine"), Quaternion.Euler(14f * facing, 0f, 0f));
        Turn(a.Bone("Neck"), Quaternion.Euler(-10f * facing, 0f, 0f));
        Turn(a.Bone("Head"), Quaternion.Euler(-14f * facing, 0f, 8f));
    }

    /// <summary>The arms of somebody who sits, until they have something to do: a hand on each thigh; in arms, the left one across the belly and the right one hanging.</summary>
    static void RestArms(CharacterAnimator a, float facing)
    {
        float size = Size(a);
        Vector3 forward = a.transform.forward * facing, right = a.transform.right * facing, up = a.transform.up;
        if (a.Rest == RestsOn.Arms)
        {
            var spine = a.Bone("Spine"); var shoulder = a.Bone("UpperArmR"); var elbow = a.Bone("ForearmR"); var wrist = a.Bone("HandR");
            if (spine == null || shoulder == null || elbow == null || wrist == null) return;
            Arm(a, Left, spine.position + (forward * 0.15f + right * 0.02f + up * 0.02f) * size, Vector3.down - right, 12f);
            Arm(a, Right, shoulder.position + (Vector3.down * 0.9f + right * 0.25f - up * 0.25f) * (ArmLength(shoulder, elbow, wrist) * 0.96f), -up, 10f);
            return;
        }
        foreach (var side in Sides)
        {
            var hip = a.Bone(side.thigh); var knee = a.Bone(side.shin);
            if (hip == null || knee == null) continue;
            Arm(a, side, Vector3.Lerp(hip.position, knee.position, a.Rest == RestsOn.Ground ? 0.75f : 0.66f) + up * (0.095f * size),
                Vector3.down + right * (side.way * 0.8f) - forward * 0.5f, 18f);
        }
    }

    /// <summary>
    /// Flat on their back, and heavy: head, heels and hands are down too, one knee a little bent, the feet fallen outwards. The body is
    /// put there by <see cref="StretcherProp.LayDown"/>. The breath of the idle still goes through the chest.
    /// </summary>
    static void Lying(CharacterAnimator a, float facing)
    {
        Set(a.Bone("Spine"), Quaternion.Euler(a.BackRaised * facing, 0f, 0f));
        Set(a.Bone("Neck"), Quaternion.Euler(-4f * facing, 0f, 0f));
        Set(a.Bone("Head"), Quaternion.Euler(-4f * facing, 22f, 0f));
        Set(a.Bone("ThighL"), Quaternion.Euler(-8f * facing, 0f, -6f));
        Set(a.Bone("ShinL"), Quaternion.Euler(20f * facing, 0f, 0f));
        Set(a.Bone("FootL"), Quaternion.Euler(22f * facing, -24f, 0f));
        Set(a.Bone("ThighR"), Quaternion.Euler(2.5f * facing, 0f, 5f));
        Set(a.Bone("ShinR"), Quaternion.Euler(2f * facing, 0f, 0f));
        Set(a.Bone("FootR"), Quaternion.Euler(22f * facing, 26f, 0f));
        float size = Size(a);
        Vector3 right = a.transform.right * facing, up = a.transform.up, back = -a.transform.forward * facing;
        foreach (var side in Sides)
        {
            var hip = a.Bone(side.thigh);
            if (hip == null) continue;
            // Beside the hip, as low as the hand is thick.
            Vector3 at = hip.position + right * (side.way * 0.15f * size) + up * (0.06f * size);
            at += back * (BackLift(a) - 0.07f * size - Vector3.Dot(at - a.transform.position, back));
            Arm(a, side, at, right * side.way - back * 0.2f, 22f);
        }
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
        Shrug(a, Right, 3f * breath);
        Shrug(a, Left, 3f * breath);
        Turn(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 5f * breath));
        Turn(a.Bone("UpperArmL"), Quaternion.Euler(0f, 0f, -5f * breath));
    }

    /// <summary>Right arm straight up, waving from the elbow. Replaces whatever the clip had that arm doing.</summary>
    static void Wave(CharacterAnimator a)
    {
        float t = Time.time * 7f + a.GetInstanceID() * 0.37f;      // everybody waves out of step
        Set(a.Bone("UpperArmR"), Quaternion.Euler(0f, 0f, 72f - Shrug(a, Right, 16f) + Mathf.Sin(t) * 10f));
        Set(a.Bone("ForearmR"), Quaternion.Euler(0f, 0f, 22f + Mathf.Sin(t + 0.6f) * 28f));
        Set(a.Bone("HandR"), Quaternion.Euler(0f, 0f, Mathf.Sin(t + 1.1f) * 12f));       // the hand comes last
        Close(a, Right, 6f, a.ForwardSign());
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

        if (a.HandTarget != null)
        {
            // The elbow hangs down and a little out, the way it does with a hand resting on a tiller.
            Vector3 elbowHint = Vector3.down + a.transform.right * (0.35f * facing);
            LeanTo(a, Right, a.HandTarget.position);
            Arm(a, Right, a.HandTarget.position, elbowHint, 68f);
            return;
        }

        Set(upper, Quaternion.Euler(0f, 55f * facing, -48f));
        Set(fore, Quaternion.Euler(0f, 18f * facing, 0f));
    }

    /// <summary>The back goes with an arm that is too short, no further than it has to, and the neck keeps half of the head's way upright.</summary>
    static void LeanTo(CharacterAnimator a, Side side, Vector3 target)
    {
        var spine = a.Bone("Spine"); var neck = a.Bone("Neck"); var upper = a.Bone(side.upper); var fore = a.Bone(side.fore); var hand = a.Bone(side.hand);
        if (spine == null || upper == null || fore == null || hand == null) return;
        float reach = ArmLength(upper, fore, hand) * 0.985f, left = 40f;
        // Leaning turns the way to the target as well, so it takes a few steps.
        for (int i = 0; i < 3 && left > 0f; i++)
        {
            Vector3 trunk = upper.position - spine.position, to = target - upper.position;
            float tooFar = to.magnitude - reach;
            Vector3 axis = Vector3.Cross(trunk, to).normalized;
            if (tooFar <= 0f || axis == Vector3.zero) return;
            float nearer = Mathf.Max(Vector3.Dot(Vector3.Cross(axis, trunk), to.normalized), 0.05f);       // metres for each radian
            float angle = Mathf.Min(left, tooFar / nearer * Mathf.Rad2Deg);
            left -= angle;
            spine.rotation = Quaternion.AngleAxis(angle, axis) * spine.rotation;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(-0.5f * angle, axis) * neck.rotation;
        }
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
        // The clip may be looking somewhere already: it is the target that counts.
        var head = a.Bone("Head");
        Vector3 now = head != null ? a.transform.InverseTransformDirection(head.forward) : Vector3.forward;
        if (new Vector2(now.x, now.z).sqrMagnitude > 0.25f) yaw -= Mathf.Atan2(now.x, now.z) * Mathf.Rad2Deg;
        var half = Quaternion.Euler(0f, yaw * 0.5f, 0f);
        Turn(a.Bone("Neck"), half);
        Turn(a.Bone("Head"), half);
    }

    internal static void Turn(Transform bone, Quaternion by)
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
