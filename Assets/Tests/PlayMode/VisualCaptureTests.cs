using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>
/// The fixed views the visual work is judged by: the same places, lens and storm every time, so two sets of pictures can be
/// compared side by side. Not a pass/fail test, so it only runs when asked for by name. BAYANIHAN_SHOTS says where the
/// pictures and views.csv go (default Screenshots/VisualOverhaul/latest). See Docs/Workflows/Visual Captures.md.
/// </summary>
[Explicit, Category("Visual")]
public class VisualCaptureTests
{
    struct View
    {
        public string name;
        public Vector3 at, look;
        public float fov;
        public View(string name, Vector3 at, Vector3 look, float fov = 60f) { this.name = name; this.at = at; this.look = look; this.fov = fov; }
    }

    // Metres east (x) and north (z) of the Barangay Hall. The flood is at y = 0. Never move one: add another instead.
    static readonly View[] Mabuhay =
    {
        new View("01_hall_start", new Vector3(-27f, 4.2f, 2.5f), new Vector3(-6f, 2.2f, 12f)),
        new View("02_bagumbayan_east", new Vector3(-44f, 2.6f, -5f), new Vector3(20f, 1.5f, 21f)),
        new View("03_bagumbayan_west", new Vector3(-20f, 2.6f, 5f), new Vector3(-90f, 1.5f, -22f)),
        new View("04_mapalad", new Vector3(-20f, 2.6f, -29f), new Vector3(-110f, 1.5f, -50f)),
        new View("05_nena_roof", new Vector3(-73f, 2.2f, -13f), new Vector3(-80.7f, 4.5f, -24f)),
        new View("06_ben_post", new Vector3(-53f, 2f, -8.5f), new Vector3(-60.3f, 0.8f, -13.7f)),
        new View("07_loyola_shops", new Vector3(110f, 2.8f, -66f), new Vector3(190f, 2.5f, -56f)),
        new View("08_hebron_houses", new Vector3(-12.5f, 2.8f, -105f), new Vector3(12f, 2f, -205f)),
        new View("09_waltermart", new Vector3(-5f, 9f, 55f), new Vector3(40f, 6f, 160f)),
        new View("10_rooftops", new Vector3(-60f, 32f, -80f), new Vector3(30f, 0f, 40f)),
        new View("11_waterline", new Vector3(-34f, 0.7f, -1.5f), new Vector3(-60f, 0.5f, -12f), 50f),
    };

    // The same for the earthquake's street: dry ground is at about y = -1.
    static readonly View[] Quake =
    {
        new View("01_station_on_hebron", new Vector3(-6.6f, 1.7f, -141.7f), new Vector3(-2.7f, 0.4f, -124.2f)),
        new View("02_down_hebron", new Vector3(-6.4f, 1.9f, -125.2f), new Vector3(5.8f, 1.4f, -178.8f)),
        new View("03_rosing", new Vector3(39.6f, 1.4f, -80.4f), new Vector3(49.2f, 0f, -84.7f)),
        new View("04_kitchen_fire", new Vector3(88.1f, 1.5f, -252.4f), new Vector3(91.5f, 0.3f, -239.7f)),
        new View("05_ben_slab", new Vector3(195.2f, 1.5f, -59.9f), new Vector3(187.3f, 0f, -68.1f)),
        new View("06_espiritu", new Vector3(250.4f, 1.8f, -56.5f), new Vector3(265.6f, 0f, -98.9f)),
        new View("07_dodong_wall", new Vector3(188.5f, 1.5f, -176.3f), new Vector3(179.0f, 0f, -175.2f)),
        new View("08_capanayan_tree_and_line", new Vector3(127.3f, 1.7f, -72.3f), new Vector3(133.9f, 0f, -94.4f)),
        new View("09_tonyo", new Vector3(133.2f, 1.3f, -95.6f), new Vector3(139.1f, 0f, -100.6f)),
        new View("10_school", new Vector3(68.3f, 1.8f, -179.6f), new Vector3(58.5f, 0.5f, -165.1f)),
        new View("11_exit", new Vector3(260.0f, 1.6f, -44.7f), new Vector3(276.8f, 0.5f, -33.6f)),
        new View("12_skyline", new Vector3(89.9f, 9f, -244.5f), new Vector3(54.3f, 1f, -207.9f)),
    };

    // The same for the fire's street: from the station's end, the row from both sides, the alley behind it, the store, the hall.
    static readonly View[] Fire =
    {
        new View("01_station_end", new Vector3(172.4f, 1.3f, 7.3f), new Vector3(59.6f, 4f, -20.0f)),
        new View("02_row_from_east", new Vector3(73.1f, 1.1f, -11.4f), new Vector3(59.0f, 0.9f, -22.2f)),
        new View("03_row_from_west", new Vector3(45.2f, 1.1f, -17.2f), new Vector3(61.9f, 0.9f, -21.6f)),
        new View("04_row_front", new Vector3(58.5f, 1.0f, -14.6f), new Vector3(59.9f, 1.0f, -22.0f), 80f),
        new View("05_alley_from_east", new Vector3(74.6f, 0.8f, -29.1f), new Vector3(56.9f, 0f, -32.2f)),
        new View("06_alley_from_west", new Vector3(50.6f, 0.8f, -34.0f), new Vector3(68.7f, 0f, -30.0f)),
        new View("07_store", new Vector3(57.6f, 1.0f, -17.9f), new Vector3(49.5f, 0.4f, -13.4f)),
        new View("08_footpath", new Vector3(0.7f, 1.2f, -29.3f), new Vector3(-7.0f, 0f, -11.5f)),
        new View("09_hall", new Vector3(-10.8f, 1.4f, 10.7f), new Vector3(-15.6f, 0.2f, -1.5f)),
        new View("10_skyline", new Vector3(82.5f, 9f, -2.1f), new Vector3(58.8f, 1f, -26.3f)),
    };

    // The middle unit just knocked down, from as low as the crew goes under its smoke.
    static readonly View[] FireSmoke =
    {
        new View("11_kitchen_crouching", new Vector3(60.7f, -0.1f, -23.1f), new Vector3(59.9f, -0.5f, -26.3f), 65f),
        new View("12_back_room_crouching", new Vector3(60.5f, -0.1f, -27.5f), new Vector3(62.6f, -0.6f, -29.2f), 65f),
    };

    // Everything out and the smoke gone; the east unit has lost its roof.
    static readonly View[] FireAfter =
    {
        new View("13_sala_standing", new Vector3(59.0f, 0.7f, -20.7f), new Vector3(61.0f, 0f, -24.8f), 70f),
        new View("14_kitchen_standing", new Vector3(61.6f, 0.7f, -24.0f), new Vector3(60.2f, -0.2f, -27.0f), 70f),
        new View("15_burnt_out_front", new Vector3(66.1f, 1.1f, -12.1f), new Vector3(64.3f, 1.0f, -21.1f)),
        new View("17_white_house", new Vector3(50.5f, 0.8f, -14.5f), new Vector3(48.4f, 1.0f, -25.0f), 65f),
        new View("18_back_shacks", new Vector3(50.4f, 0.9f, -34.0f), new Vector3(64.7f, 0f, -36.3f), 65f),
        new View("16_burnt_out_inside", new Vector3(64.0f, 0.7f, -19.8f), new Vector3(64.3f, 0.8f, -25.2f), 70f),
    };

    static readonly View[] Manila =
    {
        new View("20_manila_boat", new Vector3(float.NaN, 0f, 0f), Vector3.zero),
    };

    // 16:9, or what BAYANIHAN_SIZE asks for: 2000x900 is a long phone.
    static readonly int[] Size = (System.Environment.GetEnvironmentVariable("BAYANIHAN_SIZE") ?? "1600x900").Split('x').Select(int.Parse).ToArray();
    static int Width => Size[0];
    static int Height => Size[1];

    // Always the DEFAULT look, whatever the COLOR setting is on this computer, or two sets cannot be compared.
    // BAYANIHAN_COLOR=1 or 2 takes VIBRANT or STORMY instead.
    // BAYANIHAN_NOTCH=1 keeps the screens clear of a notch and a home bar, with the joystick on the right.
    ControlSide side;

    [SetUp] public void DefaultColours()
    {
        ColorGrade.Override = int.TryParse(System.Environment.GetEnvironmentVariable("BAYANIHAN_COLOR"), out int look) ? look : 0;
        side = GameSettings.Side;
        if (System.Environment.GetEnvironmentVariable("BAYANIHAN_NOTCH") != "1") return;
        SafeArea.Simulated = new Rect(0.05f, 0.05f, 0.9f, 0.95f);
        GameSettings.Side = ControlSide.JoystickRight;
    }

    [TearDown] public void OwnColours()
    {
        ColorGrade.Override = null;
        SafeArea.Simulated = null;
        GameSettings.Side = side;
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator Mabuhay_views()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        yield return Capture(Mabuhay, "mabuhay");
        MabuhayTestHelpers.Restore();
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator Earthquake_views()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        yield return Capture(Quake, "quake");
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        yield return WaitSeconds(1.5f);
        var touch = GameSettings.Touch;
        if (Phone != "") GameSettings.Touch = TouchMode.On;             // with the joystick, as on a phone
        yield return WithUi(Path.Combine(Folder(), "screen_quake_hud" + Phone + ".png"));
        // Beside each vehicle, then at its wheel: how big it is on the street, and what the buttons say.
        var me = FootRescuer.Instance;
        foreach (var v in RescueVehicle.All.ToArray())
        {
            me.Teleport(v.transform.position + v.transform.right * (v.hull.size.x * 0.5f + 1.2f) - v.transform.forward * 1.5f, v.transform.eulerAngles.y - 20f);
            yield return WaitSeconds(1.2f);
            yield return WithUi(Path.Combine(Folder(), "screen_quake_beside_" + v.kind + Phone + ".png"));
            v.Enter(me);
            yield return WaitSeconds(2.5f);
            yield return WithUi(Path.Combine(Folder(), "screen_quake_driving_" + v.kind + Phone + ".png"));
            v.Exit(me);
        }
        // Before each thing in the way: which vehicle it takes.
        foreach (var o in Obstacle.All.ToArray())
        {
            Vector3 at = LandMission.Instance.road.OrderBy(p => Vector3.Distance(p, o.transform.position)).First(p => Vector3.Distance(p, o.transform.position) > 6f);
            Vector3 to = o.transform.position - at;
            me.Teleport(at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            yield return WaitSeconds(1.2f);
            yield return WithUi(Path.Combine(Folder(), "screen_quake_clue_" + o.holds[0] + Phone + ".png"));
        }
        var hurt = LandCase.All.First(c => c.id == "rosing");
        me.Teleport(hurt.Middle + Vector3.forward * 1.6f + Vector3.right * 1.1f, 200f);
        yield return WaitSeconds(1.2f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_check" + Phone + ".png"));
        // Somebody walking along, behind a vehicle they can ride in.
        var walker = LandCase.All.First(c => c.id == "nico");
        var truck = LandMission.Vehicle(VehicleKind.FireTruck);
        me.Teleport(truck.RearPoint - truck.transform.forward * 3f, truck.transform.eulerAngles.y);
        walker.transform.position = me.transform.position + me.transform.right * 1.5f;
        GameplayTestHelpers.Invoke(walker, "Assess");
        GameplayTestHelpers.Invoke(walker, "Follow");
        yield return WaitSeconds(1.2f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_passenger" + Phone + ".png"));
        EarthquakeMissionTests.JumpTo(MissionDefinition.Current.aftershockAt - 2.5f);
        yield return WaitSeconds(1.2f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_birds" + Phone + ".png"));
        EarthquakeMissionTests.JumpTo(MissionDefinition.Current.aftershockAt + 1f);
        yield return WaitUntil(() => Aftershock.Shaking, 4f, "the shaking");
        yield return WaitSeconds(6f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_aftershock" + Phone + ".png"));
        GameSettings.Touch = touch;
        MabuhayTestHelpers.Restore();
    }

    /// <summary>What the crew decides in the earthquake: giving the tag, and what the later phases add.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Earthquake_decisions()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        var touch = GameSettings.Touch;
        if (Phone != "") GameSettings.Touch = TouchMode.On;
        var me = FootRescuer.Instance;
        // Giving the tag: somebody on their feet, and somebody lying down.
        foreach (var id in new[] { "mila", "tonyo" })
        {
            var who = LandCase.All.First(c => c.id == id);
            me.Teleport(who.Middle + Vector3.right * 1.4f, 270f);
            LandMission.Instance.StartCheck(who);
            yield return WaitSeconds(2.8f);
            yield return WithUi(Path.Combine(Folder(), "screen_quake_tag_" + id + Phone + ".png"));
            me.Teleport(me.transform.position + Vector3.right * 2f, 270f);
        }
        // The wall on Dodong: the first block, and the second step in the mark.
        var wall = QuakeBot.Find<LiftTarget>("dodong");
        me.Teleport(wall.transform.position + wall.transform.right * 2.4f + wall.transform.forward * 1.6f, wall.transform.eulerAngles.y - 150f);
        yield return WaitSeconds(1f);
        GameplayTestHelpers.Invoke(wall, "SetWedge");
        yield return WaitSeconds(2.5f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_kalso" + Phone + ".png"));
        var tractor = LandMission.Vehicle(VehicleKind.Tractor);
        Vector3 street = LandMission.Instance.road.OrderBy(p => Vector3.Distance(p, wall.transform.position)).First();
        EarthquakeMissionTests.Put(tractor, street, wall.transform.position - street);
        tractor.Enter(me);
        yield return WaitSeconds(2f);
        var bot = new QuakeBot();
        yield return bot.LiftStep(wall);
        TouchInput.Press(TouchAction.Throw);
        yield return WaitUntil(() => wall.InMark, 5f, "the mark");
        yield return WithUi(Path.Combine(Folder(), "screen_quake_lift" + Phone + ".png"));
        TouchInput.Release(TouchAction.Throw);
        yield return WaitUntil(() => !wall.SettingBlock && wall.Rise <= 0f, 5f, "the block");
        while (!wall.Cleared) yield return bot.LiftStep(wall);
        tractor.Exit(me);
        me.Teleport(wall.transform.position + wall.transform.right * 2.4f + wall.transform.forward * 1.6f, wall.transform.eulerAngles.y - 150f);
        yield return WaitSeconds(1.5f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_lifted" + Phone + ".png"));
        GameSettings.Touch = touch;
        MabuhayTestHelpers.Restore();
    }

    /// <summary>The aftershock from the ground: the way to open ground, everybody down, and the street it closes.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Earthquake_cover()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        var touch = GameSettings.Touch;
        if (Phone != "") GameSettings.Touch = TouchMode.On;
        var me = FootRescuer.Instance;
        var mila = LandCase.All.First(c => c.id == "mila");
        var bot = new QuakeBot();
        EarthquakeMissionTests.BringTheAmbulance(mila);
        me.Teleport(mila.Middle + Vector3.right * 1.2f, 270f);
        yield return bot.SeeTo("mila");
        yield return bot.Do("Mila", () => LandMission.Instance.Burden == mila);
        yield return WaitSeconds(1f);
        EarthquakeMissionTests.JumpTo(MissionDefinition.Current.aftershockAt - Aftershock.WarningSeconds + 0.1f);
        yield return WaitUntil(() => LandMission.Instance.SafeSpot.HasValue, 3f, "the warning");
        yield return WaitSeconds(0.4f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_open_ground" + Phone + ".png"));
        LandMission.Instance.StartCoroutine(bot.Cover());
        yield return WaitUntil(() => Aftershock.Shaking, 10f, "the shaking");
        yield return WaitSeconds(1.5f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_cover" + Phone + ".png"));
        yield return WaitUntil(() => Aftershock.IsOver, 14f, "the end of it");
        TouchInput.ReleaseAll();
        var closed = ClosedStreet.Instance;
        Vector3 along = (closed.beyond.Last() - closed.before.Last()).normalized;
        me.Teleport(closed.before.Last() - along * 7f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);
        yield return WaitUntil(() => ClosedStreet.IsClosed, 6f, "the street to close");
        yield return WaitSeconds(6f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_closed" + Phone + ".png"));
        GameSettings.Touch = touch;
        MabuhayTestHelpers.Restore();
    }

    /// <summary>Calling and listening from afar and nearer, and the neighbours: asked, clearing, and with the stretcher.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Earthquake_people()
    {
        yield return EarthquakeMissionTests.LoadQuake(RescueItemId.Radio, RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge);
        var touch = GameSettings.Touch;
        if (Phone != "") GameSettings.Touch = TouchMode.On;
        var me = FootRescuer.Instance;
        var land = LandMission.Instance;
        var bot = new QuakeBot();
        var ben = LandCase.All.First(c => c.id == "ben");
        foreach (var (name, metres) in new[] { ("far", 48f), ("near", 28f) })
        {
            Vector3 at = land.road.OrderBy(p => Mathf.Abs(Vector3.Distance(p, ben.transform.position) - metres)).First();
            me.Teleport(at, Quaternion.LookRotation(ben.transform.position - at).eulerAngles.y + 70f);
            yield return WaitSeconds(1.5f);
            yield return WaitUntil(() => land.CanCall && land.Listening.ReadyIn <= 0f, 10f, "CALL");
            yield return bot.Tap(TouchAction.Throw);
            yield return WaitUntil(() => land.Listening.Shown, 5f, "an answer");
            yield return WaitSeconds(0.6f);
            yield return WithUi(Path.Combine(Folder(), "screen_quake_listen_" + name + Phone + ".png"));
        }

        var mila = LandCase.All.First(c => c.id == "mila");
        var gate = Helpers.All.First(h => h.street == "Espiritu Street");
        EarthquakeMissionTests.BringTheAmbulance(mila);
        me.Teleport(mila.Middle + mila.transform.forward * 1.8f, 0f);
        bot.asks = false;
        yield return bot.WalkTo(() => mila.Middle, 1.7f, "mila", null, 5f);
        yield return bot.CheckAndTag(mila);
        Vector3 before = gate.Middle + mila.transform.forward * 3.5f;
        me.Teleport(before, Quaternion.LookRotation(gate.Middle - before).eulerAngles.y);
        yield return WaitSeconds(2f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_ask" + Phone + ".png"));
        yield return bot.Do("ask the neighbours", () => gate.Now != Helpers.Job.None);
        before = mila.transform.position + mila.transform.forward * 5f;
        me.Teleport(before, mila.transform.eulerAngles.y + 180f);
        var rubble = QuakeBot.Find<HandRubble>("mila");
        yield return WaitUntil(() => rubble.Left <= 3, 14f, "the neighbours at work");
        yield return WithUi(Path.Combine(Folder(), "screen_quake_clear" + Phone + ".png"));

        var dodong = LandCase.All.First(c => c.id == "dodong");
        var pair = Helpers.All.First(h => h.street == "A. Laurora Street");
        yield return EarthquakeMissionTests.DodongOnTheStretcher(bot, 30f);
        yield return bot.Ask(pair);
        yield return WaitUntil(() => dodong.With != null, 10f, "them to take the stretcher");
        yield return WaitSeconds(3f);
        Vector3 street = land.road.OrderBy(p => Mathf.Abs(Vector3.Distance(p, dodong.transform.position) - 7f)).First();
        me.Teleport(street, Quaternion.LookRotation(dodong.transform.position - street).eulerAngles.y);
        yield return WaitSeconds(0.6f);
        yield return WithUi(Path.Combine(Folder(), "screen_quake_carry" + Phone + ".png"));
        GameSettings.Touch = touch;
        MabuhayTestHelpers.Restore();
    }

    /// <summary>Fire Mission 1: the street while the middle unit burns, its rooms under the smoke, and what is left afterwards.</summary>
    [UnityTest, Timeout(900000)]
    public IEnumerator Fire_views()
    {
        yield return LoadFire();
        yield return Capture(Fire, "fire");

        yield return LoadFire();
        var units = FireGround.Instance.units;
        units[0].Douse(20f);
        FootRescuer.Instance.Teleport(units[0].transform.TransformPoint(new Vector3(-0.7f, 0f, -1.2f)), units[0].transform.eulerAngles.y + 180f);
        yield return Capture(FireSmoke, "fire_smoke");

        yield return LoadFire();
        units = FireGround.Instance.units;
        units[1].Ignite(1f);
        units[1].FallIn();
        foreach (var u in units) { u.Douse(200f); u.Douse(200f); }          // knocked down, then out
        yield return WaitSeconds(4f);
        units[3].Ignite(1f);
        yield return WaitSeconds(6f);
        yield return Capture(FireAfter, "fire_after");
        MabuhayTestHelpers.Restore();
    }

    /// <summary>The fire's HUD: on foot, at the wheel by the hydrant, with the nozzle, bent under the smoke, searching, and at the hall.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Fire_screens()
    {
        yield return LoadFire();
        var touch = GameSettings.Touch;
        if (Phone != "") GameSettings.Touch = TouchMode.On;
        yield return WaitSeconds(1.5f);
        yield return WithUi(Shot("screen_fire_hud"));

        var me = FootRescuer.Instance;
        var bot = new QuakeBot();
        var middle = FireGround.Instance.units[0];
        var row = middle.transform;
        var truck = LandMission.Vehicle(VehicleKind.FireTruck);
        var park = GameObject.Find("Quake Places/Best_Parking").transform;
        EarthquakeMissionTests.Put(truck, park.position, park.forward);
        truck.Enter(me);
        yield return WaitSeconds(2f);
        yield return WithUi(Shot("screen_fire_hydrant"));
        yield return bot.Do("connect the hydrant", () => truck.Hose.Connected);
        yield return bot.GetOut();
        me.Teleport(truck.RearPoint, truck.transform.eulerAngles.y);
        yield return bot.Do("take the nozzle", () => HandLine.InHand);
        me.Teleport(middle.JobAt + row.forward * 3.5f, row.eulerAngles.y + 180f);
        yield return WaitSeconds(1f);
        TouchInput.Press(TouchAction.Throw);
        yield return WaitSeconds(1.5f);
        yield return WithUi(Shot("screen_fire_nozzle"));
        yield return WaitUntil(() => !middle.Burning, 20f, "the fire to be knocked down");
        TouchInput.Release(TouchAction.Throw);
        yield return bot.Do("give your partner the nozzle", () => !HandLine.InHand);

        var rico = LandCase.All.First(c => c.id == "rico");
        me.Teleport(rico.Middle + row.forward * 1.5f, row.eulerAngles.y + 180f);
        yield return WaitSeconds(1.5f);
        yield return WithUi(Shot("screen_fire_smoke"));
        var bed = Object.FindFirstObjectByType<HidingPlaces>().places[2];
        me.Teleport(bed.position, bed.eulerAngles.y);
        yield return WaitSeconds(1.5f);
        yield return WithUi(Shot("screen_fire_search"));

        var hall = HandoverPoint.For(Triage.Green).transform;
        me.Teleport(hall.position + hall.forward * 7f, hall.eulerAngles.y + 180f);
        yield return WaitSeconds(1.5f);
        yield return WithUi(Shot("screen_fire_hall"));
        GameSettings.Touch = touch;
        TouchInput.Reset();
        MabuhayTestHelpers.Restore();
    }

    /// <summary>What the fire's people wear and do, close by: Rico in arms and the Maskara, Bimbo by the hand, Celso's cane, the crowd.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Fire_people()
    {
        yield return LoadFire();
        GameplayQuality.Apply(GameplayQuality.For(1));
        var fire = FireGround.Instance;
        var row = fire.units[0].transform;
        var me = FootRescuer.Instance;
        var bot = new QuakeBot();
        foreach (var u in fire.units) u.Douse(20f);
        var eye = new GameObject("People camera").AddComponent<Camera>();
        eye.CopyFrom(Camera.main);
        eye.enabled = false;
        eye.fieldOfView = 40f;
        eye.targetTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        void Snap(string name, Vector3 of, Vector3 from)
        {
            eye.transform.SetPositionAndRotation(of + from, Quaternion.LookRotation(-from));
            eye.Render();
            Save(eye.targetTexture, Path.Combine(Folder(), "fire_people_" + name + ".png"));
        }

        var rico = QuakeBot.Case("rico");
        me.Teleport(rico.transform.position - row.right * 0.8f, row.eulerAngles.y);
        yield return WaitSeconds(1f);
        Snap("mask", me.transform.position + Vector3.up * 1f, me.transform.forward * 1.5f + Vector3.up * 0.1f);
        yield return bot.CheckAndTag(rico);
        yield return bot.Do("carry Rico", () => rico.State == LandCase.Step.InArms);
        yield return bot.WalkTo(() => row.TransformPoint(new Vector3(-0.7f, 0f, 4f)), 0.5f, "the street", null, 25f);
        Vector3 mid = me.transform.position + Vector3.up * 1f;
        Snap("carry_front", mid, me.transform.forward * 3f + Vector3.up * 0.3f);
        Snap("carry_side", mid, me.transform.right * 3f + Vector3.up * 0.5f);
        yield return bot.Do("set Rico down", () => LandMission.Instance.Burden == null);

        var hiding = Object.FindFirstObjectByType<HidingPlaces>();
        me.Teleport(hiding.places[2].position, hiding.places[2].eulerAngles.y);
        yield return bot.Do("search the bed", () => hiding.Found);
        yield return bot.Do("calm Bimbo", () => hiding.Cleared);
        yield return bot.Lead("bimbo");
        yield return bot.WalkTo(() => row.TransformPoint(new Vector3(-0.7f, 0f, 3f)), 0.5f, "the street", null, 25f);
        yield return bot.WalkTo(() => row.TransformPoint(new Vector3(-7f, 0f, 4f)), 0.5f, "along the street", () => Vector3.Distance(me.transform.position, row.TransformPoint(new Vector3(-0.7f, 0f, 3f))) > 3f, 15f);
        mid = me.transform.position + Vector3.up * 0.8f;
        Snap("hand", mid, me.transform.forward * 3f + Vector3.up * 0.4f);
        Snap("hand_side", mid, me.transform.right * -3f + Vector3.up * 0.4f);

        var tank = Object.FindFirstObjectByType<HotTank>();
        tank.Douse(100f);
        me.Teleport(fire.units[2].transform.TransformPoint(new Vector3(-4.4f, 0f, -11.6f)), 0f);
        yield return bot.Lead("celso");
        yield return bot.WalkTo(() => fire.units[2].transform.TransformPoint(new Vector3(2f, 0f, -12f)), 0.5f, "the alley", null, 12f);
        yield return WaitSeconds(0.5f);
        var celso = QuakeBot.Case("celso").transform;
        Snap("cane", celso.position + Vector3.up * 0.9f, celso.forward * 2.6f + celso.right * 1f + Vector3.up * 0.3f);

        var crowd = Object.FindFirstObjectByType<CrowdLine>();
        Vector3 all = Vector3.zero, faces = Vector3.zero;
        foreach (var n in crowd.crowd) { all += n.transform.position / crowd.crowd.Length; faces += n.transform.forward / crowd.crowd.Length; }
        Snap("crowd", all + Vector3.up * 1.2f, faces.normalized * 6f + Vector3.up * 0.6f);
        Snap("tanod", crowd.tanod.transform.position + Vector3.up * 1.1f, crowd.tanod.transform.forward * 3f + Vector3.up * 0.3f);
        MabuhayTestHelpers.Restore();
    }

    static IEnumerator LoadFire() => FireMissionTests.LoadFire(RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar);

    [UnityTest, Timeout(600000)]
    public IEnumerator Manila_view()
    {
        yield return LoadGameplay();
        yield return Capture(Manila, "manila");
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator Screens()
    {
        foreach (string scene in new[] { "MainMenu", "Loadout" })
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            yield return WaitSeconds(5f);
            if (scene == "MainMenu") yield return MenuFilm();
            yield return WithUi(Path.Combine(Folder(), "screen_" + scene.ToLowerInvariant() + Phone + ".png"));
        }
        PlayerRescuer.StartAboardOverride = null;           // at the helm, as the game starts
        LoadoutState.Clear();
        MapChoice.Select(MapChoice.MabuhayId);
        yield return SceneManager.LoadSceneAsync(MapChoice.MabuhayScene, LoadSceneMode.Single);
        yield return WaitSeconds(4f);
        yield return WithUi(Path.Combine(Folder(), "screen_hud" + Phone + ".png"));
        TouchInput.Stick = Vector2.up;                      // under way, for the wake and the spray
        yield return WaitSeconds(3f);
        yield return WithUi(Path.Combine(Folder(), "screen_underway" + Phone + ".png"));
        TouchInput.Stick = Vector2.zero;
        MabuhayTestHelpers.Restore();
    }

    /// <summary>The two land missions' loadouts, packed: the fire's five cards and the earthquake's six.</summary>
    [UnityTest, Timeout(300000)]
    public IEnumerator Land_loadouts()
    {
        foreach (string map in new[] { MapChoice.FireId, MapChoice.QuakeId })
        {
            Time.timeScale = 1f;
            LoadoutState.Clear();
            MapChoice.Select(map);
            yield return SceneManager.LoadSceneAsync(SceneFlow.Loadout, LoadSceneMode.Single);
            yield return WaitSeconds(1f);
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)) if (b.name == "Button_RECOMMENDED_PACK") b.onClick.Invoke();
            yield return WaitSeconds(4f);
            yield return WithUi(Path.Combine(Folder(), "screen_loadout_" + map + Phone + ".png"));
        }
        MapChoice.Reset();
        LoadoutState.Clear();
    }

    /// <summary>The menu's pages, the swimmer's view, the pause menu and the end screen.</summary>
    [UnityTest, Timeout(600000)]
    public IEnumerator Pages()
    {
        // Not the Account scene: opening it signs in as whoever used the game last on this computer.
        foreach (string page in new[] { "HOW TO PLAY", "SETTINGS", "CREDITS", "PLAY" })
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            yield return WaitSeconds(3f);
            Press(page);
            yield return new WaitForSecondsRealtime(1f);
            yield return WithUi(Shot("page_" + page.ToLowerInvariant().Replace(' ', '_')));
        }

        var view = GameSettings.SwimView;
        yield return MabuhayTestHelpers.LoadMabuhay();      // in the water, beside the boat
        foreach (PlayerRescuer.PovMode mode in System.Enum.GetValues(typeof(PlayerRescuer.PovMode)))
        {
            GameSettings.SwimView = mode;
            yield return WaitSeconds(1.5f);
            yield return WithUi(Shot("page_swim_" + mode.ToString().ToLowerInvariant()));
        }
        GameSettings.SwimView = view;

        var pause = Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        pause.Open();
        yield return new WaitForSecondsRealtime(1f);
        yield return WithUi(Shot("page_pause"));
        pause.Close();
        SetTimeLeft(0.05f);
        yield return WaitUntil(() => RescueManager.Instance.ReportVisible, 15f, "the end screen");
        yield return new WaitForSecondsRealtime(2f);
        yield return WithUi(Shot("page_report"));
        MabuhayTestHelpers.Restore();
    }

    static string Shot(string name) => Path.Combine(Folder(), name + Phone + ".png");

    static void Press(string label) => Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
        .First(b => b.GetComponentsInChildren<TMPro.TMP_Text>().Any(x => x.text == label)).onClick.Invoke();

    /// <summary>The menu film without the menu: one picture from each shot, ending on the frame Reduce Motion holds.</summary>
    static IEnumerator MenuFilm()
    {
        yield return WaitUntil(() => MenuCinematic.Current != null && MenuCinematic.Current.Started, 30f, "the menu film");
        yield return Film("menu", MenuCinematic.Current.manager.Director, 1.5f, 6f, 10f, 14f, 17.6f);
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator Intro_film()
    {
        IntroFlow.Arm();
        PlayerRescuer.StartAboardOverride = null;           // at the helm, as the game starts
        MapChoice.Select(MapChoice.MabuhayId);
        yield return SceneManager.LoadSceneAsync(MapChoice.MabuhayScene, LoadSceneMode.Single);
        yield return null;
        yield return WaitUntil(() => IntroCutscene.Current != null && IntroCutscene.Current.Started, 30f, "the intro film");
        yield return Film("intro", IntroCutscene.Current.manager.Director, 2f, 4f, 7f, 11f, 14f, 18f, 19f, 23f, 26f, 31f, 32f, 35f, 41f, 43f, 45f, 47.5f, 50f, 51f, 53f, 54.5f);
        IntroFlow.Disarm();
        CutsceneHold.Release();
        FloodLevel.Set(0f);
        ScreenFade.Clear();
        MabuhayTestHelpers.Restore();
    }

    static IEnumerator Film(string film, UnityEngine.Playables.PlayableDirector director, params float[] times)
    {
#if UNITY_EDITOR
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;       // no stand-in colours in a picture while a shader compiles
#endif
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        foreach (float at in times)
        {
            director.time = at;
            yield return WaitSeconds(0.3f);
            var cam = Camera.main;
            cam.targetTexture = rt;
            cam.Render();
            Save(rt, Path.Combine(Folder(), "film_" + film + "_" + at.ToString("00.0") + ".png"));
            cam.targetTexture = null;
        }
        rt.Release();
    }

    /// <summary>One picture with the interface in it: the overlay canvases are drawn through the camera for a moment.</summary>
    static IEnumerator WithUi(string path)
    {
        if (Phone != "") GameplayQuality.Apply(GameplayQuality.For(1));     // a phone starts on Medium; the Editor on High
        var cam = Camera.main;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                             .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.05f; }
        for (int i = 0; i < 5; i++) yield return null;
        cam.Render();
        Save(rt, path);
        foreach (var c in canvases) if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
        cam.targetTexture = null;
        rt.Release();
    }

    /// <summary>Marks the screens of a run on the phones' quality level, taken on Medium, where phones start.</summary>
    static string Phone => QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC" ? "" : "_phone";

    static string Folder()
    {
        string dir = System.Environment.GetEnvironmentVariable("BAYANIHAN_SHOTS");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/VisualOverhaul/latest"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static IEnumerator Capture(View[] views, string set)
    {
        string dir = Folder();

        yield return WaitSeconds(2.5f);                 // the storm and the camera settle
        var weather = Object.FindFirstObjectByType<TyphoonWeather>();
        if (weather != null) weather.autoLightning = false;
        yield return WaitSeconds(0.5f);
        var cam = Camera.main;
        var brain = cam.GetComponent<CinemachineBrain>();
        var all = new List<View>();                     // both of the swimmer's views, whichever one is chosen on this computer
        var view = GameSettings.SwimView;
        if (FootRescuer.Instance != null) all.Add(new View("00_on_foot", cam.transform.position, cam.transform.position + cam.transform.forward, cam.fieldOfView));
        else foreach (PlayerRescuer.PovMode mode in new[] { PlayerRescuer.PovMode.FirstPerson, PlayerRescuer.PovMode.ThirdPerson })
        {
            GameSettings.SwimView = mode;
            yield return WaitSeconds(1.5f);
            all.Add(new View(mode == PlayerRescuer.PovMode.FirstPerson ? "00_chase_camera" : "00_behind_swimmer", cam.transform.position,
                             cam.transform.position + cam.transform.forward, cam.fieldOfView));
        }
        GameSettings.SwimView = view;
        if (brain != null) brain.enabled = false;

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        var csv = new StringBuilder("view,preset,triangles,draw_calls,batches,setpass,frame_ms\n");
        all.AddRange(views.Where(v => !float.IsNaN(v.at.x)));

        int setting = GameSettings.Quality;
        foreach (int preset in new[] { 2, 1, 0 })       // High for the pictures, Medium where phones start, Low for a weak one
        {
            // High is what a PC shows and Low what a weak phone does. The Editor only offers the level of the platform it is
            // switched to, so each run takes one of the two: -buildTarget OSXUniversal for High, Android for the others.
            if (QualitySettings.names[QualitySettings.GetQualityLevel()] != (preset == 2 ? "PC" : "Mobile")) continue;
            GameplayQuality.Apply(GameplayQuality.For(preset));
            foreach (var v in all)
            {
                cam.transform.SetPositionAndRotation(v.at, Quaternion.LookRotation(v.look - v.at));
                cam.fieldOfView = v.fov;
                for (int i = 0; i < 12; i++) yield return null;    // the water grid, the rain and the LODs catch up

                var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                var passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                for (int i = 0; i < 3; i++) yield return null;

                // Render to the end, GPU included: the readback waits for it. The middle of 24 is steady enough to compare.
                var times = new List<double>();
                for (int i = 0; i < 24; i++)
                {
                    var clock = Stopwatch.StartNew();
                    cam.Render();
                    AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
                    times.Add(clock.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                csv.AppendLine(string.Join(",", v.name, new[] { "Low", "Medium", "High" }[preset], tris.LastValue, draws.LastValue, batches.LastValue,
                                           passes.LastValue, times[times.Count / 2].ToString("0.00")));
                tris.Dispose(); draws.Dispose(); batches.Dispose(); passes.Dispose();

                if (preset != 1) Save(rt, Path.Combine(dir, set + "_" + v.name + (preset == 2 ? "" : "_low") + ".png"));
            }
        }
        GameplayQuality.Apply(GameplayQuality.For(setting));
        cam.targetTexture = null;
        rt.Release();
        File.WriteAllText(Path.Combine(dir, set + "_views_" + QualitySettings.names[QualitySettings.GetQualityLevel()] + ".csv"), csv.ToString());
        UnityEngine.Debug.Log("[views] " + dir + "\n" + csv);
    }

    static void Save(RenderTexture rt, string path)
    {
        RenderTexture.active = rt;
        var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        shot.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, shot.EncodeToPNG());
        Object.Destroy(shot);
    }
}
