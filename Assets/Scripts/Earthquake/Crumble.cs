using UnityEngine;

/// <summary>
/// One thing the aftershock brings down: a piece that tips from how it stands into how it lies, with dust and a crash. Both
/// poses are set by the builder, so where it ends is known, and a test checks that the road beside it stays open. It can also
/// swap a standing model for a fallen one, and start a column of smoke.
/// </summary>
public class Crumble : MonoBehaviour
{
    [Tooltip("When in the shaking it goes (0 = as it starts, 1 = as it ends).")]
    [Range(0f, 1f)] public float at01 = 0.3f;
    public float seconds = 1.4f;
    [Tooltip("What moves, and how it lies in the end (local to this object). Empty = nothing tips.")]
    public Transform piece;
    public Vector3 endPosition;
    public Quaternion endRotation = Quaternion.identity;
    [Tooltip("Hidden as it goes, and shown as it lands.")]
    public GameObject before, after;
    [Tooltip("Starts a smoke column here when it lands. Empty = no smoke.")]
    public Transform smokeAt;
    public float dust = 3f;

    public bool Started { get; private set; }
    public bool Done { get; private set; }

    Vector3 fromPosition;
    Quaternion fromRotation;
    float t;

    Bounds? landing;

    /// <summary>The space it comes down on. Empty if nothing falls (only smoke).</summary>
    public Bounds Landing
    {
        get
        {
            if (landing.HasValue) return landing.Value;
            Bounds? all = null;
            void Add(Transform part, Matrix4x4 moved)
            {
                foreach (var f in part.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null) continue;
                    var to = moved * f.transform.localToWorldMatrix;
                    var b = f.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 p = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                        if (all.HasValue) { var grown = all.Value; grown.Encapsulate(p); all = grown; }
                        else all = new Bounds(p, Vector3.zero);
                    }
                }
            }
            if (piece != null && !Started) Add(piece, transform.localToWorldMatrix * Matrix4x4.TRS(endPosition, endRotation, piece.localScale) * piece.worldToLocalMatrix);
            if (after != null) Add(after.transform, Matrix4x4.identity);
            landing = all ?? new Bounds(transform.position, Vector3.zero);
            return landing.Value;
        }
    }

    /// <summary>Whether it comes down within this many metres of a point on the ground.</summary>
    public bool LandsWithin(Vector3 at, float metres)
    {
        var b = Landing;
        if (b.size == Vector3.zero) return false;
        Vector3 near = b.ClosestPoint(new Vector3(at.x, b.center.y, at.z));
        return new Vector2(near.x - at.x, near.z - at.z).sqrMagnitude < metres * metres;
    }

    /// <summary>Nothing falls while anybody is under it: it waits until they are gone.</summary>
    bool SomebodyUnder()
    {
        foreach (var v in RescueVehicle.All) if (Landing.size != Vector3.zero && v.DistanceTo(Landing.ClosestPoint(v.transform.position)) < 1f) return true;
        var player = FootRescuer.Instance;
        if (player != null && !player.IsMounted && LandsWithin(player.transform.position, 1f)) return true;
        var land = LandMission.Instance;
        if (land != null && land.partner != null && land.partner.Vehicle == null && LandsWithin(land.partner.transform.position, 0.6f)) return true;
        foreach (var c in LandCase.All) if (c.IsOnTheStreet && LandsWithin(c.transform.position, 0.6f)) return true;
        foreach (var n in Neighbour.All) if (LandsWithin(n.transform.position, 0.3f)) return true;
        return false;
    }

    void Awake() { if (after != null) after.SetActive(false); }

    public void Begin()
    {
        if (Started) return;
        var whereItLands = Landing;             // while it still stands
        Started = true;
        if (piece != null) { fromPosition = piece.localPosition; fromRotation = piece.localRotation; }
    }

    void Update()
    {
        if (!Started || Done || (t <= 0f && SomebodyUnder())) return;
        if (t <= 0f) QuakeSounds.At(QuakeSound.Creak, transform.position, 0.8f, 90f);
        t += Time.deltaTime / Mathf.Max(0.1f, seconds);
        float k = Mathf.Clamp01(t);
        k *= k;                                                 // it falls: slowly, then all at once
        if (piece != null)
        {
            piece.localPosition = Vector3.Lerp(fromPosition, endPosition, k);
            piece.localRotation = Quaternion.Slerp(fromRotation, endRotation, k);
        }
        if (t < 1f) return;
        Done = true;
        if (before != null) before.SetActive(false);
        if (after != null) after.SetActive(true);
        QuakeSounds.At(QuakeSound.Collapse, transform.position, 1f, 120f);
        QuakeFx.Puff(piece != null ? piece.position : transform.position, dust);
        Aftershock.Jolt(0.25f);
        if (smokeAt != null) Plume.Create(Plume.Kind.Smoke, smokeAt.position, 2.2f);
        // Nobody is left inside a wall that has just come down.
        if (FootRescuer.Instance != null && !FootRescuer.Instance.IsMounted) FootRescuer.Instance.StepClear();
    }
}
