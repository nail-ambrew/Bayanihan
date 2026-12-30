using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Now and then a loose piece comes off a damaged house near the player: a hollow block, a roof sheet, a bit of eave. Dust
/// trickles for a second first. Being hit costs a stumble and a mark in the report, nothing more. The spots (where a piece
/// hangs) are the child objects of this one; the pieces are a small pool.
/// </summary>
public class LooseDebris : MonoBehaviour
{
    [Tooltip("What falls: one of each is made and reused.")]
    public GameObject[] pieces = new GameObject[0];
    public Vector2 every = new Vector2(16f, 30f);
    [Tooltip("Only within this far of the player (metres).")]
    public float range = 40f;
    [Tooltip("Never within this of a resident, a neighbour, a handover point or anywhere the player must stand (metres).")]
    public float keepAway = 3.5f;

    [Tooltip("Off a burning house: a crackle and sparks warn of it, and nothing falls once every fire is out.")]
    public bool burning;

    const float Trickle = 1f, HitRadius = 0.75f;

    readonly List<Transform> spots = new List<Transform>();
    GameObject[] pool;
    float nextAt, dropAt;
    Transform spot;
    GameObject falling;
    Vector3 velocity, spin;
    float groundY, restUntil;
    bool landed, hit;

    /// <summary>How many times something came down. For tests.</summary>
    public int Dropped { get; private set; }

    void Start()
    {
        foreach (Transform t in transform) spots.Add(t);
        pool = new GameObject[pieces.Length];
        nextAt = Time.time + every.y;
    }

    void Update()
    {
        if (pieces.Length == 0 || spots.Count == 0 || CutsceneHold.Active) return;
        var mission = RescueManager.Instance;
        if (falling != null)
        {
            Fall();
            // While the ground shakes the next one does not wait for this one to be cleared away: it is left lying.
            if (falling != null && !(Aftershock.Shaking && landed && velocity == Vector3.zero)) return;
        }
        if (spot != null)
        {
            if (burning) QuakeFx.Sparks(spot.position); else QuakeFx.Dust(spot.position, 0.5f);
            if (Time.time >= dropAt) Drop();
            return;
        }
        if (Aftershock.Shaking) nextAt = Mathf.Min(nextAt, Time.time + 1.2f);
        if (Time.time < nextAt || mission == null || mission.GameOver || burning && (FireGround.Instance == null || !FireGround.Instance.AnyHot)) return;
        nextAt = Time.time + (Aftershock.Shaking ? 1.2f : Random.Range(every.x, every.y));
        var found = Choose();
        if (found != null) Warn(found);
    }

    /// <summary>Starts the trickle over a spot; the piece follows a second later.</summary>
    public void Warn(Transform at)
    {
        spot = at;
        dropAt = Time.time + Trickle;
        QuakeSounds.At(burning ? QuakeSound.Crackle : QuakeSound.Trickle, at.position, burning ? 0.9f : 0.5f);
    }

    Transform Choose()
    {
        var player = FootRescuer.Instance;
        if (player == null) return null;
        Transform best = null;
        int seen = 0;
        foreach (var s in spots)
        {
            Vector3 p = s.position;
            if ((p - player.transform.position).sqrMagnitude > range * range || !IsClear(p)) continue;
            if (Random.Range(0, ++seen) == 0) best = s;
        }
        return best;
    }

    /// <summary>Nobody who has to stand still is under it.</summary>
    public bool IsClear(Vector3 p)
    {
        foreach (var c in LandCase.All) if (c.IsOnTheStreet && Near(c.transform.position, p)) return false;
        foreach (var n in Neighbour.All) if (Near(n.transform.position, p)) return false;
        foreach (var o in Obstacle.All) if ((!o.Cleared || o.Blocks) && Near(o.StandAt, p)) return false;
        foreach (var h in HandoverPoint.All) if (Near(h.transform.position, p)) return false;
        return FootRescuer.Instance == null || !FootRescuer.Instance.Busy || !Near(FootRescuer.Instance.transform.position, p);
    }

    bool Near(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < keepAway * keepAway;

    void Drop()
    {
        int i = Random.Range(0, pieces.Length);
        if (pool[i] == null)
        {
            pool[i] = Instantiate(pieces[i], transform.parent);
            foreach (var c in pool[i].GetComponentsInChildren<Collider>()) c.enabled = false;      // it is watched here, not by the physics
        }
        falling = pool[i];
        falling.transform.SetPositionAndRotation(spot.position, Random.rotation);
        falling.SetActive(true);
        velocity = spot.forward * 0.8f;
        spin = Random.insideUnitSphere * 220f;
        // A person or a vehicle under it is not ground: they go away, and it would be left hanging in the air.
        float highest = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(spot.position, Vector3.down, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider.attachedRigidbody == null && !(h.collider is CharacterController)) highest = Mathf.Max(highest, h.point.y);
        groundY = float.IsNegativeInfinity(highest) ? transform.position.y : highest;
        landed = hit = false;
        spot = null;
        Dropped++;
    }

    void Fall()
    {
        var t = falling.transform;
        if (landed && Time.time > restUntil) { falling.SetActive(false); falling = null; return; }
        if (landed && velocity == Vector3.zero) return;
        velocity += Vector3.down * (9.8f * Time.deltaTime);
        t.position += velocity * Time.deltaTime;
        t.Rotate(spin * Time.deltaTime, Space.World);
        if (!hit && !landed) Strike(t.position);
        if (t.position.y > groundY + 0.12f || velocity.y > 0f) return;

        t.position = new Vector3(t.position.x, groundY + 0.12f, t.position.z);
        if (!landed)
        {
            landed = true;
            restUntil = Time.time + 12f;
            QuakeSounds.At(QuakeSound.Debris, t.position, 0.8f);
            QuakeFx.Puff(t.position, 0.8f);
            velocity = new Vector3(velocity.x, -velocity.y * 0.22f, velocity.z);        // one bounce
            spin *= 0.4f;
        }
        else velocity = Vector3.zero;
    }

    void Strike(Vector3 at)
    {
        var player = FootRescuer.Instance;
        var mission = LandMission.Instance;
        if (mission == null || mission.IsCovered) return;       // down in the open: nothing reaches them
        if (player != null && !player.IsMounted)
        {
            Vector3 d = at - player.transform.position;
            if (d.y < 1.9f && d.y > 0f && d.x * d.x + d.z * d.z < HitRadius * HitRadius)
            {
                hit = true;
                player.Stumble(1f);
                mission.HitByDebris("Hit by falling debris! " + char.ToUpperInvariant(MissionDefinition.Current.debrisSign[0]) + MissionDefinition.Current.debrisSign.Substring(1) + ".");
                return;
            }
        }
        foreach (var v in RescueVehicle.All)
            if (v.IsDriven && at.y - v.transform.position.y < v.hull.center.y + v.hull.size.y * 0.5f && v.DistanceTo(at) <= 0f)
            {
                hit = true;
                v.HitByDebris(at);
                mission.HitByDebris("Debris on the " + v.displayName + ". Keep clear of cracked walls.");
                return;
            }
    }
}
