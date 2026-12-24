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

    void Awake() { if (after != null) after.SetActive(false); }

    public void Begin()
    {
        if (Started) return;
        Started = true;
        QuakeSounds.At(QuakeSound.Creak, transform.position, 0.8f, 90f);
        if (piece != null) { fromPosition = piece.localPosition; fromRotation = piece.localRotation; }
    }

    void Update()
    {
        if (!Started || Done) return;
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
