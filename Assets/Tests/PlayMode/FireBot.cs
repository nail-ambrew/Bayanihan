using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays Fire Mission 1 the way a person with a phone would, with the legs, the hands and the driving of <see cref="QuakeBot"/>:
/// the stick, the look and the on-screen buttons, and only what the prompt offers. The order is a crew's: power, water, search.
/// From the cab beside the hydrant the cannon saves the store and knocks the fire down; the partner takes the hose into the alley,
/// cools the tank and soaks the embers; meanwhile the player empties the houses, sends the Green ones off with the volunteer,
/// walks the others to the hall, and comes back with the ambulance for the two who need it.
/// </summary>
public sealed class FireBot
{
    readonly QuakeBot crew = new QuakeBot();

    /// <summary>Called with every line of the account (<see cref="QuakeBot.Transcript"/>).</summary>
    public Action<string> onLog { set => crew.onLog = value; }
    /// <summary>Waited for at the moments worth a photograph. May be empty.</summary>
    public Func<string, IEnumerator> onMoment;

    static FootRescuer Me => FootRescuer.Instance;
    static LandMission Land => LandMission.Instance;
    static FireGround Fire => FireGround.Instance;
    static HandLine Line => HandLine.Instance;
    static RescueVehicle Truck => QuakeBot.Vehicle(VehicleKind.FireTruck);
    static HandoverPoint Hall => HandoverPoint.For(Triage.Green);
    static LandCase Case(string id) => QuakeBot.Case(id);
    static bool Over => RescueManager.Instance == null || RescueManager.Instance.GameOver;
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>Walks with the player, and nobody else has them.</summary>
    static bool IsWithMe(LandCase c) => c.State == LandCase.Step.Following && c.With == null;
    /// <summary>Nobody has taken them yet.</summary>
    static bool Waits(string id) => !Over && Case(id).State == LandCase.Step.Waiting;

    /// <summary>Lets go of everything.</summary>
    public void Stop() => crew.Stop();

    IEnumerator Moment(string name) { var shot = onMoment?.Invoke(name); if (shot != null) yield return shot; }

    static IEnumerator Until(Func<bool> done, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end && !Over) yield return null;
    }

    // ------------------------------------------------------------------ water

    /// <summary>Swings the view to where the water has to go, a little each frame. The answer is how far off it still is (degrees).</summary>
    static float Aim(WetTarget at)
    {
        Vector3 nozzle = Me.IsMounted ? Me.Vehicle.Hose.tip.position : Me.transform.position;
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up), Vector3.ProjectOnPlane(at.AimFrom(nozzle) - nozzle, Vector3.up), Vector3.up);
        TouchInput.AddLook(new Vector2(Mathf.Clamp(yaw * 0.6f, -30f, 30f), 0f));
        return Mathf.Abs(yaw);
    }

    /// <summary>Holds HOSE on it, from the cab or with the nozzle, until it is done.</summary>
    IEnumerator Spray(WetTarget at, Func<bool> done, string what, float seconds = 25f)
    {
        float from = Time.time, end = Time.realtimeSinceStartup + seconds;
        bool on = false;
        while (!done() && Time.realtimeSinceStartup < end && !Over)
        {
            if (Aim(at) < 8f && !on) { TouchInput.Press(TouchAction.Throw); on = true; }
            yield return null;
        }
        TouchInput.Release(TouchAction.Throw);
        crew.Say(what + (done() ? " after " + (Time.time - from).ToString("0.0") + " s of water" : ": not done, the water lands at " + (Me.IsMounted ? Me.Vehicle.Hose.WaterAt : Line.WaterAt)));
        yield return null;
    }

    static bool Sees(Vector3 from, WetTarget to)
    {
        Vector3 eye = from + Vector3.up * 1.2f, at = to.AimFrom(eye);
        return !Physics.Linecast(eye, at - (at - eye).normalized * 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// The nearest place on foot, in reach of the hose, with a clear throw at it; if there is one, a place that also has
    /// <paramref name="then"/> in reach, for whoever takes the nozzle over. The eye does this for a person.
    /// </summary>
    Vector3 PlaceFor(WetTarget at, WetTarget then = null)
    {
        Vector3 best = Me.transform.position;
        float least = float.MaxValue;
        var path = new NavMeshPath();
        NavMesh.SamplePosition(Me.transform.position, out var here, 2f, NavMesh.AllAreas);
        Vector3 middle = at.AimFrom(Me.transform.position);
        middle.y = Me.transform.position.y;
        for (float far = 5f; far <= 11f; far += 1.5f)
            for (int angle = 0; angle < 360; angle += 15)
            {
                if (!NavMesh.SamplePosition(middle + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * far, out var hit, 0.6f, NavMesh.AllAreas)) continue;
                Vector3 p = hit.position;
                if (Flat(p, Truck.transform.position) > Line.reach - 1.5f || Fire.RoomAt(p) != null || !Sees(p, at)) continue;
                if (!NavMesh.CalculatePath(here.position, p, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                var way = path.corners;
                float cost = 0f;
                bool hot = false;
                for (int i = 1; i < way.Length; i++)
                {
                    cost += Vector3.Distance(way[i - 1], way[i]);
                    // Nobody can pass a hot tank.
                    Vector3 step = way[i] - way[i - 1];
                    float t = Mathf.Clamp01(Vector3.Dot(at.transform.position - way[i - 1], step) / Mathf.Max(0.01f, step.sqrMagnitude));
                    hot |= at is HotTank && Flat(way[i - 1] + step * t, at.transform.position) < 3.6f;
                }
                if (hot) continue;
                if (then != null && !(Flat(p, then.AimFrom(p)) < Line.throwsTo - 1f && Sees(p, then))) cost += 30f;
                if (cost < least) { least = cost; best = p; }
            }
        if (least == float.MaxValue) crew.Say("nowhere to stand to " + at.Task);
        return best;
    }

    /// <summary>The nozzle in the player's hands, from the truck or back from the partner.</summary>
    IEnumerator TakeTheNozzle()
    {
        if (HandLine.InHand) yield break;
        if (Me.IsMounted) yield return crew.GetOut();
        if (Line.Held == HandLine.Hands.Partner) yield return crew.WalkTo(() => Land.partner.transform.position, 1.4f, "the partner", null, 20f);
        else yield return crew.WalkTo(() => Truck.RearPoint, 1.2f, "the back of the truck", null, 30f);
        yield return crew.Do("take the nozzle", () => HandLine.InHand, 6f);
    }

    /// <summary>Runs the hose there and hands it to the partner, who goes on to <paramref name="then"/> by himself.</summary>
    IEnumerator LeaveToThePartner(WetTarget at, WetTarget then)
    {
        yield return TakeTheNozzle();
        if (!HandLine.InHand) yield break;
        Vector3 place = PlaceFor(at, then);
        yield return crew.WalkTo(() => place, 0.4f, "where the hose reaches", null, 40f);
        yield return Until(() => Aim(at) < 6f, 4f);
        yield return crew.Do("give your partner the nozzle", () => Line.Held == HandLine.Hands.Partner, 8f);
        if (crew.Did) crew.Say("the partner has the nozzle, to " + at.Task);
        else yield return Wet(at, () => at.Cleared);
    }

    /// <summary>For whatever the plan did not get done: the player holds the nozzle until it is, and puts it down again.</summary>
    IEnumerator Wet(WetTarget at, Func<bool> done)
    {
        if (done() || Over) yield break;
        crew.Say("by hand: to " + at.Task);
        yield return TakeTheNozzle();
        if (!HandLine.InHand) yield break;
        Vector3 place = PlaceFor(at);
        yield return crew.WalkTo(() => place, 0.4f, "where the hose reaches", null, 40f);
        yield return Spray(at, done, at.name);
        // Aimed at something that still burns, the button would hand it over: away from it first.
        float turned = 0f;
        while (HandLine.InHand && !(Land.Action.text ?? "").Contains("release") && turned < 400f && !Over) { TouchInput.AddLook(Vector2.right * 20f); turned += 3.6f; yield return null; }
        yield return crew.Do("release the nozzle", () => !HandLine.InHand, 6f);
    }

    /// <summary>To the hydrant with the truck, the power cut, and from the cab the store and the fire.</summary>
    IEnumerator Water()
    {
        var park = GameObject.Find("Quake Places/Best_Parking").transform;
        yield return crew.GetIn(VehicleKind.FireTruck);
        yield return crew.DriveTo(() => park.position, 1.2f, "the hydrant", null, 90f);
        yield return CutThePower();
        yield return crew.Do("connect the hydrant", () => Truck.Hose.Connected, 8f);
        if (crew.Did) crew.Say("connected to the hydrant");
        var store = QuakeBot.Find<HeatingWall>("joan");
        yield return Spray(store, () => store.Cleared, "the store's wall is wet", 14f);
        yield return Spray(Fire.units[0], () => !Fire.units[0].Burning, "the middle unit is knocked down");
        yield return Moment("water");
        yield return crew.GetOut();
        // Not past the line before it is dead.
        yield return Until(() => QuakeBot.Find<DownedLine>("liza").Cleared, 12f);
        yield return Wet(Fire.units[0], () => !Fire.units[0].Burning);
        yield return Wet(store, () => store.Cleared);
        yield return LeaveToThePartner(QuakeBot.Find<HotTank>("celso"), Fire.units[0]);
    }

    IEnumerator CutThePower()
    {
        var zone = QuakeBot.Find<DownedLine>("liza").zone;
        if (!zone.IsLive || zone.CutRequested) yield break;
        yield return Until(() => Land.ZoneToCut != null, 2f);
        yield return crew.Tap(TouchAction.PowerCut);
        crew.Say(zone.CutRequested ? "the power company is called" : "could not call the power company: " + Land.PowerPrompt);
    }

    // ------------------------------------------------------------------ the ten

    /// <summary>Whoever only has to be freed, seen to and taken along.</summary>
    IEnumerator Take(string id)
    {
        if (!Waits(id)) yield break;
        // It may have flared up, or never have been cooled.
        if (Obstacle.Holding(id) is WetTarget wet)
        {
            yield return Until(() => !wet.Blocks, Line.Held == HandLine.Hands.Partner ? 12f : 0f);
            yield return Wet(wet, () => !wet.Blocks);
        }
        if (id == "ana" && Restless.For(id) != null)
        {
            yield return crew.WalkTo(() => Case(id).Middle, 1.6f, id, null, 30f);
            yield return crew.Do("stop Ana", () => Restless.For(id) == null);
            if (crew.Did) crew.Say("Ana is stopped: " + Land.Status);
        }
        if (id == "liza")
        {
            yield return CutThePower();
            yield return Until(() => Obstacle.Holding(id) == null, 14f);
        }
        if (Obstacle.Holding(id) is JammedDoor door)
        {
            yield return crew.WalkTo(() => door.StandAt, 1.3f, "the jammed door", null, 40f);
            yield return crew.Do("force the door", () => door.Cleared);
        }
        yield return crew.Lead(id);
    }

    /// <summary>Into the burnt home once: the boy out of his hiding place, and the man carried out on the way back.</summary>
    IEnumerator SearchTheMiddleUnit()
    {
        if (Fire.units[0].Burning) yield return Wet(Fire.units[0], () => !Fire.units[0].Burning);
        if (Waits("bimbo"))
        {
            var hiding = UnityEngine.Object.FindFirstObjectByType<HidingPlaces>();
            for (int i = 0; i < hiding.places.Length && !hiding.Found && !Over; i++)
            {
                int looked = hiding.Looked;
                yield return crew.WalkTo(() => hiding.places[i].position, 0.35f, "the " + hiding.names[i], null, 25f);
                yield return crew.Do("search the " + hiding.names[i], () => hiding.Looked > looked, 6f);
            }
            crew.Say(hiding.Found ? "Bimbo is found, place " + hiding.Looked : "Bimbo was not found");
            yield return Moment("inside");
            if (hiding.Found && !hiding.Cleared) yield return crew.Do("calm Bimbo", () => hiding.Cleared);
            if (hiding.Cleared) yield return crew.Lead("bimbo");
        }
        if (!Waits("rico") || Case("rico").Survivor.Treated) yield break;
        var rico = Case("rico");
        yield return crew.WalkTo(() => rico.Middle, 1.2f, "rico", null, 30f);
        yield return crew.CheckAndTag(rico);
        yield return crew.Do("Rico", () => Land.Burden == rico, 15f);
        if (Land.Burden != rico) yield break;
        yield return Moment("carry");
        // Out to the kerb: clear air, out of the lane, and not under the eaves.
        var row = Fire.units[0].transform;
        yield return crew.WalkTo(() => row.TransformPoint(new Vector3(0.2f, 0f, 1.9f)), 0.4f, "the street", null, 30f);
        yield return crew.Do("set Rico down", () => Land.Burden == null);
        if (!rico.Survivor.Treated) yield return crew.Do("treat Rico", () => rico.Survivor.Treated);
        crew.Say("Rico is out, " + (rico.Survivor.Treated ? "treated" : "not treated"));
    }

    // ------------------------------------------------------------------ to the hall

    /// <summary>The tanod gets the crowd out of the lane, and the volunteer takes everybody Green who is along.</summary>
    IEnumerator AskForHelp()
    {
        var crowd = UnityEngine.Object.FindFirstObjectByType<CrowdLine>();
        if (!crowd.Assigned)
        {
            yield return crew.WalkTo(() => crowd.tanod.transform.position, 1.5f, "the tanod", null, 25f);
            yield return crew.Do("assign the tanod", () => crowd.Assigned, 6f);
            if (crew.Did) crew.Say("the tanod has the crowd");
        }
        var helper = Helpers.All.Single();
        LandCase[] Green() => LandCase.All.Where(c => IsWithMe(c) && c.GoesTo == Triage.Green).ToArray();
        if (Green().Length == 0 || !helper.IsHere || helper.Now != Helpers.Job.None) { crew.Say("nobody to send, or no volunteer"); yield break; }
        yield return crew.WalkTo(() => helper.Middle, 1.6f, "the volunteer", null, 20f);
        // The old come slowly.
        yield return Until(() => Green().All(c => Flat(c.transform.position, helper.Middle) < 6f), 15f);
        yield return Moment("group");
        yield return crew.Do("assign the volunteer", () => helper.Now == Helpers.Job.Guide, 6f);
        crew.Say(crew.Did ? "the volunteer takes " + string.Join(", ", LandCase.All.Where(c => c.With == helper).Select(c => c.id)) : "the volunteer does not go: " + Land.Status);
    }

    /// <summary>Whoever is still along walks to the hall with the player, who waits until the last is waved in.</summary>
    IEnumerator WalkToTheHall()
    {
        string Along() => string.Join(", ", LandCase.All.Where(IsWithMe).Select(c => c.id));
        crew.Say("to the hall with " + (Along() == "" ? "nobody" : Along()));
        yield return crew.WalkTo(() => Hall.transform.position, 5f, "the hall", null, 90f);
        yield return Until(() => !LandCase.All.Any(IsWithMe), 60f);
        crew.Say("at the hall" + (Along() == "" ? "" : "; still on the way: " + Along()));
    }

    /// <summary>The long way round with the ambulance, for the two who cannot walk so far.</summary>
    IEnumerator AmbulanceRun()
    {
        var hurt = LandCase.All.Where(c => c.State == LandCase.Step.Waiting && c.NeedsAmbulance).OrderByDescending(c => c.id == "rico").Take(2).ToArray();
        if (hurt.Length == 0 || Over) yield break;
        yield return crew.GetIn(VehicleKind.Ambulance);
        yield return crew.DriveTo(() => hurt[0].Middle, 6f, hurt[0].id, null, 120f);
        crew.Say("the ambulance is at the row");
        yield return crew.GetOut();
        foreach (var c in hurt) yield return crew.Load(c.id);
        yield return Moment("ambulance");
        yield return crew.Deliver();
        yield return crew.GetOut();
    }

    /// <summary>The whole mission, in the order a crew that knows the street would take.</summary>
    public IEnumerator PlayMission()
    {
        yield return Moment("start");
        yield return Water();
        // The alley's far end first, while the partner cools the tank; then along the row from its middle, and round behind it.
        yield return Take("lyka");
        yield return Take("ana");
        yield return SearchTheMiddleUnit();
        foreach (var id in new[] { "liza", "pacing", "celso", "toto", "joan" }) yield return Take(id);
        yield return AskForHelp();
        yield return WalkToTheHall();
        yield return AmbulanceRun();

        // Whoever was missed, as a player would who reads the roster.
        var missed = LandCase.All.Where(c => c.State == LandCase.Step.Waiting || IsWithMe(c)).Select(c => c.id).ToArray();
        if (missed.Length > 0 && !Over)
        {
            crew.Say("once more for " + string.Join(", ", missed));
            if (Waits("bimbo") || Waits("rico")) yield return SearchTheMiddleUnit();
            foreach (var id in missed) if (Waits(id) && !Case(id).NeedsAmbulance && id != "bimbo") yield return Take(id);
            yield return WalkToTheHall();
            yield return AmbulanceRun();
        }
        yield return Until(() => Over, 60f);
        crew.Say("registered: " + RescueManager.Instance.Evacuated);
        foreach (var c in LandCase.All.OrderBy(c => c.Record.IsSafe ? c.Record.registeredAt : float.MaxValue))
            crew.Say(c.id.PadRight(7) + (c.Record.IsSafe ? "registered at " + c.Record.registeredAt.ToString("0") + " s" : "NOT registered: " + c.State));
        yield return Moment("report");
    }
}
