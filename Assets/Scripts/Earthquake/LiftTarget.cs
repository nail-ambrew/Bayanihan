using UnityEngine;

/// <summary>
/// Something heavy that only the tractor can move: a slab and a beam across a door, a hollow-block wall on a leg, a tree over
/// the road. The game decides the lift (<see cref="LiftArm"/> holds one number from 0 to 1); this says what is in the way of
/// it, moves the piece along, and leaves it at the side of the road.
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
    GameObject blocks;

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
        QuakeSounds.At(QuakeSound.Debris, StandAt, 0.6f);
        blocks = new GameObject("Kalso");
        blocks.transform.SetPositionAndRotation(StandAt, wedgeAt != null ? wedgeAt.rotation : transform.rotation);
        var wood = ProceduralArt.Lit(new Color(0.62f, 0.44f, 0.25f));
        for (int i = 0; i < 6; i++)     // cribbing: pairs of blocks laid crosswise
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(blocks.transform, false);
            int layer = i / 2;
            float side = i % 2 == 0 ? -0.16f : 0.16f;
            b.transform.localPosition = layer % 2 == 0 ? new Vector3(side, 0.06f + layer * 0.12f, 0f) : new Vector3(0f, 0.06f + layer * 0.12f, side);
            b.transform.localScale = layer % 2 == 0 ? new Vector3(0.12f, 0.12f, 0.5f) : new Vector3(0.5f, 0.12f, 0.12f);
            b.GetComponent<Renderer>().sharedMaterial = wood;
        }
        if (LandMission.Instance != null) LandMission.Instance.SetStatus("The Kalso holds. Bring the tractor and lift.", 3f);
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
        if (blocks != null) blocks.SetActive(false);
        QuakeSounds.At(QuakeSound.Thud, piece.position, 1f, 90f);
        QuakeFx.Puff(piece.position, 2f);
        Aftershock.Jolt(0.18f);
        Clear();
        if (FootRescuer.Instance != null && !FootRescuer.Instance.IsMounted) FootRescuer.Instance.StepClear();
    }
}
