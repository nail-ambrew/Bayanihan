using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The on-screen controls for phones and tablets: a joystick, one big button and the item buttons
/// in the other corner, and the rest of the screen to drag (look) and pinch (zoom). Buttons only show while they can do
/// something, and the big one and the joystick are named after what they do at the moment (CHECK, TREAT, RIDE, LOAD, RELEASE;
/// WALK, CROUCH, DRIVE, STEER, SWIM): THROW when the crew is aboard, LIGHT and RADIO when packed, POWER CUT when a live wire is in reach.
/// Everything they do goes through <see cref="TouchInput"/>, so the game reads it exactly as it reads the keyboard.
/// Made by <see cref="GameHud"/>. The joystick and the drag-to-look area show when <see cref="GameSettings.ShowTouchControls"/>
/// says so; the buttons show on a keyboard too, as clickable icons with their key on a badge (the classic layout hides
/// them there, as before).
/// </summary>
public class TouchControls : MonoBehaviour
{
    static readonly List<TouchControls> all = new List<TouchControls>();

    /// <summary>How far in from either side edge the joystick or the button cluster reaches, in HUD units (classic layout).</summary>
    public const float CornerWidth = 180f;
    /// <summary>New layout: how far in from its side edge the joystick reaches, and the big button / THROW / CUT row (HUD units).</summary>
    public const float JoystickReach = 136f, ButtonReach = 236f;

    CanvasGroup group;
    RectTransform root, joystickRoot, buttonsRoot;
    TouchButton main, throwButton, light, radio, powerCut;
    readonly TouchButton[] tags = new TouchButton[3];
    TouchButton[] round;        // all but the tags
    /// <summary>The tags' row stands over the big button, which stays for TREAT (HUD units from the bottom).</summary>
    const float TagsAt = 118f, TagSize = 56f;
    public const float TagsTop = TagsAt + TagSize;
    Joystick joystick;
    CanvasGroup lookGroup, stickGroup;
    bool classic;
    BoatRescue boatRescue;
    BoatTools tools;
    PlayerRescuer player;

    public static void RefreshAll()
    {
        foreach (var t in all) if (t != null) t.Layout();
    }

    /// <param name="classic">The HUD before the Figma redesign: text buttons in one cluster, hidden on a keyboard.</param>
    public static TouchControls Create(RectTransform parent, bool classic = false)
    {
        var rt = UiKit.Rect("TouchControls", parent);
        UiKit.Stretch(rt);
        var c = rt.gameObject.AddComponent<TouchControls>();
        c.classic = classic;
        c.Build(rt);
        return c;
    }

    /// <summary>The joystick and the buttons that are on screen now, so nothing is drawn behind them.</summary>
    public IEnumerable<RectTransform> Shown()
    {
        if (GameSettings.ShowTouchControls) yield return joystickRoot;
        foreach (var b in round) if (b.Visible) yield return (RectTransform)b.transform;
        foreach (var b in tags) if (b.Visible) yield return (RectTransform)b.transform;
    }

    void OnEnable() => all.Add(this);
    void OnDisable()
    {
        all.Remove(this);
        TouchInput.ReleaseAll();
    }

    void Build(RectTransform rt)
    {
        root = rt;
        group = rt.gameObject.AddComponent<CanvasGroup>();

        // Behind everything: drag to look, pinch to zoom.
        var look = UiKit.Image("LookArea", rt, new Color(0, 0, 0, 0));
        UiKit.Stretch(look.rectTransform);
        look.raycastTarget = true;
        look.gameObject.AddComponent<LookArea>();
        lookGroup = look.gameObject.AddComponent<CanvasGroup>();

        joystickRoot = UiKit.Rect("Joystick", rt);
        joystickRoot.sizeDelta = new Vector2(110, 110);
        joystick = joystickRoot.gameObject.AddComponent<Joystick>();
        joystick.Build(classic);
        stickGroup = joystickRoot.gameObject.AddComponent<CanvasGroup>();

        buttonsRoot = UiKit.Rect("Buttons", rt);
        buttonsRoot.sizeDelta = new Vector2(200, 170);
        if (classic)
        {
            main = TouchButton.Create(buttonsRoot, HudShortPrompt.NoAction, TouchAction.Interact, 62f, UiTheme.Orange);
            // Sizes in HUD units; the HUD zoom makes the smallest of them over 44 pt, a thumb's width.
            throwButton = TouchButton.Create(buttonsRoot, "THROW", TouchAction.Throw, 46f, UiTheme.OrangeDeep);
            light = TouchButton.Create(buttonsRoot, "LIGHT", TouchAction.Flashlight, 38f, UiTheme.BrownDark);
            radio = TouchButton.Create(buttonsRoot, "RADIO", TouchAction.Radio, 38f, UiTheme.BrownDark);
            powerCut = TouchButton.Create(buttonsRoot, "POWER\nCUT", TouchAction.PowerCut, 40f, UiTheme.Error);
        }
        else
        {
            // The Figma HUD: one big button (drawn there as RESCUE with a handshake) and THROW (rope) with a soft glow, a small red CUT (lightning), and
            // the packed radio and flashlight as dark round buttons with a white rim at the side. An icon and one word each.
            var art = UiAssets.Current;
            main = TouchButton.Create(buttonsRoot, HudShortPrompt.NoAction, TouchAction.Interact, 84f, UiTheme.HudOrange, ActionIcons.Hand, "E", art.buttonGlow);
            throwButton = TouchButton.Create(buttonsRoot, "THROW", TouchAction.Throw, 62f, UiTheme.HudOrange, art.FlatItemIcon(RescueItemId.Rope), "T", art.buttonGlow);
            powerCut = TouchButton.Create(buttonsRoot, "CUT", TouchAction.PowerCut, 46f, UiTheme.Danger, Bolt(), "C");
            light = TouchButton.Create(rt, "LIGHT", TouchAction.Flashlight, 44f, UiTheme.HudPill, art.FlatItemIcon(RescueItemId.Flashlight), "F");
            radio = TouchButton.Create(rt, "RADIO", TouchAction.Radio, 44f, UiTheme.HudPill, art.FlatItemIcon(RescueItemId.Radio), "Q");
        }

        round = new[] { main, throwButton, powerCut, light, radio };
        throwButton.MakeStick();
        // A shape and a word on each, so nobody has to tell the colours apart.
        var shapes = new[] { UiKit.Circle(), UiKit.Triangle(), UiKit.Rounded(2f) };
        for (int i = 0; i < tags.Length; i++)
        {
            tags[i] = TouchButton.Create(rt, TriageStyle.Label((Triage)i), TouchAction.TagGreen + i, TagSize, TriageStyle.Colour((Triage)i), shapes[i], (i + 1).ToString());
            tags[i].Show(false);
        }
        Layout();
    }

    /// <summary>Puts the joystick and the buttons in the corners the settings ask for.</summary>
    void Layout()
    {
        if (root == null) return;
        bool joyLeft = GameSettings.Side == ControlSide.JoystickLeft;
        Vector2 joyCorner = joyLeft ? UiKit.BottomLeft : UiKit.BottomRight;
        Vector2 btnCorner = joyLeft ? UiKit.BottomRight : UiKit.BottomLeft;
        float s = joyLeft ? 1f : -1f;      // mirror x when swapped
        for (int i = 0; i < tags.Length; i++) Place(tags[i], btnCorner, new Vector2(-(16f + (joyLeft ? 2 - i : i) * (TagSize + 10f)) * s, TagsAt));    // green to red, left to right

        if (!classic)
        {
            // Measured off the Figma HUD frame (divided by the HUD zoom): the stick's ring and the big button / THROW / CUT
            // row in the bottom corners, the item buttons half-way up the button side, clear of the middle of the view.
            UiKit.Place(joystickRoot, joyCorner, new Vector2(30 * s, 26), new Vector2(104, 104));
            UiKit.Place(buttonsRoot, btnCorner, Vector2.zero, new Vector2(ButtonReach, 120));
            Place(main, btnCorner, new Vector2(-16 * s, 26));
            Place(throwButton, btnCorner, new Vector2(-112 * s, 26));
            Place(powerCut, btnCorner, new Vector2(-186 * s, 26));
            Vector2 side = joyLeft ? UiKit.Right : UiKit.Left;
            Place(light, side, new Vector2(-16 * s, 18));
            Place(radio, side, new Vector2(-72 * s, 18));
            if (!joyLeft)
            {
                // Half-way up the left side is the minimap, with the hazard pill under it: over THROW and CUT there is room.
                Place(radio, btnCorner, new Vector2(124f, 118f));
                Place(light, btnCorner, new Vector2(176f, 118f));
            }
            return;
        }

        UiKit.Place(joystickRoot, joyCorner, new Vector2(28 * s, 22), new Vector2(110, 110));
        UiKit.Place(buttonsRoot, btnCorner, new Vector2(-18 * s, 18), new Vector2(200, 170));

        // Inside the button cluster, positions measured from its outer corner.
        Vector2 a = btnCorner;
        Place(main, a, new Vector2(-8 * s, 8));
        Place(throwButton, a, new Vector2(-80 * s, 4));
        Place(powerCut, a, new Vector2(-132 * s, 6));
        Place(light, a, new Vector2(-6 * s, 80));
        Place(radio, a, new Vector2(-54 * s, 96));
    }

    static void Place(TouchButton b, Vector2 anchor, Vector2 pos) =>
        UiKit.Place((RectTransform)b.transform, anchor, pos, ((RectTransform)b.transform).sizeDelta);

    void Update()
    {
        bool touchOn = GameSettings.ShowTouchControls;
        // A keyboard still gets the buttons in the new layout (clickable, with their key shown); the stick and the
        // drag-to-look area are for fingers only, since the mouse already looks.
        bool show = (touchOn || !classic) && !InputHelper.GameplayLocked;
        group.alpha = show ? 1f : 0f;
        group.blocksRaycasts = show;
        group.interactable = show;
        if (!show) { TouchInput.ReleaseAll(); return; }
        SetShown(lookGroup, touchOn);
        SetShown(stickGroup, touchOn);

        // Before the searches: on land there is no boat, and they would look through the whole scene every frame.
        if (LandMission.Instance != null) { OnLand(LandMission.Instance); return; }

        if (player == null) player = FindFirstObjectByType<PlayerRescuer>();
        if (boatRescue == null) boatRescue = FindFirstObjectByType<BoatRescue>();
        if (tools == null) tools = FindFirstObjectByType<BoatTools>();

        bool aboard = player == null || player.IsMounted;
        Name(RescueManager.Instance != null ? RescueManager.Instance.MainAction : null);
        if (aboard) joystick.Say("STEER", UiAssets.Current.boatIcon);
        else joystick.Say("SWIM", ActionIcons.Swim);
        throwButton.Show(boatRescue != null && aboard);
        light.Show(LoadoutState.Has(RescueItemId.Flashlight) && aboard);
        radio.Show(LoadoutState.Has(RescueItemId.Radio) && aboard);
        powerCut.Show(tools != null && tools.ZoneToCut != null && aboard);
        light.SetOn(tools != null && tools.FlashlightOn);
        radio.SetCooldown(tools != null ? tools.RadioCooldown01 : 0f);
        if (!classic) foreach (var b in round) b.ShowKey(!touchOn);
    }

    /// <summary>On foot or driving: THROW is the hose or the lift, and the flashlight button is the headlights in a vehicle.</summary>
    void OnLand(LandMission land)
    {
        var driving = FootRescuer.Instance != null ? FootRescuer.Instance.Vehicle : null;
        Name(land.MainAction);
        if (driving != null) joystick.Say("DRIVE", ActionIcons.Wheel);
        else if (FootRescuer.Instance != null && FootRescuer.Instance.Crouches) joystick.Say("CROUCH", QuakeIcons.Cover);
        else joystick.Say("WALK", ActionIcons.Walk);
        bool hose = HandLine.InHand || driving != null && driving.Hose != null, lift = driving != null && driving.Arm != null;
        bool again = land.CheckAgain != null;
        if (hose) throwButton.Say("HOSE", QuakeIcons.Drop);
        if (lift) throwButton.Say("LIFT", QuakeIcons.Lift);
        if (again) throwButton.Say("CHECK", ActionIcons.Check);
        throwButton.Aims = hose || lift;
        bool call = !again && land.CanCall;
        if (call) throwButton.Say("CALL", QuakeIcons.Ear);
        throwButton.SetCooldown(call ? land.Listening.ReadyIn / Listening.ReadyAfter : 0f);
        throwButton.Show(hose || lift || again || call);
        // While somebody is being checked there is only the tag to give, and TREAT.
        bool checking = land.Check != null;
        for (int i = 0; i < tags.Length; i++)
        {
            tags[i].Show(checking && land.Check.Ready);
            tags[i].ShowKey(!GameSettings.ShowTouchControls);
        }
        light.Show(!checking && (driving != null || LoadoutState.Has(RescueItemId.Flashlight)));
        light.SetOn(driving != null ? driving.HeadlightsOn : land.FlashlightOn);
        radio.Show(!checking && LoadoutState.Has(RescueItemId.Radio));
        radio.SetCooldown(land.RadioCooldown01);
        powerCut.Show(!checking && land.ZoneToCut != null);
        if (!classic) foreach (var b in round) b.ShowKey(!GameSettings.ShowTouchControls);
    }

    /// <summary>The big button says what a press would do now. Pale = nothing.</summary>
    void Name(string action)
    {
        string word = HudShortPrompt.Button(action, out var glyph);
        main.Say(word, GameHud.GlyphSprite(glyph));
        main.SetIdle(word == HudShortPrompt.NoAction);
    }

    static void SetShown(CanvasGroup g, bool shown)
    {
        g.alpha = shown ? 1f : 0f;
        g.blocksRaycasts = shown;
    }

    static readonly Dictionary<string, Sprite> glyphs = new Dictionary<string, Sprite>();

    /// <summary>
    /// A lightning bolt for CUT. Placeholder: Figma has it only baked into its POWER CUT button, so it is drawn here (see
    /// Assets/UI/Figma/README.md).
    /// </summary>
    public static Sprite Bolt() => Glyph("bolt", new[] { new Vector2(0.62f, 1f), new Vector2(0.22f, 0.45f), new Vector2(0.48f, 0.45f),
                                                         new Vector2(0.36f, 0f), new Vector2(0.80f, 0.58f), new Vector2(0.54f, 0.58f) });

    /// <summary>
    /// A white icon filled from an outline (0..1, y up; even-odd, so a shape may cross itself), made once and kept by
    /// <paramref name="key"/>. For the HUD's placeholder icons that Figma did not export.
    /// </summary>
    public static Sprite Glyph(string key, Vector2[] poly)
    {
        if (glyphs.TryGetValue(key, out var made) && made != null) return made;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // 4 samples per pixel, for a soft edge
            int inside = 0;
            for (int k = 0; k < 4; k++)
                if (Inside(poly, new Vector2((x + 0.25f + 0.5f * (k & 1)) / n, (y + 0.25f + 0.5f * (k >> 1)) / n))) inside++;
            px[y * n + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 4));
        }
        tex.SetPixels32(px);
        tex.Apply();
        made = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        made.name = key;
        glyphs[key] = made;
        return made;
    }

    static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        return inside;
    }
}

/// <summary>
/// One round on-screen button. Down = press, up or slide off = release. THROW is a stick as well (<see cref="MakeStick"/>):
/// it belongs to the finger that pressed it until that lifts, wherever it goes, and how far it was dragged is the aim.
/// </summary>
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IDragHandler
{
    /// <summary>How far the thumb travels for a full-length throw, in HUD units.</summary>
    const float StickTravel = 52f;
    RectTransform stick, knob;
    int finger, touch;          // the pointer that pressed it, and the finger behind that
    Vector2 pressedAt;
    TouchAction action;
    Image disc, cooldown;
    TMP_Text label;
    GameObject keyBadge;
    Sprite shown;
    Color colour;
    bool down, on, idle;
    CanvasGroup group;

    /// <summary>
    /// The new layout's button: an icon, and under it one word, a white rim, an optional
    /// glow, and a badge with the key for a keyboard.
    /// </summary>
    public static TouchButton Create(Transform parent, string text, TouchAction action, float size, Color colour,
                                     Sprite icon, string key, Sprite glow = null)
    {
        var b = Create(parent, text, action, size, colour);
        if (icon == null) return b;
        var rt = (RectTransform)b.transform;
        if (glow != null)
        {
            var g = UiKit.Image("Glow", rt, UiTheme.White, glow);
            UiKit.Inset(g.rectTransform, -size * 0.12f);
            g.raycastTarget = false;
            g.transform.SetAsFirstSibling();
        }
        var img = UiKit.Image("Icon", rt, UiTheme.On(colour), icon);
        img.preserveAspect = true;
        img.raycastTarget = false;
        // The icon takes the upper half and the word sits under it, as in the Figma buttons.
        UiKit.Place(img.rectTransform, UiKit.Center, new Vector2(0, size * 0.13f), Vector2.one * size * 0.4f);
        // the label shrinks to fit (Shrink), so its ceiling is what sets the size
        b.label.fontSizeMax = b.label.fontSize = Mathf.Max(UiTheme.HudSmall, Mathf.RoundToInt(size * 0.15f));
        UiKit.Inset(b.label.rectTransform, size * 0.12f, size * 0.6f, size * 0.12f, size * 0.14f);

        var badge = UiKit.Image("Key", rt, UiTheme.HudPill, UiKit.Circle());
        UiKit.Place(badge.rectTransform, UiKit.TopRight, new Vector2(2, 2), new Vector2(15, 15));
        badge.raycastTarget = false;
        UiKit.Stretch(UiKit.Label("Letter", badge.transform, key, UiTheme.HudSmall, UiTheme.White, TextAnchor.MiddleCenter, heading: true).rectTransform);
        b.keyBadge = badge.gameObject;
        badge.gameObject.SetActive(false);
        return b;
    }

    /// <summary>Another word and icon on the same button.</summary>
    public void Say(string word, Sprite icon)
    {
        if (label.text != word) label.text = word;
        if (icon == shown) return;
        shown = icon;
        var img = transform.Find("Icon");
        if (img != null) img.GetComponent<Image>().sprite = icon;
    }

    /// <summary>The word on it now.</summary>
    public string Word => label.text;

    /// <summary>A stick shows its ring and knob while it is held. Off = a plain button for now.</summary>
    public bool Aims { get; set; } = true;

    /// <summary>Pale, its word still readable: a press would do nothing now. It still takes the finger, so nothing jumps under a thumb.</summary>
    public void SetIdle(bool value)
    {
        if (idle == value) return;
        idle = value;
        Paint();
    }

    /// <summary>Shows the key that does the same as this button (a keyboard is in use).</summary>
    public void ShowKey(bool visible)
    {
        if (keyBadge != null && keyBadge.activeSelf != visible) keyBadge.SetActive(visible);
    }

    public static TouchButton Create(Transform parent, string text, TouchAction action, float size, Color colour)
    {
        var rt = UiKit.Rect("Touch_" + action, parent);
        rt.sizeDelta = new Vector2(size, size);
        var b = rt.gameObject.AddComponent<TouchButton>();
        b.action = action;
        b.colour = colour;
        b.group = rt.gameObject.AddComponent<CanvasGroup>();

        var ring = UiKit.Image("Ring", rt, UiTheme.Fade(UiTheme.White, 0.85f), colour.a < 1f ? UiKit.Ring(0.045f) : UiKit.Circle());     // a whole disc would show through and turn it pale
        UiKit.Stretch(ring.rectTransform);
        b.disc = UiKit.Image("Disc", rt, colour, UiKit.Circle());
        UiKit.Inset(b.disc.rectTransform, 2f);
        b.disc.raycastTarget = true;
        b.cooldown = UiKit.Image("Cooldown", rt, new Color(0, 0, 0, 0.45f), UiKit.Circle());
        UiKit.Inset(b.cooldown.rectTransform, 2f);
        b.cooldown.type = Image.Type.Filled;
        b.cooldown.fillMethod = Image.FillMethod.Radial360;
        b.cooldown.fillOrigin = (int)Image.Origin360.Top;
        b.cooldown.fillAmount = 0f;
        b.label = UiKit.Label("Label", rt, text, Mathf.Max(UiTheme.HudSmall + 1, Mathf.RoundToInt(size * 0.22f)), UiTheme.On(colour), TextAnchor.MiddleCenter, heading: true);
        b.label.textWrappingMode = TextWrappingModes.NoWrap;
        b.label.Shrink(6);
        UiKit.Stretch(b.label.rectTransform);
        UiKit.Inset(b.label.rectTransform, 3f);
        if (b.label.color == UiTheme.White) b.label.TextShadow(new Color(0, 0, 0, 0.4f));       // it smudges dark letters
        return b;
    }

    public bool Visible => group.alpha > 0f;

    public void Show(bool visible)
    {
        group.alpha = visible ? 1f : 0f;     // fully opaque, like the big button (it was 0.92 and looked paler)
        group.blocksRaycasts = visible;
        if (!visible && down) { down = false; TouchInput.Release(action); Paint(); }
    }

    public void SetOn(bool value)
    {
        if (on == value) return;
        on = value;
        Paint();
    }

    public void SetCooldown(float t01) => cooldown.fillAmount = Mathf.Clamp01(t01);

    /// <summary>Makes this button a stick that writes <see cref="TouchInput.Aim"/>. Its ring and knob show while it is held.</summary>
    public TouchButton MakeStick()
    {
        stick = UiKit.Rect("Stick", transform);
        UiKit.Place(stick, UiKit.Center, Vector2.zero, Vector2.one * (StickTravel * 2f + 34f));
        var plate = UiKit.Image("Plate", stick, UiTheme.Fade(UiTheme.BrownDark, 0.3f), UiKit.Circle());
        UiKit.Stretch(plate.rectTransform);
        var ring = UiKit.Image("Ring", stick, UiTheme.Fade(UiTheme.White, 0.85f), UiKit.Ring(0.03f));
        UiKit.Stretch(ring.rectTransform);
        var k = UiKit.Image("Knob", stick, UiTheme.HudOrange, UiKit.Circle());
        UiKit.Place(k.rectTransform, UiKit.Center, Vector2.zero, new Vector2(34, 34));
        knob = k.rectTransform;
        plate.raycastTarget = ring.raycastTarget = k.raycastTarget = false;
        stick.gameObject.SetActive(false);
        return this;
    }

    public void OnPointerDown(PointerEventData e)
    {
        // Held by another finger already; unless that one is gone without a word, which a mouse or a pen can cause.
        if (stick != null && down && InputHelper.FingerDown(touch)) return;
        touch = InputHelper.Finger(e);
        down = true;
        finger = e.pointerId;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, e.position, e.pressEventCamera, out pressedAt);
        TouchInput.Press(action);
        Paint();
    }

    public void OnDrag(PointerEventData e)
    {
        if (stick == null || !down || e.pointerId != finger) return;
        // Measured from where the thumb went down, so a tap near the button's edge aims nowhere.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, e.position, e.pressEventCamera, out var at)) return;
        TouchInput.Aim = Vector2.ClampMagnitude((at - pressedAt) / StickTravel, 1f);
        knob.anchoredPosition = TouchInput.Aim * StickTravel;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (stick == null || e.pointerId == finger) Let();
    }

    public void OnPointerExit(PointerEventData e) { if (down && stick == null) Let(); }

    void Let()
    {
        down = false;
        TouchInput.Release(action);
        Paint();
    }

    void Paint()
    {
        disc.color = down ? Color.Lerp(colour, Color.black, 0.25f) : on ? UiTheme.Notice : idle ? Color.Lerp(colour, UiTheme.White, 0.6f) : colour;
        var halo = transform.Find("Glow");
        if (halo != null) halo.gameObject.SetActive(!idle);
        label.color = UiTheme.On(on && !down ? UiTheme.Notice : colour);
        var icon = transform.Find("Icon");
        if (icon != null) icon.GetComponent<Image>().color = label.color;
        transform.localScale = down && stick == null ? Vector3.one * 0.94f : Vector3.one;
        if (stick != null)
        {
            stick.gameObject.SetActive(down && Aims);
            if (!down) knob.anchoredPosition = Vector2.zero;
        }
    }

    void OnDisable()
    {
        if (down) TouchInput.Release(action);
        down = false;
        if (stick != null) stick.gameObject.SetActive(false);
    }
}

/// <summary>
/// A fixed joystick: drag the knob inside the ring; the farther out, the harder. The direction is measured from the ring's
/// centre, wherever the stick is anchored, and the finger that pressed it owns it until it lifts (a second finger on the
/// stick, or one passing over it, changes nothing). The finger may slide off the ring and keep steering.
/// </summary>
public class Joystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    RectTransform knob, area;
    Image icon;
    TMP_Text word;
    const float DeadZone = 0.12f;
    const int NoFinger = int.MinValue;
    int finger = NoFinger, touch;

    /// <summary>True while a finger holds the stick.</summary>
    public bool IsHeld => finger != NoFinger;

    /// <summary>How far the knob travels from the centre: to the ring's edge, so it never leaves the ring.</summary>
    float Radius => Mathf.Max(20f, Mathf.Min(area.rect.width, area.rect.height) * 0.5f - knob.rect.width * 0.5f);

    /// <param name="classic">The old look: a faint ring on a brown plate. The Figma one is a bold white ring, an orange thumb.</param>
    public void Build(bool classic = true)
    {
        area = (RectTransform)transform;
        var hit = UiKit.Image("Hit", area, new Color(0, 0, 0, 0));
        UiKit.Inset(hit.rectTransform, -16f);
        hit.raycastTarget = true;
        var ring = UiKit.Image("Ring", area, UiTheme.Fade(UiTheme.White, classic ? 0.55f : 0.85f), UiKit.Ring(classic ? 0.06f : 0.045f));
        UiKit.Stretch(ring.rectTransform);
        var plate = UiKit.Image("Plate", area, UiTheme.Fade(UiTheme.BrownDark, classic ? 0.35f : 0.15f), UiKit.Circle());
        UiKit.Inset(plate.rectTransform, 4f);
        var k = UiKit.Image("Knob", area, classic ? UiTheme.Orange : UiTheme.HudOrange, UiKit.Circle());
        knob = k.rectTransform;
        UiKit.Place(knob, UiKit.Center, Vector2.zero, new Vector2(44, 44));
        k.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.35f);
        if (classic) return;
        // What the stick moves, on the thumb, laid out like the round buttons.
        icon = UiKit.Image("Icon", knob, UiTheme.On(UiTheme.HudOrange));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        UiKit.Place(icon.rectTransform, UiKit.Center, new Vector2(0, 5), new Vector2(20, 20));
        word = UiKit.Label("Label", knob, "", UiTheme.HudSmall, UiTheme.On(UiTheme.HudOrange), TextAnchor.MiddleCenter, heading: true);
        word.textWrappingMode = TextWrappingModes.NoWrap;
        word.Shrink(6);
        UiKit.Stretch(word.rectTransform);
        UiKit.Inset(word.rectTransform, 5f, 27f, 5f, 6f);
    }

    /// <summary>What it moves now: WALK, CROUCH, DRIVE, STEER or SWIM.</summary>
    public void Say(string what, Sprite with)
    {
        if (word == null || word.text == what) return;
        word.text = what;
        icon.sprite = with;
    }

    /// <summary>The word on the thumb now.</summary>
    public string Word => word != null ? word.text : null;

    public void OnPointerDown(PointerEventData e)
    {
        // Held by another finger already; unless that one is gone without a word, as with TouchButton.
        if (IsHeld && InputHelper.FingerDown(touch)) return;
        touch = InputHelper.Finger(e);
        finger = e.pointerId;
        Steer(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == finger) Steer(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId == finger) Release();
    }

    void Steer(PointerEventData e)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var local)) return;
        // The stick is anchored by a bottom corner, so its pivot is that corner: measure from the ring's centre instead, or
        // every touch inside the ring reads as "up" and "down" is only reached below the stick, at the screen's edge.
        float radius = Radius;
        Vector2 v = Vector2.ClampMagnitude((local - area.rect.center) / radius, 1f);
        knob.anchoredPosition = v * radius;
        float m = v.magnitude;
        TouchInput.Stick = m < DeadZone ? Vector2.zero : v.normalized * ((m - DeadZone) / (1f - DeadZone));
    }

    void Release()
    {
        finger = NoFinger;
        if (knob != null) knob.anchoredPosition = Vector2.zero;
        TouchInput.Stick = Vector2.zero;
    }

    void OnDisable() => Release();
}

/// <summary>The empty part of the screen: one finger drags the camera round, two fingers pinch to zoom.</summary>
public class LookArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    readonly Dictionary<int, (Vector2 at, int touch)> fingers = new Dictionary<int, (Vector2 at, int touch)>();
    readonly List<int> gone = new List<int>();
    float pinchDistance = -1f;
    /// <summary>Screen pixels of pinch for one zoom step (one notch of a mouse wheel).</summary>
    const float PixelsPerZoomStep = 90f;

    public void OnPointerDown(PointerEventData e)
    {
        // One that went without a word (a mouse or a pen can cause it) would turn every later drag into a pinch.
        gone.Clear();
        foreach (var f in fingers) if (!InputHelper.FingerDown(f.Value.touch)) gone.Add(f.Key);
        foreach (int f in gone) fingers.Remove(f);
        fingers[e.pointerId] = (e.position, InputHelper.Finger(e));
        TouchInput.LookHeld = true;
        pinchDistance = -1f;
    }

    public void OnPointerUp(PointerEventData e)
    {
        fingers.Remove(e.pointerId);
        TouchInput.LookHeld = fingers.Count > 0;
        pinchDistance = -1f;
    }

    public void OnDrag(PointerEventData e)
    {
        fingers[e.pointerId] = (e.position, InputHelper.Finger(e));
        if (fingers.Count >= 2)
        {
            var it = fingers.Values.GetEnumerator();
            it.MoveNext(); var a = it.Current.at;
            it.MoveNext(); var b = it.Current.at;
            float d = Vector2.Distance(a, b);
            if (pinchDistance > 0f) TouchInput.AddZoom((d - pinchDistance) / PixelsPerZoomStep);
            pinchDistance = d;
            return;
        }
        // Drag deltas arrive in screen pixels, like the mouse, so the look speed carries over.
        TouchInput.AddLook(e.delta * 0.5f);
    }

    void OnDisable()
    {
        fingers.Clear();
        TouchInput.LookHeld = false;
        pinchDistance = -1f;
    }
}
