using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays Earthquake Mission 1 the way a person with a phone would: it only pushes the joystick and presses the on-screen
/// buttons (through TouchInput, as the buttons do), and only does what the prompt offers. It walks along the NavMesh, which is
/// what the eye does for a person, and drives along the middle of the streets by the shortest way, as the minimap shows it.
/// </summary>
public sealed class QuakeBot
{
    /// <summary>Every line logged by the bot now running, and the latest one, to be read from outside.</summary>
    public static List<string> Transcript = new List<string>();
    public static string Last = "";

    /// <summary>Asks the neighbours where they can help. Otherwise the crew does everything itself.</summary>
    public bool asks = true;

    public Action<string> onLog;
    /// <summary>Waited for at the moments worth a photograph. May be empty.</summary>
    public Func<string, IEnumerator> onMoment;

    FootRescuer Me => FootRescuer.Instance;
    LandMission Land => LandMission.Instance;
    static float Now => Time.realtimeSinceStartup;
    static bool Over => RescueManager.Instance == null || RescueManager.Instance.GameOver;

    public QuakeBot() { Transcript = new List<string>(); }

    public void Say(string line)
    {
        Last = "[" + (RescueManager.Instance != null ? RescueManager.Instance.Elapsed.ToString("0") : "-") + " s] " + line;
        Transcript.Add(Last);
        onLog?.Invoke(Last);
    }

    /// <summary>Lets go of everything.</summary>
    public void Stop() => TouchInput.ReleaseAll();

    IEnumerator Moment(string name) { var shot = onMoment?.Invoke(name); if (shot != null) yield return shot; }

    public static LandCase Case(string id) => LandCase.All.First(c => c.id == id);

    // ------------------------------------------------------------------ on foot

    /// <summary>Pushes the stick towards a point on the ground, whichever way the camera looks.</summary>
    void Push(Vector3 at, float push = 1f)
    {
        Vector3 to = Vector3.ProjectOnPlane(at - Me.transform.position, Vector3.up).normalized;
        Vector3 ahead = Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up).normalized;
        TouchInput.Stick = new Vector2(Vector3.Dot(to, Vector3.Cross(Vector3.up, ahead)), Vector3.Dot(to, ahead)) * push;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>On foot in the aftershock: to the open ground, and down until it is over.</summary>
    public IEnumerator Cover()
    {
        if (covering || Me.IsMounted || !Aftershock.CoverTime) yield break;
        covering = true;
        TouchInput.Release(TouchAction.Interact);
        yield return null;
        yield return null;
        float from = Now;
        if (!Land.InTheOpen) yield return WalkTo(() => Land.SafeSpot ?? Me.transform.position, 0.4f, "open ground", () => Land.InTheOpen, 12f);
        Say("open ground after " + (Now - from).ToString("0.0") + " s");
        TouchInput.Press(TouchAction.Interact);
        while (Aftershock.CoverTime && !Over) yield return null;
        TouchInput.Release(TouchAction.Interact);
        yield return null;
        covering = false;
    }

    bool covering;

    /// <summary>Runs to a place. Stops when within <paramref name="near"/> metres, or as soon as <paramref name="done"/>.</summary>
    public IEnumerator WalkTo(Func<Vector3> where, float near, string what, Func<bool> done = null, float timeout = 90f)
    {
        float end = Now + timeout, planAt = 0f, stillSince = Now;
        Vector3 stillAt = Me.transform.position;
        var path = new NavMeshPath();
        int corner = 1;
        while (Now < end && !Over)
        {
            if (Aftershock.CoverTime && !covering) { yield return Cover(); end = Mathf.Max(end, Now + timeout * 0.5f); planAt = 0f; stillSince = Now; continue; }
            Vector3 goal = where();
            if (done != null && done()) break;
            if (Flat(goal, Me.transform.position) <= near) break;
            if (Now >= planAt)
            {
                planAt = Now + 0.6f;
                corner = 1;
                NavMesh.SamplePosition(Me.transform.position, out var from, 3f, NavMesh.AllAreas);
                NavMesh.SamplePosition(goal, out var to, 6f, NavMesh.AllAreas);
                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
            }
            while (corner < path.corners.Length - 1 && Flat(path.corners[corner], Me.transform.position) < 0.5f) corner++;
            Push(path.corners.Length > corner ? path.corners[corner] : goal);
            if (Flat(Me.transform.position, stillAt) > 0.6f) { stillAt = Me.transform.position; stillSince = Now; }
            else if (Now - stillSince > 3f && !Aftershock.Shaking)
            {
                Say("stuck on foot at " + stillAt + " going to " + what);
                float until = Now + 0.7f;
                Vector3 aside = Me.transform.position + Vector3.Cross(Vector3.up, goal - Me.transform.position).normalized * (UnityEngine.Random.value < 0.5f ? 3f : -3f);
                while (Now < until) { Push(aside); yield return null; }
                stillSince = Now;
            }
            yield return null;
        }
        TouchInput.Stick = Vector2.zero;
        if (Now >= end) Say("gave up walking to " + what);
        yield return null;
    }

    /// <summary>Holds RESCUE until the offered action that contains <paramref name="says"/> is done. False in <see cref="Did"/> if it never was offered.</summary>
    public IEnumerator Do(string says, Func<bool> done, float timeout = 12f)
    {
        Did = false;
        float end = Now + timeout, tappedAt = 0f;
        while (Now < end && !Over)
        {
            if (done()) { Did = true; break; }
            if (Aftershock.CoverTime)
            {
                // Nothing else can be done until it is over; then back to where this was being done.
                Vector3 at = Me.transform.position;
                yield return Cover();
                if (!Me.IsMounted) yield return WalkTo(() => at, 0.5f, "back to " + says, null, 20f);
                end = Now + timeout;
            }
            bool offered = Land.Action.text != null && !Land.Action.blocked && Land.Action.text.Contains(says);
            // A tap that came too soon after the last job is made again.
            if (offered && Land.Action.hold <= 0f && Now - tappedAt > 0.4f) TouchInput.Release(TouchAction.Interact);
            if (offered && !TouchInput.Held(TouchAction.Interact)) { TouchInput.Press(TouchAction.Interact); tappedAt = Now; }
            else if (!offered && TouchInput.Held(TouchAction.Interact)) TouchInput.Release(TouchAction.Interact);
            yield return null;
        }
        TouchInput.Release(TouchAction.Interact);
        if (!Did) Say("could not do \"" + says + "\"; the prompt says: " + (Land.Prompt(out _) ?? "nothing"));
        yield return null;
        yield return null;
    }

    public bool Did { get; private set; }

    public IEnumerator Tap(TouchAction button)
    {
        TouchInput.Press(button);
        yield return null;
        yield return null;
        TouchInput.Release(button);
        yield return null;
    }

    // ------------------------------------------------------------------ driving

    public static RescueVehicle Vehicle(VehicleKind kind) => LandMission.Vehicle(kind);

    public IEnumerator GetIn(VehicleKind kind)
    {
        var v = Vehicle(kind);
        if (Me.Vehicle == v) yield break;
        if (Me.IsMounted) yield return GetOut();
        yield return WalkTo(() => v.transform.position, 0.5f, "the " + v.displayName, () => Land.Action.text != null && Land.Action.text.Contains("drive the " + v.displayName));
        yield return Do("drive the " + v.displayName, () => Me.Vehicle == v);
        if (Did) Say("in the " + v.displayName);
    }

    public IEnumerator GetOut()
    {
        if (!Me.IsMounted) yield break;
        var v = Me.Vehicle;
        yield return Do("get out", () => !Me.IsMounted);
        if (Did) Say("out of the " + v.displayName + " at " + v.transform.position);
    }

    /// <summary>The middle of every street, a point each four metres, as the mission keeps it.</summary>
    Vector3[] Road => Land.road;

    /// <summary>
    /// For each point of the road, the next one on the shortest way to <paramref name="there"/> (Dijkstra's search). The fire truck is longer
    /// than the street is wide: it never sets off backwards, but goes on round the block.
    /// </summary>
    int[] WayTo(int there, int here)
    {
        bool onward = Me.Vehicle.kind == VehicleKind.FireTruck;
        if (wayTo == there && wayClosed == ClosedStreet.IsClosed && (!onward || wayFrom == here)) return way;
        wayClosed = ClosedStreet.IsClosed;
        wayTo = there;
        wayFrom = here;
        Search(there, onward);
        if (onward && here != there && way[here] == here) Search(there, false);     // the end of a dead end
        return way;
    }

    /// <summary>Whether the rubble that closes a street lies between two points of the road.</summary>
    static bool Shut(Vector3 a, Vector3 b)
    {
        if (!ClosedStreet.IsClosed) return false;
        Vector3 at = ClosedStreet.Instance.before.Last(), across = ClosedStreet.Instance.beyond.Last() - at, middle = at + across * 0.5f;
        return Flat(a, middle) < 9f && Flat(b, middle) < 9f && Vector3.Dot(a - middle, across) * Vector3.Dot(b - middle, across) <= 0f;
    }

    void Search(int there, bool onward)
    {
        Vector3 at0 = Me.Vehicle.transform.position, ahead = Me.Vehicle.transform.forward;
        bool Backwards(int from, int to) => Flat(Road[from], at0) < 8f && Vector3.Angle(ahead, Vector3.ProjectOnPlane(Road[to] - Road[from], Vector3.up)) > 100f;
        way = new int[Road.Length];
        var far = Enumerable.Repeat(float.MaxValue, Road.Length).ToArray();
        var open = new HashSet<int>(Enumerable.Range(0, Road.Length));
        far[there] = 0f;
        way[there] = there;
        while (open.Count > 0)
        {
            int at = open.OrderBy(i => far[i]).First();
            open.Remove(at);
            if (far[at] == float.MaxValue) { way[at] = at; continue; }
            // Streets meet where their points come this near each other.
            foreach (int i in open)
            {
                float d = Flat(Road[i], Road[at]);
                if (d < 5.7f && !Shut(Road[i], Road[at]) && far[at] + d < far[i] && !(onward && Backwards(i, at))) { far[i] = far[at] + d; way[i] = at; }
            }
        }
    }

    int wayTo = -1, wayFrom = -1;
    bool wayClosed;
    int[] way;

    /// <summary>
    /// A point of the road, to the side a driver would take past what is parked there: the middle if it is free, then either side.
    /// The fire truck pulls over to the right near the end, so others can still pass it.
    /// </summary>
    Vector3 Lane(int before, int i, int after, bool pullOver)
    {
        Vector3 along = (Road[after] - Road[before]).normalized;
        var left = new Vector3(-along.z, 0f, along.x);
        if (pullOver) return Road[i] - left * 1.4f;
        foreach (float room in new[] { 5f, 2f, 0.5f })
        foreach (float side in new[] { 0f, 1.2f, -1.2f, 2.2f, -2.2f, 3.2f, -3.2f })
        {
            var inWay = Physics.OverlapBox(Road[i] + left * side + Vector3.up * 1.4f, new Vector3(Me.Vehicle.hull.size.x * 0.5f + 0.4f, 0.95f, Me.Vehicle.hull.size.z * 0.5f + room), Quaternion.LookRotation(along), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (inWay.All(c => c.GetComponentInParent<RescueVehicle>() == Me.Vehicle || c.GetComponentInParent<LiftTarget>() != null || c is CharacterController)) return Road[i] + left * side;
        }
        return Road[i];
    }

    static int Nearest(Vector3[] road, Vector3 p)
    {
        int best = 0;
        for (int i = 1; i < road.Length; i++) if (Flat(road[i], p) < Flat(road[best], p)) best = i;
        return best;
    }

    /// <summary>
    /// Along the road until within <paramref name="near"/> metres of <paramref name="to"/> or <paramref name="done"/>. Turns round first if it has to,
    /// backwards and forwards the way a driver does in a narrow street.
    /// </summary>
    public IEnumerator DriveTo(Func<Vector3> to, float near, string what, Func<bool> done = null, float timeout = 240f, bool mayReverse = false)
    {
        var v = Me.Vehicle;
        if (v == null) { Say("not in a vehicle"); yield break; }
        float end = Now + timeout, stillSince = Now;
        Vector3 stillAt = v.transform.position, stuckAt = Vector3.zero;
        int again = 0;
        float alongUntil = 0f;
        while (Now < end && !Over && Me.Vehicle == v)
        {
            if (done != null && done()) break;
            if (Aftershock.CoverTime) { TouchInput.Stick = Vector2.zero; stillSince = Now; yield return null; continue; }
            Vector3 goal = to(), street = Road[Nearest(Road, goal)];
            if (Flat(goal, street) > 7f) goal = street;             // behind the houses: as near as the street goes
            float left = Flat(goal, v.transform.position);
            if (left <= near) break;
            int here = Nearest(Road, v.transform.position), there = Nearest(Road, goal);
            // A few metres on along the road; the last stretch straight at the place.
            var on = WayTo(there, here);
            int next = on[here], ahead = on[next];
            // Round a corner, not across it; what has wheels starts to turn before it gets there.
            if (Vector3.Angle(Road[next] - Road[here], Road[ahead] - Road[next]) > 30f && Flat(Road[next], v.transform.position) > (v.spinRate > 0f ? 2f : v.kind == VehicleKind.FireTruck ? 8f : 5f)) ahead = next;
            bool truck = v.kind == VehicleKind.FireTruck;
            Vector3 aim = Now < alongUntil ? Road[ahead] : ahead == there && !truck ? goal : Lane(here, ahead, on[ahead] != ahead ? on[ahead] : ahead, truck && left < 24f);
            float error = Vector3.SignedAngle(v.transform.forward, Vector3.ProjectOnPlane(aim - v.transform.position, Vector3.up), Vector3.up);
            // A place just passed: back to it, there is no road ahead to turn round for.
            bool back = Mathf.Abs(error) > (mayReverse ? 110f : 95f) && (mayReverse || (ahead == there && left < 14f));
            if (!back && Now >= alongUntil && Mathf.Abs(error) > 95f && v.spinRate <= 0f)
            {
                yield return TurnRound(() => { int at = Nearest(Road, v.transform.position); return Vector3.SignedAngle(v.transform.forward, Vector3.ProjectOnPlane(Road[on[on[at]]] - v.transform.position, Vector3.up), Vector3.up); });
                stillSince = Now;
                // Facing along the road, only the side to pass on was behind: on along the middle for a moment.
                alongUntil = Now + 2f;
                continue;
            }
            if (back) error = Mathf.DeltaAngle(180f, error);
            float speed = Mathf.Abs(error) > 45f ? 0.45f : Mathf.Clamp(left / 7f, 0.3f, 1f);
            // Slower into a corner, as anybody would.
            int beyond = on[on[ahead]];
            if (beyond != ahead && Vector3.Angle(Road[ahead] - Road[here], Road[beyond] - Road[ahead]) > 40f) speed = Mathf.Min(speed, 0.5f);
            if (v.spinRate > 0f && Mathf.Abs(error) > 30f) speed = 0f;
            TouchInput.Stick = back ? new Vector2(Mathf.Clamp(-error / 25f, -1f, 1f), -speed) : new Vector2(Mathf.Clamp(error / 25f, -1f, 1f), speed);

            if (v.IsWedged) { Say("wedged at " + v.transform.position + " on the way to " + what); TouchInput.Stick = Vector2.zero; yield return Do("reset the", () => !v.IsWedged); }
            if (Flat(v.transform.position, stillAt) > 0.8f || Aftershock.Shaking) { stillAt = v.transform.position; stillSince = Now; }
            else if (Now - stillSince > (v.HeldForPeople ? 5f : 3f))
            {
                var who = LandCase.All.Where(c => c.IsOnTheStreet).Cast<Component>().Concat(Neighbour.All).OrderBy(p => Flat(p.transform.position, v.transform.position)).First();
                Say((v.HeldForPeople ? "held up by " + who.name + " at " + who.transform.position + ", " : "stuck against " + Touching(v) + ", ") + "driving at " + stillAt + " heading " + v.transform.eulerAngles.y.ToString("0"));
                // The same place again: further back each time.
                again = Flat(stuckAt, v.transform.position) < 3f ? Mathf.Min(again + 1, 4) : 0;
                stuckAt = v.transform.position;
                float until = Now + 1.5f + again;
                while (Now < until) { TouchInput.Stick = new Vector2(v.spinRate > 0f ? 0f : error > 0f ? -1f : 1f, -1f); yield return null; }
                stillSince = Now;
            }
            yield return null;
        }
        yield return Brake();
        if (Now >= end) Say("gave up driving to " + what + " at " + v.transform.position);
    }

    /// <summary>What a vehicle is up against, for the log.</summary>
    static string Touching(RescueVehicle v)
    {
        var what = Physics.OverlapBox(v.transform.TransformPoint(v.hull.center), v.hull.size * 0.5f + Vector3.one * 0.15f, v.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Where(c => !c.transform.IsChildOf(v.transform)).Select(c => c.name).Distinct().ToArray();
        return (what.Length == 0 ? "nothing" : string.Join(" + ", what)) + " at " + v.Speed.ToString("0.0") + " m/s, stick " + TouchInput.Stick;
    }

    public IEnumerator Brake()
    {
        TouchInput.Stick = Vector2.zero;
        var v = Me.Vehicle;
        float end = Now + 4f;
        while (v != null && !v.IsStopped && Now < end) yield return null;
        yield return null;
    }

    IEnumerator TurnRound(Func<float> error)
    {
        var v = Me.Vehicle;
        float way = error() > 0f ? 1f : -1f, end = Now + 30f;
        bool forward = true;
        int legs = 0;
        while (Mathf.Abs(error()) > 40f && Now < end && !Over && !v.IsWedged)
        {
            float leg = Now + 2.2f, stopped = 0f;
            legs++;
            while (Now < leg && Mathf.Abs(error()) > 40f)
            {
                TouchInput.Stick = forward ? new Vector2(way, 0.3f) : new Vector2(-way, -0.7f);
                stopped = v.Speed < 0.3f ? stopped + Time.unscaledDeltaTime : 0f;
                if (stopped > 0.7f) break;
                yield return null;
            }
            forward = !forward;
        }
        Say("turned round in " + legs + " legs");
    }

    // ------------------------------------------------------------------ the crew's jobs

    /// <summary>Checks and treats somebody, whatever they need before they can be moved.</summary>
    public IEnumerator SeeTo(string id)
    {
        var c = Case(id);
        yield return WalkTo(() => c.Middle, 1.7f, id);
        // Somebody else is nearer: right up to them.
        if (Land.Action.text == null || !Land.Action.text.Contains(c.FirstName)) yield return WalkTo(() => c.Middle, 0.6f, id, null, 4f);
        yield return CheckAndTag(c);
        if (c.Survivor.NeedsFirstAidKit && !c.Survivor.Treated) yield return Do("treat", () => c.Survivor.Treated);
        if (c.Assessed) Say(id + " checked: " + c.Survivor.Triage);
        if (!(Obstacle.Holding(id) is HandRubble rubble) || Over) yield break;
        float from = Now;
        var pair = PairNear(rubble.transform.position);
        if (pair != null) { yield return Ask(pair); while (pair.Now != Helpers.Job.None && !Over) yield return null; }
        if (!rubble.Cleared) { yield return WalkTo(() => rubble.transform.position, 1.2f, "the rubble"); yield return Do("clear the rubble", () => rubble.Cleared, 30f); }
        Say("the gate is clear after " + (Now - from).ToString("0") + " s");
        yield return WalkTo(() => c.Middle, 1.5f, id);
    }

    /// <summary>Neighbours who stand by near here, if they are to be asked.</summary>
    Helpers PairNear(Vector3 at) => asks ? Helpers.All.FirstOrDefault(h => h.Now == Helpers.Job.None && Flat(h.Middle, at) < 20f) : null;

    /// <summary>Goes up to the neighbours and holds ASK.</summary>
    public IEnumerator Ask(Helpers pair)
    {
        yield return WalkTo(() => pair.Middle, 2f, "the neighbours of " + pair.street, () => Land.Action.text != null && Land.Action.text.Contains("ask the neighbours"), 25f);
        yield return Do("ask the neighbours", () => pair.Now != Helpers.Job.None, 6f);
        if (Did) Say("the neighbours of " + pair.street + ": " + pair.Now);
    }

    /// <summary>Holds CHECK, and for somebody hurt waits for the signs and taps a tag: the right one, unless told another.</summary>
    public IEnumerator CheckAndTag(LandCase c, Triage? other = null)
    {
        float end = Now + 40f;
        while (!c.Assessed && Now < end && !Over)
        {
            yield return Do("check on " + c.FirstName, () => c.Assessed || (Land.Check != null && Land.Check.Who == c));
            if (!c.HasSigns || !Did) yield break;
            while (Land.Check != null && !Land.Check.Ready) yield return null;
            if (Land.Check != null) yield return Tap(TouchAction.TagGreen + (int)(other ?? Land.Check.Right));       // an aftershock may have ended it: then once more
        }
    }

    /// <summary>
    /// Finds somebody by ear: calls where the map's circle is, and goes the way the knocking came from until they are found. It
    /// reads only what the screen shows.
    /// </summary>
    public IEnumerator SearchFor(string id)
    {
        var c = Case(id);
        float end = Now + 90f;
        Vector3? towards = null;
        while (c.IsUnfound && Now < end && !Over)
        {
            if (Me.IsMounted) yield return GetOut();
            if (Aftershock.CoverTime) { yield return Cover(); continue; }
            var heard = Land.Listening;
            while (heard.ReadyIn > 0f && Now < end) yield return null;
            Vector3 stood = Me.transform.position;
            yield return Tap(TouchAction.Throw);
            while (heard.Active && !(heard.Shown && heard.IsClear) && !Aftershock.CoverTime) yield return null;
            Say("called at " + stood + ": " + (heard.Line ?? Land.Status));
            if (!c.IsUnfound) break;
            towards = heard.Shown ? stood + Quaternion.Euler(0f, heard.Bearing, 0f) * Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up).normalized * 14f : c.SearchCentre;
            yield return WalkTo(() => towards.Value, 2f, "the knocking", () => !c.IsUnfound, 8f);
        }
        Say(id + (c.IsUnfound ? " was not found" : " is found"));
    }

    /// <summary>Takes somebody along on foot.</summary>
    public IEnumerator Lead(string id)
    {
        var c = Case(id);
        yield return SeeTo(id);
        yield return Do("lead", () => c.State == LandCase.Step.Following || c.State == LandCase.Step.GoingIn);
        if (Did) Say(id + " comes along");
    }

    /// <summary>Gets somebody who cannot walk alone to the ambulance and in: on an arm, or on the stretcher.</summary>
    public IEnumerator Load(string id)
    {
        var c = Case(id);
        var a = Vehicle(VehicleKind.Ambulance);
        yield return SeeTo(id);
        yield return Do(c.FirstName, () => Land.Burden == c);
        if (Land.Burden != c) yield break;
        Say(id + (c.State == LandCase.Step.OnStretcher ? " on the stretcher" : " on my arm"));
        var pair = c.State == LandCase.Step.OnStretcher ? PairNear(c.Middle) : null;
        if (pair != null)
        {
            yield return Ask(pair);
            while (pair.Now != Helpers.Job.None && !Over) { if (Aftershock.CoverTime) yield return Cover(); yield return null; }
            if (c.State == LandCase.Step.Loaded) { Say(id + " in the ambulance, carried by the neighbours"); yield break; }
        }
        yield return WalkTo(() => a.RearPoint, 0.8f, "the ambulance", () => Land.Action.text != null && Land.Action.text.Contains("to load"), 60f);
        yield return Do("to load", () => c.State == LandCase.Step.Loaded);
        if (Did) Say(id + " in the ambulance (" + a.Patients.Count + "/2)");
    }

    /// <summary>Takes somebody who can walk along to a vehicle, and in.</summary>
    public IEnumerator Ride(string id, VehicleKind kind)
    {
        var c = Case(id);
        var v = Vehicle(kind);
        yield return Lead(id);
        var pair = c.GoesTo == Triage.Green ? PairNear(c.transform.position) : null;
        if (pair != null) yield return Ask(pair);
        if (c.With != null) { Say(id + " goes with the neighbours"); yield break; }
        yield return WalkTo(() => v.RearPoint, 0.5f, "the " + v.displayName, () => Land.Action.text != null && Land.Action.text.Contains("to load"), 40f);
        yield return Do("to load", () => c.State == LandCase.Step.Loaded);
        if (Did) Say(id + " rides in the " + v.displayName);
    }

    /// <summary>Drives whoever is on board to where their tag sends them, the most urgent first.</summary>
    public IEnumerator Deliver(VehicleKind kind = VehicleKind.Ambulance)
    {
        var a = Vehicle(kind);
        yield return GetIn(kind);
        foreach (var c in a.Patients.OrderByDescending(p => (int)p.GoesTo).ToArray())
        {
            var place = HandoverPoint.For(c.GoesTo);
            yield return DriveTo(() => place.transform.position, place.vehicleRange - 1.5f, place.shortName);
            yield return Do("hand over " + c.FirstName, () => c.State != LandCase.Step.Loaded);
            if (Did) Say(c.id + " given over at " + place.shortName);
        }
    }

    /// <summary>The tractor: drives up, and holds LIFT until the piece is down.</summary>
    public IEnumerator Lift(LiftTarget t)
    {
        yield return GetIn(VehicleKind.Tractor);
        var arm = Vehicle(VehicleKind.Tractor).Arm;
        yield return DriveTo(() => t.GrabPoint, 5.2f, "the " + t.what, () => arm.Target == t && Flat(t.GrabPoint, arm.upper.position) < arm.reach - 0.8f);
        float end = Now + 30f;
        while (t.Blocked(out _) && Now < end) yield return null;
        if (t.InSteps) while (!t.Cleared && Now < end && !Over) yield return LiftStep(t);
        else
        {
            TouchInput.Press(TouchAction.Throw);
            while (!t.Cleared && Now < end && !Over) yield return null;
            TouchInput.Release(TouchAction.Throw);
        }
        Say("the " + t.what + (t.Cleared ? (t.InSteps ? " rests on its blocks" : " is out of the way") : " did not move"));
    }

    /// <summary>One step of a load that goes up on blocks: holds LIFT until the bar is this far, lets go, and waits for what comes of it.</summary>
    public IEnumerator LiftStep(LiftTarget t, float letGoAt = LiftTarget.MarkFrom + 0.1f)
    {
        float end = Now + 14f;
        TouchInput.Press(TouchAction.Throw);
        bool up = false;
        while (Now < end && !Over && t.Rise < letGoAt && !(up && t.Rise <= 0f)) { up |= t.Rise > 0f; yield return null; }
        TouchInput.Release(TouchAction.Throw);
        yield return null;
        yield return null;
        while (Now < end && !Over && (t.SettingBlock || t.Rise > 0f)) yield return null;
    }

    /// <summary>The fire truck: parks in range, turns the view to the fire and holds HOSE until it is out.</summary>
    public IEnumerator PutOut(KitchenFire f)
    {
        yield return GetIn(VehicleKind.FireTruck);
        var hose = Vehicle(VehicleKind.FireTruck).Hose;
        // Close enough, and nothing between the nozzle and the fire.
        yield return DriveTo(() => f.transform.position, 6f, "the fire", () => hose.Fire == f && Flat(hose.tip.position, f.Centre) < 11f
            && !Physics.SphereCastAll(new Ray(hose.tip.position, f.Centre - hose.tip.position), 0.2f, Vector3.Distance(hose.tip.position, f.Centre) - 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider.GetComponentInParent<RescueVehicle>() == null && h.collider.GetComponentInParent<KitchenFire>() == null));
        float end = Now + 30f;
        bool on = false;
        while (!f.Cleared && Now < end && !Over)
        {
            Vector3 to = f.Centre - Me.EyePoint;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            TouchInput.AddLook(new Vector2(Mathf.Clamp(yaw * 0.6f, -30f, 30f), 0f));
            if (!on && Mathf.Abs(yaw) < 12f) { TouchInput.Press(TouchAction.Throw); on = true; }
            yield return null;
        }
        TouchInput.Release(TouchAction.Throw);
        Say(f.Cleared ? "the fire is out, " + hose.SecondsLeft.ToString("0") + " s of water left" : "the fire still burns");
    }

    public static T Find<T>(string holds) where T : Obstacle => Obstacle.All.OfType<T>().First(o => o.holds.Contains(holds));

    /// <summary>The whole mission, in the order a crew that knows the streets would take.</summary>
    public IEnumerator PlayMission()
    {
        yield return Moment("start");
        // The fire first: what it does to Lorna and Ella is the quickest harm. They ride back in the truck.
        yield return PutOut(Find<KitchenFire>("lorna"));
        yield return Moment("fire");
        yield return GetOut();
        yield return Ride("lorna", VehicleKind.FireTruck);
        yield return Deliver(VehicleKind.FireTruck);
        yield return GetOut();

        // Once round with the tractor: the tree, Ben's door, the wall, and home over the creek.
        var tree = Find<LiftTarget>("tonyo");
        var wall = Find<LiftTarget>("dodong");
        Vector3 stood = Vehicle(VehicleKind.Tractor).transform.position;
        yield return GetIn(VehicleKind.Tractor);
        yield return DriveTo(() => tree.GrabPoint, 9f, "the tree");
        if (tree.line.IsLive && !tree.line.CutRequested) yield return Tap(TouchAction.PowerCut);
        yield return Lift(tree);
        yield return Moment("tree");
        yield return DriveTo(() => Case("ben").SearchCentre, 9f, "the circle on J. M. Loyola", () => !Case("ben").IsUnfound, 60f);
        yield return SearchFor("ben");
        yield return Lift(Find<LiftTarget>("ben"));
        yield return Moment("slab");
        yield return DriveTo(() => wall.StandAt, 8f, "Dodong");
        yield return GetOut();
        yield return WalkTo(() => wall.StandAt, 1.2f, "the wall");
        yield return Do("Kalso", () => wall.Wedged);
        yield return Tap(TouchAction.PowerCut);         // the hospital's slot
        yield return Lift(wall);
        yield return Moment("wall");
        yield return DriveTo(() => stood, 1.5f, "where the tractor stood", timeout: 100f);        // out of everybody's way
        yield return GetOut();

        // The two reds, then each pair on the way back to where they go.
        foreach (var trip in new[] { new[] { "tonyo", "dodong" }, new[] { "mila", "kiko" }, new[] { "ben", "rosing" }, new[] { "nida", "nico" } })
            yield return Trip(trip);
        // Whoever was missed, as a player would who reads the roster.
        var missed = LandCase.All.Where(c => c.Carrier == null && c.State < LandCase.Step.Loaded).Select(c => c.id).Take(2).ToArray();
        if (missed.Length > 0 && !Over) { Say("once more for " + string.Join(", ", missed)); yield return Trip(missed); }
        yield return GetOut();
        Say("safe: " + RescueManager.Instance.Evacuated + "; not yet: " + string.Join(", ", LandCase.All.Where(c => !c.Record.IsSafe).Select(c => c.id + " " + c.State)));
        float end = Now + 60f;
        while (!Over && Now < end) yield return null;
        yield return Moment("report");
    }

    /// <summary>One round with the ambulance: everybody in, then to where they go.</summary>
    IEnumerator Trip(string[] ids)
    {
        foreach (var id in ids)
        {
            yield return GetIn(VehicleKind.Ambulance);
            if (Case(id).IsUnfound) yield return DriveTo(() => Case(id).SearchCentre, 12f, "the circle of " + id, () => !Case(id).IsUnfound, 90f);
            if (id == "nico") yield return SearchFor(id);
            yield return GetIn(VehicleKind.Ambulance);
            yield return DriveTo(() => Case(id).Middle, 9f, id);
            yield return GetOut();
            if (Case(id).NeedsAmbulance) yield return Load(id);
            else yield return Ride(id, VehicleKind.Ambulance);
        }
        if (ids[0] == "tonyo") yield return Moment("stretcher");
        yield return Deliver();
    }
}
