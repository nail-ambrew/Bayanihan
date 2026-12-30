using System.Collections;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>
/// The rescue from the throw to the hall's door as the player works it: aiming the line with the THROW stick, helping people
/// off the boat, seeing them go in and the celebration; and the view that goes with it (looking up, FOV, render distance).
/// </summary>
public class RescueFlowTests
{
    RescueManager mission;
    SimpleBoat boat;
    PlayerRescuer player;
    BoatRescue rescue;
    EvacuationCenter evac;

    [UnitySetUp]
    public IEnumerator Load()
    {
        LoadoutState.Clear();
        GameSettings.FieldOfView = GameSettings.DefaultFieldOfView;
        GameSettings.RenderDistance = 0;
        GameSettings.ReduceMotion = false;
        yield return LoadGameplay();
        StillWater();
        mission = RescueManager.Instance;
        boat = Boat();
        player = Player();
        rescue = boat.GetComponent<BoatRescue>();
        evac = Object.FindFirstObjectByType<EvacuationCenter>();
        Board(player);
        yield return WaitSeconds(0.5f);
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        TouchInput.Reset();
        LoadoutState.Clear();
        GameSettings.FieldOfView = GameSettings.DefaultFieldOfView;
        GameSettings.RenderDistance = 0;
        GameSettings.ReduceMotion = false;
        Time.timeScale = 1f;
        yield return null;
    }

    // ------------------------------------------------------------------ aiming

    /// <summary>Holds THROW and keeps the stick pointed at a place for a moment, as a thumb would. Does not let go.</summary>
    IEnumerator AimAt(System.Func<Vector3> place)
    {
        TouchInput.Press(TouchAction.Throw);
        float end = Time.time + 0.5f;
        while (Time.time < end)
        {
            TouchInput.Aim = rescue.StickFor(place());
            yield return null;
        }
    }

    Survivor Swimmer(float metres) =>
        MakeResident("Ana", Situation.OpenWater, Need.Lifebuoy, boat.transform.position + boat.HeadingForward * metres);

    [UnityTest]
    public IEnumerator A_throw_aimed_at_somebody_is_caught_and_nothing_goes_out_before_the_stick_is_let_go()
    {
        ClearTheStage();
        var ana = Swimmer(8f);
        yield return WaitUntil(() => rescue.Target == ana, 3f, "her to be in range");

        yield return AimAt(() => ana.transform.position);
        Assert.IsTrue(rescue.Aiming);
        Assert.AreEqual(ana, rescue.AimedAt, "the ring is on her");
        Assert.AreEqual(0, rescue.Lines.Count, "nothing is thrown while THROW is held");
        StringAssert.Contains("On target", rescue.Prompt);

        TouchInput.Release(TouchAction.Throw);
        yield return WaitUntil(() => ana.IsHeld, 4f, "her to take hold of the line");
        Assert.IsFalse(rescue.Aiming);
    }

    [UnityTest]
    public IEnumerator A_throw_aimed_wide_misses_comes_back_and_costs_no_score()
    {
        ClearTheStage();
        var ana = Swimmer(8f);
        yield return WaitUntil(() => rescue.Target == ana, 3f, "her to be in range");

        Vector3 across = Vector3.Cross(Vector3.up, boat.HeadingForward);
        yield return AimAt(() => ana.transform.position + across * 4f);
        Assert.IsNull(rescue.AimedAt, "four metres to the side of her");
        TouchInput.Release(TouchAction.Throw);
        yield return WaitUntil(() => rescue.Lines.Count == 1, 2f, "the line to go out");
        Assert.IsNull(rescue.Lines[0].Target);
        Assert.IsTrue(rescue.LifebuoyOut);

        yield return WaitUntil(() => rescue.Lines.Count == 0, 8f, "it to be hauled back");
        Assert.IsFalse(ana.IsHeld, "being near is not enough: it has to be aimed at her");
        Assert.IsFalse(rescue.LifebuoyOut, "and it can be thrown again");
        Assert.AreEqual(0, rescue.LinesLost);
        Assert.AreEqual(0, mission.Safety().Incidents, "a miss is not a mark against the crew");
    }

    [UnityTest]
    public IEnumerator A_tap_on_THROW_or_a_drag_back_to_the_middle_throws_nothing()
    {
        ClearTheStage();
        var ana = Swimmer(8f);
        yield return WaitUntil(() => rescue.Target == ana, 3f, "her to be in range");

        TouchInput.Press(TouchAction.Throw);
        yield return null;
        TouchInput.Release(TouchAction.Throw);
        yield return WaitSeconds(0.4f);
        Assert.AreEqual(0, rescue.Throws, "a tap used to hit by itself");
        StringAssert.Contains("to aim", boat.ActiveStatus, "it says how it is done");

        yield return AimAt(() => ana.transform.position);
        TouchInput.Aim = Vector2.zero;
        yield return null;
        TouchInput.Release(TouchAction.Throw);
        yield return WaitSeconds(0.4f);
        Assert.AreEqual(0, rescue.Throws);
    }

    [UnityTest]
    public IEnumerator Pausing_while_aiming_calls_the_throw_off()
    {
        ClearTheStage();
        var ana = Swimmer(8f);
        yield return WaitUntil(() => rescue.Target == ana, 3f, "her to be in range");
        yield return AimAt(() => ana.transform.position);

        GamePause.Pause();
        yield return null;
        yield return null;
        GamePause.Resume();
        yield return WaitSeconds(0.3f);
        Assert.IsFalse(rescue.Aiming);
        Assert.AreEqual(0, rescue.Throws);
    }

    [UnityTest]
    public IEnumerator The_THROW_button_is_a_stick_that_belongs_to_the_finger_that_pressed_it()
    {
        var button = GameObject.Find("Touch_Throw").GetComponent<TouchButton>();
        Vector2 at = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center));
        PointerEventData Finger(int id, Vector2 where) => new PointerEventData(EventSystem.current) { pointerId = id, position = where };

        button.OnPointerDown(Finger(1, at));
        Assert.IsTrue(TouchInput.Held(TouchAction.Throw));
        button.OnDrag(Finger(1, at + new Vector2(0f, 2000f)));
        Assert.AreEqual(1f, TouchInput.Aim.y, 0.01f, "dragged up as far as it goes");
        button.OnPointerExit(Finger(1, at + new Vector2(0f, 2000f)));
        Assert.IsTrue(TouchInput.Held(TouchAction.Throw), "sliding off the button is how it is aimed, not letting go");
        button.OnDrag(Finger(2, at + new Vector2(2000f, 0f)));
        Assert.AreEqual(0f, TouchInput.Aim.x, 0.01f, "another finger does not move it");
        button.OnPointerUp(Finger(2, at));
        Assert.IsTrue(TouchInput.Held(TouchAction.Throw), "or let it go");
        button.OnPointerUp(Finger(1, at));
        Assert.IsFalse(TouchInput.Held(TouchAction.Throw));
        yield break;
    }

    // ------------------------------------------------------------------ at the hall

    [UnityTest]
    public IEnumerator Nobody_gets_off_until_they_are_helped_and_then_one_at_a_time()
    {
        var people = Waiting();
        yield return TakeAboard(boat, people[0], 1f);
        yield return TakeAboard(boat, people[1], -1f);
        ArriveAtTheHall(boat);
        yield return WaitUntil(() => boat.Berth != null, 5f, "the boat to be alongside");
        yield return WaitSeconds(2f);
        Assert.AreEqual(2, boat.Passengers, "they used to get off by themselves");
        StringAssert.Contains("to help " + people[0].DisplayName + " off the boat", mission.BoatPrompt(out _));

        // Let go half-way: they sit down again and nobody has left.
        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => boat.HoldProgress01 > 0.4f, 3f, "the player to start helping");
        TouchInput.Release(TouchAction.Interact);
        yield return WaitSeconds(0.3f);
        Assert.AreEqual(0f, boat.HoldProgress01);
        Assert.AreEqual(2, boat.Passengers);
        Assert.IsTrue(player.IsMounted, "RESCUE at the hall does not put the player over the side");

        TouchInput.Press(TouchAction.Interact);
        yield return WaitUntil(() => boat.Passengers == 1, 4f, "the first to be helped off");
        TouchInput.Release(TouchAction.Interact);
        yield return WaitSeconds(0.2f);
        Assert.AreEqual(ResidentStatus.Ashore, mission.Roster.Find(people[0]).status);
        Assert.AreEqual(ResidentStatus.Aboard, mission.Roster.Find(people[1]).status);
    }

    [UnityTest]
    public IEnumerator Pressing_RESCUE_before_the_boat_has_slowed_does_not_put_the_player_over_the_side()
    {
        yield return TakeAboard(boat, Waiting()[0], 1f);
        ArriveAtTheHall(boat);
        evac.maxUnloadSpeed = -1f;          // always "too fast"
        yield return WaitUntil(() => boat.ComingAlongside, 5f, "the boat to be coming in");
        TouchInput.Press(TouchAction.Interact);
        yield return WaitSeconds(0.3f);
        TouchInput.Release(TouchAction.Interact);
        Assert.IsTrue(player.IsMounted);
        Assert.AreEqual(1, boat.Passengers);
    }

    [UnityTest]
    public IEnumerator A_player_in_the_water_at_the_hall_is_told_to_board_not_to_help()
    {
        yield return TakeAboard(boat, Waiting()[0], 1f);
        ArriveAtTheHall(boat);
        yield return WaitUntil(() => boat.Berth != null, 5f, "the boat to be alongside");
        StepOff(player);
        yield return WaitSeconds(0.3f);
        Assert.IsFalse(player.IsMounted);
        Assert.IsNotNull(boat.Berth);
        StringAssert.DoesNotContain("off the boat", mission.BoatPrompt(out _) ?? "");
        Assert.AreEqual(player.InteractPrompt, mission.PlayerPrompt);
    }

    [UnityTest]
    public IEnumerator A_registered_resident_walks_in_at_the_door_and_is_celebrated_once()
    {
        evac.Desk.secondsPerResident = 1f;
        var ana = Waiting()[0];
        yield return TakeAboard(boat, ana, 1f);
        yield return DropOffAtTheHall(boat);
        var record = mission.Roster.Find(ana);
        yield return WaitUntil(() => record.landedAs != null, 10f, "her to be ashore");
        var body = record.landedAs;
        int celebrated = 0;
        mission.Rescued += r => celebrated++;

        yield return WaitUntil(() => evac.GoingIn == 1, 6f, "her to be registered and set off");
        Assert.AreEqual(ResidentStatus.Registered, record.status, "in only once she is on the list");
        Assert.IsTrue(body.gameObject.activeSelf);
        Assert.AreEqual(0, celebrated);

        yield return WaitUntil(() => evac.GoingIn == 0, 12f, "her to go in");
        Assert.IsFalse(body.gameObject.activeSelf, "inside, and out of sight");
        Vector3 gap = body.position - evac.DoorPoint;
        gap.y = 0f;
        Assert.Less(gap.magnitude, 1f, "through the door, not a wall");
        Assert.AreEqual(1, celebrated);

        var banner = Object.FindFirstObjectByType<RescueBanner>();
        yield return WaitUntil(() => banner.Showing != null, 2f, "the celebration");
        Assert.AreEqual(ana.DisplayName.ToUpperInvariant() + " RESCUED!", banner.Showing);
        yield return WaitUntil(() => !banner.Busy, 5f, "it to be over");
    }

    [UnityTest]
    public IEnumerator Several_rescues_at_once_are_each_celebrated_in_turn([Values(false, true)] bool reduceMotion)
    {
        GameSettings.ReduceMotion = reduceMotion;
        var banner = Object.FindFirstObjectByType<RescueBanner>();
        foreach (var who in new[] { "Ana", "Ben", "Carla" }) banner.Add(who, 100);
        yield return null;
        Assert.AreEqual("ANA RESCUED!", banner.Showing);
        yield return WaitUntil(() => banner.Showing == "BEN RESCUED!", 4f, "the second");
        yield return WaitUntil(() => banner.Showing == "CARLA RESCUED!", 4f, "the third");
        yield return WaitUntil(() => !banner.Busy, 5f, "the last to be over");
    }

    // ------------------------------------------------------------------ the view

    /// <summary>Degrees above the horizon the game camera looks (negative = below).</summary>
    static float LookingUp() => Mathf.Asin(Camera.main.transform.forward.y) * Mathf.Rad2Deg;

    IEnumerator Drag(Vector2 perFrame, float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) { TouchInput.AddLook(perFrame); yield return null; }
    }

    [UnityTest]
    public IEnumerator At_the_helm_a_drag_looks_up_past_the_horizon_and_down_from_above_and_then_settles()
    {
        yield return Drag(new Vector2(0f, 60f), 1.5f);
        Assert.Greater(LookingUp(), 25f, "it used to stop looking 13 degrees down");
        yield return Drag(new Vector2(0f, -60f), 2.5f);
        Assert.Less(LookingUp(), -55f, "and down onto the boat");
        yield return Drag(new Vector2(0f, 60f), 2.5f);
        yield return WaitSeconds(player.boatLookRecenterDelay + player.boatLookRecenterTime + 2f);
        Assert.Less(LookingUp(), 0f, "left alone, it goes back to the boat");
    }

    [UnityTest]
    public IEnumerator FOV_and_render_distance_change_the_picture_at_once()
    {
        yield return WaitSeconds(0.5f);
        float before = Camera.main.fieldOfView;
        GameSettings.FieldOfView = GameSettings.DefaultFieldOfView + 30f;
        yield return null;
        yield return null;
        Assert.AreEqual(before + 30f, Camera.main.fieldOfView, 0.5f);

        GameSettings.RenderDistance = 100;
        yield return WaitSeconds(0.5f);
        Camera.main.Render();                   // the cut-off is set as the camera draws, and a run without a window draws nothing
        Assert.AreEqual(100f, Camera.main.farClipPlane, 1f);
    }
}
