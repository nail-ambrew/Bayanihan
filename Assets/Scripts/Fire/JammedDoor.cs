using UnityEngine;

/// <summary>A door that the heat has warped into its frame. Only the Bareta opens it: four seconds of leaning on it, then it gives way.</summary>
public class JammedDoor : Obstacle
{
    [Tooltip("The leaf, hinged at its own origin.")]
    public Transform leaf;
    [Tooltip("How long the Bareta takes (seconds).")]
    public float holdSeconds = 4f;

    public override VehicleKind ClearedBy => VehicleKind.None;
    public override string Task => "force the door";
    public override string Hint => LoadoutState.Has(RescueItemId.Crowbar) ? "The heat has jammed this door - force it with the Bareta" : "The heat has jammed this door - no Bareta packed to force it";

    float swing, biteAt;

    public override bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (Cleared || Vector3.ProjectOnPlane(by.transform.position - transform.position, Vector3.up).magnitude > 2f) return false;
        a.at = transform.position;
        a.text = Hint;
        a.blocked = !LoadoutState.Has(RescueItemId.Crowbar);
        if (a.blocked) return true;
        a.text = "to force the door";
        a.hold = holdSeconds;
        a.done = Force;
        return true;
    }

    void Force()
    {
        LoadoutState.RegisterUse(RescueItemId.Crowbar);
        QuakeSounds.At(QuakeSound.DoorGives, transform.position, 0.9f);
        QuakeFx.Puff(transform.position + Vector3.up, 0.8f);
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;      // an open door is never in the way
        LandMission.Instance.SetStatus("The door gives way!", 2f);
        Clear();
    }

    void Update()
    {
        var m = LandMission.Instance;
        if (!Cleared && m != null && m.HoldProgress01 > 0f && m.Action.at == transform.position && Time.time > biteAt)
        {
            biteAt = Time.time + 1.2f;
            QuakeSounds.At(QuakeSound.Crowbar, transform.position, 0.6f, 30f);
        }
        if (!Cleared || leaf == null || swing >= 1f) return;
        // It flies open and stays a little crooked on its one good hinge.
        swing = Mathf.Min(1f, swing + Time.deltaTime * 2.5f);
        leaf.localRotation = Quaternion.Euler(0f, 96f * Mathf.SmoothStep(0f, 1f, swing), 4f * swing);
    }
}
