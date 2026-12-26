using UnityEngine;

/// <summary>
/// A frightened child does not answer and does not come out: they hide. The crew looks into one place after the other, a second and
/// a half each. Once found, the child is calmed first, and then comes along. Until then even the radio only knows the room.
/// </summary>
public class HidingPlaces : Obstacle
{
    [Tooltip("Where the crew kneels to look, what it is called, and which of them it is.")]
    public Transform[] places = new Transform[0];
    public string[] names = new string[0];
    public int hidden;
    public float lookSeconds = 1.5f, calmSeconds = 2f;

    /// <summary>They have been found, and only have to be calmed.</summary>
    public bool Found { get; private set; }
    /// <summary>Places looked into so far.</summary>
    public int Looked { get; private set; }

    public override VehicleKind ClearedBy => VehicleKind.None;
    public override string Task => "search the room";
    public override string Hint => Who.FirstName + " is frightened - calm them first";
    public override Vector3 StandAt => places[hidden].position;

    bool[] empty;
    LandCase Who => LandCase.All.Find(c => c.id == holds[0]);

    /// <summary>Nobody can see, hear or reach this one yet.</summary>
    public static bool Conceals(string id)
    {
        foreach (var o in All) if (o is HidingPlaces h && !h.Found && !h.Cleared && System.Array.IndexOf(h.holds, id) >= 0) return true;
        return false;
    }

    void Awake() => empty = new bool[places.Length];

    public override bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (Cleared || FireGround.Instance == null || FireGround.Instance.Room == null) return false;
        Vector3 me = by.transform.position;
        int best = -1;
        float least = 1.5f;
        for (int i = 0; i < places.Length; i++)
        {
            if (Found ? i != hidden : empty[i]) continue;
            float d = Vector3.ProjectOnPlane(places[i].position - me, Vector3.up).magnitude;
            if (d < least) { least = d; best = i; }
        }
        if (best < 0) return false;
        a.at = places[best].position + places[best].forward * 0.6f;
        a.kneel = Found || best == hidden;
        a.text = Found ? "to calm " + Who.FirstName : "to search the " + names[best];
        a.hold = Found ? calmSeconds : lookSeconds;
        a.done = Found ? Calm : () => Look(best);
        return true;
    }

    void Look(int i)
    {
        Looked++;
        QuakeSounds.At(QuakeSound.Creak, places[i].position, 0.4f);
        if (i != hidden) { empty[i] = true; LandMission.Instance.SetStatus("Nobody in the " + names[i] + ". Keep looking.", 2.5f); return; }
        Found = true;
        var who = Who;
        who.Survivor.Discovered = true;
        LandMission.Instance.SetStatus("There you are! " + who.FirstName + " is under the " + names[i] + ".", 3f);
    }

    void Calm()
    {
        var who = Who;
        who.GetUp(places[hidden].position - places[hidden].right * 0.7f);
        LandMission.Instance.SetStatus("\"Kasama mo na ako.\" " + who.FirstName + " takes your hand.", 3f);
        Clear();
    }
}
