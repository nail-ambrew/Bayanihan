using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays Earthquake Mission 1 the way a person with a phone would: it only pushes the joystick and presses the on-screen
/// buttons (through TouchInput, as the buttons do), and only does what the prompt offers. It walks along the NavMesh, which is
/// what the eye does for a person, and drives along the middle of the two streets.
/// </summary>
public sealed class QuakeBot
{
    /// <summary>Every line logged by the bot now running, and the latest one, to be read from outside.</summary>
    public static List<string> Transcript = new List<string>();
    public static string Last = "";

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

    /// <summary>Runs to a place. Stops when within <paramref name="near"/> metres, or as soon as <paramref name="done"/>.</summary>
    public IEnumerator WalkTo(Func<Vector3> where, float near, string what, Func<bool> done = null, float timeout = 90f)
    {
        float end = Now + timeout, planAt = 0f, stillSince = Now;
        Vector3 stillAt = Me.transform.position;
        var path = new NavMeshPath();
        int corner = 1;
        while (Now < end && !Over)
        {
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
            if (Aftershock.Shaking) end = Now + timeout;            // nothing can be done until it is over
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

    /// <summary>The middle of the road, from the far end of A. Mapalad to the hospital exit, as the mission keeps it.</summary>
    Vector3[] Road => Land.road;

    /// <summary>
    /// A point of the road, to the side a driver would take past what is parked there: the middle if it is free, then either side.
    /// The fire truck pulls over to the south kerb near the end, so the tractor can still pass it.
    /// </summary>
    Vector3 Lane(int i, bool pullOver)
    {
        Vector3 along = (Road[Mathf.Min(i + 1, Road.Length - 1)] - Road[Mathf.Max(i - 1, 0)]).normalized;
        var left = new Vector3(-along.z, 0f, along.x);
        if (pullOver) return Road[i] - left * 1.9f;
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
    public IEnumerator DriveTo(Func<Vector3> to, float near, string what, Func<bool> done = null, float timeout = 100f, bool mayReverse = false)
    {
        var v = Me.Vehicle;
        if (v == null) { Say("not in a vehicle"); yield break; }
        float end = Now + timeout, stillSince = Now;
        Vector3 stillAt = v.transform.position;
        while (Now < end && !Over && Me.Vehicle == v)
        {
            if (done != null && done()) break;
            Vector3 goal = to();
            float left = Flat(goal, v.transform.position);
            if (left <= near) break;
            int here = Nearest(Road, v.transform.position), there = Nearest(Road, goal);
            // A few metres on along the road; the last stretch straight at the place.
            int step = there > here ? 1 : there < here ? -1 : 0, next = Mathf.Clamp(here + step, 0, Road.Length - 1), ahead = Mathf.Clamp(next + step, 0, Road.Length - 1);
            // Round a corner, not across it; what has wheels starts to turn before it gets there.
            if (Vector3.Angle(Road[next] - Road[here], Road[ahead] - Road[next]) > 30f && Flat(Road[next], v.transform.position) > (v.spinRate > 0f ? 2f : 5f)) ahead = next;
            bool truck = v.kind == VehicleKind.FireTruck;
            Vector3 aim = Mathf.Abs(there - here) <= 2 && !truck ? goal : Lane(ahead, truck && left < 24f);
            float error = Vector3.SignedAngle(v.transform.forward, Vector3.ProjectOnPlane(aim - v.transform.position, Vector3.up), Vector3.up);
            bool back = mayReverse && Mathf.Abs(error) > 110f;
            if (!back && Mathf.Abs(error) > 95f && v.spinRate <= 0f)
            {
                yield return TurnRound(() => Vector3.SignedAngle(v.transform.forward, Vector3.ProjectOnPlane(Road[Mathf.Clamp(Nearest(Road, v.transform.position) + (there > here ? 2 : -2), 0, Road.Length - 1)] - v.transform.position, Vector3.up), Vector3.up));
                stillSince = Now;
                continue;
            }
            if (back) error = Mathf.DeltaAngle(180f, error);
            float speed = Mathf.Abs(error) > 45f ? 0.45f : Mathf.Clamp(left / 7f, 0.3f, 1f);
            // Slower into a corner, as anybody would.
            int beyond = Mathf.Clamp(ahead + step * 2, 0, Road.Length - 1);
            if (beyond != ahead && Vector3.Angle(Road[ahead] - Road[here], Road[beyond] - Road[ahead]) > 40f) speed = Mathf.Min(speed, 0.5f);
            if (v.spinRate > 0f && Mathf.Abs(error) > 30f) speed = 0f;
            TouchInput.Stick = back ? new Vector2(Mathf.Clamp(-error / 25f, -1f, 1f), -speed) : new Vector2(Mathf.Clamp(error / 25f, -1f, 1f), speed);

            if (v.IsWedged) { Say("wedged at " + v.transform.position + " on the way to " + what); TouchInput.Stick = Vector2.zero; yield return Do("reset the", () => !v.IsWedged); }
            if (Flat(v.transform.position, stillAt) > 0.8f || Aftershock.Shaking) { stillAt = v.transform.position; stillSince = Now; }
            else if (Now - stillSince > (v.HeldForPeople ? 5f : 3f))
            {
                var who = LandCase.All.Cast<Component>().Concat(Neighbour.All).OrderBy(p => Flat(p.transform.position, v.transform.position)).First();
                Say((v.HeldForPeople ? "held up by " + who.name + " at " + who.transform.position + ", " : "stuck ") + "driving at " + stillAt + " heading " + v.transform.eulerAngles.y.ToString("0"));
                float until = Now + 1.5f;
                while (Now < until) { TouchInput.Stick = new Vector2(v.spinRate > 0f ? 0f : error > 0f ? -1f : 1f, -1f); yield return null; }
                stillSince = Now;
            }
            yield return null;
        }
        yield return Brake();
        if (Now >= end) Say("gave up driving to " + what + " at " + v.transform.position);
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
        while (Mathf.Abs(error()) > 40f && Now < end && !Over)
        {
            float leg = Now + 2.2f, stopped = 0f;
            legs++;
            while (Now < leg && Mathf.Abs(error()) > 40f)
            {
                TouchInput.Stick = forward ? new Vector2(way, 0.55f) : new Vector2(-way, -0.7f);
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
        yield return Do(c.FirstName, () => c.Assessed);
        if (c.Survivor.NeedsFirstAidKit && !c.Survivor.Treated) yield return Do("treat", () => c.Survivor.Treated);
        if (c.Assessed) Say(id + " checked: " + c.Survivor.Triage);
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
        yield return WalkTo(() => a.RearPoint, 0.8f, "the ambulance", () => Land.Action.text != null && Land.Action.text.Contains("to load"), 60f);
        yield return Do("to load", () => c.State == LandCase.Step.Loaded);
        if (Did) Say(id + " in the ambulance (" + a.Patients.Count + "/2)");
    }

    /// <summary>Drives whoever is on board to where their tag sends them, the most urgent first.</summary>
    public IEnumerator Deliver()
    {
        var a = Vehicle(VehicleKind.Ambulance);
        yield return GetIn(VehicleKind.Ambulance);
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
        TouchInput.Press(TouchAction.Throw);
        while (!t.Cleared && Now < end && !Over) yield return null;
        TouchInput.Release(TouchAction.Throw);
        Say("the " + t.what + (t.Cleared ? " is out of the way" : " did not move"));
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

    /// <summary>The whole mission. The order is the one a crew that knows the street would take: the two who cannot wait come first.</summary>
    public IEnumerator PlayMission()
    {
        yield return Moment("start");
        // The fire first: it is on the way, and what it does to Lorna and Ella is the quickest harm on the street.
        yield return PutOut(Find<KitchenFire>("lorna"));
        yield return Moment("fire");
        yield return GetOut();

        // The tractor down the whole street: Ben's door, the wall, the tree.
        var wall = Find<LiftTarget>("dodong");
        yield return Lift(Find<LiftTarget>("ben"));
        yield return Moment("slab");
        yield return DriveTo(() => wall.StandAt, 8f, "Dodong");
        yield return GetOut();
        yield return WalkTo(() => wall.StandAt, 1.2f, "the wall");
        yield return Do("Kalso", () => wall.Wedged);
        yield return Tap(TouchAction.PowerCut);
        yield return Lift(wall);
        yield return Moment("wall");
        var tree = Find<LiftTarget>("tonyo");
        yield return DriveTo(() => tree.GrabPoint, 9f, "the tree");
        if (tree.line.IsLive && !tree.line.CutRequested) yield return Tap(TouchAction.PowerCut);
        yield return Lift(tree);
        yield return Moment("tree");
        // On past Tonyo, so the ambulance has the road to him.
        yield return DriveTo(() => Road[4], 4f, "a place to leave the tractor");
        yield return GetOut();

        // Back for the ambulance, taking along whoever can walk.
        yield return Lead("ben");
        yield return GetIn(VehicleKind.Ambulance);

        // The two reds.
        yield return DriveTo(() => Case("tonyo").Middle, 9f, "Tonyo");
        yield return GetOut();
        yield return Load("tonyo");
        yield return GetIn(VehicleKind.Ambulance);
        yield return DriveTo(() => Case("dodong").Middle, 8f, "Dodong");
        yield return GetOut();
        yield return Load("dodong");
        yield return Moment("stretcher");
        yield return Deliver();

        // The three who have to ride, then those who walk.
        foreach (var pair in new[] { new[] { "mila", "kiko" }, new[] { "rosing" } })
        {
            yield return GetIn(VehicleKind.Ambulance);
            foreach (var id in pair)
            {
                yield return GetIn(VehicleKind.Ambulance);
                yield return DriveTo(() => Case(id).Middle, 8f, id);
                yield return GetOut();
                yield return Load(id);
            }
            yield return Deliver();
        }
        yield return GetOut();
        yield return Lead("lorna");
        yield return Lead("nida");
        var nico = Case("nico");
        yield return Lead("nico");
        // Each to where their tag sends them: some have got worse since the start.
        foreach (var tag in new[] { Triage.Yellow, Triage.Green })
        {
            var place = HandoverPoint.For(tag);
            bool Any() => LandCase.All.Any(c => c.InTow && c.GoesTo == tag);
            if (!Any()) continue;
            yield return WalkTo(() => place.transform.position, 1.5f, place.shortName, () => !Any());
            float wait = Now + 12f;
            while (Any() && Now < wait) yield return null;
        }
        Say("safe: " + RescueManager.Instance.Evacuated + "; not yet: " + string.Join(", ", LandCase.All.Where(c => !c.Record.IsSafe).Select(c => c.id + " " + c.State)));
        float end = Now + 60f;
        while (!Over && Now < end) yield return null;
        yield return Moment("report");
    }
}
