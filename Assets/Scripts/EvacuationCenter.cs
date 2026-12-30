using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drop-off zone. Needs a Collider set to "Is Trigger" covering the dock / shore area.
///
/// Alongside, the player helps people off the boat one at a time (SimpleBoat.HelpAshore, while this is its Berth).
/// Everybody who steps ashore joins the line at the registration desk (see RegistrationDesk): they are written on the
/// list one at a time, and only then are they safe and scored. Then they wave, walk to the hall's door and go in.
///
/// The boat can unload only once it has actually ARRIVED - its centre has to be inside the zone, not merely a
/// corner of the hull clipping the edge. A zone whose edge reaches into a survivor's pick-up radius would
/// otherwise empty the boat in the middle of a rescue: the player drives close enough to pull someone
/// aboard, the hull touches the zone, and everyone already on board is thrown off at the centre.
/// </summary>
[RequireComponent(typeof(Collider))]
public class EvacuationCenter : MonoBehaviour
{
    [Header("Arrival")]
    [Tooltip("Unload only when the boat's centre is inside the zone. Off = unload the moment the hull touches it " +
             "(the old behaviour - only safe if no survivor can be reached from inside this zone).")]
    public bool requireBoatCentreInside = true;
    [Tooltip("How far past the edge the boat's centre has to be before anyone gets off (metres). Make this bigger " +
             "than (hull half-length + survivor pick-up radius) - (gap between this zone and the nearest survivor), " +
             "so the boat can never be 'arrived' and in pick-up range at the same time. Clamped to half the zone.")]
    public float arrivalMargin = 2f;
    [Tooltip("Nobody steps off a boat that is still under way: it has to be slower than this (m/s) to unload.")]
    public float maxUnloadSpeed = 2.5f;

    [Header("Landing")]
    [Tooltip("Where evacuees end up once they are off the boat: a porch, a dock, a flight of steps. They are spread " +
             "over a rectangle around this point, at its height. Empty = on top of this zone's box (the old behaviour).")]
    public Transform landingArea;
    [Tooltip("Size of that rectangle along the landing area's own X and Z (metres).")]
    public Vector2 landingAreaSize = new Vector2(6f, 2f);

    [Tooltip("The hall's door, from the landing area in its own directions (metres). Registered residents go in here. " +
             "The default is the glass doors of Mabuhay's Barangay Hall.")]
    public Vector3 door = new Vector3(-3.4f, 0f, -1.75f);
    [Tooltip("How fast they walk to the door (m/s).")]
    public float walkSpeed = 1.5f;

    /// <summary>People on their way in from the desk. The mission report waits for them.</summary>
    public int GoingIn { get; private set; }

    /// <summary>Where the residents who have come ashore are registered. Added automatically.</summary>
    public RegistrationDesk Desk { get; private set; }

    Collider zone;
    SimpleBoat boat;            // the boat currently overlapping this zone, if any
    const float DoorWidth = 1.8f, DoorHeight = 2.9f;
    Renderer doorway;           // the light in it, made the first time somebody is brought ashore
    float doorLight;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void Awake()
    {
        zone = GetComponent<Collider>();
        Desk = GetComponent<RegistrationDesk>();
        if (Desk == null) Desk = gameObject.AddComponent<RegistrationDesk>();
        Desk.Registered += record => StartCoroutine(GoInside(record));
    }

    void OnTriggerEnter(Collider other)
    {
        var b = HullOwner(other);
        if (b != null) boat = b;
    }

    void OnTriggerExit(Collider other)
    {
        var b = HullOwner(other);
        if (b == null || b != boat) return;
        boat.Berth = null;
        boat.ComingAlongside = false;
        boat.ShoreView = null;
        boat = null;
    }

    /// <summary>
    /// Only the boat's own hull counts. Evacuees and props are parented to the boat, so a plain
    /// GetComponentInParent would let anything ever attached to the deck unload the whole boat.
    /// </summary>
    static SimpleBoat HullOwner(Collider other)
    {
        var b = other.GetComponentInParent<SimpleBoat>();
        return (b != null && other == b.Hull) ? b : null;
    }

    void Update()
    {
        LightTheDoor(GoingIn > 0 || (boat != null && boat.ShoreView != null));
        if (boat == null) return;
        var mission = RescueManager.Instance;
        bool alongside = boat.Passengers > 0
                         && (mission == null || !mission.GameOver)          // the mission is over: nobody else is let off
                         && (!requireBoatCentreInside || Arrived(boat.transform.position));
        boat.ComingAlongside = alongside && boat.GroundSpeed > maxUnloadSpeed;
        if (boat.ComingAlongside)
        {
            alongside = false;
            boat.SetStatus("Slow right down to let them off.", 0.5f);
        }
        boat.Berth = alongside ? this : null;

        var riders = boat.GetComponent<BoatPassengers>();
        // Until the last one has been celebrated, or the player drives on.
        bool toWatch = alongside || (boat.GroundSpeed < 1.5f
                       && (GoingIn > 0 || Desk.Pending > 0 || (riders != null && riders.IsUnloading)
                           || (GameHud.Instance != null && GameHud.Instance.Celebrating)));
        boat.ShoreView = toWatch ? DoorPoint : (Vector3?)null;
    }

    /// <summary>A resident is standing ashore: they take their place in the line at the desk.</summary>
    public void JoinTheLine(Survivor who, Transform body)
    {
        var mission = RescueManager.Instance;
        var record = mission != null && mission.Roster != null ? mission.Roster.Find(who) : null;
        if (record == null) return;

        record.landedAs = body;
        Desk.Enqueue(record);
    }

    /// <summary>The foot of the hall's door, in the world.</summary>
    public Vector3 DoorPoint => landingArea != null ? landingArea.TransformPoint(door) : transform.position;

    /// <summary>
    /// They are on the list: a wave to the boat, along the porch to the door, and in. Their character is only switched off
    /// once they are through it.
    /// </summary>
    System.Collections.IEnumerator GoInside(ResidentRecord record)
    {
        GoingIn++;
        var body = record.landedAs;
        var anim = body != null ? body.GetComponent<CharacterAnimator>() : null;
        if (anim != null && landingArea != null)
        {
            if (boat != null) yield return Turn(body, anim, boat.transform.position);
            anim.Overlays |= PoseOverlay.WaveForHelp;
            yield return new WaitForSeconds(0.9f);
            anim.Overlays &= ~PoseOverlay.WaveForHelp;

            // Along the porch, which is clear of the building, to in front of the door; then straight through it.
            Vector3 front = InFrontOfTheDoor;
            Vector3 inside = door + new Vector3(door.x - front.x, 0f, door.z - front.z).normalized * 0.8f;
            anim.Play(CharacterPose.Walk);
            foreach (var stop in new[] { front, inside })
            {
                Vector3 to = landingArea.TransformPoint(stop);
                to.y = body.position.y;
                while (body != null && (body.position - to).sqrMagnitude > 0.0025f)
                {
                    Face(body, anim, to);
                    body.position = Vector3.MoveTowards(body.position, to, walkSpeed * Time.deltaTime);
                    yield return null;
                }
            }
            if (body != null)
            {
                anim.Play(CharacterPose.Idle);
                body.gameObject.SetActive(false);
            }
        }
        // Whatever became of their character, they are safe, and the player hears it.
        if (RescueManager.Instance != null) RescueManager.Instance.OnInside(record);
        GoingIn--;
    }

    /// <summary>
    /// The doorway glows like a lamp-lit room while people are being brought in: it shows where they are going, and they
    /// walk into the light instead of through shut glass.
    /// </summary>
    void LightTheDoor(bool lit)
    {
        if (landingArea == null || (!lit && doorway == null)) return;
        if (doorway == null)
        {
            doorway = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            Destroy(doorway.GetComponent<Collider>());
            doorway.name = "Lit doorway";
            doorway.sharedMaterial = ProceduralArt.Unlit(Color.clear);
            doorway.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Square to the wall the door is in, and just clear of the glass: the wall and the frame, which stand out further, give it its shape.
            Vector3 way = door - InFrontOfTheDoor;
            Vector3 inwards = landingArea.TransformDirection(Mathf.Abs(way.x) > Mathf.Abs(way.z) ? new Vector3(way.x, 0f, 0f) : new Vector3(0f, 0f, way.z)).normalized;
            doorway.transform.SetPositionAndRotation(DoorPoint - inwards * 0.1f + Vector3.up * (DoorHeight * 0.5f), Quaternion.LookRotation(inwards));
            doorway.transform.localScale = new Vector3(DoorWidth, DoorHeight, 1f);
        }
        doorLight = Mathf.MoveTowards(doorLight, lit ? 1f : 0f, Time.deltaTime / 0.8f);
        doorway.enabled = doorLight > 0f;
        doorway.sharedMaterial.color = new Color(1f, 0.8f, 0.48f, 0.9f * doorLight);
    }

    /// <summary>The spot on the porch, which is clear of the building, just in front of the door (landing area space).</summary>
    Vector3 InFrontOfTheDoor => new Vector3(Mathf.Clamp(door.x, -0.5f * landingAreaSize.x, 0.5f * landingAreaSize.x), 0f,
                                            Mathf.Clamp(door.z, -0.5f * landingAreaSize.y, 0.5f * landingAreaSize.y));

    void OnDestroy()
    {
        if (doorway != null) Destroy(doorway.sharedMaterial);
    }

    static System.Collections.IEnumerator Turn(Transform body, CharacterAnimator anim, Vector3 towards)
    {
        for (float t = 0f; t < 0.3f && body != null; t += Time.deltaTime)
        {
            Face(body, anim, towards);
            yield return null;
        }
    }

    static void Face(Transform body, CharacterAnimator anim, Vector3 towards)
    {
        Vector3 way = towards - body.position;
        way.y = 0f;
        if (way.sqrMagnitude < 0.0001f) return;
        body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(way * anim.ForwardSign()), 1f - Mathf.Exp(-10f * Time.deltaTime));
    }

    /// <summary>True when the point is inside the zone with the arrival margin to spare.</summary>
    bool Arrived(Vector3 p)
    {
        // ClosestPoint returns p unchanged when p is inside the collider - works for any collider shape.
        if ((zone.ClosestPoint(p) - p).sqrMagnitude > 1e-4f) return false;

        if (arrivalMargin <= 0f) return true;

        // Shrink the bounds by the margin on every side (Expand splits the amount across both sides).
        Bounds b = zone.bounds;
        float inset = Mathf.Min(arrivalMargin, Mathf.Min(b.extents.x, b.extents.z) * 0.5f);
        b.Expand(new Vector3(-2f * inset, 0f, -2f * inset));   // height is left alone: the boat sits low in the zone
        return b.Contains(p);
    }

    /// <summary>A spot for one evacuee to stand: somewhere on the landing area, or on top of the zone if none is set.</summary>
    public Vector3 RandomLandingPoint(float yOffset = 0f)
    {
        if (landingArea != null)
        {
            var local = new Vector3(
                Random.Range(-0.5f, 0.5f) * landingAreaSize.x,
                yOffset,
                Random.Range(-0.5f, 0.5f) * landingAreaSize.y);
            return landingArea.TransformPoint(local);
        }

        Bounds b = (zone != null ? zone : GetComponent<Collider>()).bounds;
        float mx = Mathf.Min(0.6f, b.extents.x * 0.5f);
        float mz = Mathf.Min(0.6f, b.extents.z * 0.5f);
        return new Vector3(
            Random.Range(b.min.x + mx, b.max.x - mx),
            b.max.y + yOffset,
            Random.Range(b.min.z + mz, b.max.z - mz));
    }

    void OnDrawGizmosSelected()
    {
        var c = GetComponent<Collider>();
        if (c == null) return;
        Bounds b = c.bounds;
        float inset = Mathf.Min(arrivalMargin, Mathf.Min(b.extents.x, b.extents.z) * 0.5f);
        b.Expand(new Vector3(-2f * inset, 0f, -2f * inset));
        Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.9f);       // where the boat's centre must reach to unload
        Gizmos.DrawWireCube(b.center, b.size);

        if (landingArea == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);        // where evacuees stand afterwards
        Gizmos.matrix = landingArea.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(landingAreaSize.x, 0.05f, landingAreaSize.y));
        Gizmos.DrawWireCube(door + Vector3.up, new Vector3(0.9f, 2f, 0.1f));                   // the door they go in by
        Gizmos.matrix = Matrix4x4.identity;
    }
}
