using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Something that stands between the crew and somebody: a fire, a slab across a door, a wall on a leg, a tree over the road.
/// Until it is cleared, the residents named in <see cref="holds"/> cannot be brought out, and the prompt says what it takes.
/// </summary>
public abstract class Obstacle : MonoBehaviour
{
    [Tooltip("The ids of the residents who cannot leave until this is cleared.")]
    public string[] holds = new string[0];
    [Tooltip("Where those inside come out to once it is cleared. Empty = they stay where they are.")]
    public Transform comeOutTo;
    [Tooltip("The crew cannot get to them at all, not even to check on them (they are behind a door).")]
    public bool shutsThemIn = true;
    [Tooltip("Dispatch has a report of it. If not, nothing points at it until somebody behind it has been found.")]
    public bool reported = true;

    /// <summary>Every obstacle in the scene, cleared or not.</summary>
    public static readonly List<Obstacle> All = new List<Obstacle>();

    public bool Cleared { get; private set; }
    /// <summary>It is in the way just now. A fire can be down and flare up again; most things are gone for good.</summary>
    public virtual bool Blocks => !Cleared;
    /// <summary>There is still something for its vehicle to do here.</summary>
    public virtual bool Wanted => !Cleared;
    /// <summary>The crew knows that somebody is behind it: from a report, or because it found them.</summary>
    public bool Known
    {
        get
        {
            if (reported) return true;
            foreach (var c in LandCase.All) if (c.Survivor.Discovered && System.Array.IndexOf(holds, c.id) >= 0) return true;
            return false;
        }
    }
    /// <summary>The vehicle that cleared it.</summary>
    public abstract VehicleKind ClearedBy { get; }
    /// <summary>What it takes, for the prompt beside it.</summary>
    public abstract string Hint { get; }
    /// <summary>What its vehicle does here, in a few words: "lift the slab".</summary>
    public abstract string Task { get; }
    /// <summary>What has to be done before the vehicle can start, in a few words. Null if nothing.</summary>
    public virtual string Before => null;
    /// <summary>What anybody behind it has to wait for: "tractor first".</summary>
    public string First => ClearedBy == VehicleKind.None ? Task + " first" : LandMission.NameOf(ClearedBy) + " first";
    /// <summary>Where the HUD points its vehicle.</summary>
    public virtual Vector3 JobAt => transform.position;
    /// <summary>Where the crew stands to deal with it.</summary>
    public virtual Vector3 StandAt => transform.position;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    protected virtual void OnDisable() => All.Remove(this);

    /// <summary>The obstacle that holds this resident, or null.</summary>
    public static Obstacle Holding(string id)
    {
        foreach (var o in All)
            if (o.Blocks && System.Array.IndexOf(o.holds, id) >= 0) return o;
        return null;
    }

    /// <summary>Something for the player on foot to do here, if there is anything.</summary>
    public virtual bool Offer(FootRescuer by, out LandAction action) { action = default; return false; }

    protected void Clear()
    {
        if (Cleared) return;
        Cleared = true;
        foreach (var c in LandCase.All)
            if (System.Array.IndexOf(holds, c.id) >= 0) c.Freed(this);
    }
}
