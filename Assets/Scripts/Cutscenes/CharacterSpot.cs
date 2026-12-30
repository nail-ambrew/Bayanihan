using UnityEngine;

/// <summary>
/// Where a cutscene puts one of the game's characters (from the character library), in which pose: the cutscene
/// spawns them when it starts, so the scene stores only this marker. The hand and look targets drive the pose
/// overlays (HoldOn reaches both hands to points, HoldTiller puts a hand on the tiller, HeadLook turns the head).
/// The crew always wears the flood's outfit here (Find, not FindFor), whichever mission was played last.
/// </summary>
public class CharacterSpot : MonoBehaviour
{
    [Tooltip("Character id in the library, e.g. C24 (a rescuer) or C01 (a girl).")]
    public string id = "C24";
    public CharacterPose pose = CharacterPose.Idle;
    public PoseOverlay overlays = PoseOverlay.None;
    public Transform leftHand, rightHand, tillerHand, lookAt;
    [Tooltip("Seated: how far the thighs swing up and the knees bend back (degrees). They sit with their hips on this spot, not their feet.")]
    public float thighBend = 85f, shinBend = 80f;
    [Tooltip("Down on both knees, which are on this spot, and leaning this far forward from them (degrees).")]
    public bool onKnees;
    public float lean;
    [Tooltip("Ride the flood's surface (someone in the water), rather than stand where placed.")]
    public bool floatOnWater;
    [Tooltip("When floating: the character's root below the surface (metres, negative).")]
    public float floatOffset = -1.1f;

    public CharacterAnimator Spawned { get; private set; }

    public CharacterAnimator Spawn()
    {
        if (Spawned != null) return Spawned;
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.Find(id) : null;
        if (entry == null) { Debug.LogWarning("CharacterSpot: no character " + id + " in the library.", this); return null; }
        Spawned = CharacterRig.Spawn(entry, transform, pose);
        if (Spawned == null) return null;
        Spawned.Overlays = overlays;
        Spawned.SeatedThighBend = thighBend;
        Spawned.SeatedShinBend = shinBend;
        if (onKnees)
        {
            // The legs of somebody who sits, with the thighs straight. The shins lie back, a little up so that the toes stay out of the floor.
            Spawned.Overlays |= PoseOverlay.Seated;
            Spawned.SeatedThighBend = 0f;
            Spawned.SeatedShinBend = 94f - lean;
        }
        if (lookAt != null) { Spawned.Overlays |= PoseOverlay.HeadLook; Spawned.LookTarget = lookAt.position; }
        if (tillerHand != null) Spawned.HandTarget = tillerHand;
        if (leftHand != null) Spawned.LeftHandPoint = leftHand.position;
        if (rightHand != null) Spawned.RightHandPoint = rightHand.position;
        Lower();
        Spawned.animateWithinDistance = 400f;            // the cinematic camera can be far off; keep them alive
        if (floatOnWater && GetComponent<FloatOnWater>() == null) gameObject.AddComponent<FloatOnWater>().offset = floatOffset;
        return Spawned;
    }

    /// <summary>Whoever does not stand comes down until the hips or the knees are on the spot.</summary>
    void Lower()
    {
        if ((Spawned.Overlays & PoseOverlay.Seated) == 0) return;
        Spawned.Refresh();
        var body = Spawned.transform;
        var knee = Spawned.Bone("ShinR");
        if (!onKnees || knee == null) { body.localPosition = Vector3.down * CharacterPoses.SeatDrop(Spawned); return; }
        Vector3 at = body.InverseTransformPoint(knee.position);
        at.x = 0f;
        body.localRotation = Quaternion.Euler(lean * Spawned.ForwardSign(), 0f, 0f);
        body.localPosition = Vector3.up * (0.07f * CharacterPoses.Size(Spawned)) - body.localRotation * at;      // a knee is 7 cm thick
    }

    void LateUpdate()
    {
        if (Spawned == null) return;
        if (lookAt != null) Spawned.LookTarget = lookAt.position;
        if (leftHand != null) Spawned.LeftHandPoint = leftHand.position;
        if (rightHand != null) Spawned.RightHandPoint = rightHand.position;
    }
}
