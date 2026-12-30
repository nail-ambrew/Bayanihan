using UnityEngine;

/// <summary>
/// The people who watch, and the barangay tanod. Left alone, after a minute and a half they press into the road; they always step
/// aside for a vehicle, so that costs time and never blocks it. ASSIGN the tanod, and he takes them back behind a rope, with
/// whoever keeps running for a burning door.
/// </summary>
public class CrowdLine : Obstacle
{
    public Neighbour tanod;
    public Neighbour[] crowd = new Neighbour[0];
    [Tooltip("Where each of them stands behind the rope, and where they drift to without him.")]
    public Transform[] back = new Transform[0], drift = new Transform[0];
    public GameObject rope;
    public float driftsAfter = 90f;

    /// <summary>He has them behind the rope.</summary>
    public bool Assigned { get; private set; }

    public override VehicleKind ClearedBy => VehicleKind.None;
    public override bool Blocks => false;
    public override bool Wanted => false;
    public override string Task => "clear the lane";
    public override string Hint => "The crowd is in the road - ask the tanod";
    public override Vector3 StandAt => tanod.transform.position;

    float nextAt;
    bool said;

    void Start() { if (rope != null) rope.SetActive(false); }

    public override bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (Assigned || Vector3.ProjectOnPlane(by.transform.position - tanod.transform.position, Vector3.up).sqrMagnitude > 9f) return false;
        a.text = "to assign the tanod to the crowd";
        a.hold = 0.4f;
        a.at = tanod.transform.position;
        a.done = Assign;
        return true;
    }

    void Assign()
    {
        Assigned = true;
        tanod.Beckons = false;
        QuakeSounds.At(QuakeSound.Whistle, tanod.transform.position + Vector3.up * 1.6f, 0.8f, 60f);
        LandMission.Instance.SetStatus("Tanod: \"Atras po tayo! Behind the rope, everybody.\"", 4f);
        for (int i = 0; i < crowd.Length; i++) crowd[i].GoTo(back[i].position, 1.8f);
        if (rope != null) rope.SetActive(true);
        foreach (var r in Restless.All) r.Held = true;
    }

    void Update()
    {
        var mission = RescueManager.Instance;
        if (mission == null || mission.GameOver || CutsceneHold.Active || Time.time < nextAt) return;
        nextAt = Time.time + 2f;
        if (Assigned)
        {
            // Told once more, if a vehicle made one of them step aside on the way.
            for (int i = 0; i < crowd.Length; i++) if (crowd[i].Arrived && Away(crowd[i], back[i]) > 1f) crowd[i].GoTo(back[i].position, 1.8f);
            return;
        }
        tanod.Beckons = FootRescuer.Instance != null && Vector3.Distance(FootRescuer.Instance.transform.position, tanod.transform.position) < 25f;
        if (mission.Elapsed < driftsAfter) return;
        if (!said) { said = true; LandMission.Instance.SetStatus("The crowd is pressing into the road. The tanod can hold them back.", 4f); }
        for (int i = 0; i < crowd.Length; i++)
        {
            if (!crowd[i].Arrived || Away(crowd[i], drift[i]) < 1f) continue;
            bool traffic = false;
            foreach (var v in RescueVehicle.All) traffic |= v.IsDriven && v.DistanceTo(crowd[i].transform.position) < 14f;
            if (!traffic) crowd[i].GoTo(drift[i].position, 1.1f);
        }
    }

    static float Away(Neighbour n, Transform from) => Vector3.ProjectOnPlane(n.transform.position - from.position, Vector3.up).magnitude;
}
