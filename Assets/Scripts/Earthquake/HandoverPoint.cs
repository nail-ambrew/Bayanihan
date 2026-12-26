using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the crew gives somebody over: the medical station at the hall, the evacuation field, or the hospital crew at the end
/// of the street. Each has its own desk. Somebody counts once that desk has written them down; then they walk in, or are
/// carried in by two of the staff, and the banner celebrates them.
/// </summary>
[RequireComponent(typeof(RegistrationDesk))]
public class HandoverPoint : MonoBehaviour
{
    [Tooltip("Red goes to the hospital, Yellow to the medical station, Green to the field.")]
    public Triage takes = Triage.Green;
    [Tooltip("This mission has one place for everybody: any tag is right here.")]
    public bool takesAll;
    [Tooltip("As the prompts call it.")]
    public string displayName = "the evacuation area";
    [Tooltip("One word for the marker and the map.")]
    public string shortName = "FIELD";
    [Tooltip("How close a vehicle has to stop (metres), and the crew on foot.")]
    public float vehicleRange = 9f, footRange = 5f;
    [Tooltip("Where they wait to be written down, one spot each.")]
    public Transform[] spots = new Transform[0];
    [Tooltip("Where they go afterwards: through the door, to a mat, into the hospital's ambulance.")]
    public Transform inside;
    [Tooltip("They stay in sight afterwards (the field). Otherwise they are gone once they are in.")]
    public bool staysInSight;
    [Tooltip("The staff who carry a stretcher in.")]
    public Neighbour[] staff = new Neighbour[0];
    [Tooltip("Without the Radyo the hospital has not confirmed a slot: the wait before anybody is taken (seconds).")]
    public float unconfirmedWait;

    public static readonly List<HandoverPoint> All = new List<HandoverPoint>();

    public RegistrationDesk Desk { get; private set; }
    /// <summary>Somebody given over here is not inside yet.</summary>
    public bool Busy => Desk.Pending > 0 || waiting.Count > 0 || goingIn > 0;
    /// <summary>Seconds until the hospital confirms a slot (no Radyo), or 0.</summary>
    public float ConfirmIn => waiting.Count > 0 ? Mathf.Max(0f, confirmedAt - Time.time) : 0f;

    /// <summary>What a wrong tag costs: the desk sees it and checks them again first (seconds).</summary>
    public const float RecheckSeconds = 8f;

    readonly List<LandCase> waiting = new List<LandCase>();
    readonly Dictionary<LandCase, float> checkedAgainAt = new Dictionary<LandCase, float>();
    float confirmedAt = -1f;
    bool radioUsed;
    int goingIn, used, seated;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        Desk = GetComponent<RegistrationDesk>();
        Desk.Registered += Registered;
    }

    /// <summary>The place that takes this tag, or null.</summary>
    public static HandoverPoint For(Triage tag)
    {
        foreach (var h in All) if (h.Takes(tag)) return h;
        return null;
    }

    /// <summary>Somebody with this tag is given over here.</summary>
    public bool Takes(Triage tag) => takesAll || takes == tag;

    public float DistanceTo(Vector3 p) => Vector3.ProjectOnPlane(p - transform.position, Vector3.up).magnitude;

    /// <summary>The next free spot to wait on.</summary>
    public Transform NextSpot() => spots.Length > 0 ? spots[used++ % spots.Length] : transform;

    /// <summary>They are here, on their feet or on the stretcher: in the queue, once the place is ready for them.</summary>
    public void Receive(LandCase who)
    {
        if (waiting.Contains(who)) return;
        waiting.Add(who);
        Confirm();
        if (!who.Record.WrongTag) return;
        checkedAgainAt[who] = Time.time + RecheckSeconds;
        LandMission.Instance?.SetStatus("Desk: that tag looks wrong. We are checking " + who.FirstName + " again.", 4f);
    }

    /// <summary>The hospital takes nobody before a slot is confirmed.</summary>
    void Confirm()
    {
        if (unconfirmedWait <= 0f) return;
        if (LoadoutState.Has(RescueItemId.Radio))
        {
            if (!radioUsed) { radioUsed = true; LoadoutState.RegisterUse(RescueItemId.Radio); }
            LandMission.Instance?.Radio("Hospital: slot confirmed. We have them.", 3f);
        }
        else
        {
            confirmedAt = Mathf.Max(confirmedAt, Time.time + unconfirmedWait);
            LandMission.Instance?.SetStatus("No Radyo to confirm a hospital slot - they have to wait", 4f);
        }
    }

    void Update()
    {
        if (Time.time < confirmedAt) return;
        for (int i = 0; i < waiting.Count; i++)
        {
            var c = waiting[i];
            if (checkedAgainAt.TryGetValue(c, out float at) && Time.time < at) continue;
            foreach (var one in c.Together()) Desk.Enqueue(one.Record);
            waiting.RemoveAt(i--);
        }
    }

    void Registered(ResidentRecord record)
    {
        foreach (var c in LandCase.All)
            if (c.Record == record && c.Carrier == null) StartCoroutine(GoIn(c));
    }

    IEnumerator GoIn(LandCase who)
    {
        goingIn++;
        // A baby in arms is written down right after whoever carries it: they go in together.
        float giveUp = Time.time + 12f;
        while (Time.time < giveUp && who.Together().Exists(c => !c.Record.IsSafe)) yield return null;
        yield return who.GoInto(inside != null ? inside.position + (staysInSight ? Seat() : Vector3.zero) : transform.position, this);
        foreach (var c in who.Together()) if (RescueManager.Instance != null) RescueManager.Instance.OnInside(c.Record);
        goingIn--;
    }

    /// <summary>Beside each other on the mats, not on top of each other.</summary>
    Vector3 Seat() { int i = seated++; return inside.right * ((i % 4 - 1.5f) * 1.1f) + inside.forward * (i / 4 * 1.2f); }
}
