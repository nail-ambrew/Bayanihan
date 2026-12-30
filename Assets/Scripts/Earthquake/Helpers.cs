using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Two neighbours who stand by and can be asked for one thing at a time: to carry the stretcher to a parked ambulance, to walk
/// somebody with a green tag to the evacuation area, or to clear light rubble. They only do what is safe for people without
/// training, and go back to their place afterwards. The mission can be finished without them: they save time.
/// </summary>
public class Helpers : MonoBehaviour
{
    public enum Job { None, Carry, Guide, Clear }

    public Neighbour first, second;
    [Tooltip("Whose neighbours they are, for the banner and the report: Espiritu Street.")]
    public string street = "";
    [Tooltip("One volunteer alone (no second) comes after this many seconds, to this place, and guides a whole group at once.")]
    public float arrivesAt;
    public Transform standsAt;

    /// <summary>How near the player has to be to ask, how near they wave, and how far they carry somebody (metres).</summary>
    public const float AskWithin = 8f, WavesWithin = 25f, CarriesUpTo = 40f;
    const float ClearsWithin = 14f, AfterRefusing = 8f, BlockedFor = 3f;

    public static readonly List<Helpers> All = new List<Helpers>();

    public Job Now { get; private set; }
    /// <summary>Whoever they have with them, or null.</summary>
    public LandCase Who { get; private set; }
    /// <summary>There is something they could do for the crew, which is near.</summary>
    public bool Useful { get; private set; }
    public Vector3 Middle => second != null ? (first.transform.position + second.transform.position) * 0.5f : first.transform.position;
    /// <summary>They are here and can be asked.</summary>
    public bool IsHere { get; private set; }
    string Called => second != null ? "The neighbours" : "The volunteer";

    float askAgainAt, nextLookAt;
    LandMission Mission => LandMission.Instance;
    FootRescuer Player => FootRescuer.Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>A pair that has nothing to do and stands close enough to carry this one, or null.</summary>
    public static Helpers Near(Vector3 at)
    {
        foreach (var h in All) if (h.Now == Job.None && Flat(h.Middle, at) < ClearsWithin && h.Danger(at) == null) return h;
        return null;
    }

    // ------------------------------------------------------------------ what they can do

    /// <summary>What they could do now, or None.</summary>
    Job Could(out LandCase who, out HandRubble rubble)
    {
        who = null;
        rubble = null;
        if (Now != Job.None || Player == null || Player.IsMounted || second == null && !IsHere) return Job.None;
        var burden = Mission.Burden;
        if (burden != null)
        {
            who = burden;
            return burden.State == LandCase.Step.OnStretcher && Parked(burden.transform.position) != null ? Job.Carry : Job.None;
        }
        foreach (var o in Obstacle.All)
            if (o is HandRubble r && !r.Cleared && Flat(r.transform.position, Middle) < ClearsWithin) { rubble = r; return Job.Clear; }
        foreach (var c in LandCase.All)
            if (c.State == LandCase.Step.Following && c.Carrier == null && c.With == null && c.GoesTo == Triage.Green && Flat(c.transform.position, Player.transform.position) < AskWithin) { who = c; return Job.Guide; }
        return Job.None;
    }

    /// <summary>An ambulance that stands still, has room and is near enough, or null.</summary>
    static RescueVehicle Parked(Vector3 from)
    {
        foreach (var v in RescueVehicle.All)
            if (v.kind == VehicleKind.Ambulance && v.IsStopped && !v.IsFull && Flat(v.RearPoint, from) < CarriesUpTo) return v;
        return null;
    }

    /// <summary>Why nobody without training should be there, or null if it is safe.</summary>
    public string Danger(Vector3 at)
    {
        if (Aftershock.CoverTime) return "The ground shakes.";
        foreach (var z in LiveWireZone.All) if (z.onLand && z.IsLive && z.DistanceToEdge(at) < 4f) return "There is a live line.";
        foreach (var o in Obstacle.All)
        {
            if (o is FireUnit u && u.Burning && Flat(u.StandAt, at) < 3.5f) return "It is too close to the fire.";       // it may have flared up again
            if (o.Cleared) continue;
            if (o is KitchenFire && Flat(o.transform.position, at) < 12f) return "There is a fire.";
            if (o is LiftTarget t && t.needsWedge && Flat(t.transform.position, at) < 9f) return "That wall is not on its blocks.";
        }
        return FireGround.IsSmoky(at) ? "It is full of smoke." : null;
    }

    /// <summary>ASK, if the player is near and there is something they can do.</summary>
    public bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (Now != Job.None || Time.time < askAgainAt || Flat(by.transform.position, Middle) > AskWithin) return false;
        var job = Could(out var who, out var rubble);
        if (job == Job.None) return false;
        a.text = second == null ? "to assign the volunteer to guide " + who.FirstName : "to ask the neighbours to " + (job == Job.Carry ? "carry " + who.FirstName : job == Job.Guide ? "guide " + who.FirstName : "clear the rubble");
        a.hold = 0.5f;
        a.at = Middle;
        a.done = () => Ask(job, who, rubble);
        return true;
    }

    void Ask(Job job, LandCase who, HandRubble rubble)
    {
        Vector3 from = who != null ? who.transform.position : rubble.transform.position;
        string no = Danger(Middle) ?? Danger(from);
        if (no != null) { Refuse("\"Delikado diyan. After you, Ate.\" " + no); return; }
        if (job == Job.Clear) { StartCoroutine(Clears(rubble)); return; }

        var ambulance = job == Job.Carry ? Parked(from) : null;
        var place = job == Job.Guide ? HandoverPoint.For(Triage.Green).transform.position : ambulance.RearPoint;
        if (!Way(from, place, out var way, out float metres) || (job == Job.Carry && metres > CarriesUpTo)) { Refuse("\"We cannot get there from here.\" Bring the ambulance closer."); return; }
        foreach (var corner in way)
        {
            no = Danger(corner);
            if (no != null) { Refuse("\"Delikado diyan. After you, Ate.\" " + no); return; }
        }
        if (job == Job.Carry) StartCoroutine(Carries(who, ambulance)); else StartCoroutine(Guides(who, place));
    }

    void Refuse(string words)
    {
        askAgainAt = Time.time + AfterRefusing;
        Mission.SetStatus(words, 4f);
    }

    static bool Way(Vector3 from, Vector3 to, out Vector3[] corners, out float metres)
    {
        corners = null;
        metres = 0f;
        if (!NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        corners = path.corners;
        for (int i = 1; i < corners.Length; i++) metres += Vector3.Distance(corners[i - 1], corners[i]);
        return corners.Length > 1;
    }

    void Update()
    {
        if (Mission == null || first == null || Time.time < nextLookAt) return;
        nextLookAt = Time.time + 0.25f;
        if (second == null && !IsHere)
        {
            if (RescueManager.Instance == null || RescueManager.Instance.Elapsed < arrivesAt) return;
            if (!first.Arrived) return;
            // Told again until they are there: a vehicle may make them step aside on the way.
            if (Flat(first.transform.position, standsAt.position) > 1f) { first.GoTo(standsAt.position, 2f); return; }
            first.Settle();
            first.transform.rotation = standsAt.rotation;
            IsHere = true;
            Mission.SetStatus("Volunteer: \"Tutulong ako!\" I can walk people to " + HandoverPoint.For(Triage.Green).displayName + ".", 4f);
        }
        Useful = Player != null && Flat(Player.transform.position, Middle) < WavesWithin && !Aftershock.CoverTime && Could(out _, out _) != Job.None;
        Beckon(Useful && !Mission.Listening.Active);
        if (Useful && Mission.Status == null) Mission.Teach(Called + " can help. Go up to them and ask.");
    }

    void Beckon(bool on) { first.Beckons = on; if (second != null) second.Beckons = on; }

    // ------------------------------------------------------------------ the three jobs

    void Begin(Job job, LandCase who)
    {
        Now = job;
        Who = who;
        Useful = false;
        Beckon(false);
    }

    void Finish(string did, LandCase who)
    {
        if (did != null) Mission.Decisions.helped.Add(Called + (second != null ? " of " + street : "") + " " + did + ".");
        if (did != null && who != null) foreach (var c in who.Together()) c.Record.helpedBy = street;
        Now = Job.None;
        Who = null;
        first.GoHome();
        if (second != null) second.GoHome();
    }

    IEnumerator Clears(HandRubble rubble)
    {
        Begin(Job.Clear, null);
        Mission.SetStatus("\"Sige, tulungan natin!\" The neighbours clear the rubble.", 3f);
        Vector3 side = rubble.transform.right * 0.9f, out0 = rubble.transform.forward * 0.8f;
        first.GoTo(rubble.transform.position + side + out0, 2.4f);
        second.GoTo(rubble.transform.position - side + out0, 2.4f);
        float by = Time.time + 12f;
        while ((!first.Arrived || !second.Arrived) && Time.time < by) yield return null;
        float next = Time.time + HandRubble.ByNeighbours / rubble.pieces.Length;
        while (!rubble.Cleared)
        {
            yield return null;
            bool down = !Aftershock.CoverTime;
            first.WorksAt = second.WorksAt = down ? rubble.transform.position : (Vector3?)null;
            if (!down) { next = Time.time + 1f; continue; }
            if (Time.time < next) continue;
            next = Time.time + HandRubble.ByNeighbours / rubble.pieces.Length;
            rubble.TakeAway();
        }
        first.WorksAt = second.WorksAt = null;
        Mission.SetStatus("The gate is clear. Salamat!", 2.5f);
        LandCase behind = LandCase.All.Find(c => System.Array.IndexOf(rubble.holds, c.id) >= 0);
        Finish("cleared the rubble" + (behind != null ? " at " + behind.FirstName + "'s gate" : ""), behind);
    }

    IEnumerator Guides(LandCase who, Vector3 place)
    {
        Begin(Job.Guide, who);
        who.With = this;
        var group = new List<LandCase> { who };
        // One volunteer takes everybody along who is ready to go.
        if (second == null)
            foreach (var c in LandCase.All)
                if (c != who && c.State == LandCase.Step.Following && c.Carrier == null && c.With == null && c.GoesTo == Triage.Green && Flat(c.transform.position, who.transform.position) < AskWithin) { c.With = this; group.Add(c); }
        string names = string.Join(" and ", group.ConvertAll(c => c.FirstName)), to = HandoverPoint.For(Triage.Green).displayName;
        Mission.SetStatus((second != null ? "\"Kami na ang bahala.\" " : "\"Ako na ang bahala.\" ") + Called + (second != null ? " walk " : " walks ") + names + " to " + to + ".", 4f);
        float blockedSince = -1f, look = 0f;
        while (group.Exists(c => c.State == LandCase.Step.Following))
        {
            if (Time.time >= look)
            {
                look = Time.time + 0.5f;
                bool open = Way(who.transform.position, place, out _, out _);
                if (open || Aftershock.CoverTime) blockedSince = -1f; else if (blockedSince < 0f) blockedSince = Time.time;
                if (blockedSince >= 0f && Time.time - blockedSince > BlockedFor)
                {
                    foreach (var c in group) if (c.State == LandCase.Step.Following) HandBack(c);
                    Finish(null, null);
                    yield break;
                }
                if (who.State != LandCase.Step.Following) who = group.Find(c => c.State == LandCase.Step.Following) ?? who;
                // One ahead, who waits if they fall behind, and one beside them.
                if (Flat(first.transform.position, who.transform.position) < 5f) first.GoTo(place, 1.9f); else first.Stop();
                if (second != null) second.GoTo(who.transform.position - who.transform.forward * 1.3f + who.transform.right * 0.7f, 2.4f);
            }
            yield return null;
        }
        foreach (var c in group) { c.With = null; c.Record.helpedBy = street; }
        Finish("walked " + names + " to " + to, who);
    }

    IEnumerator Carries(LandCase who, RescueVehicle to)
    {
        Begin(Job.Carry, who);
        Mission.SetStatus("\"Kami na, Ate.\" The neighbours take the stretcher.", 3f);
        // To its two ends, while the crew still holds it.
        var held = Mission.Stretcher.transform;
        float by = Time.time + 8f;
        while (Time.time < by && Mission.Burden == who)
        {
            Vector3 front = held.position + held.forward * StretcherProp.End + held.right * 0.7f, back = held.position - held.forward * StretcherProp.End + held.right * 0.7f;
            first.GoTo(front, 2.8f);
            second.GoTo(back, 2.8f);
            if (Flat(first.transform.position, front) < 0.7f && Flat(second.transform.position, back) < 0.7f) break;
            yield return null;
        }
        // The crew loaded them or set them down in the meantime: then there is nothing left to take.
        if (Mission.Burden != who || who.State != LandCase.Step.OnStretcher) { Finish(null, null); yield break; }

        Vector3 middle = held.position, along = held.forward, aside = Vector3.zero;
        float height = StretcherProp.Carried, look = 0f, blockedSince = -1f;
        middle.y = who.Feet.y;
        who.With = this;
        var stretcher = StretcherProp.Create(Mission.stretcherModel);
        stretcher.gameObject.SetActive(true);
        first.Working = second.Working = true;
        Vector3[] way = null;
        int corner = 1;
        bool there = false;
        while (true)
        {
            bool down = Aftershock.Shaking;
            first.Cover(down);
            second.Cover(down);
            height = Mathf.MoveTowards(height, down ? StretcherProp.Grounded : StretcherProp.Carried, Time.deltaTime * 1.5f);
            if (Time.time >= look && !down)
            {
                look = Time.time + 0.4f;
                bool open = !to.IsFull && Way(middle, to.RearPoint, out way, out float metres) && metres < CarriesUpTo * 1.5f;
                corner = 1;
                if (open) blockedSince = -1f; else if (blockedSince < 0f) blockedSince = Time.time;
            }
            if (blockedSince >= 0f && Time.time - blockedSince > BlockedFor) break;
            bool atRear = Flat(middle, to.RearPoint) < 1.7f;
            if (atRear && to.IsStopped && !down) { there = true; break; }
            if (!down && !atRear && blockedSince < 0f && way != null)
            {
                while (corner < way.Length - 1 && Flat(way[corner], middle) < 0.3f) corner++;
                Vector3 next = way[corner];
                next.y = Mathf.Lerp(middle.y, next.y, 0.1f);
                Vector3 step = Vector3.MoveTowards(middle, next, 1.4f * Time.deltaTime);
                Vector3 flat = Vector3.ProjectOnPlane(step - middle, Vector3.up);
                if (flat.sqrMagnitude > 1e-7f) along = Vector3.Slerp(along, flat.normalized, 1f - Mathf.Exp(-4f * Time.deltaTime)).normalized;
                middle = step;
            }
            // To the side of the street a vehicle leaves free, for as long as it wants to pass.
            aside = Vector3.MoveTowards(aside, first.Aside, 1.2f * Time.deltaTime);
            Vector3 shown = middle;
            if (aside != Vector3.zero && NavMesh.Raycast(middle, middle + aside, out var edge, NavMesh.AllAreas)) shown = edge.position; else shown += aside;
            if (NavMesh.SamplePosition(shown, out var ground, 1f, NavMesh.AllAreas)) shown.y = middle.y = Mathf.Lerp(shown.y, ground.position.y, 0.2f);
            stretcher.transform.SetPositionAndRotation(shown + Vector3.up * height, Quaternion.LookRotation(along));
            who.LieOn(stretcher);
            bool walks = !down && !atRear && blockedSince < 0f;
            LandCase.Bear(first, stretcher, shown + along * StretcherProp.End, along, 1, walks);
            LandCase.Bear(second, stretcher, shown - along * StretcherProp.End, along, -1, walks);
            yield return null;
        }
        Destroy(stretcher.gameObject);
        foreach (var n in new[] { first, second }) n.PutDown();
        there = there && !to.IsFull;            // somebody else got the last place while they walked up
        if (there) who.Load(to); else HandBack(who, to.IsFull);
        Finish(there ? "carried " + who.FirstName + " to the ambulance" : null, there ? who : null);
    }

    void HandBack(LandCase who, bool full = false)
    {
        who.SetDown();
        Mission.SetStatus(Called + (full ? " found the ambulance full. " : " cannot get through. ") + who.FirstName + " waits there for you.", 5f);
    }
}
