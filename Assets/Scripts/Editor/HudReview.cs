using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Helpers for the HUD screenshot review (Screenshots/HUDReview): puts the Game view at a phone or tablet resolution and
/// gives the UI a notch-shaped safe area, so the HUD and menus can be captured as they would look on that device, with
/// `unity cmd capture_game_view --source screen` (which includes the overlay canvases).
/// Used from `unity cmd eval`, e.g. <c>HudReview.Device(2400, 1080)</c>; <c>HudReview.Reset()</c> puts things back.
/// </summary>
public static class HudReview
{
    /// <summary>The devices the review covers: 20:9, 19.5:9 and 16:9 phones, and a 4:3 tablet.</summary>
    public static readonly Vector2Int[] Devices =
    {
        new Vector2Int(2400, 1080), new Vector2Int(2340, 1080), new Vector2Int(1920, 1080), new Vector2Int(2048, 1536)
    };

    /// <summary>
    /// Sets the Game view to <paramref name="width"/> x <paramref name="height"/> and simulates the device's safe area:
    /// phones in landscape lose a notch's width on the left and the home bar at the bottom; the tablet a status bar.
    /// </summary>
    public static string Device(int width, int height)
    {
        SetGameViewSize(width, height);
        bool phone = width > height * 1.5f;
        SafeArea.Simulated = phone
            ? new Rect(0.045f, 0.03f, 1f - 0.045f - 0.02f, 0.97f)
            : new Rect(0f, 0f, 1f, 0.97f);
        return width + "x" + height + (phone ? " phone" : " tablet") + " safe " + SafeArea.Simulated;
    }

    /// <summary>
    /// Play mode: parks the boat <paramref name="metres"/> from the nearest resident who needs a line, bow towards them,
    /// and marks them found, so the throw target, their card and the THROW button are all on screen.
    /// </summary>
    public static string StageThrow(float metres = 8f)
    {
        var boat = UnityEngine.Object.FindFirstObjectByType<SimpleBoat>();
        if (boat == null) return "no boat";
        // The nearest resident who needs a line and can be seen from a spot on the water around them.
        Survivor best = null;
        Vector3 bestAt = default;
        float bestDist = float.MaxValue;
        foreach (var s in Survivor.All)
        {
            if (s == null || s.IsRescued || (!s.RequiresLine && (s.needs & (Need.Lifebuoy | Need.Rope)) == 0)) continue;
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                Vector3 at = s.transform.position + dir * metres;
                at.y = boat.transform.position.y;
                if (!LineOfSight.Clear(at + Vector3.up * 1.2f, s.SightPoint)) continue;
                if (Physics.CheckSphere(at + Vector3.up * 0.8f, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !OnlyBoat(at, boat)) continue;
                float d = Vector3.Distance(at, boat.transform.position);
                if (d >= bestDist) continue;
                bestDist = d;
                best = s;
                bestAt = at;
                break;
            }
        }
        if (best == null) return "nobody needs a line in plain view";
        best.Discovered = true;
        return Park(boat, bestAt, best.transform.position) + " near " + best.DisplayName;
    }

    static bool OnlyBoat(Vector3 at, SimpleBoat boat)
    {
        foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.8f, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c.attachedRigidbody == null || c.attachedRigidbody.gameObject != boat.gameObject) return false;
        return true;
    }

    /// <summary>Play mode: parks the boat inside radio reach of the nearest live wire, facing it (the CUT button shows).</summary>
    public static string StageWire()
    {
        var boat = UnityEngine.Object.FindFirstObjectByType<SimpleBoat>();
        LiveWireZone best = null;
        float bestDist = float.MaxValue;
        foreach (var z in LiveWireZone.All)
        {
            if (z == null || !z.IsLive) continue;
            float d = Vector3.Distance(z.transform.position, boat.transform.position);
            if (d < bestDist) { bestDist = d; best = z; }
        }
        if (best == null) return "no live wire";
        Vector3 away = boat.transform.position - best.transform.position;
        away.y = 0f;
        float edge = best.DistanceToEdge(boat.transform.position);
        float to = Mathf.Max(2f, Vector3.Distance(Flat(boat.transform.position), Flat(best.transform.position)) - edge + best.requestRange * 0.5f);
        return Park(boat, best.transform.position + away.normalized * to, best.transform.position);
    }

    /// <summary>
    /// Play mode, MainMenu scene: opens PLAY and goes to <paramref name="screen"/> (mode, category, mission or blank),
    /// tapping the cards and NEXT as a player would. Flood is picked for the mission screen; the blank page is Flood
    /// Mission 2.
    /// </summary>
    public static string Menu(string screen)
    {
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
        if (menu == null) return "no main menu";
        var open = UnityEngine.Object.FindFirstObjectByType<PlaySelection>();
        if (open != null) UnityEngine.Object.DestroyImmediate(open.gameObject);
        typeof(MainMenuScreen).GetField("selection", AnyInstance).SetValue(menu, null);
        typeof(MainMenuScreen).GetMethod("Play", AnyInstance).Invoke(menu, null);
        var sel = UnityEngine.Object.FindFirstObjectByType<PlaySelection>();
        string[] taps = screen == "category" ? new[] { "Button_NEXT" }
                      : screen == "mission" ? new[] { "Button_NEXT", "Button_NEXT" }
                      : screen == "blank" ? new[] { "Button_NEXT", "Button_NEXT", "Card_MISSION 2", "Button_NEXT" }
                      : new string[0];
        foreach (var name in taps)
        {
            // the newest page is the last child; an old one may still be there until the end of the frame
            var page = sel.transform.GetChild(sel.transform.childCount - 1);
            Transform found = null;
            foreach (var t in page.GetComponentsInChildren<Transform>()) if (t.name == name) { found = t; break; }
            if (found == null) return "no " + name + " on " + sel.Current;
            var button = found.GetComponentInChildren<UnityEngine.UI.Button>();
            for (int i = 0; i < sel.transform.childCount - 1; i++) UnityEngine.Object.DestroyImmediate(sel.transform.GetChild(i).gameObject);
            button.onClick.Invoke();
            for (int i = sel.transform.childCount - 2; i >= 0; i--) UnityEngine.Object.DestroyImmediate(sel.transform.GetChild(i).gameObject);
        }
        return sel.Current;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static string Park(SimpleBoat boat, Vector3 at, Vector3 lookAt)
    {
        at.y = boat.transform.position.y;
        Vector3 toward = lookAt - at;
        toward.y = 0f;
        // Turn so the bow (whichever local axis that is) points at the target.
        Quaternion turn = Quaternion.FromToRotation(boat.transform.TransformDirection(boat.LocalBow).normalized, toward.normalized);
        var rb = boat.GetComponent<Rigidbody>();
        Quaternion rot = Quaternion.Euler(0f, turn.eulerAngles.y, 0f) * boat.transform.rotation;
        if (rb != null) { rb.position = at; rb.rotation = rot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        boat.transform.SetPositionAndRotation(at, rot);
        return "boat at " + at;
    }

    /// <summary>
    /// Back to the real safe area, and the main play view back to the Device Simulator if the review swapped it to a
    /// Game view. (The Game view keeps the last size; pick another in its menu.)
    /// </summary>
    public static void Reset()
    {
        SafeArea.Simulated = null;
        // Kept in SessionState: entering Play mode reloads scripts, which would forget a static.
        string from = SessionState.GetString(SwappedKey, "");
        if (from.Length == 0) return;
        Type type = null;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) if ((type = asm.GetType(from)) != null) break;
        var main = PlayModeView.GetMethod("GetMainPlayModeView", AnyStatic).Invoke(null, null);
        if (main != null && type != null) PlayModeView.GetMethod("SwapMainWindow", AnyInstance).Invoke(main, new object[] { type });
        SessionState.EraseString(SwappedKey);
    }

    const string SwappedKey = "HudReview.SwappedFrom";
    static Type PlayModeView => typeof(Editor).Assembly.GetType("UnityEditor.PlayModeView");
    const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>
    /// The view the game renders into (Screen.width and the safe area come from it). If that is the Device Simulator,
    /// it is swapped to a Game view (Reset swaps it back), since the simulator only offers its own devices' sizes.
    /// </summary>
    static EditorWindow MainGameView()
    {
        var gameViewType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var main = (EditorWindow)PlayModeView.GetMethod("GetMainPlayModeView", AnyStatic).Invoke(null, null);
        if (main != null && main.GetType() != gameViewType)
        {
            SessionState.SetString(SwappedKey, main.GetType().FullName);
            PlayModeView.GetMethod("SwapMainWindow", AnyInstance).Invoke(main, new object[] { gameViewType });
            main = (EditorWindow)PlayModeView.GetMethod("GetMainPlayModeView", AnyStatic).Invoke(null, null);
        }
        return main != null ? main : EditorWindow.GetWindow(gameViewType, false, null, false);
    }

    /// <summary>Selects (adding it once) a fixed-resolution size in the Game view's size menu.</summary>
    public static void SetGameViewSize(int width, int height)
    {
        var editorAsm = typeof(Editor).Assembly;
        var sizesType = editorAsm.GetType("UnityEditor.GameViewSizes");
        var sizeType = editorAsm.GetType("UnityEditor.GameViewSize");
        var sizeKind = editorAsm.GetType("UnityEditor.GameViewSizeType");
        var gameViewType = editorAsm.GetType("UnityEditor.GameView");
        var instance = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group = sizesType.GetProperty("currentGroup").GetValue(instance);
        var groupType = group.GetType();

        string label = "HUD review " + width + "x" + height;
        int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            var size = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            if ((int)sizeType.GetProperty("width").GetValue(size) == width &&
                (int)sizeType.GetProperty("height").GetValue(size) == height &&
                (string)sizeType.GetProperty("baseText").GetValue(size) == label) { index = i; break; }
        }
        if (index < 0)
        {
            var fixedRes = Enum.Parse(sizeKind, "FixedResolution");
            var size = Activator.CreateInstance(sizeType, fixedRes, width, height, label);
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
            index = count;
        }

        var view = MainGameView();
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var select = gameViewType.GetMethod("SizeSelectionCallback", any);
        if (select != null) select.Invoke(view, new object[] { index, null });
        else gameViewType.GetProperty("selectedSizeIndex", any).SetValue(view, index);
        view.Repaint();
    }
}
