using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>Earthquake Mission 1 in its own scene: what is there and what is not, on foot, the vehicles, each kind of rescue, and the aftershock.</summary>
public class EarthquakeMissionTests
{
    static FootRescuer Me => FootRescuer.Instance;
    static LandMission Land => LandMission.Instance;
    static LandCase Case(string id) => QuakeBot.Case(id);
    static RescueVehicle Ambulance => LandMission.Vehicle(VehicleKind.Ambulance);
    static RescueVehicle Truck => LandMission.Vehicle(VehicleKind.FireTruck);
    static RescueVehicle Tractor => LandMission.Vehicle(VehicleKind.Tractor);

    internal static float ShakesAt => MissionDefinition.Current.aftershockAt;

    [UnitySetUp]
    public IEnumerator Load() => LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);

    /// <summary>The mission's scene with this pack, a moment after it has started.</summary>
    public static IEnumerator LoadQuake(params RescueItemId[] pack)
    {
        Application.runInBackground = true;
        Time.timeScale = 1f;
        TouchInput.Reset();
        MapChoice.Select(MapChoice.QuakeId);
        LoadoutState.Set(pack);
        yield return SceneManager.LoadSceneAsync(MapChoice.QuakeScene, LoadSceneMode.Single);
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

    // ------------------------------------------------------------------ the scene

    [UnityTest]
    public IEnumerator Nothing_of_the_flood_is_left()
    {
        Assert.IsNull(Object.FindFirstObjectByType<SimpleBoat>());
        Assert.IsNull(Object.FindFirstObjectByType<PlayerRescuer>());
        Assert.IsNull(WaterSurface.Instance);
        Assert.IsNull(FloodCurrent.Instance);
        Assert.IsNull(Object.FindFirstObjectByType<TyphoonWeather>());
        Assert.IsNull(Object.FindFirstObjectByType<EvacuationCenter>());
        Assert.IsEmpty(Object.FindObjectsByType<Buoyancy>(FindObjectsSortMode.None));
        Assert.IsEmpty(Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader.name == "Bayanihan/FloodWater").Select(r => r.name).ToArray());
        Assert.AreEqual(10, RescueManager.Instance.TotalSurvivors);
        Assert.AreEqual(3, RescueVehicle.All.Count);
        EverythingHasAShape();
        yield break;
    }

    /// <summary>A prop whose mesh file was written over is in the scene and cannot be seen.</summary>
    public static void EverythingHasAShape() => Assert.IsEmpty(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
        .Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh == null && r.GetComponent<TMPro.TMP_Text>() == null)
        .Select(r => r.transform.parent + "/" + r.name).ToArray(), "drawn, but without a shape");

    [UnityTest]
    public IEnumerator Every_resident_the_station_the_school_and_the_exit_are_joined_on_foot()
    {
        var goals = HandoverPoint.All.Select(h => (h.shortName, h.transform.position))
            .Concat(LandCase.All.Where(c => c.Carrier == null).Select(c => (c.id, Obstacle.Holding(c.id) is Obstacle o && o.comeOutTo != null ? o.comeOutTo.position : c.transform.position)));
        foreach (var (name, at) in goals)
        {
            Assert.IsTrue(NavMesh.SamplePosition(at, out var to, 2.5f, NavMesh.AllAreas), "nowhere to stand at " + name + " " + at);
            NavMesh.SamplePosition(Me.transform.position, out var from, 2f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "no way on foot to " + name + " " + at);
        }
        yield break;
    }

    // ------------------------------------------------------------------ on foot

    [UnityTest]
    [Timeout(400000)]
    public IEnumerator The_whole_route_can_be_run()
    {
        var bot = new QuakeBot { onLog = l => Debug.Log("[quake] " + l) };
        foreach (var id in new[] { "rosing", "nida", "tonyo", "ben", "mila", "dodong" })
        {
            Vector3 at = Obstacle.Holding(id) is Obstacle o && o.comeOutTo != null ? o.comeOutTo.position : Case(id).transform.position;
            yield return bot.WalkTo(() => at, 2.6f, id, null, 100f);
            Assert.Less(Vector3.ProjectOnPlane(Me.transform.position - at, Vector3.up).magnitude, 2.7f, "did not get to " + id);
        }
        Assert.AreEqual(0, QuakeBot.Transcript.Count(l => l.Contains("stuck")), string.Join("\n", QuakeBot.Transcript));
    }

    [UnityTest]
    public IEnumerator A_full_push_runs_and_a_half_push_walks()
    {
        TouchInput.Stick = new Vector2(0f, 1f);
        yield return WaitSeconds(1f);
        Assert.AreEqual(4.5f, Me.Speed, 0.3f);
        TouchInput.Stick = new Vector2(0f, 0.5f);
        yield return WaitSeconds(1f);
        Assert.Less(Me.Speed, 2.05f);
        Assert.Greater(Me.Speed, 0.8f);
    }

    /// <summary>The ways out of fallen houses, as they were measured: the last point is in the open. Rubble up to 0.41 m high lies across them.</summary>
    static readonly (Vector3 from, Vector2[] way)[] Ruins =
    {
        (new Vector3(134f, -0.1f, -227.4f), new[] { new Vector2(132.8f, -226.1f), new Vector2(133f, -225.5f), new Vector2(131.2f, -223.7f) }),
        (new Vector3(102.6f, 0.4f, -249.5f), new[] { new Vector2(101.4f, -248.1f), new Vector2(101.6f, -247.1f), new Vector2(101.6f, -245.1f) }),
        (new Vector3(170.1f, -0.7f, -181.1f), new[] { new Vector2(171.4f, -182.5f), new Vector2(171.2f, -183.7f), new Vector2(171.2f, -185.5f) }),
        (new Vector3(217.7f, -0.7f, -159.1f), new[] { new Vector2(216.2f, -158.1f), new Vector2(216.4f, -157.3f), new Vector2(214.6f, -155.7f) }),
        (new Vector3(265.14f, -0.37f, -78.52f), new[] { new Vector2(266.4f, -78.6f), new Vector2(268f, -78.9f), new Vector2(269.6f, -79.3f) }),
    };

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator Whoever_gets_into_a_fallen_house_can_walk_out_again()
    {
        var stuck = new List<string>();
        foreach (var (from, way) in Ruins)
        {
            float Away() => Vector3.ProjectOnPlane(Me.transform.position - from, Vector3.up).magnitude;
            Me.Teleport(from + Vector3.up * 0.05f, 0f);
            yield return WaitSeconds(0.3f);
            string got = "";
            foreach (var to in way)
            {
                yield return Push(new Vector3(to.x, 0f, to.y), 3f);
                got += " " + Me.transform.position.ToString("F2");
            }
            // Not that way: then any other.
            for (int i = 0; i < 12 && Away() < 3.5f; i++)
            {
                Me.Teleport(from + Vector3.up * 0.05f, 0f);
                yield return Push(from + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 6f, 2f);
            }
            if (Away() < 3.5f) stuck.Add(from + ", the way out ended at" + got);
        }
        TouchInput.Stick = Vector2.zero;
        Assert.IsEmpty(stuck, string.Join("\n", stuck));
    }

    /// <summary>The stick straight towards a place, whatever is in between.</summary>
    static IEnumerator Push(Vector3 to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Vector3 d = Vector3.ProjectOnPlane(to - Me.transform.position, Vector3.up), ahead = Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up).normalized;
            if (d.magnitude < 0.25f) break;
            d.Normalize();
            TouchInput.Stick = new Vector2(Vector3.Dot(d, Vector3.Cross(Vector3.up, ahead)), Vector3.Dot(d, ahead));
            yield return null;
        }
        TouchInput.Stick = Vector2.zero;
    }

    // ------------------------------------------------------------------ the vehicles

    static IEnumerator Take(RescueVehicle v)
    {
        if (Me.IsMounted) Me.Vehicle.Exit(Me);
        v.Enter(Me);
        yield return null;
        Assert.AreSame(v, Me.Vehicle);
    }

    /// <summary>In the street some metres from somebody, so that they may be moved.</summary>
    public static void BringTheAmbulance(LandCase who) =>
        Put(Ambulance, Land.road.OrderBy(p => Mathf.Abs(Vector3.Distance(p, who.transform.position) - 9f)).First(), Ambulance.transform.forward);

    public static void Put(RescueVehicle v, Vector3 at, Vector3 facing)
    {
        v.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        v.GetComponent<Rigidbody>().position = at;
        v.GetComponent<Rigidbody>().rotation = v.transform.rotation;
        Physics.SyncTransforms();
    }

    [UnityTest]
    [Timeout(500000)]
    public IEnumerator Each_vehicle_drives_from_the_station_to_its_furthest_job()
    {
        var bot = new QuakeBot { onLog = l => Debug.Log("[quake] " + l) };
        // The tree lies over the street until the tractor has been there; here only the driving is tried.
        var tree = QuakeBot.Find<LiftTarget>("tonyo");
        foreach (var (kind, to, near) in new[] { (VehicleKind.Tractor, tree.GrabPoint, 7f), (VehicleKind.FireTruck, QuakeBot.Find<KitchenFire>("lorna").transform.position, 14f), (VehicleKind.Ambulance, Case("dodong").Middle, 11f) })
        {
            yield return bot.GetIn(kind);
            yield return bot.DriveTo(() => to, near, kind.ToString());
            Assert.Less(Vector3.ProjectOnPlane(Me.Vehicle.transform.position - to, Vector3.up).magnitude, near + 0.5f, kind + " did not get there\n" + string.Join("\n", QuakeBot.Transcript));
            yield return bot.GetOut();
            Assert.IsFalse(Me.IsMounted);
            if (kind != VehicleKind.Tractor) continue;
            Put(Tractor, Land.road[Land.road.Length - 1], Vector3.right);       // out of the others' way
            Me.Teleport(Truck.transform.position + Truck.transform.right * 2.6f, 0f);
        }
    }

    [UnityTest]
    public IEnumerator Somebody_led_along_steps_out_of_a_vehicles_way()
    {
        // They stop where they are when the crew drives off. In the middle of the street, that would hold the vehicle for good.
        var c = Case("rosing");
        Invoke(c, "Assess");
        yield return Take(Ambulance);
        Vector3 on = Ambulance.transform.forward, from = Ambulance.transform.position;
        c.transform.position = from + on * 9f;
        Invoke(c, "Follow");
        yield return WaitSeconds(0.5f);
        TouchInput.Stick = Vector2.up;
        yield return WaitUntil(() => Vector3.Dot(Ambulance.transform.position - from, on) > 14f, 15f, "the ambulance to get past her");
        TouchInput.Stick = Vector2.zero;
    }

    [UnityTest]
    public IEnumerator A_wedged_vehicle_can_be_put_back_on_the_road()
    {
        yield return Take(Ambulance);
        Vector3 north = Vector3.Cross(Vector3.up, Ambulance.transform.forward);
        var wall = new GameObject("Test wall", typeof(BoxCollider));
        wall.GetComponent<BoxCollider>().size = new Vector3(6f, 4f, 0.5f);
        wall.transform.SetPositionAndRotation(Ambulance.transform.position + Ambulance.transform.forward * 4.2f + Vector3.up, Ambulance.transform.rotation);
        Vector3 stuck = Ambulance.transform.position;
        TouchInput.Stick = new Vector2(0f, 1f);
        yield return WaitUntil(() => Ambulance.IsWedged, 14f, "the reset to be offered");
        TouchInput.Stick = Vector2.zero;
        yield return null;
        StringAssert.Contains("reset", Land.Action.text);
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => !Ambulance.IsWedged, 4f, "the ambulance to be put back");
        TouchInput.Release(TouchAction.Interact);
        Assert.Greater(Land.road.Length, 0);
        Assert.Less(Land.road.Min(p => Vector3.Distance(p, Ambulance.transform.position)), 1.5f, "it stands on the road again");
        Object.Destroy(wall);
        Assert.AreNotEqual(stuck, Ambulance.transform.position);
        Assert.IsNotNull(north);
    }

    [UnityTest]
    public IEnumerator A_vehicle_that_only_shuffles_back_and_forth_is_offered_the_road_too()
    {
        yield return Take(Ambulance);
        float until = Time.time + 45f, push = 1f;
        Vector3 from = Ambulance.transform.position, ahead = Ambulance.transform.forward;
        while (!Ambulance.IsWedged && Time.time < until)
        {
            // By the metre and not by the clock: forwards is faster than back, and it would work its way out.
            float gone = Vector3.Dot(Ambulance.transform.position - from, ahead);
            push = gone > 2.5f ? -1f : gone < 0.5f ? 1f : push;
            TouchInput.Stick = new Vector2(0f, push);
            yield return null;
        }
        TouchInput.Stick = Vector2.zero;
        Assert.IsTrue(Ambulance.IsWedged, "it never left the place");
        yield return null;
        StringAssert.Contains("reset", Land.Action.text);
    }

    [UnityTest]
    public IEnumerator The_ambulance_takes_two_and_not_three()
    {
        foreach (var id in new[] { "mila", "rosing" }) Case(id).Load(Ambulance);
        yield return null;
        Assert.IsTrue(Ambulance.IsFull);
        Assert.AreEqual(2, Ambulance.Patients.Count);
        Case("nida").Load(Ambulance);
        Assert.AreEqual(2, Ambulance.Patients.Count, "a third does not fit");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Whoever_can_sit_rides_in_the_ambulance_or_the_fire_truck_and_nobody_in_the_tractor()
    {
        // One who walks along, one with an arm round their shoulder, one on the stretcher.
        foreach (var (id, how, inTruck) in new[] { ("nico", "Follow", true), ("rosing", "Support", true), ("tonyo", "PickUp", false) })
        {
            var c = Case(id);
            Invoke(c, "Assess");
            c.Survivor.Treated = true;
            foreach (var v in new[] { Tractor, Truck, Ambulance })
            {
                bool takes = v == Ambulance || (v == Truck && inTruck);
                Me.Teleport(v.RearPoint, v.transform.eulerAngles.y);
                c.transform.position = v.RearPoint - v.transform.forward;
                Invoke(c, how);
                yield return WaitSeconds(0.4f);
                bool offered = Land.Action.text == "to load " + c.FirstName;
                Assert.AreEqual(takes, offered, id + " and the " + v.displayName + ": " + Land.Action.text);
                if (takes)
                {
                    Assert.IsTrue(Chips.Any(t => t.StartsWith("LOAD " + c.FirstName.ToUpperInvariant() + " HERE")), AllChips);
                    c.Load(v);
                    yield return null;
                    Assert.Contains(c, v.Patients);
                    v.Patients.Clear();
                    c.transform.SetParent(null, true);
                }
                else if (how != "Follow") c.SetDown();
            }
        }
    }

    // ------------------------------------------------------------------ what is in the way

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_fire_goes_out_under_the_hose_and_the_tank_empties()
    {
        var fire = QuakeBot.Find<KitchenFire>("lorna");
        var near = Land.road.OrderBy(p => Vector3.Distance(p, fire.transform.position)).Take(2).ToArray();
        Vector3 along = (near[1] - near[0]).normalized;
        Put(Truck, near[0] - along * 5f, along);
        var bot = new QuakeBot();
        yield return Take(Truck);
        float full = Truck.Hose.SecondsLeft;
        yield return bot.PutOut(fire);
        Assert.IsTrue(fire.Cleared, string.Join("\n", QuakeBot.Transcript));
        Assert.Less(Truck.Hose.SecondsLeft, full - 7f, "it takes about eight seconds of water");
        Assert.IsNull(Obstacle.Holding("lorna"));
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => Truck.Hose.Water01 <= 0f, 25f, "the tank to run dry");
        yield return null;
        Assert.IsFalse(Truck.Hose.IsSpraying);
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_slab_goes_in_one_lift_and_hangs_where_it_is_while_the_ground_shakes()
    {
        Case("ben").Survivor.Discovered = true;
        var slab = QuakeBot.Find<LiftTarget>("ben");
        yield return ToTheLoad(slab);
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => slab.Progress > 0.4f, 6f, "the lift to be under way");
        JumpTo(ShakesAt + 0.5f);
        yield return WaitUntil(() => Aftershock.Shaking, 3f, "the aftershock");
        yield return null;
        float held = slab.Progress;
        yield return WaitSeconds(2f);
        Assert.AreEqual(held, slab.Progress, 0.001f, "what is in the air stays there");
        yield return WaitUntil(() => slab.Cleared, 20f, "the lift to be finished");
        TouchInput.Release(TouchAction.Throw);
        Assert.IsNull(Obstacle.Holding("ben"));
        Assert.AreEqual(0, slab.Blocks);
    }

    static IEnumerator ToTheLoad(LiftTarget t)
    {
        Vector3 road = Land.road.OrderBy(p => Vector3.Distance(p, t.transform.position)).First();
        Put(Tractor, road, t.transform.position - road);
        yield return Take(Tractor);
        yield return WaitUntil(() => Tractor.Arm.Target == t, 3f, "the " + t.what + " to be in reach");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_wall_comes_up_in_three_steps_and_only_too_long_a_lift_costs_anything()
    {
        var bot = new QuakeBot();
        var wall = QuakeBot.Find<LiftTarget>("dodong");
        var him = Case("dodong").Survivor.Condition;
        yield return ToTheLoad(wall);
        TouchInput.Press(TouchAction.Throw);
        yield return WaitSeconds(1.5f);
        TouchInput.Release(TouchAction.Throw);
        Assert.AreEqual(0f, wall.Rise, "it would shift on him without the Kalso");
        Invoke(wall, "SetWedge");
        yield return null;
        Quaternion flat = wall.piece.rotation;

        // Too early: back down, and nothing lost.
        float before = him.Condition01;
        yield return bot.LiftStep(wall, 0.4f);
        Assert.AreEqual(0, wall.Blocks);
        Assert.AreEqual(0f, wall.Rise);
        Assert.AreEqual(0f, Quaternion.Angle(flat, wall.piece.rotation), 0.1f);
        Assert.AreEqual(before, him.Condition01, 0.02f);
        Assert.AreEqual(0, Land.Decisions.liftSlips);

        yield return bot.LiftStep(wall);
        Assert.AreEqual(1, wall.Blocks, "let go inside the mark");
        float onOne = Quaternion.Angle(flat, wall.piece.rotation);
        Assert.Greater(onOne, 3f);

        // Too long: once back onto the block, once counted, although LIFT is still held.
        before = him.Condition01;
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => Land.Decisions.liftSlips > 0, 4f, "the slip");
        yield return WaitSeconds(3f);
        TouchInput.Release(TouchAction.Throw);
        Assert.AreEqual(1, Land.Decisions.liftSlips);
        Assert.AreEqual(1, RescueManager.Instance.Safety().LiftSlips);
        Assert.AreEqual(onOne, Quaternion.Angle(flat, wall.piece.rotation), 0.1f, "it rests on the last block");
        Assert.AreEqual(before - 0.05f, him.Condition01, 0.02f);
        yield return null;

        // Paused half way up, and shaken half way up: it stays where it is.
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => wall.Rise > 0.3f, 4f, "the second step");
        GamePause.Pause();
        float at = wall.Rise;
        yield return new WaitForSecondsRealtime(1f);
        Assert.AreEqual(at, wall.Rise, 0.001f);
        GamePause.Resume();
        JumpTo(ShakesAt + 0.5f);
        yield return WaitUntil(() => Aftershock.Shaking, 3f, "the aftershock");
        yield return null;
        at = wall.Rise;
        yield return WaitSeconds(1f);
        Assert.AreEqual(at, wall.Rise, 0.001f, "in the air it stays there");
        TouchInput.Release(TouchAction.Throw);
        yield return WaitUntil(() => !Aftershock.Shaking, 14f, "the shaking to stop");
        yield return WaitUntil(() => wall.Rise <= 0f && !wall.SettingBlock, 4f, "it to settle");

        Assert.IsNotNull(Obstacle.Holding("dodong"));
        while (!wall.Cleared) yield return bot.LiftStep(wall);
        Assert.AreEqual(LiftTarget.Steps, wall.Blocks);
        Assert.IsNull(Obstacle.Holding("dodong"), "he can be moved");
        Assert.IsNull(Land.partner.Post, "and the partner is free again");
        Assert.AreEqual("Dodong", Land.Decisions.liftedOff);
    }

    [UnityTest]
    public IEnumerator A_new_game_in_the_middle_of_a_lift_starts_with_the_wall_down()
    {
        var wall = QuakeBot.Find<LiftTarget>("dodong");
        yield return ToTheLoad(wall);
        Invoke(wall, "SetWedge");
        yield return new QuakeBot().LiftStep(wall);
        Assert.AreEqual(1, wall.Blocks);
        yield return LoadQuake(RescueItemId.Wedge);
        wall = QuakeBot.Find<LiftTarget>("dodong");
        Assert.AreEqual(0, wall.Blocks);
        Assert.IsFalse(wall.Wedged);
        Assert.IsNull(Land.partner.Post);
        Assert.AreEqual(0, Land.Decisions.liftSlips);
    }

    [UnityTest]
    public IEnumerator The_live_line_holds_the_tree_until_the_power_is_cut_and_shocks_who_steps_on_it()
    {
        var tree = QuakeBot.Find<LiftTarget>("tonyo");
        var line = tree.line;
        Assert.IsTrue(tree.Blocked(out string why));
        StringAssert.Contains("live", why.ToLowerInvariant());
        Me.Teleport(line.transform.position + Vector3.right, 0f);
        yield return WaitUntil(() => Land.Shocks > 0, 3f, "the shock");
        yield return WaitSeconds(3.5f);
        Me.Teleport(tree.transform.position + (tree.transform.position - line.transform.position).normalized * 6f, 0f);
        yield return null;
        yield return null;
        Assert.IsTrue(Land.TryRequestCut(), Land.PowerPrompt);
        yield return WaitUntil(() => !line.IsLive, 13f, "the power to be cut");
        Assert.IsFalse(tree.Blocked(out _));
    }

    // ------------------------------------------------------------------ what each vehicle is for

    /// <summary>The chips over the 3D view that are on show.</summary>
    static string[] Chips => Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(t => t.name == "Chip")
        .Select(t => t.GetComponentInChildren<TMPro.TMP_Text>().text).ToArray();
    static Rect OnScreen(RectTransform t)
    {
        var c = new Vector3[4];
        t.GetWorldCorners(c);
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }
    static string AllChips => string.Join(" | ", Chips);

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Each_vehicle_says_what_it_is_for_and_points_at_it()
    {
        // The slab counts once somebody has been heard behind it.
        Assert.AreEqual(2, LandMission.JobsFor(VehicleKind.Tractor, Tractor.transform.position).Count);
        foreach (var c in LandCase.All) c.Survivor.Discovered = true;
        foreach (var (v, jobs, task) in new[] { (Tractor, 3, "lift the "), (Truck, 1, "put out the fire"), (Ambulance, LandCase.All.Count(c => c.Carrier == null && c.NeedsAmbulance), "fetch ") })
        {
            Assert.IsNull(Land.NextJob.text, "nothing to point at on foot");
            Assert.AreEqual(jobs, LandMission.JobsFor(v.kind, v.transform.position).Count, v.displayName);
            yield return Take(v);
            yield return WaitUntil(() => Land.NextJob.text != null, 2f, v.displayName + " to have a job");
            StringAssert.StartsWith(task, Land.NextJob.text);
            Assert.IsNull(Land.NextJob.before, "what can be done now comes first");
            yield return WaitUntil(() => Land.Status != null && Land.Status.Contains(jobs + " job"), 6f, "the " + v.displayName + "'s task to be said, not " + Land.Status);
            yield return WaitUntil(() => Chips.Any(c => c.StartsWith(Land.NextJob.text.ToUpperInvariant())), 2f, "the marker, not " + AllChips);
            var marker = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).First(t => t.name == "Chip" && t.GetComponentInChildren<TMPro.TMP_Text>().text.StartsWith(Land.NextJob.text.ToUpperInvariant()));
            foreach (var button in Object.FindObjectsByType<TouchButton>(FindObjectsSortMode.None).Where(b => b.Visible))
                Assert.IsFalse(OnScreen(marker).Overlaps(OnScreen((RectTransform)button.transform)), "the marker is behind " + button.name);
            v.Exit(Me);
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(Land.Status != null && Land.Status.Contains(" job"), "on foot, but it still says " + Land.Status);
        }
    }

    [UnityTest]
    public IEnumerator A_full_ambulance_hands_over_first_and_then_hears_its_next_job()
    {
        foreach (var id in new[] { "mila", "rosing" }) Case(id).Load(Ambulance);
        yield return Take(Ambulance);
        yield return WaitSeconds(4f);
        Assert.IsNull(Land.NextJob.text);
        Assert.IsFalse(Land.Status != null && Land.Status.Contains(" job"), Land.Status);
        Ambulance.Patients.Clear();
        yield return WaitUntil(() => Land.Status != null && Land.Status.StartsWith("Ambulance: 3 jobs."), 4f, "the next job, not " + Land.Status);
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Whatever_is_in_the_way_names_the_vehicle_it_takes()
    {
        Case("ben").Survivor.Discovered = true;           // before that nothing points at the slab
        foreach (var (id, clue, kind) in new[] { ("ben", "TRACTOR: LIFT THE SLAB  ", "TRACTOR  "), ("dodong", "TRACTOR: LIFT THE WALL - KALSO FIRST", null), ("tonyo", "TRACTOR: LIFT THE TREE - POWER CUT FIRST", null), ("lorna", "FIRE TRUCK: PUT OUT THE FIRE", "FIRE TRUCK  ") })
        {
            var o = Obstacle.Holding(id);
            Vector3 at = Land.road.OrderBy(p => Vector3.Distance(p, o.transform.position)).First(p => Vector3.Distance(p, o.transform.position) > 5f);
            Vector3 to = o.transform.position - at;
            Me.Teleport(at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return WaitUntil(() => Chips.Any(c => c.StartsWith(clue)), 4f, id + ": " + clue + ", not " + AllChips);
            if (kind != null) yield return WaitUntil(() => Chips.Any(c => c.StartsWith(kind)), 2f, id + ": the way to the " + kind + ", not " + AllChips);
        }
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator With_a_job_done_the_vehicle_is_sent_to_the_next_and_then_says_there_is_none()
    {
        // The slab on Ben's door is not in dispatch's reports.
        Assert.AreEqual(2, LandMission.JobsFor(VehicleKind.Tractor, Vector3.zero).Count);
        Case("ben").Survivor.Discovered = true;
        Assert.AreEqual(3, LandMission.JobsFor(VehicleKind.Tractor, Vector3.zero).Count);
        yield return Take(Tractor);
        yield return WaitSeconds(0.5f);
        for (int left = 2; left >= 0; left--)
        {
            var o = Obstacle.All.OfType<LiftTarget>().First(t => !t.Cleared);
            o.MoveTo(1f);
            yield return WaitUntil(() => Land.Status != null && Land.Status.Contains(left == 0 ? "Nothing more that we know of for the tractor. Still needed" : left + " job"), 14f, left + " left, not " + Land.Status);
            Assert.AreEqual(left > 0, Land.NextJob.text != null);
        }
        StringAssert.Contains("ambulance (", Land.Status);
        StringAssert.Contains("fire truck (1)", Land.Status);
    }

    // ------------------------------------------------------------------ call and listen

    /// <summary>Away from the camera's eyes: on open road this far from somebody, going back along the street.</summary>
    static Vector3 RoadAt(Vector3 from, float metres) => Land.road.OrderBy(p => Mathf.Abs(Vector3.Distance(p, from) - metres)).First();

    static AudioSource KnockNear(Vector3 at) => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
        .FirstOrDefault(s => s.clip != null && s.clip.name.StartsWith("Knock") && Vector3.Distance(s.transform.position, at) < 1f);

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Those_out_of_sight_are_found_by_ear_and_nothing_points_at_them_before()
    {
        foreach (var id in new[] { "ben", "nico" })
        {
            var c = Case(id);
            // Past their place on the street, all along it: not seen, no label, no vehicle's job on the spot.
            foreach (var p in Land.road.Where(p => Vector3.Distance(p, c.transform.position) < 26f).ToArray())
            {
                Me.Teleport(p, 0f);
                yield return WaitSeconds(0.3f);
                Assert.IsTrue(c.IsUnfound, id + " is seen from " + p);
                Assert.IsFalse(Chips.Any(x => x.Contains("SLAB")), AllChips);
            }
            Assert.IsNull(Object.FindObjectsByType<RescueVehicle>(FindObjectsSortMode.None).SelectMany(v => LandMission.JobsFor(v.kind, v.transform.position)).Where(j => Vector3.Distance(j.at, c.transform.position) < 5f).Select(j => j.text).FirstOrDefault());
            Assert.Greater(Vector3.Distance(c.SearchCentre, c.transform.position), 5f, "the circle is not centred on them");
            Assert.Less(Vector3.Distance(c.SearchCentre, c.transform.position), c.SearchRadius);

            // By sound: it comes from where they are, louder the nearer. By sight alone: the arc and the line say the same.
            float faint = 0f;
            foreach (float d in id == "ben" ? new[] { 48f, 25f } : new[] { 24f })
            {
                Me.Teleport(RoadAt(c.transform.position, d), 0f);
                yield return WaitUntil(() => Land.Listening.ReadyIn <= 0f && Land.CanCall, 10f, "CALL");
                yield return Tap(TouchAction.Throw);
                Assert.IsTrue(Land.Listening.Active);
                yield return WaitUntil(() => Land.Listening.Shown, 3f, id + "'s answer from " + d + " m");
                var knock = KnockNear(Land.Listening.Answering.transform.position);
                Assert.IsNotNull(knock, "heard from where they are");
                float loud = 1f - Mathf.InverseLerp(knock.minDistance, knock.maxDistance, Vector3.Distance(knock.transform.position, Me.transform.position));
                Assert.Greater(loud, faint);
                faint = loud;
                bool clear = Vector3.Distance(Land.Listening.Answering.transform.position, Me.transform.position) <= Listening.Clear;
                StringAssert.Contains(clear ? "clear" : "faint", Land.Listening.Line);
                Vector3 way = Quaternion.Euler(0f, Land.Listening.Bearing, 0f) * Vector3.ProjectOnPlane(Me.LookDirection, Vector3.up);
                Assert.Less(Vector3.Angle(way, Vector3.ProjectOnPlane(Land.Listening.Answering.transform.position - Me.transform.position, Vector3.up)), clear ? 2f : 46f, "the side it is on");
                yield return null;
                yield return null;
                var arc = Object.FindFirstObjectByType<ListenArc>();
                Assert.IsTrue(arc.gameObject.activeInHierarchy && arc.canvasRenderer.absoluteDepth >= 0 && arc.canvasRenderer.GetMesh().vertexCount > 20, "the arc is drawn, not only switched on");
                Assert.IsTrue(c.IsUnfound);
                yield return WaitUntil(() => !Land.Listening.Active, 8f, "the end of it");
            }
            // Close by they are found, behind a door or not.
            Me.Teleport(RoadAt(c.transform.position, 9f), 0f);
            yield return new QuakeBot().SearchFor(id);
            Assert.IsFalse(c.IsUnfound, string.Join("\n", QuakeBot.Transcript));
            CollectionAssert.Contains(Land.Decisions.heard, c.FirstName);
        }
        Assert.IsFalse(Case("kiko").IsUnfound, "with Ben, behind the same door");
        yield return WaitUntil(() => LandMission.JobsFor(VehicleKind.Tractor, Vector3.zero).Any(j => j.text == "lift the slab"), 1f, "the tractor to be told");
    }

    static IEnumerator Tap(TouchAction button) => new QuakeBot().Tap(button);

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Moving_ends_the_listening_small_children_do_not_answer_from_afar_and_the_radio_narrows_the_circle()
    {
        foreach (var other in LandCase.All.Where(c => c.id != "nico")) other.Survivor.Discovered = true;
        var nico = Case("nico");
        Me.Teleport(RoadAt(nico.transform.position, 45f), 0f);
        yield return WaitUntil(() => Land.CanCall, 2f, "CALL");
        yield return Tap(TouchAction.Throw);
        yield return WaitUntil(() => !Land.Listening.Active, 8f, "the end of it");
        Assert.IsFalse(Land.Listening.Shown, "he only answers from 30 m");
        StringAssert.Contains("No answer", Land.Status);

        yield return WaitUntil(() => Land.Listening.ReadyIn <= 0f, 10f, "the next call");
        GameSettings.Subtitles = false;
        try
        {
            Land.SetStatus("", 0f);
            yield return Tap(TouchAction.Throw);
            Assert.IsNull(Land.Status, "the spoken line is a subtitle");
            StringAssert.Contains("Listening", Land.Listening.Line);
        }
        finally { GameSettings.Subtitles = true; }
        Assert.AreNotEqual(PoseOverlay.None, Land.partner.Animator.Overlays & PoseOverlay.FistUp);
        TouchInput.Stick = Vector2.up;
        yield return WaitUntil(() => !Land.Listening.Active, 2f, "walking to end it");
        TouchInput.Stick = Vector2.zero;
        float ready = Land.Listening.ReadyIn;
        yield return Tap(TouchAction.Throw);
        Assert.IsFalse(Land.Listening.Active, "not again so soon");
        Assert.Greater(ready, 2f);

        Assert.AreEqual(25f, nico.SearchRadius);
        yield return Tap(TouchAction.Radio);
        Assert.AreEqual(10f, nico.SearchRadius);
        Assert.Less(Vector3.Distance(nico.SearchCentre, nico.transform.position), 10f);
        Assert.Greater(Vector3.Distance(nico.SearchCentre, nico.transform.position), 3f);
        yield return WaitUntil(() => Chips.Any(c => c.StartsWith("SEARCH HERE")), 2f, "the way to the circle, not " + AllChips);
    }

    // ------------------------------------------------------------------ the neighbours

    static Helpers Pair(string street) => Helpers.All.First(h => h.street == street);

    /// <summary>Dodong on the stretcher, his wall on its blocks, and the ambulance this far off.</summary>
    public static IEnumerator DodongOnTheStretcher(QuakeBot bot, float metres)
    {
        var c = Case("dodong");
        Invoke(QuakeBot.Find<LiftTarget>("dodong"), "Clear");
        Invoke(c, "Assess");
        c.Survivor.Treated = true;
        Put(Ambulance, Land.road.Where(p => p.z > -400f).OrderBy(p => Mathf.Abs(Vector3.Distance(p, c.transform.position) - metres)).First(), Ambulance.transform.forward);
        Me.Teleport(Pair("A. Laurora Street").Middle + (c.Middle - Pair("A. Laurora Street").Middle).normalized * 3f, 0f);
        yield return bot.WalkTo(() => c.Middle, 1.6f, "dodong", null, 15f);
        yield return bot.Do("Dodong", () => Land.Burden == c);
        Assert.AreEqual(LandCase.Step.OnStretcher, c.State, Land.Prompt(out _));
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator The_neighbours_carry_the_stretcher_to_an_ambulance_further_off_and_go_back()
    {
        yield return LoadQuake(RescueItemId.Stretcher, RescueItemId.FirstAid);
        var bot = new QuakeBot();
        var c = Case("dodong");
        var pair = Pair("A. Laurora Street");
        Vector3 home = pair.first.transform.position;
        yield return DodongOnTheStretcher(bot, 28f);
        yield return bot.Ask(pair);
        Assert.AreEqual(Helpers.Job.Carry, pair.Now, Land.Prompt(out _) + " / " + Land.Status);
        yield return WaitUntil(() => c.With == pair, 10f, "them to take it");
        Assert.IsNull(Land.Burden, "the crew has its hands free");
        Assert.IsNull(Land.partner.Carrying);
        yield return WaitUntil(() => Chips.Any(x => x.StartsWith("Dodong") && x.Contains("NEIGHBOURS")), 2f, "the marker, not " + AllChips);
        yield return WaitSeconds(1f);
        GamePause.Pause();
        Vector3 held = c.transform.position;
        yield return new WaitForSecondsRealtime(1f);
        Assert.Less(Vector3.Distance(held, c.transform.position), 0.02f, "paused, they stand");
        Assert.AreSame(pair, c.With);
        GamePause.Resume();
        yield return WaitUntil(() => c.State == LandCase.Step.Loaded, 60f, "Dodong in the ambulance");
        CollectionAssert.Contains(Ambulance.Patients, c);
        Assert.IsNull(c.With);
        Assert.AreEqual("A. Laurora Street", c.Record.helpedBy);
        StringAssert.Contains("carried Dodong", string.Join(" ", Land.Decisions.helped));
        yield return WaitUntil(() => Vector3.Distance(pair.first.transform.position, home) < 0.5f && pair.Now == Helpers.Job.None, 60f, "them back in their place");
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator If_the_last_place_is_taken_as_they_arrive_they_hand_him_back()
    {
        yield return LoadQuake(RescueItemId.Stretcher, RescueItemId.FirstAid);
        var bot = new QuakeBot();
        var c = Case("dodong");
        var pair = Pair("A. Laurora Street");
        yield return DodongOnTheStretcher(bot, 28f);
        yield return bot.Ask(pair);
        yield return WaitUntil(() => c.With == pair, 10f, "them to take it");
        yield return WaitSeconds(1f);
        foreach (var id in new[] { "mila", "rosing" })
        {
            Case(id).Survivor.TakeIntoCare();
            Case(id).Load(Ambulance);
        }
        Assert.IsTrue(Ambulance.IsFull);
        Put(Ambulance, Ambulance.transform.position + c.Feet - Ambulance.RearPoint, Ambulance.transform.forward);
        yield return WaitUntil(() => pair.Now == Helpers.Job.None, 12f, "them to be done");
        Assert.AreEqual(LandCase.Step.Waiting, c.State, "he waits for the crew, not in nobody's hands");
        Assert.IsNull(c.With);
        Assert.IsNull(c.Record.helpedBy, "nobody carried him to the ambulance");
        StringAssert.Contains("Dodong waits there", Land.Status);
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Those_who_get_out_walk_round_the_ambulance_to_places_of_their_own()
    {
        var place = HandoverPoint.For(Triage.Yellow);
        yield return Take(Ambulance);
        // Its nose to the station: their places are on the far side of it.
        Put(Ambulance, place.transform.position + place.transform.forward * 6f, -place.transform.forward);
        yield return WaitSeconds(0.3f);
        var both = new[] { Case("rosing"), Case("mila") };
        foreach (var c in both) { c.Survivor.TakeIntoCare(); c.Load(Ambulance); }
        foreach (var c in both) c.HandOver(place, Ambulance);
        var stood = new Dictionary<LandCase, Vector3>();
        float from = Time.time;
        while (stood.Count < 2 && Time.time - from < 12f)
        {
            foreach (var c in both)
            {
                Assert.Greater(Ambulance.DistanceTo(c.transform.position), 0f, c.id + " walks through the ambulance");
                if (c.State != LandCase.Step.GoingIn && !stood.ContainsKey(c)) stood[c] = c.transform.position;
            }
            yield return null;
        }
        Assert.AreEqual(2, stood.Count, "nobody waits for ever to be written down");
        Assert.Greater(Vector3.Distance(stood[both[0]], stood[both[1]]), 0.4f, "they stand in each other");
        foreach (var c in both) Assert.Greater(Vector3.Distance(stood[c], Ambulance.RearPoint), 2f, c.id + " did not leave the tailgate");
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator If_they_cannot_get_through_they_hand_him_back_and_a_restart_leaves_nothing_behind()
    {
        yield return LoadQuake(RescueItemId.Stretcher, RescueItemId.FirstAid);
        var bot = new QuakeBot();
        var c = Case("dodong");
        var pair = Pair("A. Laurora Street");
        yield return DodongOnTheStretcher(bot, 28f);
        yield return bot.Ask(pair);
        yield return WaitUntil(() => c.With == pair, 10f, "them to take it");
        yield return WaitSeconds(2f);
        Put(Ambulance, Land.road[0], Ambulance.transform.forward);         // gone, and too far to follow
        yield return WaitUntil(() => c.With == null, 12f, "them to give up");
        Assert.AreEqual(LandCase.Step.Waiting, c.State);
        Assert.IsTrue(c.Assessed && c.Survivor.Treated);
        StringAssert.Contains("Dodong waits there", Land.Status);
        Assert.IsNull(c.Record.helpedBy);
        // The crew can take him up again; and in the middle of the next carry the player starts over.
        BringTheAmbulance(c);
        Me.Teleport(c.Middle + Vector3.right * 1.5f, 0f);
        yield return bot.Do("Dodong", () => Land.Burden == c);
        yield return LoadQuake(RescueItemId.Stretcher);
        Assert.IsTrue(Helpers.All.Count == 3 && Helpers.All.All(h => h.Now == Helpers.Job.None));
        Assert.AreEqual(LandCase.Step.Waiting, Case("dodong").State);
    }

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator The_neighbours_walk_a_green_tag_to_the_field_also_through_the_aftershock()
    {
        yield return LoadQuake(RescueItemId.FirstAid);
        var bot = new QuakeBot();
        var c = Case("nida");
        var pair = Pair("the school lane");
        Invoke(c, "Assess");
        c.Survivor.Treated = true;
        Me.Teleport(c.Middle + (pair.Middle - c.Middle).normalized * 1.5f, 0f);
        yield return bot.Do("lead", () => c.State == LandCase.Step.Following);
        yield return bot.Ask(pair);
        Assert.AreEqual(Helpers.Job.Guide, pair.Now, Land.Prompt(out _) + " / " + Land.Status);
        Assert.AreSame(pair, c.With);
        yield return WaitSeconds(4f);
        JumpTo(MissionDefinition.Current.aftershockAt - Aftershock.WarningSeconds + 0.1f);
        yield return WaitUntil(() => Aftershock.Shaking, 12f, "the shaking");
        yield return WaitSeconds(1f);
        foreach (var n in new[] { pair.first, pair.second }) Assert.AreNotEqual(PoseOverlay.None, n.Animator.Overlays & PoseOverlay.Cover, "down by themselves");
        yield return WaitUntil(() => c.State > LandCase.Step.Loaded, 110f, "Nida at the field, she is " + c.State + " at " + c.transform.position);
        yield return WaitUntil(() => c.Record.IsSafe, 40f, "Nida on the list");
        Assert.AreEqual("the school lane", c.Record.helpedBy);
        yield return WaitUntil(() => pair.Now == Helpers.Job.None, 5f, "them free again");
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator The_rubble_goes_by_hand_a_piece_at_a_time_and_quicker_with_the_neighbours()
    {
        var mila = Case("mila");
        var rubble = QuakeBot.Find<HandRubble>("mila");
        var bot = new QuakeBot { asks = false };
        Invoke(mila, "Assess");
        mila.Survivor.Treated = true;
        BringTheAmbulance(mila);
        Me.Teleport(rubble.transform.position + rubble.transform.forward * 1.2f, 0f);
        yield return null;
        yield return null;
        Assert.AreEqual(5, rubble.Left);
        yield return bot.Do("clear the rubble", () => rubble.Left == 4);
        Assert.IsTrue(bot.Did, Land.Prompt(out _));
        yield return WaitSeconds(1f);
        Assert.AreEqual(4, rubble.Left, "what is gone stays gone");
        Assert.AreEqual(VehicleKind.None, rubble.ClearedBy);
        StringAssert.DoesNotStartWith(" ", LandMission.JobsFor(VehicleKind.Ambulance, mila.transform.position).First(j => j.at == mila.Middle).before);

        bot.asks = true;
        var pair = Pair("Espiritu Street");
        yield return bot.Ask(pair);
        Assert.AreEqual(Helpers.Job.Clear, pair.Now, Land.Prompt(out _));
        yield return WaitUntil(() => rubble.Cleared, 14f, "them to clear it");
        Assert.AreEqual("Espiritu Street", mila.Record.helpedBy);
        yield return bot.WalkTo(() => mila.Middle, 1.6f, "mila", null, 15f);
        yield return bot.Do("Mila", () => Land.Burden == mila);
        Assert.IsTrue(bot.Did, "she can be brought out: " + Land.Prompt(out _));
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_neighbours_refuse_what_is_not_safe()
    {
        var pair = Pair("A. Laurora Street");
        StringAssert.Contains("wall", pair.Danger(pair.Middle), "Dodong's wall is not on its blocks yet");
        StringAssert.Contains("live line", pair.Danger(QuakeBot.Find<LiftTarget>("tonyo").line.transform.position));
        StringAssert.Contains("fire", pair.Danger(QuakeBot.Find<KitchenFire>("lorna").transform.position));

        // Somebody they could walk to the field, but beside that wall.
        var c = Case("nico");
        Invoke(c, "Assess");
        Me.Teleport(pair.Middle + Vector3.right, 0f);
        c.transform.position = pair.Middle;
        Invoke(c, "Follow");
        yield return WaitUntil(() => Land.Action.text != null && Land.Action.text.Contains("ask the neighbours"), 3f, "ASK");
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => Land.Status != null && Land.Status.Contains("Delikado"), 3f, "them to say no");
        TouchInput.Release(TouchAction.Interact);
        Assert.AreEqual(Helpers.Job.None, pair.Now);
        Assert.IsNull(c.With);
        yield return WaitSeconds(0.5f);
        Assert.IsFalse(Land.Action.text != null && Land.Action.text.Contains("ask the neighbours"), "not offered again at once");
        Invoke(QuakeBot.Find<LiftTarget>("dodong"), "Clear");
        JumpTo(MissionDefinition.Current.aftershockAt - 4f);
        yield return null;
        StringAssert.Contains("shakes", pair.Danger(pair.Middle));
    }

    // ------------------------------------------------------------------ given over

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Each_tag_goes_to_its_own_place_and_is_registered_and_scored_there()
    {
        foreach (var (id, tag) in new[] { ("rosing", Triage.Yellow), ("tonyo", Triage.Red), ("nico", Triage.Green) })
        {
            var c = Case(id);
            Invoke(c, "Assess");
            Assert.AreEqual(tag, c.GoesTo, id);
            var place = HandoverPoint.For(tag);
            int before = RescueManager.Instance.Score;
            c.transform.position = place.transform.position + place.transform.forward * 3f;      // people are only ever given over at the place itself
            c.HandOver(place, null);
            Assert.IsFalse(c.Record.IsSafe, "not before the desk has written them down");
            yield return WaitUntil(() => c.State == LandCase.Step.Safe, 40f, id + " to be safe");
            Assert.IsTrue(c.Record.IsSafe);
            Assert.Greater(RescueManager.Instance.Score, before);
        }
    }

    // ------------------------------------------------------------------ the tag is the player's

    static readonly string[] Hurt = { "rosing", "nida", "kiko", "mila", "dodong", "tonyo" };

    /// <summary>The words of the signs on screen now.</summary>
    static string[] SignsShown => Object.FindObjectsByType<TagPanel>(FindObjectsSortMode.None).SelectMany(p => p.GetComponentsInChildren<TMPro.TMP_Text>()).Select(t => t.text).ToArray();

    static Color Pip(string id) => GameObject.Find("Row_" + Case(id).Survivor.DisplayName).transform.Find("Pip").GetComponent<UnityEngine.UI.Image>().color;

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator The_signs_say_the_tag_at_the_start_and_after_waiting_and_nothing_gives_it_away_before()
    {
        GameObject.Find("Roster").GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
        foreach (var o in Obstacle.All) foreach (var c in LandCase.All) if (o.holds.Contains(c.id)) c.Freed(o);
        foreach (float condition in new[] { -1f, 0.3f })
            foreach (var id in Hurt)
            {
                var c = Case(id);
                if (condition >= 0f) c.Survivor.Condition.SetCondition(condition);
                var right = c.Survivor.Triage;
                c.Survivor.Discovered = true;
                yield return null;
                if (!c.Assessed) Assert.AreEqual(UiTheme.Placeholder, Pip(id), id + "'s tag shows on the roster before the check");
                Me.Teleport(c.Middle + Vector3.right * 1.2f, 270f);
                Land.StartCheck(c);
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(new[] { c.Sign(right, 0) }, SignsShown, id + ": one sign first");
                yield return WaitUntil(() => Land.Check.Ready, 5f, "the tags");
                yield return null;
                CollectionAssert.AreEqual(new[] { c.Sign(right, 0), c.Sign(right, 1), c.Sign(right, 2) }, SignsShown, id);
                TouchInput.Press(TouchAction.TagGreen + (int)right);
                yield return WaitUntil(() => Land.Check == null, 1f, "the tag to be given");
                TouchInput.Release(TouchAction.TagGreen + (int)right);
                Assert.AreEqual(right, c.GoesTo, id);
                Assert.IsFalse(c.Record.WrongTag, id);
                yield return null;
                Assert.AreEqual(TriageStyle.Colour(right), Pip(id), id + " wears the tag now");
            }
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator A_wrong_tag_costs_the_bonus_and_eight_seconds_and_still_ends_safe()
    {
        var c = Case("mila");
        Me.Teleport(c.Middle + Vector3.right * 1.2f, 270f);
        yield return new QuakeBot().CheckAndTag(c, Triage.Green);
        Assert.IsTrue(c.Assessed, Land.Prompt(out _));
        Assert.AreEqual(Triage.Green, c.GoesTo, "they go where the player's tag sends them");
        var place = HandoverPoint.For(Triage.Green);
        c.transform.position = place.transform.position + place.transform.forward * 3f;
        RescueManager.Instance.OnSurvivorPickedUp(c.Survivor);
        c.HandOver(place, null);
        yield return WaitUntil(() => c.State == LandCase.Step.HandedOver, 20f, "Mila to be in the queue");
        float at = Time.time;
        yield return WaitUntil(() => c.State == LandCase.Step.Safe, 40f, "Mila to be safe");
        Assert.Greater(Time.time - at, HandoverPoint.RecheckSeconds + place.Desk.secondsPerResident);
        Assert.AreEqual(100, c.Record.points, "a wrong tag scores as green");
        Assert.IsTrue(RescueManager.Instance.Safety().IsClean, "and is no mark against a clean run");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Walking_off_leaves_the_check_and_the_tag_can_be_changed_before_they_are_moved()
    {
        var c = Case("mila");
        var bot = new QuakeBot();
        Vector3 at = c.Middle + Vector3.back * 1.2f;            // her yard is open on this side; the house stands on the other
        Me.Teleport(at, 0f);
        yield return bot.Do("check on", () => Land.Check != null);
        Assert.IsFalse(Me.Kneeling, "she is on her feet, and so is who checks on her");
        StringAssert.Contains("to treat", Land.Action.text, "they can be treated before the tag");
        TouchInput.Stick = Vector2.down;
        yield return WaitUntil(() => Land.Check == null, 2f, "the check to be left");
        TouchInput.Stick = Vector2.zero;
        Assert.IsFalse(c.Assessed);
        Me.Teleport(at, 0f);

        // The pause menu holds it: no sign comes up behind it, and no tag is taken.
        yield return bot.Do("check on", () => Land.Check != null);
        GamePause.Pause();
        yield return new WaitForSecondsRealtime(3f);
        Assert.IsFalse(Land.Check.Ready);
        GamePause.Resume();
        yield return WaitUntil(() => Land.Check.Ready, 5f, "the tags");
        yield return bot.Tap(TouchAction.TagRed);
        Assert.AreEqual(Triage.Red, c.GoesTo);
        Assert.IsTrue(c.Record.WrongTag);

        yield return WaitUntil(() => Land.CheckAgain == c, 2f, "CHECK to be offered again");
        yield return bot.Tap(TouchAction.Throw);
        yield return WaitUntil(() => Land.Check != null && Land.Check.Ready, 5f, "the tags again");
        yield return bot.Tap(TouchAction.TagYellow);
        Assert.AreEqual(Triage.Yellow, c.GoesTo);
        Assert.IsFalse(c.Record.WrongTag);

        // Left for a new game in the middle of a check: nothing of it is there afterwards.
        yield return bot.Tap(TouchAction.Throw);
        Assert.IsNotNull(Land.Check);
        yield return LoadQuake(RescueItemId.FirstAid);
        Assert.IsNull(Land.Check);
        Assert.IsFalse(Case("mila").Assessed);
    }

    [UnityTest]
    public IEnumerator The_crew_sits_under_the_roof_and_every_vehicle_fits_the_narrowest_street()
    {
        const float lane = 2.7f;            // between the kerbs of P. Barabat Street
        foreach (var v in RescueVehicle.All) Assert.Less(v.hull.size.x, lane - 0.2f, v.displayName + " is too wide");
        Assert.Less(Truck.hull.size.z, 7.5f, "the fire truck is longer than a street is wide");
        foreach (var v in new[] { Ambulance, Truck })
        {
            yield return Take(v);
            yield return WaitSeconds(1f);
            float roof = v.lightBars.Min(r => r.bounds.min.y);          // the bar stands on it
            foreach (var who in new Component[] { Me, Object.FindFirstObjectByType<Partner>() })
{
                float head = who.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).Max(r => r.bounds.max.y);
                Assert.Less(head, roof + 0.03f, who.name + "'s head comes out of the " + v.displayName);
                Assert.Greater(head, roof - 0.5f, who.name + " has sunk into the " + v.displayName);
            }
        }
    }

    static string Big => GameObject.Find("Touch_Interact").GetComponent<TouchButton>().Word;
    static string Thumb => Object.FindFirstObjectByType<Joystick>().Word;

    [UnityTest]
    public IEnumerator The_big_button_and_the_joystick_are_named_after_what_they_do_now()
    {
        // Nobody and nothing in reach: it does not promise a rescue.
        Me.Teleport(Land.road.OrderByDescending(p => RescueVehicle.All.Min(v => v.DistanceTo(p)) + LandCase.All.Min(c => Vector3.Distance(p, c.transform.position))).First(), 0f);
        yield return WaitUntil(() => Big == HudShortPrompt.NoAction, 3f, "nothing to do, but it says " + Big);
        Assert.AreEqual("WALK", Thumb);

        var c = Case("rosing");
        Put(Ambulance, Land.road.OrderBy(p => Vector3.Distance(p, c.transform.position)).First(), Ambulance.transform.forward);
        Me.Teleport(Ambulance.transform.position + Ambulance.transform.right * (Ambulance.hull.size.x * 0.5f + 0.9f), 0f);
        yield return WaitUntil(() => Big == "RIDE", 3f, "RIDE beside the ambulance, but it says " + Big);
        yield return Take(Ambulance);
        yield return WaitUntil(() => Big == "GET OUT" && Thumb == "DRIVE", 3f, "GET OUT at the wheel, but it says " + Big + " and " + Thumb);
        Ambulance.Exit(Me);

        Me.Teleport(c.Middle + Vector3.forward * 1.1f, 180f);
        yield return WaitUntil(() => Big == "CHECK", 3f, "CHECK first, but it says " + Big);
        Invoke(c, "Assess");
        yield return WaitUntil(() => Big != "CHECK" && Big != "RESCUE", 3f, "the next thing to do");
        StringAssert.Contains(Big, PromptOnAPhone(), "the prompt names the button as the button names itself");
    }

    static string PromptOnAPhone()
    {
        var was = GameSettings.Touch;
        GameSettings.Touch = TouchMode.On;
        try { return Land.Prompt(out _) ?? HudShortPrompt.NoAction; }
        finally { GameSettings.Touch = was; }
    }

    [UnityTest]
    public IEnumerator The_picture_darkens_with_the_aftershock_and_the_dust_and_clears_again()
    {
        yield return WaitUntil(() => GameObject.Find("Dust wave") != null, 3f, "the filter");
        UnityEngine.Rendering.Volume shock = Object.FindFirstObjectByType<QuakeFilter>().transform.Find("Aftershock").GetComponent<UnityEngine.Rendering.Volume>(), dust = GameObject.Find("Dust wave").GetComponent<UnityEngine.Rendering.Volume>();
        Assert.AreEqual(0f, dust.weight, 0.01f);
        JumpTo(ShakesAt - 4f);
        yield return WaitUntil(() => GameObject.Find("Birds").GetComponent<ParticleSystem>().particleCount > 0, 3f, "the birds to leave");
        yield return WaitUntil(() => Aftershock.Strength > 0.9f, 9f, "the height of it");
        yield return null;
        Assert.Greater(shock.weight, 0.7f);
        Assert.Greater(dust.weight, 0.3f);
        yield return WaitUntil(() => Aftershock.IsOver && Aftershock.Strength <= 0f, 16f, "the end of it");
        yield return null;
        Assert.AreEqual(0f, shock.weight, 0.01f);
    }

    // ------------------------------------------------------------------ the aftershock

    /// <summary>Winds the mission on: its clock, and the moment it counts from.</summary>
    public static void JumpTo(float elapsed)
    {
        SetTimeLeft(RescueManager.Instance.timeLimit - elapsed);
        typeof(RescueManager).GetProperty("StartedAt").GetSetMethod(true).Invoke(RescueManager.Instance, new object[] { Time.time - elapsed });
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_aftershock_comes_on_time_lasts_ten_seconds_stops_the_vehicles_and_cuts_nobody_off()
    {
        // By the damaged houses, where loose pieces hang; there are none near the station.
        Vector3 road = Land.road.OrderBy(p => Vector3.Distance(p, Case("mila").transform.position)).First();
        Put(Ambulance, road, Ambulance.transform.forward);
        yield return Take(Ambulance);
        JumpTo(ShakesAt - Aftershock.WarningSeconds - 0.5f);
        yield return WaitUntil(() => Aftershock.Warning, 3f, "the warning");
        Assert.That(RescueManager.Instance.Elapsed, Is.InRange(ShakesAt - Aftershock.WarningSeconds - 0.1f, ShakesAt - Aftershock.WarningSeconds + 1f));
        TouchInput.Stick = new Vector2(0f, 1f);
        yield return WaitUntil(() => Aftershock.Shaking, 10f, "the shaking");
        Assert.AreEqual("Stay inside until it stops", Land.Prompt(out _));
        Assert.That(RescueManager.Instance.Elapsed, Is.InRange(ShakesAt - 0.1f, ShakesAt + 1f));
        yield return WaitSeconds(1.5f);
        Assert.Less(Ambulance.Speed, 0.3f, "nobody drives while the ground shakes");

        // The pause menu holds it.
        GamePause.Pause();
        float left = Aftershock.SecondsLeft;
        yield return new WaitForSecondsRealtime(1f);
        Assert.AreEqual(left, Aftershock.SecondsLeft, 0.01f);
        GamePause.Resume();
        yield return WaitUntil(() => Aftershock.IsOver, 14f, "the end of it");
        Assert.GreaterOrEqual(Object.FindObjectsByType<LooseDebris>(FindObjectsSortMode.None).Sum(d => d.Dropped), 3, "loose pieces come down while it shakes");
        Assert.That(RescueManager.Instance.Elapsed, Is.InRange(ShakesAt + 9.5f, ShakesAt + 11.5f));
        TouchInput.Stick = Vector2.zero;
        yield return WaitSeconds(2f);
        Ambulance.Exit(Me);
        yield return WaitSeconds(0.5f);
        yield return Every_resident_the_station_the_school_and_the_exit_are_joined_on_foot();
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator At_the_warning_the_crew_gets_to_open_ground_covers_and_carries_on()
    {
        // With Mila on the player's arm, the slow way there.
        var mila = Case("mila");
        var bot = new QuakeBot();
        BringTheAmbulance(mila);
        Me.Teleport(mila.Middle + Vector3.left * 1.2f, 90f);          // on the street side: on the other is a fallen house
        yield return bot.SeeTo("mila");
        yield return bot.Do("Mila", () => Land.Burden == mila);
        Assert.IsFalse(Land.SafeSpot.HasValue);
        JumpTo(ShakesAt - Aftershock.WarningSeconds - 0.2f);
        yield return WaitUntil(() => Land.SafeSpot.HasValue, 2f, "the way to open ground");
        Assert.LessOrEqual(Land.SafeMetres, OpenGround.Reach);
        Assert.AreEqual("to take cover", Land.MainAction);
        StringAssert.Contains("COVER", HudShortPrompt.Button(Land.Action.text, out _));
        Assert.IsTrue(GameObject.Find("Open ground").activeSelf);
        yield return bot.Cover();
        Assert.AreEqual(CrewDecisions.Shelter.Covered, Land.Decisions.shelter, string.Join("\n", QuakeBot.Transcript));
        Assert.AreEqual(0, RescueManager.Instance.Safety().NotCovered);
        Assert.IsNull(GameObject.Find("Open ground"));
        yield return WaitSeconds(0.5f);
        Assert.IsFalse(Me.Covers);
        Assert.AreEqual(PoseOverlay.None, Me.Animator.Overlays & PoseOverlay.Cover);
        Assert.AreEqual(PoseOverlay.None, Land.partner.Animator.Overlays & PoseOverlay.Cover);
        Assert.AreSame(mila, Land.Burden, "she is still on the player's arm");
        Vector3 from = Me.transform.position;
        TouchInput.Stick = Vector2.up;
        yield return WaitSeconds(1.5f);
        Assert.Greater(Vector3.Distance(from, Me.transform.position), 1f, "and they go on");
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator The_stretcher_is_set_down_while_they_cover_and_taken_up_again()
    {
        var tonyo = Case("tonyo");
        QuakeBot.Find<LiftTarget>("tonyo").MoveTo(1f);
        BringTheAmbulance(tonyo);
        yield return null;
        var bot = new QuakeBot();
        Me.Teleport(tonyo.Middle + Vector3.right * 1.2f, 270f);
        yield return bot.SeeTo("tonyo");
        yield return bot.Do("Tonyo", () => Land.Burden == tonyo);
        Assert.AreEqual(LandCase.Step.OnStretcher, tonyo.State, string.Join("\n", QuakeBot.Transcript));
        yield return WaitSeconds(1f);
        float carried = Land.Stretcher.transform.position.y;
        JumpTo(ShakesAt - Aftershock.WarningSeconds - 0.2f);
        yield return WaitUntil(() => Land.SafeSpot.HasValue, 2f, "the warning");
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => Me.Covers, 1f, "getting down");
        yield return WaitSeconds(1f);
        Assert.Less(Land.Stretcher.transform.position.y, carried - (StretcherProp.Carried - StretcherProp.Grounded) + 0.05f, "set down");
        Assert.AreNotEqual(PoseOverlay.None, Land.partner.Animator.Overlays & PoseOverlay.Cover);
        TouchInput.Release(TouchAction.Interact);
        yield return WaitSeconds(1f);
        Assert.AreEqual(carried, Land.Stretcher.transform.position.y, 0.1f, "taken up again");
        Assert.AreEqual(PoseOverlay.None, Land.partner.Animator.Overlays & PoseOverlay.Cover);
    }

    [UnityTest]
    [Timeout(180000)]
    public IEnumerator Staying_up_or_covering_under_a_wall_is_marked_and_costs_no_condition()
    {
        var mila = Case("mila").Survivor;
        Me.Teleport(Land.openGround.OrderBy(p => Vector3.Distance(p, Case("mila").transform.position)).First(), 0f);
        float before = mila.Condition.Condition01;
        JumpTo(ShakesAt - 0.5f);
        yield return WaitUntil(() => Me.IsStumbling, 6f, "being thrown");
        Assert.AreEqual(CrewDecisions.Shelter.NotCovered, Land.Decisions.shelter);
        Assert.AreEqual(1, RescueManager.Instance.Safety().NotCovered);
        yield return WaitUntil(() => Aftershock.IsOver, 14f, "the end");
        Assert.AreEqual(1, RescueManager.Instance.Safety().NotCovered, "one mark, however long");
        Assert.Greater(mila.Condition.Condition01, before - 0.1f);

        yield return LoadQuake(RescueItemId.Radio);
        Assert.AreEqual(CrewDecisions.Shelter.None, Land.Decisions.shelter);
        // Right up against the wall that is about to come down.
        var wall = Object.FindObjectsByType<Crumble>(FindObjectsSortMode.None).First(c => c.name == "Aftershock wall");
        Vector3 street = Land.road.OrderBy(p => Vector3.Distance(p, wall.transform.position)).First();
        Me.Teleport(Vector3.MoveTowards(wall.transform.position, street, 1.2f), 0f);
        JumpTo(ShakesAt - 0.5f);
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => Me.IsStumbling, 6f, "the warning to get away from it");
        Assert.AreEqual(CrewDecisions.Shelter.UnderSomething, Land.Decisions.shelter);
        yield return WaitUntil(() => Aftershock.SecondsLeft < 3f, 12f, "most of it");
        Assert.IsFalse(wall.Done && wall.LandsWithin(Me.transform.position, 0.5f), "nothing comes down on somebody");
    }

    [UnityTest]
    public IEnumerator Every_marked_place_is_open_and_a_new_game_or_a_pause_in_cover_leaves_nothing_behind()
    {
        Assert.Greater(Land.openGround.Length, 200);
        var not = Land.openGround.Select(p => (p, why: OpenGround.TooNear(p))).Where(x => x.why != null).Select(x => x.p + " " + x.why).ToArray();
        Assert.IsEmpty(not, string.Join("\n", not));

        JumpTo(ShakesAt - 4f);
        yield return WaitUntil(() => Land.SafeSpot.HasValue, 2f, "the warning");
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => Me.Covers, 1f, "getting down");
        GamePause.Pause();
        yield return new WaitForSecondsRealtime(0.5f);
        GamePause.Resume();
        yield return LoadQuake(RescueItemId.Radio);
        TouchInput.Reset();
        yield return null;
        Assert.IsFalse(Me.Covers);
        Assert.IsFalse(Me.Busy);
        Assert.IsFalse(Land.SafeSpot.HasValue);
        Assert.IsFalse(ClosedStreet.IsClosed);
        Assert.IsNull(GameObject.Find("Open ground"));
    }

    // ------------------------------------------------------------------ the closed street

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator The_closed_street_stops_vehicles_not_people_and_every_vehicle_gets_out_of_it()
    {
        var closed = ClosedStreet.Instance;
        // While a vehicle stands under it, it waits.
        Put(Tractor, closed.before.Last(), closed.beyond.Last() - closed.before.Last());
        Vector3 inTheOpen = Land.openGround.OrderBy(p => Vector3.Distance(p, closed.before[0])).First();
        Me.Teleport(inTheOpen, 0f);
        JumpTo(ShakesAt + 0.5f);
        yield return WaitUntil(() => Aftershock.IsOver, 14f, "the end of it");
        yield return WaitSeconds(1f);
        Assert.IsFalse(closed.fall.Done, "a vehicle is under it");
        Assert.IsFalse(ClosedStreet.IsClosed);
        Put(Tractor, closed.before[0], closed.before[1] - closed.before[0]);
        yield return WaitUntil(() => ClosedStreet.IsClosed, 6f, "the wall to come down");
        yield return WaitSeconds(0.5f);

        // On foot there is a way past, and no long one.
        var path = new NavMeshPath();
        NavMesh.SamplePosition(closed.before.Last(), out var a, 6f, NavMesh.AllAreas);
        NavMesh.SamplePosition(closed.beyond.Last(), out var b, 6f, NavMesh.AllAreas);
        NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
        Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status);
        Assert.Less(path.corners.Zip(path.corners.Skip(1), Vector3.Distance).Sum(), 25f);

        // A vehicle is stopped by it.
        var bot = new QuakeBot { onLog = l => Debug.Log("[quake] " + l) };
        Vector3 along = (closed.beyond.Last() - closed.before.Last()).normalized;
        // The narrowest vehicle, in the middle of what is left open.
        Vector3 gap = (path.corners.OrderBy(p => Vector3.Distance(p, closed.transform.position)).First());
        Put(Ambulance, gap - along * 9f + Vector3.up * 0.3f, along);
        yield return Take(Ambulance);
        TouchInput.Stick = Vector2.up;
        yield return WaitSeconds(5f);
        TouchInput.Stick = Vector2.zero;
        Assert.Less(Vector3.Dot(Ambulance.transform.position - closed.before.Last(), along), 3.5f, "it does not get through");

        // The way round is known, and from the evacuation area each of the three gets out of the street.
        Assert.IsTrue(ClosedStreet.GoRound(closed.before.Last(), Case("nida").transform.position, out var first));
        Assert.Less(Vector3.Distance(first, closed.before[0]), 1f, "back out of their end first");
        Vector3 field = HandoverPoint.For(Triage.Green).transform.position;
        Vector3 stop = closed.before.OrderBy(p => Vector3.Distance(p, field)).First();
        Put(Tractor, Land.road[0], Vector3.forward);
        foreach (var v in new[] { Truck, Ambulance, Tractor })
        {
            if (Me.IsMounted) Me.Vehicle.Exit(Me);
            foreach (var other in RescueVehicle.All) if (other != v) Put(other, HandoverPoint.For(Triage.Red).transform.position + Vector3.right * (other.kind == VehicleKind.Tractor ? 30f : 45f), Vector3.forward);
            Put(v, stop, along);
            yield return Take(v);
            float from = Time.time;
            yield return bot.DriveTo(() => closed.before[0], 4f, "the end of the street", null, 45f, v.kind != VehicleKind.Tractor);
            Debug.Log("[quake] " + v.displayName + " out in " + (Time.time - from).ToString("0.0") + " s");
            Assert.Less(Time.time - from, 30f, v.displayName + ": " + string.Join("\n", QuakeBot.Transcript));
        }
    }

    [UnityTest]
    public IEnumerator With_Reduce_Motion_the_camera_does_not_shake()
    {
        GameSettings.ReduceMotion = true;
        JumpTo(ShakesAt + 0.2f);
        yield return WaitUntil(() => Aftershock.Shaking, 4f, "the shaking");
        for (int i = 0; i < 30; i++)
        {
            Assert.AreEqual(Vector3.zero, Aftershock.CameraShake);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ the whole mission

    [UnityTest]
    [Explicit("Plays the whole mission in real time, up to eighteen minutes: run it by name, with the Game view showing.")]
    [Timeout(1500000)]
    public IEnumerator The_bot_saves_all_ten_with_a_minute_to_spare([Values(true, false)] bool withTheNeighbours)
    {
        string folder = Path.Combine(Application.dataPath, "..", "Temp", "QuakeBot");
        Directory.CreateDirectory(folder);
        var bot = new QuakeBot { asks = withTheNeighbours, onLog = l => Debug.Log("[quake] " + l), onMoment = name => Shot(folder, name) };
        try { yield return bot.PlayMission(); }
        finally { bot.Stop(); File.WriteAllLines(Path.Combine(folder, "log.txt"), QuakeBot.Transcript); }
        var m = RescueManager.Instance;
        string log = string.Join("\n", QuakeBot.Transcript);
        Assert.AreEqual(10, m.Evacuated, log);
        Assert.LessOrEqual(m.Elapsed, m.timeLimit - 60f, log);
    }

    static IEnumerator Shot(string folder, string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null;
        yield return null;
    }
}
