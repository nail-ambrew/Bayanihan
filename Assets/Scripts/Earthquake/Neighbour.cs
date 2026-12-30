using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Somebody of the barangay who is safe: watching from the side, sitting on a mat at the field, working at the desk, or
/// clearing rubble by hand. They look at the player going by. They are nobody's case, and have no marker.
/// Whoever has nothing to do lives a little: a few steps along the sidewalk and back, a talk with whoever stands beside them, an
/// eye on the fire, the vehicles and the crew. Any job, a vehicle or the shaking comes first.
/// </summary>
public class Neighbour : MonoBehaviour
{
    public string characterId = "";
    [Tooltip("Sitting on the ground or a chair.")]
    public bool sits;
    [Tooltip("Bent over a heap, working with their hands.")]
    public bool works;
    [Tooltip("Waves the crew in (the marshal, the volunteers).")]
    public bool waves;
    [Tooltip("How far from their place they stroll when they have nothing to do (metres). 0 = they stay where they are.")]
    public float roams = 4f;

    public static readonly List<Neighbour> All = new List<Neighbour>();

    public CharacterAnimator Animator { get; private set; }
    /// <summary>Busy carrying somebody in: whoever moves them now sets their pose.</summary>
    public bool Working { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    bool covering;

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { EndTalk(); All.Remove(this); }

    void Start()
    {
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.FindFor(characterId) ?? library.RandomCivilian() : null;
        if (entry == null) return;
        Animator = CharacterRig.Spawn(entry, transform, CharacterPose.Idle);
        if (Animator == null) return;
        Animator.animateWithinDistance = 40f;
        CharacterRig.DropFarOff(Animator, 0.006f);
        Animator.speedRange = new Vector2(0.8f, 1.1f);
        if (Animator.ForwardSign() < 0f) Animator.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        if (sits) Animator.SitOnGround();
        if (works)
        {
            Animator.Overlays |= PoseOverlay.Kneel;
            Animator.transform.localPosition = Vector3.down * CharacterPoses.KneelDrop(Animator);
        }
    }

    // ------------------------------------------------------------------ on their feet

    NavMeshAgent agent;
    Vector3 home, last, asideTo;
    Quaternion facing;
    Vector3? goal;
    float pace, shown, asideUntil, homeAt = -1f;
    bool atHome = true;

    /// <summary>Waves the crew over, because there is something they can do.</summary>
    public bool Beckons { get; set; }
    /// <summary>On one knee, working with their hands at this place. Null = not.</summary>
    public Vector3? WorksAt { get; set; }
    /// <summary>They are where they were told to go.</summary>
    public bool Arrived => goal == null || strolls;
    /// <summary>While both hands are full: how far to the side a vehicle wants them (metres).</summary>
    public Vector3 Aside => Time.time < asideUntil ? asideTo : Vector3.zero;

    /// <summary>Walks there. May be called again and again with a new place.</summary>
    public void GoTo(Vector3 at, float speed)
    {
        if (Working || Time.time < asideUntil) return;
        Head(at, speed);
        homeAt = -1f;
    }

    void Head(Vector3 at, float speed)
    {
        EndTalk();
        strolls = false;
        faces = null;
        if (atHome) { Remember(); atHome = turned = false; }
        if (agent == null)
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1.6f;
            agent.acceleration = 10f;
            agent.angularSpeed = 420f;
        }
        if (!agent.enabled) agent.enabled = true;
        goal = NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas) ? hit.position : at;
        pace = speed;
        agent.speed = speed;
        agent.avoidancePriority = 60;
        if (agent.isOnNavMesh) agent.SetDestination(goal.Value);
    }

    /// <summary>Stays where they are.</summary>
    public void Stop()
    {
        goal = null;
        strolls = false;
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
    }

    /// <summary>Back to where they stood at first.</summary>
    public void GoHome() { if (!atHome) { asideUntil = 0f; Head(home, 2.2f); homeAt = 0f; } }

    /// <summary>From now on, this is their place.</summary>
    public void Settle() { Stop(); atHome = true; turned = false; if (agent != null) agent.enabled = false; }

    /// <summary>Both hands free again.</summary>
    public void PutDown()
    {
        Working = false;
        Cover(false);
        if (Animator == null) return;
        Animator.Overlays &= ~PoseOverlay.Carry;
        Animator.Play(CharacterPose.Idle);
        last = transform.position;
    }

    /// <summary>A vehicle has stopped for them: they step to the side they are nearest to, and come back after it.</summary>
    public void MakeWay(Transform vehicle)
    {
        if (sits || works || Time.time < asideUntil) return;
        float side = Vector3.Dot(transform.position - vehicle.position, vehicle.right) >= 0f ? 1f : -1f;
        asideTo = vehicle.right * (side * 2.6f);
        if (!Working)
        {
            Vector3? before = strolls ? null : goal;
            // Not to a place behind a wall or a fence: they would never get there, and never be done.
            Head(NavMesh.Raycast(transform.position, transform.position + asideTo, out var edge, NavMesh.AllAreas) ? edge.position : transform.position + asideTo, 2.4f);
            // Whoever was only standing there goes back by themselves; others are told again where to go.
            homeAt = before == null || homeAt >= 0f ? Time.time + 6f : -1f;
        }
        asideUntil = Time.time + 3f;
    }

    /// <summary>Down with the arms over the head, or up again.</summary>
    public void Cover(bool on)
    {
        if (on == covering || Animator == null) return;
        covering = on;
        if (on) Animator.Overlays = (Animator.Overlays | PoseOverlay.Cover) & ~(PoseOverlay.Carry | PoseOverlay.WaveForHelp | PoseOverlay.Kneel); else Animator.Overlays &= ~PoseOverlay.Cover;
        if (!on && works) Animator.Overlays |= PoseOverlay.Kneel;               // back to the rubble
        Animator.transform.localPosition = Vector3.down * (on ? CharacterPoses.CoverDrop(Animator) : works ? CharacterPoses.KneelDrop(Animator) : 0f);
    }

    void Walk()
    {
        if (atHome || agent == null) return;
        // Whoever carries is placed by the job, not by their own legs.
        if (Working) { if (agent.enabled) agent.enabled = false; goal = null; return; }
        if (homeAt > 0f && Time.time > homeAt) { homeAt = 0f; Head(home, 1.6f); }
        if (agent.isOnNavMesh) agent.isStopped = covering || (strolls && Traffic(7f) != null);
        if (goal.HasValue && new Vector2(transform.position.x - goal.Value.x, transform.position.z - goal.Value.z).magnitude < (strolls ? 0.12f : 0.35f))
        {
            goal = null;
            strolls = false;
            nextAt = Time.time + Random.Range(4f, 10f);
            // The last step, and turning to how they stood, is Turn's.
            if (homeAt == 0f) { homeAt = -1f; atHome = turned = true; agent.enabled = false; }
        }
        if (Time.deltaTime <= 0f) return;
        float speed = Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude / Time.deltaTime;
        last = transform.position;
        shown = atHome ? 0f : Mathf.Lerp(shown, Mathf.Min(speed, 6f), 1f - Mathf.Exp(-10f * Time.deltaTime));
        bool walks = shown > 0.2f;
        Animator.Play(walks ? CharacterPose.Walk : CharacterPose.Idle);
        Animator.SpeedScale = walks ? Mathf.Clamp(shown / Animator.Entry.WalkPace, 0.6f, 2.4f) : 1f;
    }

    // ------------------------------------------------------------------ with time on their hands

    /// <summary>Further from the player than this they stand still, to spare the phone (metres).</summary>
    const float LivesWithin = 40f;
    /// <summary>From the middle of a street that vehicles use, from anything there is a job at, and from where something can fall (metres).</summary>
    const float OffTheRoad = 2.4f, FromWork = 5f, FromEaves = 2.5f;
    const float TalksWithin = 2.6f, Strolling = 1.1f;
    /// <summary>Away from their place longer than this, they go back to it before anything else (seconds).</summary>
    const float AwayFor = 40f;

    /// <summary>Strolling about, of their own accord.</summary>
    public bool IsStrolling => strolls;
    /// <summary>Whom they are talking with, or null.</summary>
    public Neighbour TalksWith => mate;

    /// <summary>Time to go home: they neither stroll on nor let themselves be talked to.</summary>
    bool HomeCalls => !atHome && !hasPart && roams > 0f && Time.time > homeBy;

    float nextAt = -1f, homeBy, giveUpAt, talkUntil, speaksUntil, nextGiveWayAt, wonders;
    bool strolls, speaks, surveyed, hasPart;
    Helpers team;
    Neighbour mate;
    static NavMeshPath path;

    // What is round their place, looked up once.
    readonly List<(Vector3 a, Vector3 b)> road = new List<(Vector3, Vector3)>();
    readonly List<Vector3> eaves = new List<Vector3>();
    readonly List<Crumble> falls = new List<Crumble>();

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>Nobody needs them for anything just now.</summary>
    bool AtEase => Animator != null && isActiveAndEnabled && !sits && !works && !waves && !Working && !covering && !Beckons && !WorksAt.HasValue
                   && (goal == null || strolls) && homeAt <= 0f && Time.time >= asideUntil && (team == null || team.Now == Helpers.Job.None);

    /// <summary>One hand holds a cloth over the mouth: they listen.</summary>
    bool CanSpeak => (Animator.Overlays & PoseOverlay.HandToFace) == 0;

    /// <summary>What they do now, if nobody wants anything of them.</summary>
    void Live(FootRescuer me)
    {
        bool quiet = Aftershock.CoverTime || CutsceneHold.Active || LandMission.Instance == null || LandMission.Instance.Listening.Active;
        if (quiet || !AtEase || Flat(me.transform.position, transform.position) > LivesWithin)
        {
            EndTalk();
            if (strolls) { Stop(); homeAt = -1f; }
            return;
        }
        if (!surveyed) Survey();
        if (!hasPart && Time.time >= nextGiveWayAt)
        {
            var partner = LandMission.Instance.partner;
            if (!me.IsMounted && GiveWay(me.transform, me.Facing, me.Speed) || partner != null && partner.Vehicle == null && GiveWay(partner.transform, partner.transform.forward, partner.Speed)) return;
        }
        if (mate != null) { Talk(); return; }
        if (strolls)
        {
            if (Time.time > giveUpAt) { Stop(); homeAt = -1f; }
            return;
        }
        if (Time.time < nextAt) return;
        nextAt = Time.time + Random.Range(5f, 12f);
        if ((HomeCalls || !StartTalk()) && !hasPart && roams > 0f) Stroll();
    }

    void Survey()
    {
        surveyed = true;
        nextAt = Time.time + Random.Range(1f, 9f);
        wonders = Random.value * 100f;
        team = Helpers.All.Find(h => h.first == this || h.second == this);
        hasPart = team != null || Obstacle.All.Exists(o => o is CrowdLine l && (l.tanod == this || System.Array.IndexOf(l.crowd, this) >= 0));
        if (hasPart || roams <= 0f) return;

        float round = roams + 8f;
        var line = LandMission.Instance.road;
        for (int i = 0; i + 1 < line.Length; i++)        // two far apart are the end of one street and the start of the next
            if ((line[i + 1] - line[i]).sqrMagnitude < 36f && Flat(line[i], transform.position) < round) road.Add((line[i], line[i + 1]));
        foreach (var d in FindObjectsByType<LooseDebris>(FindObjectsSortMode.None))
            foreach (Transform spot in d.transform) if (Flat(spot.position, transform.position) < round) eaves.Add(spot.position);
        foreach (var c in FindObjectsByType<Crumble>(FindObjectsSortMode.None)) if (c.LandsWithin(transform.position, round)) falls.Add(c);
    }

    // ------------------------------------------------------------------ a few steps

    /// <summary>Along the sidewalk, up to somebody they know, or back to their place. If nowhere will do, they stay.</summary>
    void Stroll()
    {
        if (atHome) Remember();
        if (!IsFit(home)) return;               // placed close to a job or the road: they could not come back
        if (!atHome && (HomeCalls || Random.value < 0.5f) && CanWalk(home, out _, false)) { SetOff(home); homeAt = 0f; return; }
        if (HomeCalls) return;                  // something is in the way just now

        var friend = All.Find(n => n != this && n.AtEase && !n.strolls && n.mate == null && Flat(n.transform.position, home) < roams + 1f && Flat(n.transform.position, transform.position) > TalksWithin);
        for (int i = 0; i < 8; i++)
        {
            Vector3 to;
            if (friend != null && i < 3)
                to = friend.transform.position + Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * Vector3.ProjectOnPlane(transform.position - friend.transform.position, Vector3.up).normalized * 1.2f;
            else
            {
                Vector2 off = Random.insideUnitCircle * roams;
                to = home + new Vector3(off.x, 0f, off.y);
            }
            if (Flat(to, transform.position) < 1.5f || !CanWalk(to, out to) || IsTaken(to)) continue;
            SetOff(to);
            return;
        }
    }

    void SetOff(Vector3 to)
    {
        if (atHome) homeBy = Time.time + AwayFor;
        Head(to, Strolling);
        agent.avoidancePriority = 80;           // the crew and those who are led go first
        homeAt = -1f;
        strolls = true;
        giveUpAt = Time.time + 20f;
    }

    /// <summary>Somebody or a vehicle is there already.</summary>
    bool IsTaken(Vector3 at)
    {
        var me = FootRescuer.Instance;
        if (Flat(me.transform.position, at) < 2f || All.Exists(n => n != this && Flat(n.transform.position, at) < 0.9f)) return true;
        foreach (var v in RescueVehicle.All) if (v.DistanceTo(at) < 2.5f) return true;
        return false;
    }

    /// <summary>
    /// They can stand there and the way there is fit for them: on foot, not a detour, never on a street that vehicles use, in a doorway or
    /// under a roof, near a case, a job or anything dangerous. WalterMart and Macaria are 45 m and more from both missions' streets.
    /// </summary>
    /// <param name="anew">A place nobody chose for them. Their own may be by a wall or under an eave.</param>
    bool CanWalk(Vector3 to, out Vector3 at, bool anew = true)
    {
        at = to;
        if (!NavMesh.SamplePosition(to, out var hit, 0.6f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - transform.position.y) > 0.7f) return false;
        at = hit.position;
        // A doorway or a gap between two walls is narrow; a sidewalk is open to the street.
        if (anew && NavMesh.FindClosestEdge(at, out var edge, NavMesh.AllAreas) && edge.distance < 0.5f) return false;
        if (anew && Physics.Raycast(at + Vector3.up * 1.9f, Vector3.up, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        path ??= new NavMeshPath();
        if (!NavMesh.SamplePosition(transform.position, out var start, 1f, NavMesh.AllAreas) || !NavMesh.CalculatePath(start.position, at, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        var corners = path.corners;
        float walked = 0f, most = Flat(start.position, at) * 1.5f + 1f;
        for (int i = 1; i < corners.Length; i++)
        {
            float leg = Vector3.Distance(corners[i - 1], corners[i]);
            for (float s = 0.6f; s < leg; s += 0.6f)
                if (walked + s > 0.8f && !IsFit(Vector3.Lerp(corners[i - 1], corners[i], s / leg))) return false;       // out of a bad place they may go
            walked += leg;
        }
        return walked <= most && IsFit(at);
    }

    bool IsFit(Vector3 p)
    {
        foreach (var (a, b) in road) if (Flat(p, Vector3.Lerp(a, b, Along(p, a, b))) < OffTheRoad) return false;
        foreach (var e in eaves) if (Flat(e, p) < FromEaves) return false;
        foreach (var c in falls) if (!c.Done && c.LandsWithin(p, FromEaves)) return false;
        foreach (var z in LiveWireZone.All) if (z.IsLive && z.DistanceToEdge(p) < 4f) return false;
        foreach (var o in Obstacle.All)
            if ((!o.Cleared || o.Blocks) && (Flat(o.transform.position, p) < FromWork || Flat(o.StandAt, p) < FromWork)) return false;
        foreach (var c in LandCase.All) if (c.IsOnTheStreet && Flat(c.transform.position, p) < 3f) return false;
        foreach (var h in HandoverPoint.All) if (h.DistanceTo(p) < FromWork) return false;
        foreach (var h in Helpers.All) if (h.first != null && Flat(h.Middle, p) < 3f) return false;
        return FireGround.Instance == null || FireGround.Instance.RoomAt(p) == null;
    }

    /// <summary>How far along a line from a to b the nearest place to p is (0..1), seen from above.</summary>
    static float Along(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 way = new Vector2(b.x - a.x, b.z - a.z);
        return way == Vector2.zero ? 0f : Mathf.Clamp01(Vector2.Dot(new Vector2(p.x - a.x, p.z - a.z), way) / way.sqrMagnitude);
    }

    /// <summary>Somebody of the crew comes straight at them: a step to the side, and back a little later.</summary>
    bool GiveWay(Transform who, Vector3 heading, float speed)
    {
        Vector3 to = Vector3.ProjectOnPlane(transform.position - who.position, Vector3.up);
        if (speed < 0.8f || to.sqrMagnitude > 1.6f * 1.6f || Vector3.Dot(to.normalized, heading) < 0.6f) return false;
        nextGiveWayAt = Time.time + 1f;
        Vector3 side = Vector3.Cross(Vector3.up, heading);
        if (Vector3.Dot(to, side) < 0f) side = -side;
        foreach (float way in new[] { 1.1f, -1.1f })
        {
            if (!CanWalk(transform.position + side * way, out var at)) continue;
            Head(at, 1.8f);
            homeAt = Time.time + 5f;
            return true;
        }
        return false;
    }

    /// <summary>A vehicle on the move this near, or null.</summary>
    RescueVehicle Traffic(float within)
    {
        foreach (var v in RescueVehicle.All) if (v.Speed > 1f && v.DistanceTo(transform.position) < within) return v;
        return null;
    }

    // ------------------------------------------------------------------ a talk

    bool StartTalk()
    {
        var other = All.Find(n => n != this && n.mate == null && !n.strolls && !n.HomeCalls && n.AtEase && Flat(n.transform.position, transform.position) < TalksWithin && (CanSpeak || n.CanSpeak));
        if (other == null || Random.value > 0.7f) return false;
        mate = other;
        other.mate = this;
        speaks = CanSpeak;
        other.speaks = !speaks;
        talkUntil = other.talkUntil = Time.time + Random.Range(9f, 22f);
        speaksUntil = other.speaksUntil = Time.time + Random.Range(2.5f, 6f);
        return true;
    }

    /// <summary>One speaks, the other listens, and then the other way round.</summary>
    void Talk()
    {
        if (Time.time > talkUntil || !mate.AtEase) { EndTalk(); return; }
        faces = mate.transform.position;
        if (speaks && Time.time > speaksUntil && mate.CanSpeak)
        {
            speaks = false;
            mate.speaks = true;
            mate.speaksUntil = Time.time + Random.Range(2.5f, 6f);
        }
        Animator.Talking = speaks && CanSpeak;
    }

    void EndTalk()
    {
        if (mate == null) return;
        var other = mate;
        mate = null;
        faces = null;
        nextAt = Time.time + Random.Range(4f, 10f);
        if (Animator != null) Animator.Talking = false;
        other.EndTalk();
    }

    // ------------------------------------------------------------------ what they look at

    /// <summary>Turned towards this, at rest. Null = the way they stood.</summary>
    Vector3? faces;
    /// <summary>They have turned from how they stood at their place, or are not quite on it yet.</summary>
    bool turned;

    void Remember()
    {
        if (turned) return;
        home = transform.position;
        facing = transform.rotation;
        turned = true;
    }

    /// <summary>Whoever they talk with; a vehicle going by; the crew, and now and then the fire.</summary>
    Vector3? Notices(Vector3 eye, float away)
    {
        if (mate != null) return mate.Animator.Bone("Head") is Transform head ? head.position : mate.transform.position + Vector3.up * 1.4f;
        var v = Traffic(18f);
        if (v != null) return v.transform.position + Vector3.up * 1.5f;
        Vector3? fire = null;
        if (FireGround.Instance != null)
        {
            float nearest = 45f;
            foreach (var u in FireGround.Instance.units)
                if (u.Heat > 0f && Flat(u.transform.position, transform.position) is float d && d < nearest) { nearest = d; fire = u.transform.position + Vector3.up * 2.5f; }
        }
        if (away > 14f * 14f || fire.HasValue && away > 25f && Mathf.PerlinNoise(wonders, Time.time * 0.12f) > 0.45f) return fire;
        return eye;
    }

    /// <summary>At rest: round to what they look at, and in the end back to how they stood.</summary>
    void Turn()
    {
        if (goal != null || shown > 0.3f || kneels) return;
        if (atHome && turned) transform.position = Vector3.MoveTowards(transform.position, home, 0.8f * Time.deltaTime);
        Quaternion to;
        if (faces.HasValue)
        {
            Vector3 way = Vector3.ProjectOnPlane(faces.Value - transform.position, Vector3.up);
            if (way.sqrMagnitude < 0.01f) return;
            if (atHome) Remember();
            to = Quaternion.LookRotation(way);
        }
        else if (atHome && turned) to = facing;
        else return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, to, 150f * Time.deltaTime);
        if (!faces.HasValue && transform.position == home && Quaternion.Angle(transform.rotation, facing) < 0.5f) turned = false;
    }

    bool kneels;

    void Kneel()
    {
        bool down = WorksAt.HasValue && !covering;
        if (down != kneels)
        {
            kneels = down;
            if (down) Animator.Overlays |= PoseOverlay.Kneel; else Animator.Overlays &= ~PoseOverlay.Kneel;
            if (!covering) Animator.transform.localPosition = Vector3.down * (down ? CharacterPoses.KneelDrop(Animator) : 0f);
        }
        if (!down) return;
        Vector3 to = Vector3.ProjectOnPlane(WorksAt.Value - transform.position, Vector3.up);
        if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-8f * Time.deltaTime));
    }

    void Update()
    {
        if (Animator == null || FootRescuer.Instance == null) return;
        if (works) { Cover(Aftershock.Shaking); return; }
        Walk();
        Live(FootRescuer.Instance);
        if (Working) return;
        if (!sits) Cover(Aftershock.Shaking);
        Kneel();
        if (covering) return;
        Vector3 eye = FootRescuer.Instance.EyePoint;
        float away = (eye - transform.position).sqrMagnitude;
        bool looks = away < 14f * 14f && goal == null && !kneels;
        Vector3? at = goal == null && !kneels ? Notices(eye, away) : null;
        if (at.HasValue) { Animator.LookTarget = at.Value; Animator.Overlays |= PoseOverlay.HeadLook; }
        else Animator.Overlays &= ~PoseOverlay.HeadLook;
        // Too far round for the neck: the feet follow, and stay so until there is nothing to see.
        if (mate == null && surveyed && team == null)
        {
            if (!at.HasValue || !AtEase) faces = null;
            else if (faces.HasValue || Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(at.Value - transform.position, Vector3.up)) > 60f) faces = at;
        }
        Turn();
        bool wave = goal == null && !kneels && (Beckons || (waves && looks && LandMission.Instance != null && !LandMission.Instance.Listening.Active && LandMission.Instance.HasSomebodyFor(transform.position)));
        if (wave) Animator.Overlays |= PoseOverlay.WaveForHelp;
        else Animator.Overlays &= ~PoseOverlay.WaveForHelp;
    }
}
