using UnityEngine;

/// <summary>
/// The street the aftershock closes: rubble right across the carriageway, which people can still walk round and vehicles cannot
/// pass. The vehicles' arrows then lead to the end of the street that a place can be reached from.
/// </summary>
public class ClosedStreet : MonoBehaviour
{
    public Crumble fall;
    [Tooltip("As the radio calls it.")]
    public string street = "the lane beside the school";
    [Tooltip("The middle of the street on each side of the rubble, from the street's end to the rubble.")]
    public Vector3[] before = new Vector3[0], beyond = new Vector3[0];

    public static ClosedStreet Instance { get; private set; }
    public static bool IsClosed => Instance != null && Instance.fall != null && Instance.fall.Done;

    void OnEnable() => Instance = this;
    void OnDisable() { if (Instance == this) Instance = null; }

    /// <summary>-1 on the first part of the street, 1 on the part beyond the rubble, 0 anywhere else.</summary>
    int Part(Vector3 p)
    {
        float a = Near(before, p), b = Near(beyond, p);
        return Mathf.Min(a, b) > 14f ? 0 : a < b ? -1 : 1;
    }

    static float Near(Vector3[] line, Vector3 p)
    {
        float best = float.MaxValue;
        foreach (var q in line) best = Mathf.Min(best, new Vector2(p.x - q.x, p.z - q.z).magnitude);
        return best;
    }

    /// <summary>Where a vehicle at <paramref name="from"/> has to head for first to get to <paramref name="to"/>. True if that is a way round.</summary>
    public static bool GoRound(Vector3 from, Vector3 to, out Vector3 first)
    {
        first = to;
        if (!IsClosed) return false;
        int there = Instance.Part(to), here = Instance.Part(from);
        if (here == there) return false;
        // Out of the end they are in, if they are in one, then in at the other.
        if (here != 0 && there != 0) first = Instance.End(here);
        else if (there != 0) first = Instance.End(there);
        else return false;
        if ((first - from).sqrMagnitude < 12f * 12f) { first = there != 0 && here != 0 ? Instance.End(there) : to; }
        return first != to;
    }

    Vector3 End(int part) => part < 0 ? before[0] : beyond[0];
}
