using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>The ten rescues of Fire Mission 1 one by one, the people who help, and what a missing item does. Buttons and the stick only, but starting close by.</summary>
public class FireRescueTests
{
    static readonly RescueItemId[] Full = { RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar };

    static FootRescuer Me => FootRescuer.Instance;
    static LandCase Case(string id) => QuakeBot.Case(id);
    static FireGround Fire => FireGround.Instance;
    static HandoverPoint Hall => HandoverPoint.For(Triage.Green);
    static string Log => "\n" + string.Join("\n", QuakeBot.Transcript.Skip(Mathf.Max(0, QuakeBot.Transcript.Count() - 12))) + "\nprompt: " + LandMission.Instance.Prompt(out _) + ", action: " + LandMission.Instance.Action.text;

    QuakeBot bot;

    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return FireMissionTests.LoadFire(Full);
        bot = new QuakeBot();
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        TouchInput.Reset();
        Time.timeScale = 1f;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    /// <summary>Nothing burns any more, everywhere; the smoke needs longer than that.</summary>
    static void PutAllOut() { foreach (var u in Fire.units) u.Douse(100f); foreach (var u in Fire.units) u.Douse(100f); }

    static Vector3 Centre(FireRoom r) { Vector3 p = r.area.center; p.y = 0f; return r.unit.transform.TransformPoint(p); }

    static IEnumerator Stand(Vector3 at)
    {
        if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) at = hit.position;
        Me.Teleport(at, 180f);
        yield return WaitSeconds(0.3f);
    }

    static Vector3 Front(int unit, float out_ = 1.8f) => Fire.units[unit].JobAt + Fire.units[unit].transform.forward * out_;

    /// <summary>Both at the hall, and in.</summary>
    IEnumerator BringToTheHall(string id)
    {
        var c = Case(id);
        Vector3 at = Hall.transform.position + Hall.transform.forward * 4f;
        Me.Teleport(at, 0f);
        c.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(at + Hall.transform.right * 1.2f);
        yield return WaitUntil(() => c.Record.IsSafe, 25f, id + " to be written down" + Log);
    }

    // ------------------------------------------------------------------ the ten

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Ana_runs_for_the_door_until_she_is_stopped_and_then_tells_where_Bimbo_is()
    {
        var ana = Case("ana");
        var restless = Restless.All.Single();
        Vector3 stood = ana.transform.position;
        yield return WaitUntil(() => restless.Dashes > 0, 16f, "her first dash");
        yield return WaitUntil(() => Vector3.Distance(ana.transform.position, stood) > 0.8f, 3f, "her to run");
        yield return WaitUntil(() => Vector3.Distance(ana.transform.position, stood) < 0.4f, 8f, "the heat to drive her back");
        yield return Stand(stood + Fire.units[0].transform.forward * 1.2f);
        yield return bot.Do("stop Ana", () => restless.Stopped);
        Assert.IsTrue(bot.Did, Log);
        StringAssert.Contains("back room", LandMission.Instance.Status);
        yield return bot.Lead("ana");
        Assert.AreEqual(LandCase.Step.Following, ana.State, Log);
        Assert.AreEqual(Triage.Green, ana.GoesTo);
        yield return BringToTheHall("ana");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Ana_does_not_run_for_Bimbo_once_he_is_out()
    {
        Case("bimbo").Survivor.TakeIntoCare();
        yield return null;
        yield return null;
        Assert.IsNull(Restless.For("ana"), "nothing keeps her from coming along");
        var restless = Restless.All.Single();
        Time.timeScale = 4f;
        yield return WaitSeconds(restless.every * 0.5f + 3f);
        Assert.AreEqual(0, restless.Dashes);
        restless.Stop();
        Assert.IsFalse((LandMission.Instance.Status ?? "").Contains(restless.tells), "she does not tell where he is any more");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Bimbo_is_only_found_by_looking_under_the_bed_and_comes_along_once_he_is_calm()
    {
        PutAllOut();
        var hiding = Object.FindFirstObjectByType<HidingPlaces>();
        var bimbo = Case("bimbo");
        yield return Stand(Centre(Fire.units[0].rooms[1]));
        yield return bot.WalkTo(() => Centre(Fire.units[0].rooms[2]), 0.5f, "the back room", null, 10f);
        yield return WaitSeconds(1f);
        Assert.IsFalse(bimbo.Survivor.Discovered, "nobody sees him by standing in the room");
        yield return bot.WalkTo(() => hiding.places[0].position, 0.3f, "the wardrobe", null, 10f);
        yield return bot.Do("search the wardrobe", () => hiding.Looked == 1);
        Assert.IsTrue(bot.Did, Log);
        Assert.IsFalse(hiding.Found);
        yield return bot.WalkTo(() => hiding.places[2].position, 0.3f, "the bed", null, 10f);
        yield return bot.Do("search the bed", () => hiding.Found);
        Assert.IsTrue(bot.Did, Log);
        Assert.IsTrue(bimbo.Survivor.Discovered);
        yield return bot.Do("calm Bimbo", () => hiding.Cleared);
        Assert.IsTrue(bot.Did, Log);
        yield return bot.Lead("bimbo");
        Assert.AreEqual(LandCase.Step.Following, bimbo.State, Log);
        yield return bot.WalkTo(() => Front(0, 3f), 0.5f, "the street", null, 20f);
        yield return WaitSeconds(2.5f);
        Debug.Log("[fire] bimbo at " + Fire.units[0].transform.InverseTransformPoint(bimbo.transform.position) + " me " + Fire.units[0].transform.InverseTransformPoint(Me.transform.position));
        Assert.Less(Vector3.Distance(bimbo.transform.position, Me.transform.position), 2f, "a child keeps hold of a hand");
        yield return BringToTheHall("bimbo");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Pacing_is_got_out_by_forcing_her_door_and_led_under_the_smoke()
    {
        var door = QuakeBot.Find<JammedDoor>("pacing");
        yield return Stand(door.StandAt + Fire.units[2].transform.forward * 0.4f);
        yield return bot.Do("force the door", () => door.Cleared);
        Assert.IsTrue(bot.Did, Log);
        yield return WaitSeconds(1f);
        yield return bot.Lead("pacing");
        Assert.AreEqual(LandCase.Step.Following, Case("pacing").State, Log);
        yield return bot.WalkTo(() => Front(2, 3f), 0.5f, "the street", null, 20f);
        yield return WaitUntil(() => Fire.RoomAt(Case("pacing").transform.position) == null, 10f, "her to come out" + Log);
        yield return BringToTheHall("pacing");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Toto_is_treated_and_led_and_a_volunteer_can_take_him()
    {
        var helper = Helpers.All.Single();
        Time.timeScale = 8f;
        yield return WaitUntil(() => helper.IsHere, 30f, "the volunteer to come at 100 s, it is " + RescueManager.Instance.Elapsed);
        Assert.Greater(RescueManager.Instance.Elapsed, 100f);
        Time.timeScale = 1f;
        yield return Stand(Case("toto").transform.position + Vector3.right);
        yield return bot.Lead("toto");
        Assert.IsTrue(Case("toto").Survivor.Treated);
        Assert.AreEqual(LandCase.Step.Following, Case("toto").State, Log);
        yield return bot.WalkTo(() => helper.Middle, 1.6f, "the volunteer", null, 20f);
        yield return WaitSeconds(1f);
        yield return bot.Do("assign the volunteer", () => helper.Now == Helpers.Job.Guide);
        Assert.IsTrue(bot.Did, Log);
        Assert.AreSame(helper, Case("toto").With);
        Time.timeScale = 3f;
        Case("pacing").Survivor.Discovered = false;         // seen in passing, perhaps
        yield return WaitUntil(() => Case("toto").Record.IsSafe, 90f, "him to be taken to the hall" + Log);
        yield return WaitUntil(() => (LandMission.Instance.Status ?? "").Contains("Nasaan si Lola Pacing?"), 3f, "a teenager to ask for his elder with respect, not " + LandMission.Instance.Status);
        Assert.IsTrue(LandMission.Instance.Decisions.helped.Any(h => h.StartsWith("The volunteer")));
        yield return WaitUntil(() => helper.Now == Helpers.Job.None, 5f, "the volunteer to be free again");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_volunteer_still_comes_when_a_vehicle_made_him_step_aside()
    {
        var helper = Helpers.All.Single();
        Time.timeScale = 8f;
        yield return WaitUntil(() => !helper.first.Arrived, 30f, "the volunteer to set off");
        Time.timeScale = 1f;
        yield return WaitSeconds(0.5f);
        Assert.IsFalse(helper.IsHere);
        helper.first.MakeWay(QuakeBot.Vehicle(VehicleKind.FireTruck).transform);
        Time.timeScale = 4f;
        yield return WaitUntil(() => helper.IsHere, 40f, "him to come");
        Assert.Less(Vector3.ProjectOnPlane(helper.first.transform.position - helper.standsAt.position, Vector3.up).magnitude, 1.1f, "he stopped where he stepped aside");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Rico_set_down_in_the_street_can_be_taken_on_when_his_home_flares_up_again()
    {
        var home = Fire.units[0];
        home.Douse(home.knockSeconds);
        Assert.IsTrue(home.Smouldering, "at " + home.Heat);
        var rico = Case("rico");
        yield return Stand(rico.transform.position + home.transform.right * -0.8f);
        yield return bot.CheckAndTag(rico);
        yield return bot.Do("carry Rico", () => rico.State == LandCase.Step.InArms);
        Assert.IsTrue(bot.Did, Log);
        yield return bot.WalkTo(() => Front(0, 4f), 0.5f, "the street", null, 25f);
        yield return bot.Do("set Rico down", () => LandMission.Instance.Burden == null);
        Assert.IsTrue(bot.Did, Log);
        home.Flare();
        Assert.IsTrue(home.Burning);
        Assert.IsNotNull(Obstacle.Holding("rico"), "his home burns again");
        Assert.IsNull(rico.HeldBy, "but he is not in it");
        var fetch = LandMission.JobsFor(VehicleKind.Ambulance, Me.transform.position).Single(j => j.text == "fetch Rico");
        Assert.IsNull(fetch.before, "and the ambulance need not wait for the fire truck");
        yield return bot.Do("treat", () => rico.Survivor.Treated);
        Assert.IsTrue(bot.Did, Log);
        yield return bot.Do("carry Rico", () => rico.State == LandCase.Step.InArms);
        Assert.IsTrue(bot.Did, Log);
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Rico_is_carried_out_treated_in_clear_air_and_loaded()
    {
        PutAllOut();
        var rico = Case("rico");
        Assert.AreEqual(Triage.Red, rico.Survivor.Triage);
        yield return Stand(rico.transform.position + Fire.units[0].transform.right * -0.8f);
        Vector3 lies = Fire.units[0].transform.InverseTransformPoint(rico.Middle);
        Assert.IsTrue(FireGround.IsSmoky(rico.Middle), "it still smokes where he lies, at " + lies + " in the row; the kitchen has " + Fire.units[0].rooms[1].smoke);
        yield return bot.CheckAndTag(rico);
        yield return bot.Do("carry Rico", () => rico.State == LandCase.Step.InArms);
        Assert.IsTrue(bot.Did, Log);
        yield return bot.WalkTo(() => Front(0, 4f), 0.5f, "the street", null, 25f);
        Assert.IsNull(Fire.Room, "outside with him" + Log);
        Assert.Less(Me.Speed, 1.75f, "a grown man weighs something");
        yield return bot.Do("set Rico down", () => LandMission.Instance.Burden == null);
        Assert.IsTrue(bot.Did, Log);
        yield return bot.Do("treat", () => rico.Survivor.Treated);
        Assert.IsTrue(bot.Did, Log);
        var ambulance = QuakeBot.Vehicle(VehicleKind.Ambulance);
        EarthquakeMissionTests.Put(ambulance, Me.transform.position + Fire.units[0].transform.right * 9f - Fire.units[0].transform.forward, Fire.units[0].transform.right);
        yield return WaitSeconds(0.3f);
        yield return bot.Load("rico");
        Assert.AreEqual(LandCase.Step.Loaded, rico.State, Log);
        yield return bot.GetIn(VehicleKind.Ambulance);
        EarthquakeMissionTests.Put(ambulance, Hall.transform.position + Hall.transform.forward * 5f, Hall.transform.right);
        yield return WaitSeconds(0.3f);
        yield return bot.Do("hand over Rico", () => rico.State != LandCase.Step.Loaded);
        yield return WaitUntil(() => rico.State == LandCase.Step.Safe, 40f, "the staff to carry him in" + Log);
        yield return WaitSeconds(0.5f);
        Assert.Less(Mathf.Abs(rico.Middle.y - Hall.inside.position.y), 0.4f, "he lies on the mat, not in the air");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Liza_is_led_out_after_the_power_is_cut()
    {
        var line = QuakeBot.Find<DownedLine>("liza");
        yield return Stand(Front(1, 4f));
        yield return bot.WalkTo(() => line.zone.transform.position, 2.2f, "the line", () => LandMission.Instance.Action.text != null && LandMission.Instance.Action.text.Contains("cut"), 6f);
        yield return bot.Tap(TouchAction.PowerCut);
        yield return WaitUntil(() => line.Cleared, 16f, "the power to be cut" + Log);
        yield return bot.Lead("liza");
        Assert.AreEqual(LandCase.Step.Following, Case("liza").State, Log);
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Celso_walks_out_by_the_back_once_his_tank_is_cool_and_rides_in_the_truck()
    {
        var tank = Object.FindFirstObjectByType<HotTank>();
        Assert.IsTrue(tank.Blocks);
        tank.Douse(100f);
        Assert.IsTrue(tank.Cleared);
        yield return Stand(tank.comeOutTo != null ? tank.comeOutTo.position : Fire.units[2].transform.TransformPoint(new Vector3(-4.4f, 0f, -11.6f)));
        yield return bot.Lead("celso");
        Assert.AreEqual(LandCase.Step.Following, Case("celso").State, Log);
        yield return bot.WalkTo(() => Fire.units[2].transform.TransformPoint(new Vector3(0f, 0f, -12f)), 0.5f, "the alley", null, 12f);
        yield return WaitUntil(() => Fire.RoomAt(Case("celso").transform.position) == null, 10f, "him to come out" + Log);
        Assert.IsFalse(Case("celso").NeedsAmbulance, "the truck will do");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Joan_comes_out_when_her_wall_is_wet_and_waits_when_it_burns()
    {
        var wall = QuakeBot.Find<HeatingWall>("joan");
        yield return WaitSeconds(0.5f);
        wall.Douse(100f);
        Assert.IsTrue(wall.Cleared);
        yield return WaitUntil(() => Vector3.Distance(Case("joan").transform.position, wall.comeOutTo.position) < 1f, 8f, "her to come out");
        yield return Stand(wall.comeOutTo.position + Vector3.right);
        yield return bot.Lead("joan");
        Assert.AreEqual(LandCase.Step.Following, Case("joan").State, Log);
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Jomar_once_registered_asks_for_Lyka_and_her_place_is_marked()
    {
        var jomar = Case("jomar");
        yield return Stand(jomar.transform.position + Vector3.right);
        yield return bot.SeeTo("jomar");
        Assert.AreEqual(Triage.Yellow, jomar.GoesTo);
        Assert.IsTrue(jomar.Survivor.Treated, Log);
        var ambulance = QuakeBot.Vehicle(VehicleKind.Ambulance);
        EarthquakeMissionTests.Put(ambulance, jomar.transform.position - Fire.units[0].transform.right * 9f - Fire.units[0].transform.forward * 1.5f, Fire.units[0].transform.right);
        yield return WaitSeconds(0.3f);
        yield return bot.Load("jomar");
        Assert.AreEqual(LandCase.Step.Loaded, jomar.State, Log);
        Assert.IsFalse(Case("lyka").AskedFor);
        // The way there is another test's; here it stands before the hall.
        yield return bot.GetIn(VehicleKind.Ambulance);
        EarthquakeMissionTests.Put(ambulance, Hall.transform.position + Hall.transform.forward * 5f, Hall.transform.right);
        yield return WaitSeconds(0.3f);
        yield return bot.Do("hand over Jomar", () => jomar.State != LandCase.Step.Loaded);
        yield return WaitUntil(() => jomar.Record.IsSafe, 20f, "him to be written down" + Log);
        yield return WaitUntil(() => Case("lyka").AskedFor, 2f, "him to ask for his sister");
        StringAssert.Contains("Nasaan si Lyka", LandMission.Instance.Status);
        yield return bot.GetOut();
        yield return Stand(Case("lyka").transform.position + Vector3.right);
        yield return bot.Lead("lyka");
        Assert.AreEqual(LandCase.Step.Following, Case("lyka").State, Log);
    }

    // ------------------------------------------------------------------ the pack

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator Each_item_left_behind_locks_out_exactly_those_whose_row_names_it()
    {
        foreach (var left in Full)
        {
            yield return FireMissionTests.LoadFire(Full.Where(i => i != left).Append(RescueItemId.Flashlight).ToArray());
            PutAllOut();
            foreach (var o in Object.FindObjectsByType<HotTank>(FindObjectsSortMode.None)) o.Douse(100f);
            foreach (var o in Object.FindObjectsByType<HeatingWall>(FindObjectsSortMode.None)) o.Douse(100f);
            if (left != RescueItemId.Crowbar) QuakeBot.Find<JammedDoor>("pacing").SendMessage("Clear");
            if (left != RescueItemId.Radio) QuakeBot.Find<DownedLine>("liza").SendMessage("Clear");
            QuakeBot.Find<HidingPlaces>("bimbo").SendMessage("Calm");
            foreach (var r in Restless.All) r.Stop();
            yield return WaitSeconds(0.3f);
            foreach (var c in LandCase.All)
            {
                var needs = c.Survivor.needs;
                bool locked = left == RescueItemId.Mask && (needs & Need.Mask) != 0 || left == RescueItemId.Radio && (needs & Need.Radio) != 0
                    || left == RescueItemId.Crowbar && (needs & Need.Crowbar) != 0 || left == RescueItemId.FirstAid && (needs & Need.FirstAid) != 0;
                typeof(LandCase).GetProperty("Assessed").SetValue(c, true);
                Me.Teleport(c.Middle, 0f);
                bool offered = c.Offer(Me, out var a);
                Assert.AreEqual(!locked, offered && !a.blocked, "without " + left + ", " + c.id + " says: " + a.text);
            }
        }
    }

    // ------------------------------------------------------------------ the crowd, and what falls

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator The_crowd_drifts_into_the_road_steps_aside_for_the_truck_and_the_tanod_holds_it_back()
    {
        var crowd = Object.FindFirstObjectByType<CrowdLine>();
        bool InTheRoad(Neighbour n) => crowd.drift.Any(d => Vector3.Distance(d.position, n.transform.position) < 1.2f);
        Time.timeScale = 8f;
        yield return WaitUntil(() => crowd.crowd.Count(InTheRoad) >= 3, 40f, "the crowd to press into the road");
        Assert.Greater(RescueManager.Instance.Elapsed, 90f);
        Time.timeScale = 1f;
        // The truck comes: they are out of its way within 6 s.
        var truck = QuakeBot.Vehicle(VehicleKind.FireTruck);
        Vector3 middle = Vector3.zero;
        foreach (var d in crowd.drift) middle += d.position / crowd.drift.Length;
        EarthquakeMissionTests.Put(truck, middle + Fire.units[0].transform.right * 9f, -Fire.units[0].transform.right);
        Me.Teleport(truck.ExitPoint(1), 0f);
        yield return bot.GetIn(VehicleKind.FireTruck);
        TouchInput.Stick = Vector2.up;
        float t = 0f;
        Vector3 from = truck.transform.position;
        while (t < 8f && Vector3.Distance(from, truck.transform.position) < 16f) { t += Time.deltaTime; yield return null; }
        TouchInput.Stick = Vector2.zero;
        Assert.Less(t, 8f, "the crowd blocked the truck");
        yield return bot.GetOut();
        yield return bot.WalkTo(() => crowd.tanod.transform.position, 1.5f, "the tanod", null, 25f);
        yield return bot.Do("assign the tanod", () => crowd.Assigned);
        Assert.IsTrue(bot.Did, Log);
        Assert.IsTrue(crowd.rope.activeSelf);
        Assert.IsFalse(crowd.tanod.Beckons, "he has what he waved for");
        Assert.IsTrue(Restless.All.All(r => r.Held));
        Time.timeScale = 4f;
        yield return WaitUntil(() => crowd.crowd.Select((n, i) => Vector3.Distance(n.transform.position, crowd.back[i].position)).All(d => d < 1.6f), 40f, "all of them behind the rope");
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Pieces_fall_with_a_warning_near_the_fire_and_no_more_once_it_is_out()
    {
        var loose = Object.FindFirstObjectByType<LooseDebris>();
        yield return Stand(Front(0, 0.6f));
        var over = loose.transform.Cast<Transform>().OrderBy(s => Vector3.ProjectOnPlane(s.position - Me.transform.position, Vector3.up).magnitude).First();
        Me.Teleport(new Vector3(over.position.x, Me.transform.position.y, over.position.z), 0f);
        loose.Warn(over);
        yield return WaitSeconds(0.8f);
        Assert.AreEqual(0, loose.Dropped, "a second's warning first");
        yield return WaitUntil(() => loose.Dropped == 1, 1f, "it to fall");
        yield return WaitUntil(() => LandMission.Instance.DebrisHits == 1, 2f, "whoever stays under it to be hit");
        StringAssert.Contains("falling debris", LandMission.Instance.Status.ToLowerInvariant());
        foreach (var u in Fire.units) u.Douse(100f);
        Assert.AreEqual(1, RescueManager.Instance.Safety().DebrisHits);
    }
}
