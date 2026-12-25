using UnityEngine;

/// <summary>
/// Something heavy that only the tractor can move: a slab and a beam across a door, a hollow-block wall on a leg, a tree over
/// the road. The game decides the lift (<see cref="LiftArm"/> holds one number from 0 to 1); this says what is in the way of
/// it, moves the piece along, and leaves it at the side of the road. A load that lies on somebody is not taken away: it goes up a
/// little at a time and rests on blocks (<see cref="Step"/>).
/// </summary>
public class LiftTarget : Obstacle
{
    [Tooltip("As the prompts call it: the wall, the slab, the tree.")]
    public string what = "slab";
    [Tooltip("What moves, colliders and all.")]
    public Transform piece;
    [Tooltip("Where on the piece the arm takes hold.")]
    public Transform grab;
    [Tooltip("Where the piece ends up. Set by the builder, clear of the road.")]
    public Transform setDown;
    [Tooltip("The Kalso has to hold it first, or it shifts on whoever is under it.")]
    public bool needsWedge;
    [Tooltip("Where the Kalso goes.")]
    public Transform wedgeAt;
    [Tooltip("The line that has to be dead before the tractor may touch it.")]
    public LiveWireZone line;
    [Tooltip("Seconds of LIFT.")]
    public float seconds = 4f;
    public float liftHeight = 1.7f;
    [Tooltip("Set for a load that lies on somebody: its far edge, which stays on the ground. It is then not taken away but raised a little at a time, and a block set under it at each step.")]
    public Transform hinge;
    [Tooltip("Where the blocks go under it, one stack on each side of whoever lies there.")]
    public Transform[] stacks = new Transform[0];

    // The numbers of a lift in steps. The mark is half a second wide, near the end of two seconds of LIFT.
    /// <summary>Good steps until it rests on its blocks for good.</summary>
    public const int Steps = 3;
    public const float StepSeconds = 2f, MarkFrom = 0.68f, MarkTo = 0.93f, BlockSeconds = 1.5f;
    /// <summary>A block's height (metres), and what a slip costs whoever is under it.</summary>
    const float BlockHeight = 0.16f, SlipCosts = 0.05f;

    /// <summary>Raised in steps, onto blocks.</summary>
    public bool InSteps => hinge != null;
    /// <summary>Good steps so far.</summary>
    public int Blocks { get; private set; }
    /// <summary>0..1 of the step under way; the mark is from <see cref="MarkFrom"/> to <see cref="MarkTo"/>.</summary>
    public float Rise { get; private set; }
    public bool InMark => Rise >= MarkFrom && Rise <= MarkTo;
    /// <summary>The partner is setting a block; the load is held where it is.</summary>
    public bool SettingBlock => Time.time < blockSetAt;
    float blockSetAt;
    bool settling, needsRelease;

    public bool Wedged { get; private set; }
    /// <summary>0..1: how far the lift is.</summary>
    public float Progress { get; private set; }
    public override VehicleKind ClearedBy => VehicleKind.Tractor;
    public override Vector3 StandAt => needsWedge && wedgeAt != null ? wedgeAt.position : transform.position;

    public override string Hint =>
        Blocked(out string why) ? why : "The " + what + " is too heavy - bring the tractor and hold " + InputHelper.Key("T", "LIFT");

    public override string Task => "lift the " + what;
    public override string Before =>
        line != null && line.IsLive ? (line.CutRequested || LoadoutState.Has(RescueItemId.Radio) ? "power cut first" : "no Radyo packed")
        : needsWedge && !Wedged ? (LoadoutState.Has(RescueItemId.Wedge) ? "Kalso first" : "no Kalso packed") : null;

    /// <summary>Where the arm has hold of it right now.</summary>
    public Vector3 GrabPoint => grab != null ? grab.position : piece.position;

    Vector3 fromPosition;
    Quaternion fromRotation;
    Vector3 grabLocal;
    Collider[] colliders;

    void Awake()
    {
        fromPosition = piece.position;
        fromRotation = piece.rotation;
        grabLocal = piece.InverseTransformPoint(GrabPoint);
        colliders = piece.GetComponentsInChildren<Collider>();
        foreach (var c in colliders)
        {
            // It is left out of the bake (the builder marks it) and cuts the walkable ground itself, wherever it lies.
            if (c.GetComponent<UnityEngine.AI.NavMeshObstacle>() != null) continue;
            var o = c.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            o.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            var size = c is BoxCollider box ? new Bounds(box.center, box.size) : c is MeshCollider mesh && mesh.sharedMesh != null ? mesh.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            o.center = size.center;
            o.size = size.size;
            o.carving = true;
        }
    }

    /// <summary>What still has to be done before it can be lifted, in words. False if nothing.</summary>
    public bool Blocked(out string why)
    {
        why = null;
        if (line != null && line.IsLive) why = "A live line lies on the " + what + " - have the power cut first (" + InputHelper.Key("C", "CUT") + ")";
        else if (needsWedge && !Wedged)
            why = LoadoutState.Has(RescueItemId.Wedge) ? "The " + what + " would shift - set the Kalso first" : "The " + what + " would shift on him - no Kalso packed";
        return why != null;
    }

    public override bool Offer(FootRescuer by, out LandAction action)
    {
        action = default;
        if (Cleared || !needsWedge || Wedged || !LoadoutState.Has(RescueItemId.Wedge)) return false;
        if ((by.transform.position - StandAt).sqrMagnitude > 2.4f * 2.4f) return false;
        action = new LandAction { text = "to set the Kalso", at = StandAt, hold = 2f, kneel = true, done = SetWedge };
        return true;
    }

    void SetWedge()
    {
        Wedged = true;
        LoadoutState.RegisterUse(RescueItemId.Wedge);
        QuakeSounds.At(QuakeSound.BlockIn, StandAt, 0.7f);
        for (int layer = 0; layer < 3; layer++) AddLayer();
        var land = LandMission.Instance;
        if (land == null) return;
        land.SetStatus("The Kalso holds. I'll stay with " + HeldName + ". Bring the tractor.", 4f);
        if (land.partner != null) land.partner.Post = StandAt;
    }

    string HeldName { get { foreach (var c in LandCase.All) if (System.Array.IndexOf(holds, c.id) >= 0) return c.FirstName; return "them"; } }

    static Material wood;
    int layers;

    /// <summary>One layer more on every stack: two blocks, laid across those under them.</summary>
    void AddLayer()
    {
        if (wood == null) wood = ProceduralArt.Lit(new Color(0.62f, 0.44f, 0.25f));
        foreach (var stack in stacks)
            for (int i = -1; i <= 1; i += 2)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(b.GetComponent<Collider>());
                b.name = "Kalso";
                b.transform.SetParent(stack, false);
                float up = (layers + 0.5f) * BlockHeight;
                bool along = layers % 2 == 0;
                b.transform.localPosition = along ? new Vector3(i * 0.15f, up, 0f) : new Vector3(0f, up, i * 0.15f);
                b.transform.localScale = along ? new Vector3(0.13f, BlockHeight - 0.01f, 0.46f) : new Vector3(0.46f, BlockHeight - 0.01f, 0.13f);
                b.GetComponent<Renderer>().sharedMaterial = wood;
            }
        layers++;
    }

    // ------------------------------------------------------------------ a little up, a block under it
    /// <summary>
    /// LIFT raises it towards the mark; let go inside the mark, and the partner sets a block. Too early and it settles back
    /// onto the last block. Held past the mark, it slips back, and that hurts whoever lies there. Returns whether it moved.
    /// </summary>
    public bool Step(bool held)
    {
        if (Cleared || SettingBlock) return false;
        if (blockSetAt > 0f) { BlockIsSet(); return false; }
        if (!held) needsRelease = false;

        bool wasInMark = InMark;
        if (held && !needsRelease && !settling)
        {
            Rise += Time.deltaTime / StepSeconds;
            if (InMark && !wasInMark) UiSound.Play(UiSoundKind.Confirm);
            if (Rise > MarkTo) Slip();
        }
        else if (Rise > 0f)
        {
            if (wasInMark && !settling) { SetBlock(); return false; }
            settling = true;
            Rise = Mathf.Max(0f, Rise - Time.deltaTime / 0.35f);
            if (Rise <= 0f) settling = false;
        }
        else return false;
        Raise(Blocks + Rise);
        return true;
    }

    void SetBlock()
    {
        blockSetAt = Time.time + BlockSeconds;
        Rise = MarkTo;
        Raise(Blocks + 1.12f);      // a little over the block, so that it goes in
        var land = LandMission.Instance;
        if (land == null) return;
        string[] number = { "One", "Two", "Three" };
        land.SetStatus("Kalso! " + number[Blocks] + " of three.", 2f);
        if (land.partner != null) { land.partner.Post = StandAt; land.partner.AtWork = true; }
    }

    void BlockIsSet()
    {
        blockSetAt = 0f;
        Rise = 0f;
        Blocks++;
        AddLayer();
        Raise(Blocks);
        QuakeSounds.At(QuakeSound.BlockIn, StandAt, 0.9f);
        var land = LandMission.Instance;
        if (land != null && land.partner != null) land.partner.AtWork = false;
        if (Blocks < Steps) return;
        if (land != null)
        {
            if (land.partner != null) land.partner.Post = null;
            land.Decisions.liftedOff = HeldName;
            land.SetStatus("It rests on the blocks. " + HeldName + " can be moved now.", 4f);
        }
        Clear();
        if (FootRescuer.Instance != null && !FootRescuer.Instance.IsMounted) FootRescuer.Instance.StepClear();
    }

    void Slip()
    {
        settling = needsRelease = true;
        QuakeSounds.At(QuakeSound.Slip, GrabPoint, 1f);
        QuakeFx.Puff(GrabPoint, 1.2f);
        foreach (var c in LandCase.All)
            if (System.Array.IndexOf(holds, c.id) >= 0) c.Survivor.Condition.SetCondition(c.Survivor.Condition.Condition01 - SlipCosts);
        var land = LandMission.Instance;
        if (land == null) return;
        land.Decisions.liftSlips++;
        land.SetStatus("It slipped! Let go when the bar is in the green.", 3f);
    }

    /// <summary>Turned up about its far edge, by this many blocks.</summary>
    void Raise(float blocksUp)
    {
        float arm = stacks.Length > 0 ? Vector3.ProjectOnPlane(stacks[0].position - hinge.position, hinge.right).magnitude : 1.4f;
        var turn = Quaternion.AngleAxis(-Mathf.Atan(blocksUp * BlockHeight / arm) * Mathf.Rad2Deg, hinge.right);
        piece.SetPositionAndRotation(hinge.position + turn * (fromPosition - hinge.position), turn * fromRotation);
    }

    /// <summary>Where the arm's grip belongs at this point of the lift (0..1), whether or not it has hold yet.</summary>
    public Vector3 GripAt(float p)
    {
        Place(p, out var position, out var rotation);
        return position + rotation * Vector3.Scale(grabLocal, piece.lossyScale);
    }

    /// <summary>The first quarter is the arm coming down to it; then up, across, and down.</summary>
    void Place(float p, out Vector3 position, out Quaternion rotation)
    {
        float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.5f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, p)));
        float across = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.88f, p));
        position = Vector3.Lerp(fromPosition, setDown.position, across) + Vector3.up * (liftHeight * up);
        rotation = Quaternion.Slerp(fromRotation, setDown.rotation, across);
    }

    /// <summary>The arm has moved it to here (0..1). At 1 it is set down and the way is clear.</summary>
    public void MoveTo(float p)
    {
        if (Cleared) return;
        bool loose = Progress > 0.25f;
        Progress = Mathf.Clamp01(p);
        Place(Progress, out var position, out var rotation);
        piece.SetPositionAndRotation(position, rotation);
        if (Progress > 0.25f != loose) foreach (var c in colliders) c.enabled = loose;       // in the air it pushes nobody about
        if (Progress > 0.25f && Progress < 1f) QuakeFx.Dust(piece.position, 0.5f);
        if (Progress < 1f) return;

        foreach (var c in colliders) c.enabled = true;
        QuakeSounds.At(QuakeSound.Thud, piece.position, 1f, 90f);
        QuakeFx.Puff(piece.position, 2f);
        Aftershock.Jolt(0.18f);
        Clear();
        if (FootRescuer.Instance != null && !FootRescuer.Instance.IsMounted) FootRescuer.Instance.StepClear();
    }
}
