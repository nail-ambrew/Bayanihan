using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>Fire Mission 1 in its own scene: what is there and what is not, the row, the fire and the water, and each kind of rescue.</summary>
public class FireMissionTests
{
    static FootRescuer Me => FootRescuer.Instance;
    static LandCase Case(string id) => QuakeBot.Case(id);

    [UnitySetUp]
    public IEnumerator Load() => LoadFire(RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar);

    /// <summary>The mission's scene with this pack, a moment after it has started.</summary>
    public static IEnumerator LoadFire(params RescueItemId[] pack)
    {
        Application.runInBackground = true;
        Time.timeScale = 1f;
        TouchInput.Reset();
        MapChoice.Select(MapChoice.FireId);
        LoadoutState.Set(pack);
        yield return SceneManager.LoadSceneAsync(MapChoice.FireScene, LoadSceneMode.Single);
        yield return null;
        yield return WaitSeconds(0.4f);
    }

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        TouchInput.Reset();
        GameSettings.ReduceMotion = false;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    [UnityTest]
    public IEnumerator Nothing_of_the_flood_or_the_earthquake_is_left()
    {
        Assert.IsNull(Object.FindFirstObjectByType<SimpleBoat>());
        Assert.IsNull(Object.FindFirstObjectByType<PlayerRescuer>());
        Assert.IsNull(WaterSurface.Instance);
        Assert.IsNull(Object.FindFirstObjectByType<TyphoonWeather>());
        Assert.IsNull(QuakeAtmosphere.Instance);
        Assert.IsNotNull(FireAtmosphere.Instance);
        Assert.IsEmpty(Object.FindObjectsByType<Buoyancy>(FindObjectsSortMode.None));
        Assert.AreEqual(10, RescueManager.Instance.TotalSurvivors);
        CollectionAssert.AreEquivalent(new[] { VehicleKind.FireTruck, VehicleKind.Ambulance }, RescueVehicle.All.Select(v => v.kind), "no tractor here");
        EarthquakeMissionTests.EverythingHasAShape();
        yield return WaitSeconds(0.5f);
        Assert.IsFalse(Aftershock.CoverTime);
        Assert.IsFalse(Aftershock.Shaking);
    }

    [UnityTest]
    public IEnumerator Everybody_and_the_hall_are_joined_on_foot_by_the_short_cut()
    {
        var goals = HandoverPoint.All.Select(h => (h.shortName, h.transform.position))
            .Concat(LandCase.All.Where(c => c.id != "joan" || Obstacle.Holding(c.id) != null).Select(c => (c.id, Obstacle.Holding(c.id) is Obstacle o && o.comeOutTo != null ? o.comeOutTo.position : c.transform.position)));
        NavMesh.SamplePosition(Me.transform.position, out var from, 2f, NavMesh.AllAreas);
        foreach (var (name, at) in goals)
        {
            Assert.IsTrue(NavMesh.SamplePosition(at, out var to, name == "bimbo" ? 2f : 1.2f, NavMesh.AllAreas), "nowhere to stand at " + name + " " + at);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, Way(from.position, to.position).status, "no way on foot to " + name + " " + at);
        }
        // A walker takes the 80 m short cut, not the 285 m of the road.
        var hall = HandoverPoint.For(Triage.Green);
        Assert.AreSame(hall, HandoverPoint.For(Triage.Red), "one place for every tag");
        NavMesh.SamplePosition(Case("jomar").transform.position, out var row, 2f, NavMesh.AllAreas);
        NavMesh.SamplePosition(hall.transform.position, out var there, 2f, NavMesh.AllAreas);
        var corners = Way(row.position, there.position).corners;
        Assert.Less(Enumerable.Range(1, corners.Length - 1).Sum(i => Vector3.Distance(corners[i - 1], corners[i])), 125f, "from the row to the hall");
        yield break;
    }

    [UnityTest]
    [Timeout(400000)]
    public IEnumerator Both_vehicles_drive_the_whole_of_their_ways()
    {
        var bot = new QuakeBot { onLog = l => Debug.Log("[fire] " + l) };
        Vector3 row = Fire.units[0].JobAt, hall = HandoverPoint.For(Triage.Red).transform.position, hydrant = LandMission.Instance.hydrant.position;
        // The truck from the station to the hydrant, the ambulance from the hall to the row and back.
        foreach (var (kind, to, near) in new[] { (VehicleKind.FireTruck, hydrant, 7f), (VehicleKind.Ambulance, row, 10f), (VehicleKind.Ambulance, hall, 12f) })
        {
            if (!Me.IsMounted) Me.Teleport(QuakeBot.Vehicle(kind).ExitPoint(1), 0f);
            yield return bot.GetIn(kind);
            yield return bot.DriveTo(() => to, near, kind.ToString());
            Assert.Less(Vector3.ProjectOnPlane(Me.Vehicle.transform.position - to, Vector3.up).magnitude, near + 0.5f, kind + " did not get there\n" + string.Join("\n", QuakeBot.Transcript));
            if (kind == VehicleKind.FireTruck) yield return bot.GetOut();
        }
    }

    // ------------------------------------------------------------------ the row

    static FireGround Fire => FireGround.Instance;

    /// <summary>Nothing burns any more, everywhere.</summary>
    static void PutAllOut() { foreach (var u in Fire.units) u.Douse(100f); foreach (var u in Fire.units) u.Douse(100f); }

    static Vector3 Centre(FireRoom r) { Vector3 p = r.area.center; p.y = 0f; return r.unit.transform.TransformPoint(p); }

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator Every_room_and_the_alley_can_be_walked_and_the_camera_stays_out_of_the_walls()
    {
        PutAllOut();
        foreach (var o in Object.FindObjectsByType<JammedDoor>(FindObjectsSortMode.None)) Invoke(o, "Force");
        Object.FindFirstObjectByType<HotTank>().Douse(100f);
        yield return WaitSeconds(0.5f);
        var bot = new QuakeBot { onLog = l => Debug.Log("[fire] " + l) };
        Me.Teleport(Fire.units[0].JobAt, 180f);
        var cam = Camera.main;
        int frames = 0, seen = 0;
        string where = null;
        bool on = true;
        IEnumerator Watch()
        {
            while (on)
            {
                yield return null;
                TouchInput.AddLook(new Vector2(Mathf.Sin(Time.time * 0.9f) * 9f, 0f));
                frames++;
                Vector3 eye = cam.transform.position;
                if (Fire.Room != null) seen++;
                // Their own body does not count: it is not drawn while the camera is squeezed up to it.
                if (where == null && Physics.OverlapSphere(eye, 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).FirstOrDefault(c => !c.transform.IsChildOf(Me.transform)) is Collider c) where = c.name + " under " + c.transform.parent?.name + " (" + c.GetType().Name + ", layer " + c.gameObject.layer + ", " + c.bounds + ") looking " + cam.transform.forward + " at " + Fire.transform.InverseTransformPoint(eye) + ", " + Fire.units[0].transform.InverseTransformPoint(eye) + " in the row, while they stand at " + Fire.units[0].transform.InverseTransformPoint(Me.transform.position);
            }
        }
        Me.StartCoroutine(Watch());
        foreach (var unit in Fire.units)
            foreach (var r in unit.rooms)
            {
                yield return bot.WalkTo(() => Centre(r), 0.5f, unit.title + ", " + r.name, null, 25f);
                Assert.AreSame(r, Fire.Room, unit.title + ", " + r.name + " was not reached\n" + string.Join("\n", QuakeBot.Transcript));
            }
        // And out again by the alley, to its far end.
        yield return bot.WalkTo(() => Case("lyka").transform.position, 2f, "the alley's far end", null, 25f);
        Assert.Less((Me.transform.position - Case("lyka").transform.position).magnitude, 3f, "the alley");
        on = false;
        Assert.IsNull(where, "the camera was in something solid");
        Assert.Greater(seen, 60);
    }

    // ------------------------------------------------------------------ fire and water

    static RescueVehicle Truck => QuakeBot.Vehicle(VehicleKind.FireTruck);
    static HandLine Line => HandLine.Instance;

    /// <summary>The truck parked where the mission wants it, beside the hydrant, and the player at its back.</summary>
    static IEnumerator Park()
    {
        var at = GameObject.Find("Quake Places/Best_Parking").transform;
        EarthquakeMissionTests.Put(Truck, at.position, at.forward);
        yield return WaitSeconds(0.3f);
        Me.Teleport(Truck.RearPoint, 0f);
        yield return WaitSeconds(0.3f);
    }

    /// <summary>Turns the camera to a place.</summary>
    static void LookAt(Vector3 at)
    {
        Vector3 to = at - Me.EyePoint;
        Me.Teleport(Me.transform.position, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
    }

    static IEnumerator TakeTheNozzle(QuakeBot bot)
    {
        yield return bot.Do("take the nozzle", () => HandLine.InHand);
        Assert.IsTrue(HandLine.InHand, string.Join("\n", QuakeBot.Transcript));
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator The_hand_line_knocks_the_fire_down_and_the_partner_keeps_it_down()
    {
        var bot = new QuakeBot();
        var unit = Fire.units[0];
        yield return Park();
        yield return TakeTheNozzle(bot);
        Assert.IsTrue(Truck.Tied, "the truck stays while the hose is out");
        yield return bot.WalkTo(() => unit.JobAt + unit.transform.forward * 1.6f, 0.4f, "the middle door");
        LookAt(unit.JobAt);
        float water = Truck.Hose.Water01;
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => !unit.Burning, 12f, "the fire to be knocked down, it is at " + unit.Heat);
        TouchInput.Release(TouchAction.Throw);
        Assert.Less(Truck.Hose.Water01, water, "it drinks from the truck's tank");
        Assert.IsTrue(unit.Smouldering);
        // Somebody who needs both hands comes first, and Ana runs about here.
        Case("ana").transform.position += unit.transform.right * 6f + unit.transform.forward * 3f;
        yield return bot.Do("give your partner the nozzle", () => Line.Held == HandLine.Hands.Partner);
        Assert.IsTrue(bot.Did, LandMission.Instance.Action.text + ", looks at " + unit.JobAt + " from " + Me.transform.position + ", the partner " + Vector3.Distance(Me.transform.position, Object.FindFirstObjectByType<Partner>().transform.position) + " m off\n" + string.Join("\n", QuakeBot.Transcript));
        float heat = unit.Heat;
        yield return WaitSeconds(3f);
        Assert.IsTrue(Line.IsSpraying, "the partner sprays");
        Assert.Less(unit.Heat, heat);
        // In through the doorway that burned a moment ago.
        yield return bot.WalkTo(() => Centre(unit.rooms[0]), 0.6f, "the sala", null, 15f);
        Assert.AreSame(unit.rooms[0], Fire.Room);
        Assert.IsTrue(Me.Crouches, "bent low under the smoke");
        Assert.Less(Camera.main.transform.position.y - Me.transform.position.y, 1.2f, "and the camera under it");
        // Too far off for one hose: the partner comes along.
        Me.Teleport(HandoverPoint.For(Triage.Green).transform.position, 0f);
        yield return WaitSeconds(0.5f);
        Assert.AreEqual(HandLine.Hands.Nobody, Line.Held);
        Assert.IsFalse(Truck.Tied);
    }

    [UnityTest]
    [Timeout(200000)]
    public IEnumerator Left_alone_it_spreads_every_150_seconds_and_water_winds_that_back()
    {
        Time.timeScale = 12f;
        yield return WaitUntil(() => RescueManager.Instance.Elapsed > 142f, 20f, "142 s");
        Assert.IsTrue(Fire.units[1].Threatened, "a warning before it catches");
        Assert.IsFalse(Fire.units[1].Caught);
        yield return WaitUntil(() => Fire.units[1].Caught, 3f, "the east unit to catch");
        Assert.AreEqual(150f, RescueManager.Instance.Elapsed, 3f);
        yield return WaitUntil(() => Fire.units[2].Caught, 20f, "the west unit to catch");
        Assert.AreEqual(300f, RescueManager.Instance.Elapsed, 5f);
        Time.timeScale = 1f;
        float clock = Fire.SpreadClock = 60f;
        Fire.units[0].Douse(1f);
        Assert.Less(Fire.SpreadClock, clock - 3f, "water buys time");
    }

    [UnityTest]
    public IEnumerator A_knocked_down_fire_flares_up_after_45_seconds_and_a_dead_one_does_not()
    {
        var unit = Fire.units[0];
        unit.Douse(unit.knockSeconds);
        Assert.IsTrue(unit.Smouldering, "at " + unit.Heat);
        Time.timeScale = 10f;
        yield return WaitSeconds(38f);
        Assert.IsFalse(unit.Burning);
        yield return WaitUntil(() => unit.Burning, 4f, "it to flare up");
        unit.Douse(200f);
        unit.Douse(200f);
        Assert.AreEqual(0f, unit.Heat);
        yield return WaitSeconds(80f);
        Assert.AreEqual(0f, unit.Heat, "out is out");
    }

    [UnityTest]
    public IEnumerator A_roof_stays_up_if_the_home_is_doused_after_the_warning()
    {
        var unit = Fire.units[1];
        foreach (var c in LandCase.All) c.transform.position += unit.transform.forward * 30f;
        Assert.IsTrue(Fire.IsEmpty(unit));
        unit.lostAfter = 0.1f;
        unit.Ignite(1f);
        yield return WaitUntil(() => (LandMission.Instance.Status ?? "").Contains("The roof of the " + unit.title), 5f, "the warning");
        unit.Douse(100f);
        unit.Douse(100f);
        Assert.IsFalse(unit.Burning);
        yield return WaitSeconds(4.5f);
        Assert.IsFalse(unit.Lost, "it was put out in time");
    }

    [UnityTest]
    public IEnumerator Water_on_the_live_line_shocks_until_the_power_is_cut()
    {
        var bot = new QuakeBot();
        yield return Park();
        yield return TakeTheNozzle(bot);
        var line = Object.FindFirstObjectByType<LiveWireZone>();
        Me.Teleport(line.transform.position + Fire.units[0].transform.forward * 5f, 0f);
        LookAt(line.transform.position);
        TouchInput.Press(TouchAction.Throw);
        for (float t = 0f; t < 3f && LandMission.Instance.Shocks == 0; t += Time.deltaTime) yield return null;
        Assert.AreEqual(1, LandMission.Instance.Shocks, "a shock: the line at " + line.transform.position + ", they at " + Me.transform.position + " looking " + Me.LookDirection + ", water at " + Line.WaterAt + ", spraying " + Line.IsSpraying + ", at " + Line.Target);
        TouchInput.Release(TouchAction.Throw);
        Assert.IsNotNull(Obstacle.Holding("liza"));
        yield return WaitSeconds(1.5f);
        Assert.IsTrue(LandMission.Instance.TryRequestCut());
        yield return WaitUntil(() => !line.IsLive, 12f, "the power to be cut");
        yield return WaitSeconds(0.3f);
        Assert.IsNull(Obstacle.Holding("liza"));
        int shocks = LandMission.Instance.Shocks;
        TouchInput.Press(TouchAction.Throw);
        yield return WaitSeconds(1f);
        TouchInput.Release(TouchAction.Throw);
        Assert.AreEqual(shocks, LandMission.Instance.Shocks);
    }

    [UnityTest]
    public IEnumerator The_hydrant_is_connected_by_hand_and_lost_by_driving_off()
    {
        var bot = new QuakeBot();
        yield return Park();
        yield return bot.GetIn(VehicleKind.FireTruck);
        Assert.IsFalse(Truck.Hose.Connected);
        yield return bot.Do("connect the hydrant", () => Truck.Hose.Connected, 6f);
        Assert.IsTrue(Truck.Hose.Connected, "connected; it says " + LandMission.Instance.MainAction + ", " + Truck.DistanceTo(LandMission.Instance.hydrant.position) + " m off");
        // The cannon, from the cab, and the water does not run out.
        LookAtFromCab(Fire.units[0].JobAt);
        TouchInput.Press(TouchAction.Throw);
        yield return WaitSeconds(1.5f);
        Assert.IsTrue(Truck.Hose.IsSpraying, "the cannon sprays at " + Truck.Hose.Fire + "; water at " + Fire.units[0].transform.InverseTransformPoint(Truck.Hose.WaterAt) + " from " + Fire.units[0].transform.InverseTransformPoint(Truck.Hose.tip.position) + ", the line at " + Fire.units[0].transform.InverseTransformPoint(LiveWireZone.All[0].transform.position) + ", shocks " + LandMission.Instance.Shocks);
        Assert.AreEqual(1f, Truck.Hose.Water01, 0.01f);
        // Driving, it does not spray, and it pulls the hydrant's hose off.
        TouchInput.Stick = Vector2.up;
        yield return WaitUntil(() => Truck.Speed > 1.5f, 5f, "it to drive");
        yield return WaitSeconds(0.2f);
        Assert.IsFalse(Truck.Hose.IsSpraying, "no spraying while driving");
        yield return WaitUntil(() => !Truck.Hose.Connected, 5f, "the hydrant to come off");
        TouchInput.ReleaseAll();
    }

    static void LookAtFromCab(Vector3 at)
    {
        Vector3 to = at - Truck.transform.position;
        typeof(FootRescuer).GetField("camYaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(Me, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_hose_ends_25_metres_from_the_truck()
    {
        var bot = new QuakeBot();
        yield return Park();
        yield return TakeTheNozzle(bot);
        Vector3 far = Truck.transform.position + Truck.transform.forward * 32f;
        yield return bot.WalkTo(() => far, 0.5f, "as far as it goes", null, 16f);
        float away = Vector3.ProjectOnPlane(Me.transform.position - Truck.transform.position, Vector3.up).magnitude;
        Assert.Less(away, 26f);
        Assert.Greater(away, 23.5f);
        LookAt(Me.transform.position + Truck.transform.forward);        // away from anything that burns
        yield return null;
        yield return bot.Do("release the nozzle", () => !HandLine.InHand);
        Assert.IsTrue(bot.Did, "it can always be put down");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Without_a_Maskara_the_smoke_turns_the_player_back()
    {
        yield return LoadFire(RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Crowbar);
        var bot = new QuakeBot();
        var unit = Fire.units[0];
        unit.Douse(unit.knockSeconds);
        Me.Teleport(unit.JobAt, 180f);
        yield return WaitSeconds(0.3f);
        yield return bot.WalkTo(() => Centre(unit.rooms[1]), 0.6f, "the kitchen", () => Me.WalksBackTo.HasValue, 12f);
        StringAssert.Contains("Maskara", LandMission.Instance.Prompt(out _) + LandMission.Instance.Status);
        for (float t = 0f; t < 8f && Fire.Room != null; t += Time.deltaTime) yield return null;
        Assert.IsNull(Fire.Room, "outside again; at " + unit.transform.InverseTransformPoint(Me.transform.position) + " going to " + (Me.WalksBackTo.HasValue ? unit.transform.InverseTransformPoint(Me.WalksBackTo.Value) : Vector3.zero) + " at " + Me.Speed + " m/s, stick " + InputHelper.Move() + ", stumbling " + Me.IsStumbling + ", turned back " + Fire.TurnedBack);
        Assert.AreEqual(1, Fire.TurnedBack);
    }

    [UnityTest]
    public IEnumerator A_burning_doorway_keeps_people_out_but_never_in()
    {
        var bot = new QuakeBot();
        var unit = Fire.units[0];
        Me.Teleport(unit.JobAt + unit.transform.forward, 180f);
        yield return WaitSeconds(0.3f);
        yield return bot.WalkTo(() => Centre(unit.rooms[0]), 0.6f, "the sala", null, 4f);
        Assert.IsNull(Fire.Room, "nobody walks into the flames");
        // Inside when it flares up: the embers part.
        unit.Douse(unit.knockSeconds);
        yield return null;
        Me.Teleport(Centre(unit.rooms[2]), 0f);
        yield return WaitSeconds(0.2f);
        unit.Flare();
        yield return bot.WalkTo(() => unit.JobAt + unit.transform.forward * 1.5f, 0.6f, "the street", null, 20f);
        Assert.IsNull(Fire.Room, "out again through the fire");
    }

    static NavMeshPath Way(Vector3 from, Vector3 to)
    {
        var path = new NavMeshPath();
        NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path);
        return path;
    }
}
