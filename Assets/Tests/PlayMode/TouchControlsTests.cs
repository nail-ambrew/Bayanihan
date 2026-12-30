using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using static GameplayTestHelpers;

/// <summary>
/// What a thumb can do that no other test does: tap SKIP twice, lose the stick or the view to a mouse or a pen, and hold the phone
/// with the joystick on the right.
/// </summary>
public class TouchControlsTests
{
    InputSettings.BackgroundBehavior backgroundBefore;
    InputSettings.EditorInputBehaviorInPlayMode editorBefore;
    Touchscreen screen;
    Mouse mouse;

    [UnitySetUp]
    public IEnumerator Prepare()
    {
        GameSettings.Reset();
        GameSettings.Touch = TouchMode.On;
        GamePause.Clear();
        TouchInput.Reset();
        LoadoutState.Clear();
        Time.timeScale = 1f;
        Application.runInBackground = true;
        backgroundBefore = InputSystem.settings.backgroundBehavior;
        editorBefore = InputSystem.settings.editorInputBehaviorInPlayMode;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        if (screen != null) InputSystem.RemoveDevice(screen);
        if (mouse != null) InputSystem.RemoveDevice(mouse);
        screen = null;
        mouse = null;
        InputSystem.settings.backgroundBehavior = backgroundBefore;
        InputSystem.settings.editorInputBehaviorInPlayMode = editorBefore;
        PlayerRescuer.StartAboardOverride = null;
        IntroFlow.Disarm();
        CutsceneHold.Release();
        FloodLevel.Set(0f);
        ScreenFade.Clear();
        GamePause.Clear();
        TouchInput.Reset();
        GameSettings.Reset();
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    /// <summary>A tap by a finger: whatever is on top there gets it, as it would on a phone.</summary>
    static IEnumerator TapAt(Vector2 at)
    {
        var events = EventSystem.current;
        var data = new PointerEventData(events) { pointerId = 7, position = at, pressPosition = at, button = PointerEventData.InputButton.Left };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        events.RaycastAll(data, hits);
        if (hits.Count == 0) { yield return null; yield break; }
        data.pointerPressRaycast = data.pointerCurrentRaycast = hits[0];
        var pressed = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerDownHandler);
        yield return null;
        yield return null;
        if (pressed != null) ExecuteEvents.Execute(pressed, data, ExecuteEvents.pointerUpHandler);
        var clicked = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        if (clicked != null) ExecuteEvents.Execute(clicked, data, ExecuteEvents.pointerClickHandler);
        yield return null;
    }

    // The big button lies under SKIP: the HUD takes no touches until it is fully shown.
    [UnityTest]
    public IEnumerator A_second_tap_on_SKIP_does_not_put_the_rescuer_over_the_side()
    {
        PlayerRescuer.StartAboardOverride = null;               // at the helm, as the game starts
        MapChoice.Select(MapChoice.MabuhayId);
        IntroFlow.Arm();
        yield return SceneManager.LoadSceneAsync(MapChoice.MabuhayScene, LoadSceneMode.Single);
        yield return WaitUntil(() => IntroCutscene.Current != null && IntroCutscene.Current.Started, 20f, "the intro to start");

        var corners = new Vector3[4];
        var skip = IntroCutscene.Current.manager.Overlay.Skip;
        var thumb = Vector2.zero;
        bool OnTop()
        {
            skip.Rect.GetWorldCorners(corners);
            thumb = new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, 0.5f), Mathf.Lerp(corners[0].y, corners[2].y, 0.8f));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = thumb }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(skip.transform);
        }
        yield return WaitUntil(OnTop, 2f, "SKIP to be what a thumb touches there");

        yield return TapAt(thumb);
        yield return WaitUntil(() => !CutsceneHold.Active, 3f, "the first tap to skip the film");
        var player = Object.FindFirstObjectByType<PlayerRescuer>();
        Assert.IsTrue(player.IsMounted, "the mission starts at the helm");

        yield return TapAt(thumb);
        yield return null;
        Assert.IsTrue(player.IsMounted, "an impatient second tap on SKIP made the rescuer leave the boat");
    }

    void Touch(int id, TouchPhase phase, Vector2 at) =>
        InputSystem.QueueStateEvent(screen, new TouchState { touchId = id, phase = phase, position = at });

    // Nothing tells the stick that the first finger has gone: the next one has to find out.
    [UnityTest]
    public IEnumerator The_stick_works_again_after_a_mouse_or_a_pen_took_its_finger()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        yield return LoadGameplay();
        screen = InputSystem.AddDevice<Touchscreen>("TestTouch");
        mouse = InputSystem.AddDevice<Mouse>("TestMouse");
        screen.MakeCurrent();
        yield return null;
        yield return null;
        Canvas.ForceUpdateCanvases();

        var stick = Object.FindFirstObjectByType<Joystick>();
        var corners = new Vector3[4];
        ((RectTransform)stick.transform).GetWorldCorners(corners);
        Vector2 centre = (corners[0] + corners[2]) * 0.5f;
        Vector2 up = Vector2.up * (corners[2].y - corners[0].y) * 0.4f, right = Vector2.right * (corners[2].x - corners[0].x) * 0.4f;

        Touch(1, TouchPhase.Began, centre + up);
        yield return null;
        yield return null;
        Assert.Greater(TouchInput.Stick.y, 0.5f, "set-up: the first finger pushes the stick");

        InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(5f, 5f) });
        yield return null;
        yield return null;
        Touch(1, TouchPhase.Ended, centre + up);
        yield return null;
        yield return null;
        screen.MakeCurrent();

        Touch(2, TouchPhase.Began, centre + right);
        yield return null;
        yield return null;
        Assert.Greater(TouchInput.Stick.x, 0.5f, "the stick is dead, still held by a finger that has gone");
        Assert.Less(Mathf.Abs(TouchInput.Stick.y), 0.3f, "it still pushes the way the lost finger did");

        Touch(2, TouchPhase.Ended, centre + right);
        yield return null;
        yield return null;
        Assert.AreEqual(Vector2.zero, TouchInput.Stick, "letting go stops");
    }

    [UnityTest]
    public IEnumerator A_finger_that_went_without_a_word_does_not_turn_the_next_drag_into_a_pinch()
    {
        yield return LoadGameplay();
        screen = InputSystem.AddDevice<Touchscreen>("TestTouch");
        screen.MakeCurrent();
        yield return null;
        var look = Object.FindFirstObjectByType<LookArea>();
        ExtendedPointerEventData Finger(int id) => new ExtendedPointerEventData(EventSystem.current) { pointerId = id, touchId = id, position = new Vector2(100f * id, 100f) };

        look.OnPointerDown(Finger(1));          // not on the screen (any more), and never lifted
        look.OnPointerDown(Finger(2));
        look.OnPointerUp(Finger(2));
        Assert.IsFalse(TouchInput.LookHeld, "the lost finger still holds the view");
    }

    [UnityTest]
    public IEnumerator With_the_joystick_on_the_right_no_button_lies_on_the_minimap_or_on_another()
    {
        yield return LoadGameplay();
        GameSettings.Side = ControlSide.JoystickRight;
        TouchControls.RefreshAll();
        yield return null;
        Canvas.ForceUpdateCanvases();

        var controls = Object.FindFirstObjectByType<TouchControls>().transform;
        Rect Of(string name)
        {
            foreach (var t in controls.root.GetComponentsInChildren<RectTransform>(true))
                if (t.name == name)
                {
                    var c = new Vector3[4];
                    t.GetWorldCorners(c);
                    return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
                }
            Assert.Fail("no " + name + " on the HUD");
            return default;
        }
        var all = new[] { "Touch_Flashlight", "Touch_Radio", "Touch_Throw", "Touch_PowerCut", "Touch_Interact", "Minimap", "Hazard" };
        for (int i = 0; i < all.Length; i++)
            for (int k = i + 1; k < all.Length; k++)
                Assert.IsFalse(Of(all[i]).Overlaps(Of(all[k])), all[i] + " lies on " + all[k]);
    }
}
