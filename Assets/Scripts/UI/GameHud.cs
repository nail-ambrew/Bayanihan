using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Everything the crew reads off the screen during a mission, laid out as the Figma HUD frame
/// (Assets/UI/Figma/Reference/hud.png):
/// <list type="bullet">
/// <item>top left: four chips, an icon, one word and a number (clock, safe, aboard, score); under them a north-up minimap
/// of the streets and buildings (<see cref="MinimapArt"/>) with the player's arrow and a "!" for each resident found, the
/// nearest live wire as a pill, and the roster (folded);</item>
/// <item>top right: the pause button; half-way down the side, the packed radio and flashlight (in <see cref="TouchControls"/>);</item>
/// <item>over the 3D view: a card over each resident in sight (tag, name, distance, needs, condition), a marker for
/// those already found, live wires, the evacuation center, the radio's find, the throw target, the registration desk;</item>
/// <item>bottom centre: what to do next (the boat, the throw, the swimmer, boarding, the power cut);</item>
/// <item>the touch controls on phones, the pause menu, and the Mission Complete screen at the end.</item>
/// </list>
/// Added to the RescueManager's object by the manager. It only reads the game; it never changes it.
/// </summary>
public class GameHud : MonoBehaviour
{
    [Tooltip("Found residents further than this are not marked on screen (they are still on the roster).")]
    public float knownMarkerRange = 90f;
    [Tooltip("Live wires are labelled on screen when the edge of their zone is closer than this (metres).")]
    public float hazardMarkerRange = 70f;
    [Tooltip("From how far off something in the way says which vehicle it takes. Metres.")]
    public float obstacleMarkerRange = 40f;
    [Tooltip("How many metres from the middle to the edge of the minimap.")]
    public float minimapRange = 60f;
    [Tooltip("The same for a mission on land, whose streets are a kilometre round.")]
    public float landMinimapRange = 110f;

    [Header("Resident cards (new layout)")]
    [Tooltip("How solid the card behind a resident's name is: the world shows through the rest.")]
    [Range(0f, 1f)] public float cardOpacity = 0.6f;
    [Tooltip("Residents in sight further than this get no card (they are on the minimap). Metres.")]
    public float cardMaxDistance = 45f;
    [Tooltip("Cards start to fade out at this distance, and are gone at Card Max Distance. Metres.")]
    public float cardFadeStart = 30f;
    [Tooltip("How big a card is at Card Max Distance, next to one 10 m away.")]
    [Range(0.3f, 1f)] public float cardFarScale = 0.7f;

    /// <summary>
    /// The HUD as it was before the Figma redesign (captioned chips, item chips top right, text buttons hidden on a
    /// keyboard, live-wire labels over the view), kept as a backup. Read when the HUD is built; off by default.
    /// </summary>
    public static bool ClassicLayout;
    bool classic;

    RescueManager manager;
    Camera cam;
    BoatTools tools;
    BoatRescue throwing;
    SwimRescue swimming;

    Canvas canvas;
    RectTransform safe, markers, hud;
    TMP_Text timeValue, savedValue, boatValue, boatCaption, scoreValue;
    Image boatIcon;
    // The mission on land, or null: then there is no boat, and the vehicles take its place on the HUD.
    LandMission land;
    Pill alarm;
    ListenArc listenArc;
    FireHud fire;               // the fire's own part, or null
    Image timeChip;
    Graphic[] timeParts;
    RectTransform rosterCard, rosterRows;
    TMP_Text rosterHead;
    bool rosterFolded;
    readonly List<RosterRow> rows = new List<RosterRow>();
    RectTransform promptStack;
    readonly Pill[] prompts = new Pill[4];
    Image holdTrack, holdFill, holdMark;
    RectTransform itemBar;
    RectTransform minimap, mapDots, playerArrow;
    RawImage streets;
    Rect streetsWorld;
    readonly List<Image> mapMarks = new List<Image>();
    readonly List<MapMark> marks = new List<MapMark>();     // this frame's, before the rim is thinned out
    readonly List<float> distances = new List<float>();
    Image hazardPill;
    TMP_Text hazardText;
    float rosterTop = 42f, rosterLeft = 12f;
    readonly List<ItemChip> items = new List<ItemChip>();
    PauseMenu pause;
    MissionCompleteScreen complete;
    TouchControls touch;

    // marker pools
    readonly Pool<ResidentCard> cards = new Pool<ResidentCard>();
    readonly Pool<TagCard> tags = new Pool<TagCard>();
    // Where this frame's cards, the throw reticle and the voice subtitle are, in marker space, so the next card can keep clear of them.
    readonly List<Rect> taken = new List<Rect>();
    // In a fire only: this frame's job markers, chosen from once all are known, and the chips of whoever is only remembered.
    readonly List<FireHud.Tag> jobs = new List<FireHud.Tag>();
    readonly Pool<FireHud.Disc> discs = new Pool<FireHud.Disc>();
    readonly List<(Survivor who, Vector2 at, float away)> names = new List<(Survivor who, Vector2 at, float away)>();
    readonly List<Rect> people = new List<Rect>();      // the residents' cards among taken
    RectTransform subtitle;
    readonly Vector3[] worldCorners = new Vector3[4];
    readonly Pool<Chip> chips = new Pool<Chip>();
    TargetFrame frame;
    TagPanel signs;
    RescueBanner banner;

    /// <summary>A rescue is being celebrated, or is waiting to be. The mission report waits for it.</summary>
    public bool Celebrating => banner != null && banner.Busy;

    public static GameHud Instance { get; private set; }

    void Awake()
    {
        Instance = this;
        manager = GetComponent<RescueManager>();
        land = GetComponent<LandMission>();
    }

    void OnEnable() => Instance = this;

    void Start()
    {
        UiKit.EnsureEventSystem();
        safe = UiKit.NewCanvas("GameHud", 10, out canvas, centred: false);
        // Hidden while the intro cutscene plays over the mission, then faded in (see FadeWithCutscene).
        fade = canvas.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = CutsceneHold.Active ? 0f : 1f;

        // The HUD layers are drawn bigger than the Figma frame so they read and tap like a phone game's; the pause
        // menu and Mission Complete, built on the same canvas below, keep the frame.
        classic = ClassicLayout;
        markers = UiKit.Rect("Markers", safe);
        UiZoom.Apply(markers, UiTheme.HudZoom);
        touch = TouchControls.Create(safe, classic);
        UiZoom.Apply((RectTransform)touch.transform, UiTheme.HudZoom);
        hud = UiKit.Rect("Hud", safe);
        UiZoom.Apply(hud, UiTheme.HudZoom);

        BuildTopLeft();
        if (!classic) BuildMinimap();
        BuildRoster();
        BuildItemsAndPause();
        BuildPrompts();
        if (FireGround.Instance != null && !classic) fire = FireHud.Create(hud);
        frame = TargetFrame.Create(markers, classic);
        if (land != null) signs = TagPanel.Create(markers, hud);
        banner = RescueBanner.Create(hud);
        manager.Rescued += Celebrate;

        pause = PauseMenu.Create(canvas.transform, manager);
        complete = MissionCompleteScreen.Create(canvas.transform, manager);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (manager != null) manager.Rescued -= Celebrate;
        if (streets != null) Destroy(streets.texture);
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Celebrate(ResidentRecord record) => banner.Add(record.name, record.points, Thanks(record.helpedBy));

    /// <summary>Who else brought them in: the neighbours of a street, one volunteer ("", who is of none), or nobody (null).</summary>
    public static string Thanks(string helpedBy) => helpedBy == null ? null : "With help from " + (helpedBy == "" ? "a volunteer" : "the neighbours of " + helpedBy);

    /// <summary>How long the HUD takes to appear once the intro cutscene hands over.</summary>
    public const float FadeInSeconds = 0.5f;
    CanvasGroup fade;

    /// <summary>How visible the HUD is: 0 while the intro plays, rising to 1 after it.</summary>
    public float Alpha => fade != null ? fade.alpha : 1f;

    void FadeWithCutscene()
    {
        if (fade == null) return;
        bool held = CutsceneHold.Active;
        fade.alpha = held ? 0f : Mathf.MoveTowards(fade.alpha, 1f, Time.unscaledDeltaTime / FadeInSeconds);
        // Only once it can be seen in full: the big button lies under SKIP, and a second tap there would press it.
        fade.blocksRaycasts = fade.interactable = fade.alpha >= 1f;
    }

    void Update()
    {
        FadeWithCutscene();
        if (manager == null || manager.Roster == null || hud == null) return;
        if (CutsceneHold.Active) return;           // Esc skips the cutscene; it must not also open the pause menu
        if (cam == null) cam = Camera.main;
        if (land == null)       // on land there is no boat, and these would look through the whole scene every frame
        {
            if (tools == null) tools = FindFirstObjectByType<BoatTools>();
            if (throwing == null) throwing = FindFirstObjectByType<BoatRescue>();
            if (swimming == null) swimming = FindFirstObjectByType<SwimRescue>();
        }

        // Esc / Android back: pause, or close what is open.
        if (!manager.GameOver && !SceneFlow.IsLoading && InputHelper.BackPressed()) pause.Toggle();

        bool showHud = !manager.ReportVisible && !GamePause.IsPaused;
        hud.gameObject.SetActive(showHud);
        markers.gameObject.SetActive(showHud);
        if (!showHud) return;

        RefreshTopLeft();
        if (!classic) RefreshMinimap();
        RefreshRoster();
        if (fire != null) fire.Refresh(rosterCard);
        RefreshItems();
        RefreshPrompts();
        RefreshMarkers();
    }

    // ------------------------------------------------------------------ top left: clock, safe, aboard, score
    void BuildTopLeft()
    {
        var row = UiKit.Rect("Stats", hud);
        UiKit.Place(row, UiKit.TopLeft, new Vector2(12, -10), new Vector2(classic ? 330 : 280, classic ? 26 : 28));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = classic ? 5 : 6;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        var art = UiAssets.Current;
        // Wide enough for the widest value each shows: 10:00, 10/10, 4/4, 12,345.
        timeChip = StatChip(row, "TIME", classic ? 72 : 64, classic ? null : art.clockIcon, out timeValue);
        timeParts = timeChip.GetComponentsInChildren<Graphic>();
        StatChip(row, "SAFE", classic ? 66 : 62, classic ? null : art.shieldIcon, out savedValue);
        var boat = StatChip(row, "BOAT", land != null ? 86 : classic ? 62 : 56, classic ? null : land != null ? QuakeIcons.Ambulance : art.boatIcon, out boatValue);
        boatCaption = boat.transform.Find("Caption").GetComponent<TMP_Text>();
        var icon = boat.transform.Find("Icon");
        if (icon != null) boatIcon = icon.GetComponent<Image>();
        StatChip(row, "SCORE", classic ? 84 : 76, classic ? null : art.trophyIcon, out scoreValue);
    }

    Color ChipColour => classic ? UiTheme.Orange : UiTheme.HudOrange;

    /// <param name="icon">The new layout's icon, left of the words; null = the classic chip, without one.</param>
    Image StatChip(Transform row, string caption, float width, Sprite icon, out TMP_Text value)
    {
        var chip = UiKit.Panel("Chip_" + caption, row, ChipColour, UiTheme.RadiusCard);
        chip.raycastTarget = false;     // a look-drag that starts on a chip still turns the camera
        var le = chip.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        chip.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.3f);
        var ink = UiTheme.On(ChipColour);
        float left = 7f;
        if (icon != null)
        {
            var img = UiKit.Image("Icon", chip.transform, ink, icon);
            img.preserveAspect = true;
            img.raycastTarget = false;
            UiKit.Place(img.rectTransform, UiKit.Left, new Vector2(5, 0), new Vector2(18, 18));
            left = 26f;
        }
        var cap = UiKit.Label("Caption", chip.transform, caption, UiTheme.HudSmall, ink, TextAnchor.UpperLeft, heading: true);
        UiKit.Inset(cap.rectTransform, left, 2, 3, 14);
        value = UiKit.Label("Value", chip.transform, "", UiTheme.HudValue, ink, TextAnchor.LowerLeft, heading: true);
        value.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Inset(value.rectTransform, left, 9, 3, 1);
        return chip;
    }

    void RefreshTopLeft()
    {
        float left = manager.TimeLeft;
        int mins = Mathf.FloorToInt(left / 60f), secs = Mathf.FloorToInt(left % 60f);
        timeValue.text = mins.ToString("00") + ":" + secs.ToString("00");
        bool hurry = left < 60f && !manager.GameOver;
        // The last minute beats between two reds, both dark enough for white; half-way to orange neither ink nor white reads.
        timeChip.color = hurry ? Color.Lerp(UiTheme.Error, UiTheme.Danger, (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f) : ChipColour;
        foreach (var part in timeParts) if (part != timeChip) part.color = UiTheme.On(timeChip.color);

        savedValue.text = manager.Evacuated + "/" + manager.TotalSurvivors;
        if (land != null) { VehicleChip(); scoreValue.text = manager.Score.ToString("N0"); return; }
        int aboard = manager.boat != null ? manager.boat.Passengers : 0;
        int cap = manager.boat != null ? manager.boat.capacity : 0;
        boatValue.text = aboard + "/" + cap;
        scoreValue.text = manager.Score.ToString("N0");
    }

    /// <summary>The vehicle being driven; on foot, the ambulance and who is in it.</summary>
    void VehicleChip()
    {
        var driving = FootRescuer.Instance != null ? FootRescuer.Instance.Vehicle : null;
        var v = driving != null ? driving : LandMission.Vehicle(VehicleKind.Ambulance);
        if (v == null) return;
        boatCaption.text = v.kind == VehicleKind.FireTruck ? "TRUCK" : v.kind == VehicleKind.Tractor ? "TRACTOR" : "AMBULANCE";
        if (boatIcon != null) boatIcon.sprite = QuakeIcons.Of(v.kind);
        // In the fire the water has a chip of its own (FireHud), on foot too.
        boatValue.text = v.Hose != null && v.Patients.Count == 0 && fire == null ? Mathf.CeilToInt(v.Hose.SecondsLeft) + "s water"
                       : v.Arm != null ? (v.Arm.IsLifting ? Mathf.RoundToInt(v.Arm.Progress * 100f) + "%" : "Lift")
                       : v.Patients.Count + "/" + v.capacity;
    }

    // ------------------------------------------------------------------ minimap and hazard pill (new layout)
    const float MapSize = 80f;

    /// <summary>
    /// A north-up radar under the chips: the player's arrow in the middle, a red "!" for each resident found and not yet
    /// safe, a red triangle for each live wire, green for the hall; the next goal and the nearest few out of range sit on the
    /// edge, pointing the way. Under them the streets and buildings, one small picture made here and slid about after (no second camera, so
    /// it costs a phone next to nothing); a map without a layout keeps the plain ground.
    /// Under it, the nearest live wire as a pill: a red triangle and "Wire 26m".
    /// </summary>
    void BuildMinimap()
    {
        float top = 10f + 28f + 8f;
        var rim = UiKit.Panel("Minimap", hud, UiTheme.White, UiTheme.RadiusPanel);
        rim.raycastTarget = false;
        minimap = rim.rectTransform;
        UiKit.Place(minimap, UiKit.TopLeft, new Vector2(12, -top), new Vector2(MapSize, MapSize));
        rim.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.3f);
        var ground = UiKit.Panel("Map", minimap, MinimapArt.Ground, UiTheme.RadiusPanel - 2f);
        ground.raycastTarget = false;
        UiKit.Inset(ground.rectTransform, 3f);
        ground.gameObject.AddComponent<Mask>();     // follows the round corners, which the streets reach
        mapDots = ground.rectTransform;
        var art = MinimapArt.ForScene(out streetsWorld);
        if (art != null)
        {
            streets = UiKit.Rect("Streets", mapDots).gameObject.AddComponent<RawImage>();
            streets.texture = art;
            streets.raycastTarget = false;
        }

        var arrow = UiKit.Image("Player", mapDots, UiTheme.White, UiKit.Triangle());
        arrow.raycastTarget = false;
        playerArrow = arrow.rectTransform;
        UiKit.Place(playerArrow, UiKit.Center, Vector2.zero, new Vector2(10, 12));
        playerArrow.pivot = new Vector2(0.5f, 0.4f);
        UiKit.Edge(arrow, UiTheme.Ink);

        var north = UiKit.Image("North", minimap, UiTheme.Ink, UiKit.Circle());
        north.raycastTarget = false;
        UiKit.Place(north.rectTransform, UiKit.Top, new Vector2(0, 6), new Vector2(14, 14));
        UiKit.Stretch(UiKit.Label("N", north.transform, "N", UiTheme.HudSmall, UiTheme.White, TextAnchor.MiddleCenter, heading: true).rectTransform);

        hazardPill = UiKit.Panel("Hazard", hud, UiTheme.HudPill, UiTheme.RadiusCard);
        hazardPill.raycastTarget = false;
        UiKit.Place(hazardPill.rectTransform, UiKit.TopLeft, new Vector2(12, -(top + MapSize + 5f)), new Vector2(MapSize, 17));
        var warn = UiKit.Image("Icon", hazardPill.transform, UiTheme.Danger, UiKit.Triangle());
        warn.raycastTarget = false;
        UiKit.Place(warn.rectTransform, UiKit.Left, new Vector2(4, 0), new Vector2(13, 12));
        UiKit.Stretch(UiKit.Label("Mark", warn.transform, "!", UiTheme.HudTiny, UiTheme.White, TextAnchor.LowerCenter, heading: true).rectTransform);
        hazardText = UiKit.Label("Text", hazardPill.transform, "", UiTheme.HudText, UiTheme.White, TextAnchor.MiddleLeft, heading: true);
        hazardText.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Inset(hazardText.rectTransform, 20, 0, 3, 0);
        hazardPill.gameObject.SetActive(false);

        // The roster goes beside the map, not under the pill: under it, it would meet the joystick on a wide phone.
        rosterTop = top;
        rosterLeft = 12f + MapSize + 6f;
    }

    void RefreshMinimap()
    {
        // With the buttons on the left the three tags need the map's corner, for as long as somebody is being checked.
        bool tagsOnMap = land != null && land.Check != null && GameSettings.Side == ControlSide.JoystickRight;
        minimap.gameObject.SetActive(!tagsOnMap);
        if (cam == null) return;
        var player = manager.player;
        Vector3 me = player != null && player.IsMounted && manager.boat != null ? manager.boat.transform.position
                   : player != null ? player.transform.position
                   : FootRescuer.Instance != null ? FootRescuer.Instance.EyePoint : cam.transform.position;
        playerArrow.localRotation = Quaternion.Euler(0, 0, -cam.transform.eulerAngles.y);
        float half = (MapSize - 6f) * 0.5f - 5f;
        float scale = half / Mathf.Max(1f, land != null ? landMinimapRange : minimapRange);
        marks.Clear();
        if (streets != null)
            UiKit.Place(streets.rectTransform, UiKit.Center, (streetsWorld.center - new Vector2(me.x, me.z)) * scale, streetsWorld.size * scale);

        foreach (var record in manager.Roster.Records)
        {
            var s = record.survivor;
            // On land dispatch has a report of everybody: a "?" to go and look at until they are seen.
            if (s == null || s.IsRescued || (!s.Discovered && land == null)) continue;
            if (land != null && !s.Discovered)
            {
                SearchCircle(s.GetComponent<LandCase>(), me, scale, half);
                continue;
            }
            Mark(UiKit.Circle(), UiTheme.Danger, "!", 10f, s.transform.position - me, scale, half);
        }
        foreach (var zone in LiveWireZone.All)
        {
            if (zone == null || !zone.IsLive) continue;
            Mark(UiKit.Triangle(), UiTheme.Danger, null, 9f, zone.transform.position - me, scale, half);
        }
        if (land != null)
        {
            float last = float.MaxValue;
            foreach (var h in HandoverPoint.All)
            {
                var at = MapPoint(h.transform.position - me, scale, half);
                // Two that are off the same edge of the map: one above the other.
                if (at.x >= half && Mathf.Abs(at.y - last) < 13f) at.y = last + (at.y >= last ? 13f : -13f);
                if (at.x >= half) last = at.y;
                bool goal = false;          // somebody with the crew goes there
                foreach (var c in LandCase.All) if (c.Carrier == null && h.Takes(c.GoesTo) && (c.InTow || c.State == LandCase.Step.Loaded)) goal = true;
                Mark(UiKit.Rounded(2f), h.takes == Triage.Red ? UiTheme.Error : UiTheme.Ok, h.shortName.Substring(0, 1), 11f, h.transform.position - me, scale, half, goal, at: at);
            }
            if (ClosedStreet.IsClosed)
                Mark(UiKit.Rounded(2f), UiTheme.Danger, "X", 11f, ClosedStreet.Instance.transform.position - me, scale, half);
            foreach (var v in RescueVehicle.All)
                if (!v.IsDriven) Mark(QuakeIcons.Of(v.kind), UiTheme.White, null, 8f, v.transform.position - me, scale, half);
                else if (land.NextJob.text != null)     // its next job, by the tool it takes
                    Mark(GlyphSprite(v.Arm != null ? PromptGlyph.Lift : v.Hose != null ? PromptGlyph.Water : PromptGlyph.FirstAid), UiTheme.Notice, null, 13f,
                         land.NextJob.at - me, scale, half, true);
        }
        if (manager.Evac != null)
        {
            Mark(UiKit.Rounded(2f), UiTheme.Ok, null, 9f, manager.Evac.transform.position - me, scale, half, true);
        }
        DrawMarks();

        // The nearest live wire, as the pill under the map.
        LiveWireZone nearest = null;
        float best = hazardMarkerRange;
        foreach (var zone in LiveWireZone.All)
        {
            if (zone == null || !zone.IsLive) continue;
            float away = Mathf.Max(0f, zone.DistanceToEdge(me));
            if (away <= best) { best = away; nearest = zone; }
        }
        hazardPill.gameObject.SetActive(nearest != null);
        hazardPill.rectTransform.anchoredPosition = new Vector2(12f, minimap.anchoredPosition.y - (tagsOnMap ? 0f : MapSize + 5f));
        if (nearest != null)
            hazardText.text = nearest.CutRequested ? "Off " + Mathf.CeilToInt(nearest.CutTimeLeft) + "s" : "Wire " + best.ToString("0") + "m";
    }

    /// <summary>On land dispatch knows of everybody, but only roughly where: they are somewhere in this circle.</summary>
    void SearchCircle(LandCase c, Vector3 me, float scale, float half)
    {
        if (!c.IsUnfound) return;               // a baby in arms
        Vector2 at = new Vector2(c.SearchCentre.x - me.x, c.SearchCentre.z - me.z) * scale;
        bool onMap = Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.y)) < half - c.SearchRadius * scale;
        // Off the map, or across its edge: a small mark there. Through a see-through circle the white edge would show as a pale fill.
        Mark(UiKit.Circle(), onMap ? UiTheme.Fade(UiTheme.Orange, 0.55f) : UiTheme.Warning, c.AskedFor ? null : "?", onMap ? c.SearchRadius * 2f * scale : 10f,
             c.SearchCentre - me, scale, half, edge: !onMap);
        // Their family misses them: a solid mark that stands out from the circles of the others.
        if (c.AskedFor) Mark(UiKit.Circle(), UiTheme.Target, "?", 13f, c.SearchCentre - me, scale, half, true, ink: UiTheme.Ink);
    }

    /// <summary>A world offset on the north-up map, kept inside its edge.</summary>
    static Vector2 MapPoint(Vector3 offset, float scale, float half) =>
        new Vector2(Mathf.Clamp(offset.x * scale, -half, half), Mathf.Clamp(offset.z * scale, -half, half));

    struct MapMark
    {
        public Sprite shape;
        public Color colour, ink;
        public string glyph;
        public float size, away;
        public Vector2 at;
        /// <summary>Out of range, so it sits on the rim, and not where the crew is going: only the nearest few of these are drawn.</summary>
        public bool spare;
        public bool edge;
    }

    /// <summary>How many marks may sit on the minimap's rim beside the next goal, and names over people out of sight on a touch screen.</summary>
    public const int RimMarks = 4, NamesShown = 3;

    /// <param name="goal">Where the crew is going next: on the rim it always shows.</param>
    /// <param name="at">Where to draw it, if not simply at its <paramref name="offset"/> from the player.</param>
    void Mark(Sprite shape, Color colour, string glyph, float size, Vector3 offset, float scale, float half, bool goal = false, bool edge = true, Color? ink = null, Vector2? at = null)
    {
        bool rim = Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.z)) * scale >= half;
        marks.Add(new MapMark { shape = shape, colour = colour, ink = ink ?? UiTheme.White, glyph = glyph ?? "", size = size, away = new Vector2(offset.x, offset.z).magnitude,
                                at = at ?? MapPoint(offset, scale, half), spare = rim && !goal, edge = edge });
    }

    /// <summary>
    /// Draws this frame's marks, each once in its final state: an outline or a letter that is changed back and forth is a mesh built
    /// anew every frame.
    /// </summary>
    void DrawMarks()
    {
        distances.Clear();
        foreach (var m in marks) if (m.spare) distances.Add(m.away);
        float reach = Reach(distances, RimMarks);
        int used = 0;
        foreach (var mark in marks)
        {
            if (mark.spare && mark.away > reach) continue;
            if (used == mapMarks.Count)
            {
                var made = UiKit.Image("Mark", mapDots, Color.white);
                made.raycastTarget = false;
                UiKit.Edge(made, UiTheme.White);       // red on a brown street is nearly the same grey
                UiKit.Stretch(UiKit.Label("Glyph", made.transform, "", UiTheme.HudTiny, UiTheme.White, TextAnchor.MiddleCenter, heading: true).rectTransform);
                mapMarks.Add(made);
                playerArrow.SetAsLastSibling();
            }
            var m = mapMarks[used++];
            m.gameObject.SetActive(true);
            m.GetComponent<Outline>().enabled = mark.edge;
            m.sprite = mark.shape;
            m.color = mark.colour;
            UiKit.Place(m.rectTransform, UiKit.Center, mark.at, new Vector2(mark.size, mark.size));
            var letter = m.GetComponentInChildren<TMP_Text>();
            letter.text = mark.glyph;
            letter.color = mark.ink;
        }
        for (int i = used; i < mapMarks.Count; i++) mapMarks[i].gameObject.SetActive(false);
    }

    /// <summary>How far away the <paramref name="few"/> nearest of these go: whatever is farther does not show. Sorts the list.</summary>
    public static float Reach(List<float> away, int few)
    {
        if (away.Count <= few) return float.MaxValue;
        away.Sort();
        return away[few - 1];
    }

    // ------------------------------------------------------------------ roster
    class RosterRow
    {
        public Image pip;
        public TMP_Text name, status;
        public ResidentRecord record;
    }

    void BuildRoster()
    {
        var rosterBack = UiKit.Panel("Roster", hud, UiTheme.Fade(UiTheme.Paper, 0.9f), UiTheme.RadiusCard);
        rosterBack.raycastTarget = false;     // only its header is a button
        rosterCard = rosterBack.rectTransform;
        UiKit.Place(rosterCard, UiKit.TopLeft, new Vector2(rosterLeft, -rosterTop), new Vector2(170, 20));
        // square underneath, so it sits flush on the card instead of showing the card's corners below its own
        var head = UiKit.Image("Head", rosterCard, UiTheme.OrangeDeep, UiKit.Rounded(UiTheme.RadiusCard, UiTheme.RadiusCard, 0f, 0f));
        head.rectTransform.anchorMin = new Vector2(0, 1);
        head.rectTransform.anchorMax = new Vector2(1, 1);
        head.rectTransform.pivot = new Vector2(0.5f, 1);
        head.rectTransform.offsetMin = new Vector2(0, -18);
        head.rectTransform.offsetMax = Vector2.zero;
        var fold = head.gameObject.AddComponent<Button>();
        fold.onClick.AddListener(() => rosterFolded = !rosterFolded);
        UiKit.TouchArea(head.transform, new Vector2(2f, 4f));       // 26 HUD units, a fingertip once zoomed
        rosterHead = UiKit.Label("Label", head.transform, "ROSTER", UiTheme.HudText, UiTheme.On(UiTheme.OrangeDeep), TextAnchor.MiddleLeft, heading: true);
        UiKit.Inset(rosterHead.rectTransform, 7, 0, 7, 0);

        rosterRows = UiKit.Rect("Rows", rosterCard);
        UiKit.Inset(rosterRows, 6, 20, 6, 3);
        var v = rosterRows.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childControlHeight = true;
        v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.spacing = 0;

        foreach (var r in manager.Roster.Records)
        {
            var row = UiKit.Rect("Row_" + r.name, rosterRows);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 11;
            var pip = UiKit.Image("Pip", row, UiTheme.Placeholder, UiKit.Circle());
            UiKit.Place(pip.rectTransform, UiKit.Left, new Vector2(1, 0), new Vector2(6, 6));
            var name = UiKit.Label("Name", row, r.name, UiTheme.HudSmall, UiTheme.Ink, TextAnchor.MiddleLeft);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Inset(name.rectTransform, 11, 0, 58, 0);
            var status = UiKit.Label("Status", row, "", UiTheme.HudSmall, UiTheme.InkSoft, TextAnchor.MiddleRight, heading: true);
            status.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Inset(status.rectTransform, 100, 0, 0, 0);
            rows.Add(new RosterRow { pip = pip, name = name, status = status, record = r });
        }
        // On a phone the roster starts folded so it does not cover the view; a tap on its header opens it. The new layout
        // always starts it folded: the chips and the minimap already say how many are safe and where the rest are.
        rosterFolded = InputHelper.TouchActive || !classic;
    }

    void RefreshRoster()
    {
        var records = manager.Roster.Records;
        int safeCount = manager.Roster.CountWith(ResidentStatus.Registered);
        // The new layout's header is one word: the SAFE chip already gives the count.
        rosterHead.text = classic ? "ROSTER   " + safeCount + " / " + records.Count + " SAFE   " + (rosterFolded ? "+" : "-")
                                  : "ROSTER  " + (rosterFolded ? "+" : "-");

        // Never taller than the room above the joystick and prompts.
        float room = ((RectTransform)hud).rect.height - rosterTop - 120f;
        float rowH = Mathf.Clamp(room / Mathf.Max(1, records.Count), 0f, 11f);
        bool folded = rosterFolded || rowH < 7f;
        rosterRows.gameObject.SetActive(!folded);
        rosterCard.sizeDelta = new Vector2(classic || !folded ? 170 : 72, folded ? 18 : 22 + rowH * records.Count);

        foreach (var row in rows)
        {
            row.name.transform.parent.GetComponent<LayoutElement>().preferredHeight = rowH;
            var r = row.record;
            var s = r.survivor;
            bool done = r.status == ResidentStatus.Registered;
            bool known = s != null && s.Discovered;
            bool tagged = known && HasTag(s, out _);
            row.pip.color = done ? UiTheme.Ok : known ? TagColour(s) : UiTheme.Placeholder;
            row.name.color = done ? UiTheme.Fade(UiTheme.Ink, 0.5f) : UiTheme.Ink;
            row.status.text = StatusText(r, known, manager.Desk);
            row.status.color = tagged && s.IsCritical && !done ? UiTheme.Danger : UiTheme.InkSoft;
        }
    }

    /// <summary>The tag somebody goes by. On land that is the one they were given, and until then nothing on screen may give it away.</summary>
    static bool HasTag(Survivor s, out Triage tag)
    {
        tag = s.Triage;
        if (!s.situation.OnLand() || !s.TryGetComponent(out LandCase c)) return true;
        tag = c.GoesTo;
        return c.Assessed;
    }

    static Color TagColour(Survivor s) => HasTag(s, out var tag) ? TriageStyle.Colour(tag) : UiTheme.Placeholder;

    static string StatusText(ResidentRecord r, bool known, RegistrationDesk desk)
    {
        switch (r.status)
        {
            case ResidentStatus.Registered: return "SAFE";
            case ResidentStatus.Ashore:     return desk != null && desk.Current == r ? "REGISTERING" : LandMission.Instance != null ? "HANDED OVER" : "AT THE HALL";
            case ResidentStatus.Aboard:
                var taken = r.survivor != null ? r.survivor.GetComponent<LandCase>() : null;
                return taken == null ? "ABOARD" : taken.With != null ? (taken.With.second != null ? "NEIGHBOURS" : "VOLUNTEER") : taken.State == LandCase.Step.Loaded ? (taken.CameIn == VehicleKind.FireTruck ? "FIRE TRUCK" : "AMBULANCE") : taken.State == LandCase.Step.Waiting ? "SET DOWN" : "WITH YOU";
            case ResidentStatus.Held:       return "COMING IN";
            default:
                if (!known) return "?";
                var s = r.survivor;
                if (s != null && s.situation.OnLand())
                    return s.IsCritical && HasTag(s, out _) ? "CRITICAL" : s.situation == Situation.Fire ? "FIRE" : s.situation == Situation.BehindDebris ? "TRAPPED" :
                           s.situation == Situation.Pinned ? "PINNED" : s.situation == Situation.AtHome ? "AT HOME" : s.situation == Situation.InSmoke ? "SMOKE" :
                           s.situation == Situation.BurningRoom ? "FIRE" : "OUTSIDE";
                return s != null && s.IsCritical ? "CRITICAL" : r.situation == Situation.Rooftop ? "ROOF" :
                       r.situation == Situation.Clinging ? "POST" : r.situation == Situation.Trapped ? "DEBRIS" : "WATER";
        }
    }

    // ------------------------------------------------------------------ top right: pause and items
    class ItemChip
    {
        public RescueItemId id;
        public TMP_Text state;
        public Image back;
    }

    void BuildItemsAndPause()
    {
        var pauseBack = UiKit.Image("Pause", hud, ChipColour, UiKit.Circle());
        float pauseSize = classic ? 30f : 34f;
        UiKit.Place(pauseBack.rectTransform, UiKit.TopRight, new Vector2(-12, -8), new Vector2(pauseSize, pauseSize));
        pauseBack.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.3f);
        var bars = UiAssets.Current.pauseIcon;
        if (!classic && bars != null)
        {
            var icon = UiKit.Image("Bars", pauseBack.transform, UiTheme.On(ChipColour), bars);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UiKit.Place(icon.rectTransform, UiKit.Center, Vector2.zero, new Vector2(14, 14));
        }
        else
        {
            var bar1 = UiKit.Image("Bar", pauseBack.transform, UiTheme.On(ChipColour), UiKit.Rounded(1f));
            UiKit.Place(bar1.rectTransform, UiKit.Center, new Vector2(-4, 0), new Vector2(4, 12));
            var bar2 = UiKit.Image("Bar", pauseBack.transform, UiTheme.On(ChipColour), UiKit.Rounded(1f));
            UiKit.Place(bar2.rectTransform, UiKit.Center, new Vector2(4, 0), new Vector2(4, 12));
        }
        pauseBack.gameObject.AddComponent<Button>().onClick.AddListener(() => pause.Open());
        // The new layout shows the radio and flashlight as round buttons at the side (TouchControls) instead of chips here.
        if (!classic) return;

        itemBar = UiKit.Rect("Items", hud);
        UiKit.Place(itemBar, UiKit.TopRight, new Vector2(-48, -8), new Vector2(200, 30));
        var h = itemBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4;
        h.childAlignment = TextAnchor.UpperRight;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.reverseArrangement = false;

        foreach (var id in LoadoutState.Selected)
        {
            var def = RescueItems.Get(id);
            var back = UiKit.Panel("Item_" + id, itemBar, UiTheme.Fade(UiTheme.CreamLight, 0.92f), UiTheme.RadiusCard);
            back.raycastTarget = false;
            back.rectTransform.sizeDelta = new Vector2(48, 30);
            var iconHolder = UiKit.Rect("IconArea", back.transform);
            UiKit.Place(iconHolder, UiKit.Top, new Vector2(0, -2), new Vector2(18, 16));
            var icon = UiKit.ItemIcon(iconHolder, def);
            UiKit.Stretch(icon.rectTransform);
            var state = UiKit.Label("State", back.transform, "", UiTheme.HudTiny, UiTheme.Ink, TextAnchor.LowerCenter, heading: true);
            state.textWrappingMode = TextWrappingModes.NoWrap;
            state.Shrink(5);
            UiKit.Inset(state.rectTransform, 1, 18, 1, 1);
            items.Add(new ItemChip { id = id, state = state, back = back });
        }
    }

    void RefreshItems()
    {
        foreach (var c in items)
        {
            var def = RescueItems.Get(c.id);
            string state = def.name.ToUpperInvariant();
            bool active = false;
            if (c.id == RescueItemId.Flashlight && tools != null)
            {
                active = tools.FlashlightOn;
                state = (active ? "ON" : "OFF") + (InputHelper.TouchActive ? "" : " · F");
            }
            else if (c.id == RescueItemId.Radio && tools != null)
            {
                float left = tools.RadioCooldownLeft;
                state = left > 0f ? Mathf.CeilToInt(left) + "s" : "READY" + (InputHelper.TouchActive ? "" : " · Q");
            }
            c.state.text = state;
            c.back.color = active ? UiTheme.Notice : UiTheme.Fade(UiTheme.CreamLight, 0.92f);
        }
    }

    // ------------------------------------------------------------------ prompts
    class Pill
    {
        public Image back, icon;
        public TMP_Text text;
    }

    void BuildPrompts()
    {
        promptStack = UiKit.Rect("Prompts", hud);
        UiKit.Place(promptStack, UiKit.Bottom, new Vector2(0, 14), new Vector2(400, 110));

        for (int i = 0; i < prompts.Length; i++)
        {
            var back = UiKit.Panel("Prompt" + i, promptStack, UiTheme.HudPanel, UiTheme.RadiusPanel);
            back.raycastTarget = false;
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = back.rectTransform.pivot = UiKit.Bottom;
            var text = UiKit.Label("Text", back.transform, "", UiTheme.HudPrompt, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
            UiKit.Inset(text.rectTransform, 10, 3, 10, 3);
            var icon = UiKit.Image("Icon", back.transform, UiTheme.White);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UiKit.Place(icon.rectTransform, UiKit.Left, new Vector2(7, 0), new Vector2(14, 14));
            icon.gameObject.SetActive(false);
            prompts[i] = new Pill { back = back, text = text, icon = icon };
            back.gameObject.SetActive(false);
        }

        if (land != null) { BuildAlarm(); listenArc = ListenArc.Create(hud); }

        holdTrack = UiKit.Panel("Hold", promptStack, UiTheme.HudPanel, UiTheme.RadiusSmall);
        holdTrack.raycastTarget = false;
        UiKit.Place(holdTrack.rectTransform, UiKit.Bottom, Vector2.zero, new Vector2(140, 8));
        // The part of a stepped lift to let go in. It stands out over and under the bar, so it is a shape and not only a colour.
        holdMark = UiKit.Panel("Mark", holdTrack.transform, UiTheme.Green, 2f);
        holdMark.rectTransform.anchorMin = new Vector2(LiftTarget.MarkFrom, 0f);
        holdMark.rectTransform.anchorMax = new Vector2(LiftTarget.MarkTo, 1f);
        holdFill = UiKit.Panel("Fill", holdTrack.transform, UiTheme.Green, 2f);
        holdFill.rectTransform.anchorMin = Vector2.zero;
        holdFill.rectTransform.anchorMax = new Vector2(0, 1);
        holdFill.rectTransform.offsetMin = new Vector2(1, 1);
        holdFill.rectTransform.offsetMax = new Vector2(-1, -1);
        holdTrack.gameObject.SetActive(false);
    }

    /// <summary>The aftershock's own banner, high in the view: an icon and words, not only a colour.</summary>
    void BuildAlarm()
    {
        var back = UiKit.Panel("Aftershock", hud, UiTheme.Danger, UiTheme.RadiusPanel);
        back.raycastTarget = false;
        UiKit.Place(back.rectTransform, UiKit.Top, new Vector2(0, -46), new Vector2(210, 34));
        UiKit.Edge(back, UiTheme.White);
        var icon = UiKit.Image("Icon", back.transform, UiTheme.White, UiKit.Triangle());
        icon.raycastTarget = false;
        UiKit.Place(icon.rectTransform, UiKit.Left, new Vector2(10, 0), new Vector2(22, 20));
        UiKit.Stretch(UiKit.Label("Mark", icon.transform, "!", UiTheme.HudText, UiTheme.Danger, TextAnchor.LowerCenter, heading: true).rectTransform);
        var text = UiKit.Label("Text", back.transform, "", UiTheme.HudPrompt, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
        UiKit.Inset(text.rectTransform, 36, 2, 10, 2);
        alarm = new Pill { back = back, icon = icon, text = text };
        back.gameObject.SetActive(false);
    }

    void RefreshPrompts()
    {
        int used = 0;
        // Under a thumb the view of the person or the door is worth more than a line that says what the lit button there says already.
        bool thumbs = !classic && GameSettings.ShowTouchControls;
        if (land != null)
        {
            bool shaking = Aftershock.Shaking && !manager.GameOver, warned = Aftershock.Warning && !manager.GameOver;
            alarm.back.gameObject.SetActive(shaking || warned);
            listenArc.Show(land.Listening);
            if (shaking) alarm.text.text = "DUCK, COVER, HOLD  " + Mathf.CeilToInt(Aftershock.SecondsLeft);
            else if (warned) alarm.text.text = !land.SafeSpot.HasValue ? "AFTERSHOCK! STOP" : land.InTheOpen ? "AFTERSHOCK! TAKE COVER" : "AFTERSHOCK! GO TO OPEN GROUND";
            if (!manager.GameOver)
            {
                string says = land.Prompt(out var landTone);
                if (says != null && !(thumbs && landTone == PromptTone.Normal && HudShortPrompt.RepeatsTheButton(says))) Set(used++, says, landTone);
                if (land.Listening.Line != null) Set(used++, land.Listening.Line, PromptTone.Notice);
                bool lifting = FootRescuer.Instance != null && FootRescuer.Instance.IsMounted && FootRescuer.Instance.Vehicle.Arm != null && FootRescuer.Instance.Vehicle.Arm.Stepping != null;
                if (land.Status != null && !(lifting && land.IsBriefing)) Set(used++, land.Status, land.StatusTone);
                string work = land.WorkPrompt(out bool workWarns);
                if (work != null && !(thumbs && !workWarns && land.CheckAgain == null && work.StartsWith("Hold HOSE"))) Set(used++, work, workWarns ? PromptTone.Warning : PromptTone.Normal);
                if (land.PowerPrompt != null && !shaking && !(thumbs && land.ZoneToCut != null)) Set(used++, land.PowerPrompt, land.PowerPromptIsWarning ? PromptTone.Warning : PromptTone.Notice);
            }
        }
        else if (!manager.GameOver)
        {
            // Most urgent nearest the middle of the screen: the power cut, the throw, the swimmer, then the boat.
            string boatSays = manager.BoatPrompt(out var tone);
            string line = boatSays ?? manager.PlayerPrompt;
            if (line != null && !(thumbs && tone == PromptTone.Normal && HudShortPrompt.RepeatsTheButton(line))) Set(used++, line, tone);
            if (swimming != null && swimming.Prompt != null && manager.player != null && !manager.player.IsMounted)
                Set(used++, swimming.Prompt, swimming.PromptIsWarning ? PromptTone.Warning : PromptTone.Normal);
            if (throwing != null && throwing.Prompt != null && (throwing.Target != null || throwing.Aiming) && manager.boat != null && manager.boat.IsPlayerAboard && !Unloading)
                Set(used++, throwing.Prompt, throwing.PromptIsWarning ? PromptTone.Warning : PromptTone.Normal);
            if (tools != null && tools.PowerPrompt != null && !(thumbs && tools.ZoneToCut != null && manager.boat != null && manager.boat.IsPlayerAboard))
                Set(used++, tools.PowerPrompt, tools.PowerPromptIsWarning ? PromptTone.Warning : PromptTone.Notice);
        }
        for (int i = used; i < prompts.Length; i++) prompts[i].back.gameObject.SetActive(false);

        // Stack them bottom-up, each sized to its text, the hold bar under the boat's line.
        float hold = manager.GameOver ? 0f : land != null ? land.HoldProgress01 : manager.boat != null ? manager.boat.HoldProgress01 : 0f;
        var steps = land != null && !manager.GameOver && FootRescuer.Instance != null && FootRescuer.Instance.IsMounted && FootRescuer.Instance.Vehicle.Arm != null ? FootRescuer.Instance.Vehicle.Arm.Stepping : null;
        if (steps != null) hold = steps.Rise;
        bool barShown = hold > 0f || steps != null;
        holdTrack.gameObject.SetActive(barShown);
        holdTrack.rectTransform.sizeDelta = steps != null ? new Vector2(190, 12) : new Vector2(140, 8);
        holdFill.rectTransform.anchorMax = new Vector2(hold, 1);
        holdFill.color = steps != null ? UiTheme.HudOrange : UiTheme.Green;          // the mark is green: its end has to be seen inside it
        holdMark.gameObject.SetActive(steps != null);
        float grow = steps != null && steps.InMark ? 5f : 2f;
        holdMark.rectTransform.offsetMin = new Vector2(0f, -grow);
        holdMark.rectTransform.offsetMax = new Vector2(0f, grow);
        float y = steps != null ? 20f : barShown ? 12f : 0f;
        // Between the joystick and the buttons when they are on screen, so a long line never covers a thumb's spot.
        float maxW;
        if (classic)
        {
            float room = ((RectTransform)hud).rect.width - (GameSettings.ShowTouchControls ? 2f * TouchControls.CornerWidth : 40f);
            maxW = Mathf.Clamp(room, 160f, 400f);
        }
        else
        {
            // The new layout's buttons are on screen with a keyboard too, and the two corners are not the same width: the
            // prompts sit in the gap between them, along the bottom edge, out of the middle of the view.
            bool joyLeft = GameSettings.Side == ControlSide.JoystickLeft;
            float stick = GameSettings.ShowTouchControls ? TouchControls.JoystickReach : 12f;
            float left = joyLeft ? stick : TouchControls.ButtonReach, right = joyLeft ? TouchControls.ButtonReach : stick;
            maxW = Mathf.Clamp(((RectTransform)hud).rect.width - left - right, 120f, 400f);
            promptStack.anchoredPosition = new Vector2((left - right) * 0.5f, 10f);
        }
        promptStack.sizeDelta = new Vector2(maxW, promptStack.sizeDelta.y);
        for (int i = 0; i < used; i++)
        {
            var p = prompts[i];
            bool iconed = p.icon.gameObject.activeSelf;
            UiKit.Inset(p.text.rectTransform, iconed ? 24 : 10, 3, 10, 3);
            float w = iconed ? Mathf.Clamp(p.text.preferredWidth + 36f, 50f, maxW) : Mathf.Clamp(p.text.preferredWidth + 22f, 90f, maxW);
            // a long line wraps; the pill grows to the lines it needs
            float h = Mathf.Max(20f, p.text.GetPreferredValues(p.text.text, w - 20f, 0f).y + 7f);
            p.back.rectTransform.sizeDelta = new Vector2(w, h);
            p.back.rectTransform.anchoredPosition = new Vector2(0, y);
            y += h + 4f;
        }
    }

    void Set(int i, string text, PromptTone tone)
    {
        if (i >= prompts.Length) return;
        var p = prompts[i];
        p.back.gameObject.SetActive(true);
        // The new layout says it in an icon and a word; a line it does not know is shown in full (HudShortPrompt).
        PromptGlyph glyph = PromptGlyph.Warning;
        string word = null;
        bool shortened = !classic && HudShortPrompt.TryShorten(text, out glyph, out word);
        p.icon.gameObject.SetActive(shortened);
        if (shortened)
        {
            text = word;
            p.icon.sprite = GlyphSprite(glyph);
        }
        p.text.text = text;
        p.text.color = tone == PromptTone.Warning ? UiTheme.Warning : tone == PromptTone.Notice ? UiTheme.Notice : UiTheme.White;
        p.icon.color = p.text.color;
    }

    /// <summary>The icon of a prompt or of the big button.</summary>
    public static Sprite GlyphSprite(PromptGlyph glyph)
    {
        var art = UiAssets.Current;
        switch (glyph)
        {
            case PromptGlyph.Rescue:     return art.handshakeIcon;
            case PromptGlyph.Rope:       return art.FlatItemIcon(RescueItemId.Rope);
            case PromptGlyph.Lifebuoy:   return art.FlatItemIcon(RescueItemId.Lifebuoy);
            case PromptGlyph.FirstAid:   return art.FlatItemIcon(RescueItemId.FirstAid);
            case PromptGlyph.Radio:      return art.FlatItemIcon(RescueItemId.Radio);
            case PromptGlyph.Flashlight: return art.FlatItemIcon(RescueItemId.Flashlight);
            case PromptGlyph.Boat:       return art.boatIcon;
            case PromptGlyph.Power:      return TouchControls.Bolt();
            case PromptGlyph.Ambulance:  return QuakeIcons.Ambulance;
            case PromptGlyph.Truck:      return QuakeIcons.Truck;
            case PromptGlyph.Tractor:    return QuakeIcons.Tractor;
            case PromptGlyph.Water:      return QuakeIcons.Drop;
            case PromptGlyph.Lift:       return QuakeIcons.Lift;
            case PromptGlyph.Stretcher:  return art.FlatItemIcon(RescueItemId.Stretcher);
            case PromptGlyph.Wedge:      return art.FlatItemIcon(RescueItemId.Wedge);
            case PromptGlyph.Check:      return ActionIcons.Check;
            case PromptGlyph.Lead:       return ActionIcons.Walk;
            case PromptGlyph.Release:    return ActionIcons.Release;
            case PromptGlyph.GetOut:     return ActionIcons.GetOut;
            case PromptGlyph.Reset:      return ActionIcons.Reset;
            case PromptGlyph.Hand:       return ActionIcons.Hand;
            case PromptGlyph.Cover:      return QuakeIcons.Cover;
            case PromptGlyph.Ask:        return QuakeIcons.Ask;
            case PromptGlyph.Mask:       return art.FlatItemIcon(RescueItemId.Mask);
            case PromptGlyph.Crowbar:    return art.FlatItemIcon(RescueItemId.Crowbar);
            case PromptGlyph.Stop:       return ActionIcons.Hand;
            case PromptGlyph.Carry:      return ActionIcons.Carry;
            default:                     return UiKit.Triangle();
        }
    }

    // ------------------------------------------------------------------ over the 3D view
    void RefreshMarkers()
    {
        cards.Begin();
        tags.Begin();
        chips.Begin();
        discs.Begin();
        frame.Hide();
        taken.Clear();
        jobs.Clear();
        names.Clear();
        people.Clear();
        if (cam == null) { cards.End(); tags.End(); chips.End(); discs.End(); return; }
        KeepClearOfSubtitle();
        if (land != null && !classic)
        {
            foreach (var control in touch.Shown()) Avoid(control);
            Avoid(minimap);
            if (alarm != null && alarm.back.gameObject.activeSelf) Avoid(alarm.back.rectTransform);
            Avoid(rosterCard);
            if (hazardPill.gameObject.activeSelf) Avoid(hazardPill.rectTransform);
            if (fire != null) foreach (var part in fire.Shown()) Avoid(part);
        }
        if (signs != null) Signs();
        // The reticle first: the cards are placed round it, never over it.
        if (!manager.GameOver && !classic) ThrowTarget();

        if (!manager.GameOver)
        {
            // Those only remembered go down first, so the cards for people in view are never hidden behind them.
            for (int pass = 0; pass < 2; pass++)
                foreach (var record in manager.Roster.Records)
                {
                    var s = record.survivor;
                    if (s == null || s.IsRescued || !s.Discovered) continue;
                    if (s.InView == (pass == 0)) continue;
                    if (s.InView) ResidentMarker(s); else KnownMarker(s);
                }
            // Nearest first. On a phone they lie over the doors and the people: a few will do, fewer with cards on show.
            names.Sort((a, b) => a.away.CompareTo(b.away));
            int room = GameSettings.ShowTouchControls ? Mathf.Max(1, NamesShown - people.Count) : names.Count;
            for (int i = 0; i < names.Count && i < room; i++)
            {
                // Ten people round one row: where a card, a button or the map is already, a name only remembered can wait.
                var chip = NameChip(names[i].who, names[i].at, names[i].away);
                var rt = (RectTransform)chip.transform;
                var r = new Rect(rt.anchoredPosition - rt.sizeDelta * 0.5f, rt.sizeDelta);
                if (Hits(r, out _)) chip.gameObject.SetActive(false); else taken.Add(r);
            }

            if (classic) Hazards();         // the new layout has the hazard pill under the minimap instead
            Evacuation();
            RadioFind();
            if (fire != null) FireTags();
            if (classic) ThrowTarget();
        }
        Registration();

        cards.End();
        tags.End();
        chips.End();
        discs.End();
    }

    /// <summary>The camera the HUD is drawn through, or null when it is drawn straight to the screen, as in the game. The visual captures use one.</summary>
    Camera UiCamera
    {
        get
        {
            var canvas = markers.GetComponentInParent<Canvas>().rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }
    }

    bool ToLocal(Vector3 world, out Vector2 local, float marginPx = 30f)
    {
        local = default;
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z <= 0f) return false;
        if (sp.x < marginPx || sp.x > cam.pixelWidth - marginPx || sp.y < marginPx || sp.y > cam.pixelHeight - marginPx) return false;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(markers, sp, UiCamera, out local);
    }

    /// <summary>A point pinned to the edge of the screen when it is out of view (HudMarker), in marker-space.</summary>
    Vector2 EdgeLocal(Vector3 world, float marginPx)
    {
        Vector2 gui = HudMarker.ScreenPosition(cam, world, marginPx, marginPx);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(markers, new Vector2(gui.x, cam.pixelHeight - gui.y), UiCamera, out var local);
        return local;
    }

    void ResidentMarker(Survivor s)
    {
        if (!ToLocal(s.SightPoint + Vector3.up * 0.7f, out var at)) return;
        float distance = Vector3.Distance(cam.transform.position, s.transform.position);
        if (classic) { cards.Next(markers, ResidentCard.Create).Show(s, at, distance); return; }

        // Only those near enough to matter; smaller and fainter with distance; off the reticle and the other cards.
        if (distance > cardMaxDistance) return;
        float scale = Mathf.Lerp(1f, cardFarScale, Mathf.InverseLerp(10f, cardMaxDistance, distance));
        float alpha = 1f - Mathf.InverseLerp(cardFadeStart, cardMaxDistance, distance);
        var card = tags.Next(markers, TagCard.Create);
        card.Show(s, distance, cardOpacity, scale, alpha);
        var rt = (RectTransform)card.transform;
        Vector2 size = rt.sizeDelta * scale;
        var spot = Clear(new Rect(at.x - size.x * 0.5f, at.y + 4f, size.x, size.y), BelowStats(rt));
        rt.anchoredPosition = new Vector2(spot.center.x, spot.y);
        taken.Add(spot);
        people.Add(spot);
    }

    /// <summary>
    /// Moves <paramref name="r"/> up until it overlaps nothing placed this frame (the reticle, earlier cards); if that
    /// would take it above <paramref name="top"/> (under the chips), it moves sideways instead, away from the middle, or down.
    /// </summary>
    Rect Clear(Rect r, float top)
    {
        var up = r;
        for (int tries = 0; tries < 8 && Hits(up, out var t); tries++) up.y = t.yMax + 2f;
        if (up.yMax <= top && !Hits(up, out _)) return up;

        var side = new Rect(r.x, Mathf.Min(r.y, top - r.height), r.width, r.height);
        bool right = side.center.x >= 0f;
        for (int tries = 0; tries < 8 && Hits(side, out var t); tries++)
            side.x = right ? t.xMax + 2f : t.xMin - side.width - 2f;
        // Not off the edge of the screen: then under what is in the way.
        return side.xMin >= markers.rect.xMin && side.xMax <= markers.rect.xMax ? side : Below(r);
    }

    Rect Below(Rect r)
    {
        for (int tries = 0; tries < 8 && Hits(r, out var t); tries++) r.y = t.yMin - r.height - 2f;
        return r;
    }

    bool Hits(Rect r, out Rect hit)
    {
        foreach (var t in taken)
            if (r.Overlaps(t)) { hit = t; return true; }
        hit = default;
        return false;
    }

    /// <summary>The subtitle of a resident calling out is on a canvas of its own (ResidentCalls), over this one.</summary>
    void KeepClearOfSubtitle()
    {
        if (ResidentCalls.Instance == null || ResidentCalls.Instance.SubtitleShown == null) return;
        if (subtitle == null)
        {
            var box = GameObject.Find("ResidentCallSubtitles/SafeArea/Subtitle");
            if (box == null) return;
            subtitle = (RectTransform)box.transform;
        }
        Avoid(subtitle);
    }

    /// <summary>Nothing over the 3D view is placed where this is.</summary>
    void Avoid(RectTransform shown)
    {
        shown.GetWorldCorners(worldCorners);
        Vector2 min = markers.InverseTransformPoint(worldCorners[0]), max = markers.InverseTransformPoint(worldCorners[2]);
        taken.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
    }

    /// <summary>The signs of whoever is being checked: beside them, on the side away from the buttons, never over them.</summary>
    void Signs()
    {
        var check = land.Check;
        if (check == null || classic) { signs.Hide(); return; }
        if (!ToLocal(check.Who.Middle + Vector3.up * (check.Who.Lies ? 0.4f : 1.1f), out var at, 0f)) at = Vector2.zero;       // looking elsewhere: they still have to be read
        float side = GameSettings.Side == ControlSide.JoystickLeft ? -1f : 1f;
        var size = TagPanel.Size;
        var spot = Clear(new Rect(at.x + side * (size.x * 0.5f + 62f) - size.x * 0.5f, at.y - size.y * 0.5f, size.x, size.y), markers.rect.yMax - 42f);
        spot.x = Mathf.Clamp(spot.x, markers.rect.xMin + 6f, markers.rect.xMax - size.x - 6f);
        spot.y = Mathf.Max(spot.y, markers.rect.yMin + 64f);         // over the prompts, also for somebody lying at the player's feet
        signs.Show(check, spot.center);
        taken.Add(spot);
    }

    void KnownMarker(Survivor s)
    {
        float distance = Vector3.Distance(cam.transform.position, s.transform.position);
        if (distance > knownMarkerRange) return;
        if (!ToLocal(s.SightPoint + Vector3.up * 0.7f, out var at)) return;
        if (classic) NameChip(s, at, distance); else names.Add((s, at, distance));
    }

    Chip NameChip(Survivor s, Vector2 at, float distance)
    {
        var chip = chips.Next(markers, Chip.Create);
        chip.Show(FirstName(s) + " · " + distance.ToString("0") + " m", at,
            UiTheme.Fade(UiTheme.HudPanel, 0.6f), UiTheme.White, TagColour(s));
        return chip;
    }

    void Hazards()
    {
        foreach (var zone in LiveWireZone.All)
        {
            if (zone == null || !zone.IsLive) continue;
            float away = Mathf.Max(0f, zone.DistanceToEdge(cam.transform.position));
            if (away > hazardMarkerRange) continue;
            Vector3 sp = cam.WorldToScreenPoint(zone.transform.position + Vector3.up * 1.6f);
            if (sp.z <= 0f) continue;
            // Kept on screen: a wire straight ahead at the edge of the view still wants its label.
            sp.x = Mathf.Clamp(sp.x, cam.pixelWidth * 0.12f, cam.pixelWidth * 0.88f);
            sp.y = Mathf.Clamp(sp.y, cam.pixelHeight * 0.15f, cam.pixelHeight * 0.85f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(markers, sp, UiCamera, out var at);

            string text = zone.CutRequested
                ? "POWER OFF IN " + Mathf.CeilToInt(zone.CutTimeLeft) + " s"
                : "LIVE WIRE · " + (away < 1f ? "HERE" : away.ToString("0") + " m");
            var colour = zone.CutRequested ? UiTheme.Notice : UiTheme.Error;
            chips.Next(markers, Chip.Create).Show(text, at, UiTheme.HudPanel, colour, colour);
        }
    }

    /// <summary>Points the way to the evacuation center once there is somebody aboard to take there.</summary>
    /// <summary>An arrow to each place somebody in tow or on board has to go, by their tag.</summary>
    void Handovers()
    {
        var me = FootRescuer.Instance;
        if (me == null) return;
        foreach (var h in HandoverPoint.All)
        {
            int going = 0;
            LandCase one = null;
            foreach (var c in LandCase.All)
                if (c.Carrier == null && c.With == null && h.Takes(c.GoesTo) && (c.InTow || c.State == LandCase.Step.Loaded)) { going++; one = c; }
            if (going == 0) continue;
            float dist = h.DistanceTo(me.EyePoint);
            if (dist < 6f) continue;
            var first = h.transform.position;
            bool round = me.IsMounted && ClosedStreet.GoRound(me.Vehicle.transform.position, h.transform.position, out first);
            var at = EdgeLocal(first + Vector3.up * 2.5f, Screen.height * 0.12f);
            bool red = h.takes == Triage.Red;
            var chip = chips.Next(markers, Chip.Create);
            chip.Show(h.shortName + "  " + (going == 1 ? FirstName(one.Survivor) : going.ToString()) + "  " + dist.ToString("0") + " m" + (round ? "  GO ROUND" : ""), at,
                red ? UiTheme.Error : h.takes == Triage.Yellow ? UiTheme.Notice : UiTheme.Green, red ? UiTheme.White : UiTheme.Ink, TriageStyle.Colour(h.takes));
            KeepClear(chip);
        }
        // Nobody is ever lost: whoever is with the neighbours is shown wherever they are.
        foreach (var c in LandCase.All)
            if (c.Carrier == null && c.With != null)
            {
                var chip = chips.Next(markers, Chip.Create);
                chip.Show(FirstName(c.Survivor) + (c.With.second != null ? " · WITH THE NEIGHBOURS  " : " · WITH THE VOLUNTEER  ") + Vector3.Distance(me.EyePoint, c.transform.position).ToString("0") + " m",
                    EdgeLocal(c.transform.position + Vector3.up * 2.2f, Screen.height * 0.12f), UiTheme.HudPanel, UiTheme.White, TriageStyle.Colour(c.GoesTo));
                KeepClear(chip);
            }
        // Somebody the crew put down again has no card of their own any more.
        foreach (var c in LandCase.All)
            if (c.Carrier == null && c.State == LandCase.Step.Waiting && c.Survivor.IsRescued && ToLocal(c.Middle + Vector3.up * 1.6f, out var over))
            {
                var chip = chips.Next(markers, Chip.Create);
                chip.Show(FirstName(c.Survivor) + " · WAITING", over, UiTheme.HudPanel, UiTheme.White, TriageStyle.Colour(c.GoesTo));
                if (fire != null) KeepClear(chip);
            }
    }

    void Evacuation()
    {
        if (land != null) { if (!land.SafeSpot.HasValue) Handovers(); VehicleJobs(); return; }
        var evac = manager.Evac;
        if (evac == null || manager.boat == null || manager.boat.Passengers <= 0) return;
        Vector3 offset = evac.transform.position - manager.boat.transform.position;
        offset.y = 0f;
        float dist = offset.magnitude;
        if (dist < 10f) return;
        var at = EdgeLocal(evac.transform.position + Vector3.up * 2f, Screen.height * 0.12f);
        chips.Next(markers, Chip.Create).Show("EVAC  " + dist.ToString("0") + " m", at, UiTheme.Green, UiTheme.Ink, UiTheme.GreenDeep);
    }

    /// <summary>
    /// The clues to the vehicles: an arrow to the next job of the one being driven; over anything in the way, the vehicle it
    /// takes and what for; with somebody along on foot, the vehicle they can ride in; and, standing before what needs one, an arrow to where that vehicle is.
    /// </summary>
    void VehicleJobs()
    {
        var me = FootRescuer.Instance;
        if (me == null) return;
        if (land.SafeSpot.HasValue)
        {
            // Nothing else matters now.
            if (me.Covers || land.InTheOpen) return;
            var open = chips.Next(markers, Chip.Create);
            open.Show("OPEN GROUND  " + Mathf.CeilToInt(land.SafeMetres) + " m", EdgeLocal(land.SafeSpot.Value + Vector3.up * 2.6f, Screen.height * 0.12f), UiTheme.Green, UiTheme.Ink, UiTheme.GreenDeep);
            KeepClear(open);
            return;
        }
        var driven = me.Vehicle != null ? me.Vehicle.kind : VehicleKind.None;
        var next = land.NextJob;
        if (next.text != null && me.IsMounted && me.Vehicle.DistanceTo(next.at) > 6f)
        {
            bool round = ClosedStreet.GoRound(me.Vehicle.transform.position, next.at, out var first);
            JobChip((fire != null ? FireHud.Word(next.text) : next.text) + (next.before != null ? " - " + next.before : round ? " - go round" : ""), EdgeLocal(first + Vector3.up * 2.4f, Screen.height * 0.12f), next.at, true, icon: FireHud.Icon(next.text));
        }
        var needed = land.Action.blocked ? land.Action.bring : VehicleKind.None;
        if (fire != null) FireJobs(me, driven, ref needed);
        else foreach (var o in Obstacle.All)
        {
            float away = Vector3.Distance(o.transform.position, me.EyePoint);
            if (o.Cleared || !o.Known || (driven != VehicleKind.None && o.ClearedBy == driven) || away > obstacleMarkerRange) continue;
            if (driven == VehicleKind.None && away < 8f && o.Before == null) needed = o.ClearedBy;
            if (!ToLocal(o.transform.position + Vector3.up * 2.4f, out var over)) continue;
            bool theirs = o is HandRubble && Helpers.All.Exists(h => h.Now == Helpers.Job.Clear && Vector3.Distance(h.Middle, o.transform.position) < 15f);
            JobChip(theirs ? "the neighbours clear it" : (o.ClearedBy == VehicleKind.None ? "by hand" : LandMission.NameOf(o.ClearedBy)) + ": " + o.Task + (o.Before != null ? " - " + o.Before : ""), over, o.transform.position, false, mayHide: true);
        }
        if (ClosedStreet.IsClosed && Vector3.Distance(ClosedStreet.Instance.transform.position, me.EyePoint) < obstacleMarkerRange
            && ToLocal(ClosedStreet.Instance.transform.position + Vector3.up * 2.8f, out var shut))
            JobChip(driven == VehicleKind.None ? "no vehicles - walk past" : "closed - go round", shut, ClosedStreet.Instance.transform.position, false);
        foreach (var h in Helpers.All)
            if (h.Useful && ToLocal(h.Middle + Vector3.up * 2.3f, out var hands)) JobChip(h.second != null ? "the neighbours can help" : fire != null ? "volunteer" : "the volunteer can help", hands, h.Middle, fire == null, icon: GlyphSprite(PromptGlyph.Ask));
        // Somebody is with the crew on foot: where they can get in.
        var with = driven == VehicleKind.None ? land.WithUs : null;
        var ride = with != null ? LandMission.RideFor(with, me.EyePoint, obstacleMarkerRange) : null;
        if (ride != null) JobChip("load " + with.FirstName + (fire != null ? "" : " here"), EdgeLocal(ride.RearPoint + Vector3.up * 2f, Screen.height * 0.12f), ride.RearPoint, true, icon: GlyphSprite(PromptGlyph.Ambulance));

        var bring = LandMission.Vehicle(needed);
        if (bring != null) JobChip(bring.displayName, EdgeLocal(bring.transform.position + Vector3.up * 2.4f, Screen.height * 0.12f), bring.transform.position, true, icon: GlyphSprite(bring.kind == VehicleKind.Ambulance ? PromptGlyph.Ambulance : PromptGlyph.Truck));
    }

    /// <summary>The same for what a fire puts in the way. What is done by hand is only named near by: there is a lot round one row.</summary>
    void FireJobs(FootRescuer me, VehicleKind driven, ref VehicleKind needed)
    {
        foreach (var o in Obstacle.All)
        {
            string job = FireHud.Job(o);
            if (job == null || !o.Known || (driven != VehicleKind.None && o.ClearedBy == driven)) continue;
            Vector3 at = o is CrowdLine ? o.StandAt : o.JobAt;
            float away = Vector3.Distance(at, me.EyePoint);
            if (away > (o.ClearedBy == VehicleKind.None ? 20f : obstacleMarkerRange)) continue;
            if (driven == VehicleKind.None && away < 8f && o.ClearedBy != VehicleKind.None && !FireHud.LineIsOut) needed = o.ClearedBy;
            if (ToLocal(at + Vector3.up * 2.4f, out var over)) JobChip(job, over, at, false, mayHide: true, icon: FireHud.Icon(o.Task));
        }
    }

    /// <summary>
    /// The fire's job markers, once all of them are known: the next job and the nearest other one in words, if they do not crowd
    /// each other or the same people; the rest as an icon and the metres, so they do not cover what they are about. None is ever
    /// drawn over somebody's card.
    /// </summary>
    void FireTags()
    {
        int next = jobs.FindIndex(j => j.next), other = FireHud.Nearest(jobs, next);
        Rect? first = null;
        if (next >= 0 && Words(jobs[next], null)) first = taken[taken.Count - 1];
        else if (next >= 0) Disc(jobs[next]);
        if (other >= 0)
        {
            // Once an icon, it stays one for a while: at the very limit it would flicker between the two.
            bool held = Time.unscaledTime < iconUntil, words = !held && Words(jobs[other], first);
            if (!held && !words) iconUntil = Time.unscaledTime + 1.5f;
            if (!words) Disc(jobs[other]);
        }
        for (int i = 0; i < jobs.Count; i++) if (i != next && i != other) Disc(jobs[i]);
    }

    float iconUntil;

    static Color Back(FireHud.Tag job) => job.next ? UiTheme.Notice : UiTheme.HudPanel;
    static Color Ink(FireHud.Tag job) => job.next ? UiTheme.Ink : UiTheme.White;

    /// <summary>
    /// A job's marker in words. False, and nothing shown, if there is no room for it, only so far off that it would seem to name
    /// something else, or if it would crowd the <paramref name="first"/> one.
    /// </summary>
    bool Words(FireHud.Tag job, Rect? first)
    {
        var chip = chips.Next(markers, Chip.Create);
        chip.Show(job.text.ToUpperInvariant() + "  " + job.Metres, job.at, Back(job), Ink(job), UiTheme.Warning);
        KeepClear(chip);
        var r = taken[taken.Count - 1];
        taken.RemoveAt(taken.Count - 1);
        if (Hits(r, out _) || (job.mayHide && Mathf.Abs(r.center.y - job.at.y) >= FireHud.Far) || (first.HasValue && FireHud.Crowds(r, first.Value, people)))
        {
            chip.gameObject.SetActive(false);
            return false;
        }
        taken.Add(r);
        return true;
    }

    void Disc(FireHud.Tag job)
    {
        var disc = discs.Next(markers, FireHud.Disc.Create);
        disc.Show(job.icon, job.Metres, job.at, Back(job), Ink(job));
        var rt = (RectTransform)disc.transform;
        // The minimap and the pill under it are a column of their own, down to the joystick.
        minimap.GetWorldCorners(worldCorners);
        float left = markers.InverseTransformPoint(worldCorners[2]).x + FireHud.Gap;
        var room = Rect.MinMaxRect(left, markers.rect.yMin + 6f, markers.rect.xMax - 6f, BelowStats(rt));
        if (FireHud.Place(job.at, rt.sizeDelta, room, taken, job.mayHide ? FireHud.Far : float.MaxValue, out var r))
        {
            rt.anchoredPosition = r.center;
            taken.Add(r);
        }
        else disc.gameObject.SetActive(false);
    }

    /// <param name="icon">For the fire, where most of these are only an icon (<see cref="FireTags"/>).</param>
    void JobChip(string text, Vector2 at, Vector3 place, bool bright, bool mayHide = false, Sprite icon = null)
    {
        if (fire != null)
        {
            jobs.Add(new FireHud.Tag { text = text, icon = icon, at = at, away = Vector3.Distance(FootRescuer.Instance.EyePoint, place), next = bright, mayHide = mayHide });
            return;
        }
        var chip = chips.Next(markers, Chip.Create);
        chip.Show(text.ToUpperInvariant() + "  " + Vector3.Distance(FootRescuer.Instance.EyePoint, place).ToString("0") + " m", at,
            bright ? UiTheme.Notice : UiTheme.HudPanel, bright ? UiTheme.Ink : UiTheme.White, UiTheme.Warning);
        KeepClear(chip);
        // Pushed far from what it names, it would seem to name something else.
        if (!mayHide || Mathf.Abs(((RectTransform)chip.transform).anchoredPosition.y - at.y) < 70f) return;
        chip.gameObject.SetActive(false);
        taken.RemoveAt(taken.Count - 1);
    }

    /// <summary>Moves a chip up, or else down, off whatever has its place already: cards, chips, the minimap and the buttons, which would hide it.</summary>
    void KeepClear(Component chip)
    {
        var rt = (RectTransform)chip.transform;
        Vector2 size = rt.sizeDelta;
        float side = Mathf.Max(0f, markers.rect.width * 0.5f - size.x * 0.5f - 6f), top = BelowStats(rt);
        var start = new Rect(new Vector2(Mathf.Clamp(rt.anchoredPosition.x, -side, side), rt.anchoredPosition.y) - size * 0.5f, size);
        var r = start;
        for (int tries = 0; tries < 8 && Hits(r, out var t); tries++) r.y = t.yMax + 2f;
        if (r.yMax > top) r = Below(start);
        rt.anchoredPosition = r.center;
        taken.Add(r);
    }

    void RadioFind()
    {
        if (land != null)
        {
            if (land.PingCase != null)
                JobChip("search here", EdgeLocal(land.PingCase.SearchCentre + Vector3.up * 1.5f, Screen.height * 0.1f), land.PingCase.SearchCentre, true, icon: GlyphSprite(PromptGlyph.Radio));
            return;
        }
        var target = tools != null ? tools.PingTarget : null;
        if (target == null) return;
        Vector3 from = tools != null ? tools.transform.position : FootRescuer.Instance != null ? FootRescuer.Instance.transform.position : cam.transform.position;
        float dist = Vector3.Distance(from, target.transform.position);
        var at = EdgeLocal(target.transform.position + Vector3.up * 1.5f, Screen.height * 0.1f);
        chips.Next(markers, Chip.Create).Show("RADIO  !  " + dist.ToString("0") + " m", at, UiTheme.Notice, UiTheme.Ink, UiTheme.OrangeDeep);
    }

    /// <summary>Busy at the hall, helping people off or watching them go in: who else could be thrown to waits, unless the player starts aiming.</summary>
    bool Unloading => manager.boat != null && manager.boat.ShoreView != null && !throwing.Aiming;

    void ThrowTarget()
    {
        if (throwing == null || throwing.Target == null || throwing.Prompt == null) return;
        if (manager.boat == null || !manager.boat.IsPlayerAboard || Unloading) return;
        if (!ToLocal(throwing.Target.SightPoint, out var at, 0f)) return;
        frame.Show(at, throwing.PromptIsWarning ? UiTheme.Warning : throwing.AimedAt == throwing.Target ? UiTheme.Green : classic ? UiTheme.Notice : UiTheme.Target);
        // the brackets, and the chevrons and THROW pill over them
        taken.Add(new Rect(at.x - 36f, at.y - 20f, 72f, 84f));
    }

    /// <summary>Over the resident being written on the list at the hall: who, and how far through.</summary>
    void Registration()
    {
        // Who is next off the boat, and how far up the player has got them.
        if (manager.boat != null && manager.boat.Berth != null && manager.boat.IsPlayerAboard)
        {
            var riders = manager.boat.GetComponent<BoatPassengers>();
            bool helping = manager.boat.HoldProgress01 > 0f;
            // Not while somebody is still wading off, or it would seem to be about them.
            if (riders.NextAshore != null && riders.NextAshoreIs != null && (helping || !riders.IsUnloading)
                && ToLocal(riders.NextAshore.position + Vector3.up * (helping ? 1.9f : 1.5f), out var over))
                chips.Next(markers, Chip.Create).Show("HELP  " + FirstName(riders.NextAshoreIs).ToUpperInvariant() + "  ASHORE", over,
                    UiTheme.HudPanel, UiTheme.White, UiTheme.Green, manager.boat.HoldProgress01);
        }

        var desk = manager.Desk;
        if (desk == null || desk.Current == null || desk.Current.landedAs == null) return;
        if (!ToLocal(desk.Current.landedAs.position + Vector3.up * 2.2f, out var at)) return;
        var chip = chips.Next(markers, Chip.Create);
        chip.Show("REGISTERING  " + desk.Current.name, at, UiTheme.HudPanel, UiTheme.White, UiTheme.Notice, desk.Progress01);
        if (fire != null) KeepClear(chip);
    }

    static string FirstName(Survivor s)
    {
        string full = s.DisplayName;
        int space = full.IndexOf(' ');
        return space > 0 ? full.Substring(0, space) : full;
    }

    // ------------------------------------------------------------------ marker widgets
    /// <summary>The highest a marker may reach in its layer: just under the clock, safe, boat and score chips.</summary>
    static float BelowStats(RectTransform marker) => ((RectTransform)marker.parent).rect.yMax - 42f;

    /// <summary>Reuses marker objects frame to frame instead of making new ones.</summary>
    class Pool<T> where T : Component
    {
        readonly List<T> items = new List<T>();
        int used;
        public void Begin() => used = 0;
        public T Next(RectTransform parent, System.Func<RectTransform, T> make)
        {
            if (used == items.Count) items.Add(make(parent));
            var item = items[used++];
            item.gameObject.SetActive(true);
            return item;
        }
        public void End()
        {
            for (int i = used; i < items.Count; i++) items[i].gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// The new layout's card over a resident in sight, after the Figma frame but with less text: a pin, name and
    /// distance; then where they are as an icon (a water drop, a roof, a post, debris; a red "!" when critical), the
    /// items they need, and their condition as a small bar. Its background is see-through (GameHud.cardOpacity), and the
    /// name has a light edge so it reads over the world.
    /// </summary>
    class TagCard : MonoBehaviour
    {
        Image back, strip, status, bar;
        TMP_Text title, mark;
        CanvasGroup group;
        RectTransform needs;
        readonly List<Image> needIcons = new List<Image>();

        public static TagCard Create(RectTransform parent)
        {
            var back = UiKit.Panel("ResidentCard", parent, UiTheme.CardCream, UiTheme.RadiusCard);
            back.raycastTarget = false;
            back.rectTransform.pivot = new Vector2(0.5f, 0f);
            back.rectTransform.sizeDelta = new Vector2(94, 30);
            var c = back.gameObject.AddComponent<TagCard>();
            c.back = back;
            c.group = back.gameObject.AddComponent<CanvasGroup>();
            c.group.blocksRaycasts = false;
            // the triage colour down the left, as wide as the card's corner (the bar repeats it, and the "!" marks Red)
            c.strip = UiKit.Image("Tag", back.transform, Color.white, UiKit.Rounded(UiTheme.RadiusCard, 0f, 0f, UiTheme.RadiusCard));
            c.strip.rectTransform.anchorMin = Vector2.zero;
            c.strip.rectTransform.anchorMax = new Vector2(0, 1);
            c.strip.rectTransform.pivot = new Vector2(0, 0.5f);
            c.strip.rectTransform.sizeDelta = new Vector2(UiTheme.RadiusCard * 0.6f, 0);
            c.strip.rectTransform.anchoredPosition = Vector2.zero;

            var pin = UiKit.Image("Pin", back.transform, UiTheme.Danger, Pin());
            pin.raycastTarget = false;
            UiKit.Place(pin.rectTransform, UiKit.TopLeft, new Vector2(7, -3), new Vector2(9, 11));
            c.title = UiKit.Label("Name", back.transform, "", UiTheme.HudText, UiTheme.Ink, TextAnchor.MiddleLeft, heading: true);
            c.title.textWrappingMode = TextWrappingModes.NoWrap;
            c.title.overflowMode = TextOverflowModes.Ellipsis;
            c.title.TextOutline(new Color(1f, 0.97f, 0.9f, 0.9f), 0.22f);   // a light edge: reads over a dark street too
            UiKit.Inset(c.title.rectTransform, 18, 1, 4, 15);

            c.status = UiKit.Image("Status", back.transform, Color.white);
            c.status.raycastTarget = false;
            c.status.preserveAspect = true;
            UiKit.Place(c.status.rectTransform, UiKit.BottomLeft, new Vector2(7, 3), new Vector2(11, 11));
            c.mark = UiKit.Label("Mark", c.status.transform, "", UiTheme.HudTiny, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
            UiKit.Stretch(c.mark.rectTransform);
            c.needs = UiKit.Rect("Needs", back.transform);
            UiKit.Place(c.needs, UiKit.BottomLeft, new Vector2(21, 3), new Vector2(36, 11));

            var barBack = UiKit.Panel("Condition", back.transform, UiTheme.Fade(UiTheme.Ink, 0.85f), 2f);     // dark: yellow and green vanish on cream
            barBack.raycastTarget = false;
            UiKit.Place(barBack.rectTransform, UiKit.BottomRight, new Vector2(-5, 6), new Vector2(30, 5));
            c.bar = UiKit.Panel("Fill", barBack.transform, Color.white, 2f);
            c.bar.raycastTarget = false;
            c.bar.rectTransform.anchorMin = Vector2.zero;
            c.bar.rectTransform.anchorMax = Vector2.one;
            c.bar.rectTransform.offsetMin = c.bar.rectTransform.offsetMax = Vector2.zero;
            return c;
        }

        public void Show(Survivor s, float distance, float opacity, float scale, float alpha)
        {
            transform.localScale = new Vector3(scale, scale, 1f);
            group.alpha = alpha;
            back.color = UiTheme.Fade(UiTheme.CardCream, opacity);
            var tag = TagColour(s);
            bool tagged = HasTag(s, out _);     // how they are is for the check to find out
            strip.color = tag;
            title.text = FirstName(s) + " · " + distance.ToString("0") + " m";

            // Where they are, as an icon; critical overrides it with a red "!" (a shape and a colour, not colour alone).
            bool critical = s.IsCritical && tagged;
            mark.text = critical ? "!" : "";
            status.sprite = critical ? UiKit.Circle() : SituationGlyph(s.situation);
            status.color = critical ? UiTheme.Danger : s.situation == Situation.OpenWater ? new Color(0.22f, 0.55f, 0.95f) : UiTheme.InkSoft;

            int n = 0;
            if ((s.needs & Need.Lifebuoy) != 0) ShowNeed(n++, RescueItemId.Lifebuoy);
            if ((s.needs & Need.Rope) != 0) ShowNeed(n++, RescueItemId.Rope);
            if (s.NeedsFirstAidKit && !s.Treated) ShowNeed(n++, RescueItemId.FirstAid);
            if (s.situation.OnLand())
            {
                if (s.NeedsStretcher) ShowNeed(n++, RescueItemId.Stretcher);
                if ((s.needs & Need.Wedge) != 0) ShowNeed(n++, RescueItemId.Wedge);
                if ((s.needs & Need.Radio) != 0 && n < 3) ShowNeed(n++, RescueItemId.Radio);
                if ((s.needs & Need.Crowbar) != 0 && FireHud.DoorHolds(s.GetComponent<LandCase>().id)) ShowNeed(n++, RescueItemId.Crowbar);
                if ((s.needs & Need.Mask) != 0 && n < 3) ShowNeed(n++, RescueItemId.Mask);
            }
            for (int i = n; i < needIcons.Count; i++) needIcons[i].gameObject.SetActive(false);

            float cond = s.Condition != null ? s.Condition.Condition01 : 1f;
            bar.color = tag;
            bar.transform.parent.gameObject.SetActive(tagged);
            bar.rectTransform.anchorMax = new Vector2(cond, 1);

            // The vehicle this takes next, at the end of the name.
            var onLand = s.situation.OnLand() ? s.GetComponent<LandCase>() : null;
            var holds = onLand != null && !s.InCare ? Obstacle.Holding(onLand.id) : null;     // nothing holds whoever the crew has with them
            var needed = holds != null && holds.ClearedBy != VehicleKind.None ? holds.ClearedBy : onLand != null && onLand.NeedsAmbulance ? VehicleKind.Ambulance : VehicleKind.None;
            if (needed == VehicleKind.None && vehicle == null) return;
            if (vehicle == null)
            {
                vehicle = UiKit.Image("Vehicle", back.transform, UiTheme.Ink);
                vehicle.raycastTarget = false;
                vehicle.preserveAspect = true;
                UiKit.Place(vehicle.rectTransform, UiKit.TopRight, new Vector2(-3, -1), new Vector2(14, 14));
            }
            vehicle.gameObject.SetActive(needed != VehicleKind.None);
            vehicle.sprite = QuakeIcons.Of(needed);
            UiKit.Inset(title.rectTransform, 18, 1, needed != VehicleKind.None ? 18 : 4, 15);
        }

        Image vehicle;

        /// <summary>An item they need, as its white Figma icon: ink when packed, red with a cross when it is not.</summary>
        void ShowNeed(int index, RescueItemId item)
        {
            while (needIcons.Count <= index)
            {
                var icon = UiKit.Image("Need", needs, UiTheme.Ink);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                UiKit.Place(icon.rectTransform, UiKit.Left, new Vector2(needIcons.Count * 12f, 0), new Vector2(11, 11));
                var cross = UiKit.Image("Missing", icon.transform, UiTheme.Danger);
                cross.raycastTarget = false;
                UiKit.Place(cross.rectTransform, UiKit.Center, Vector2.zero, new Vector2(14, 1.6f));
                cross.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                needIcons.Add(icon);
            }
            var box = needIcons[index];
            box.gameObject.SetActive(true);
            box.sprite = UiAssets.Current.FlatItemIcon(item);
            bool packed = LoadoutState.Has(item);
            box.color = packed ? UiTheme.Ink : UiTheme.Danger;
            box.transform.GetChild(0).gameObject.SetActive(!packed);
        }

        // Placeholders (Figma has these only baked into its card): see Assets/UI/Figma/README.md.
        static Sprite Pin() => TouchControls.Glyph("pin", Drop(0.5f, 0.62f, 0.34f, 0.02f));

        static Sprite SituationGlyph(Situation where)
        {
            switch (where)
            {
                case Situation.Rooftop:   // a house: a roof over a wall
                    return ActionIcons.House;
                case Situation.Clinging:  // a street lamp's post (a crossbar made it a grave's cross)
                    return TouchControls.Glyph("post", new[] { new Vector2(0.24f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.82f),
                        new Vector2(0.62f, 0.82f), new Vector2(0.56f, 0.64f), new Vector2(0.98f, 0.64f), new Vector2(0.9f, 0.96f), new Vector2(0.24f, 0.96f) });
                case Situation.Trapped:   // two planks across each other
                    return TouchControls.Glyph("debris", new[] { new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.66f), new Vector2(0.95f, 0.86f),
                        new Vector2(0.05f, 0.4f), new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.2f), new Vector2(0.95f, 0.4f), new Vector2(0.05f, 0.86f) });
                case Situation.BurningRoom:
                case Situation.Fire:      // a flame
                    return ActionIcons.Flame;
                case Situation.Outdoors:  // standing in the open: a person
                    return TouchControls.Glyph("person", new[] { new Vector2(0.40f, 0.98f), new Vector2(0.60f, 0.98f), new Vector2(0.64f, 0.78f), new Vector2(0.54f, 0.70f), new Vector2(0.80f, 0.62f),
                        new Vector2(0.80f, 0.32f), new Vector2(0.66f, 0.32f), new Vector2(0.64f, 0.02f), new Vector2(0.36f, 0.02f), new Vector2(0.34f, 0.32f), new Vector2(0.20f, 0.32f),
                        new Vector2(0.20f, 0.62f), new Vector2(0.46f, 0.70f), new Vector2(0.36f, 0.78f) });
                case Situation.InSmoke:
                case Situation.AtHome: goto case Situation.Rooftop;
                case Situation.BehindDebris:
                case Situation.Pinned: goto case Situation.Trapped;
                default:                  // in the water: a drop
                    return TouchControls.Glyph("drop", Drop(0.5f, 0.36f, 0.3f, 0.98f));
            }
        }

        /// <summary>A teardrop: a circle at (x, y) of radius r, drawn out to a point at height tip (above or below it).</summary>
        static Vector2[] Drop(float x, float y, float r, float tip)
        {
            // The sides run from the point to where they touch the circle, then round its far side.
            float d = Mathf.Abs(tip - y);
            float phi = Mathf.Asin(Mathf.Clamp01(r / Mathf.Max(d, r))) * Mathf.Rad2Deg;
            float sign = tip > y ? 1f : -1f;
            var pts = new List<Vector2> { new Vector2(x, tip) };
            for (int i = 0; i <= 20; i++)
            {
                float deg = sign * Mathf.Lerp(phi, -180f - phi, i / 20f);
                pts.Add(new Vector2(x + Mathf.Cos(deg * Mathf.Deg2Rad) * r, y + Mathf.Sin(deg * Mathf.Deg2Rad) * r));
            }
            return pts.ToArray();
        }
    }

    /// <summary>The card over a resident in sight: tag strip, name and distance, needs, condition, where they are.</summary>
    class ResidentCard : MonoBehaviour
    {
        Image strip, bar, barBack;
        TMP_Text title, where;
        RectTransform needs;
        readonly List<Image> needIcons = new List<Image>();

        public static ResidentCard Create(RectTransform parent)
        {
            var back = UiKit.Panel("ResidentCard", parent, UiTheme.Fade(UiTheme.Paper, 0.94f), UiTheme.RadiusCard);
            back.raycastTarget = false;
            back.rectTransform.pivot = new Vector2(0.5f, 0f);
            back.rectTransform.sizeDelta = new Vector2(118, 40);
            back.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.3f);
            var c = back.gameObject.AddComponent<ResidentCard>();
            // the triage colour down the left: as wide as the card's corner, so its curve is the card's curve
            c.strip = UiKit.Image("Tag", back.transform, Color.white, UiKit.Rounded(UiTheme.RadiusCard, 0f, 0f, UiTheme.RadiusCard));
            c.strip.rectTransform.anchorMin = Vector2.zero;
            c.strip.rectTransform.anchorMax = new Vector2(0, 1);
            c.strip.rectTransform.pivot = new Vector2(0, 0.5f);
            c.strip.rectTransform.sizeDelta = new Vector2(UiTheme.RadiusCard, 0);
            c.strip.rectTransform.anchoredPosition = Vector2.zero;
            c.title = UiKit.Label("Name", back.transform, "", UiTheme.HudText, UiTheme.Ink, TextAnchor.MiddleLeft, heading: true);
            c.title.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Inset(c.title.rectTransform, 10, 2, 3, 26);
            c.needs = UiKit.Rect("Needs", back.transform);
            UiKit.Inset(c.needs, 10, 15, 50, 13);
            c.barBack = UiKit.Panel("Condition", back.transform, UiTheme.Fade(UiTheme.Ink, 0.25f), 2f);
            UiKit.Place(c.barBack.rectTransform, UiKit.TopRight, new Vector2(-5, -18), new Vector2(44, 5));
            c.bar = UiKit.Panel("Fill", c.barBack.transform, Color.white, 2f);
            c.bar.rectTransform.anchorMin = Vector2.zero;
            c.bar.rectTransform.anchorMax = new Vector2(1, 1);
            c.bar.rectTransform.offsetMin = c.bar.rectTransform.offsetMax = Vector2.zero;
            c.where = UiKit.Label("Where", back.transform, "", UiTheme.HudSmall, UiTheme.InkSoft, TextAnchor.MiddleLeft);
            c.where.textWrappingMode = TextWrappingModes.NoWrap;
            c.where.Shrink(6);
            UiKit.Inset(c.where.rectTransform, 9, 28, 3, 2);
            return c;
        }

        public void Show(Survivor s, Vector2 at, float distance)
        {
            var rt = (RectTransform)transform;
            rt.anchoredPosition = new Vector2(at.x, Mathf.Min(at.y + 4f, BelowStats(rt) - rt.sizeDelta.y));
            var tag = TagColour(s);
            bool tagged = HasTag(s, out _);     // how they are is for the check to find out
            strip.color = tag;
            title.text = FirstName(s) + " · " + distance.ToString("0") + " m";

            int n = 0;
            if ((s.needs & Need.Lifebuoy) != 0) ShowNeed(n++, RescueItemId.Lifebuoy);
            if ((s.needs & Need.Rope) != 0) ShowNeed(n++, RescueItemId.Rope);
            if (s.NeedsFirstAidKit && !s.Treated) ShowNeed(n++, RescueItemId.FirstAid);
            if (s.situation.OnLand())
            {
                if (s.NeedsStretcher) ShowNeed(n++, RescueItemId.Stretcher);
                if ((s.needs & Need.Wedge) != 0) ShowNeed(n++, RescueItemId.Wedge);
                if ((s.needs & Need.Radio) != 0 && n < 3) ShowNeed(n++, RescueItemId.Radio);
                if ((s.needs & Need.Crowbar) != 0 && FireHud.DoorHolds(s.GetComponent<LandCase>().id)) ShowNeed(n++, RescueItemId.Crowbar);
                if ((s.needs & Need.Mask) != 0 && n < 3) ShowNeed(n++, RescueItemId.Mask);
            }
            for (int i = n; i < needIcons.Count; i++) needIcons[i].gameObject.SetActive(false);

            float cond = s.Condition != null ? s.Condition.Condition01 : 1f;
            bar.color = tag;
            bar.transform.parent.gameObject.SetActive(tagged);
            bar.rectTransform.anchorMax = new Vector2(cond, 1);

            string place = s.situation == Situation.Rooftop ? "on a roof" :
                           s.situation == Situation.Trapped ? "behind debris" :
                           s.situation == Situation.Clinging ? "clinging to a post" :
                           s.situation == Situation.Fire ? "behind a fire" : s.situation == Situation.BehindDebris ? "behind a blocked door" :
                           s.situation == Situation.Pinned ? "pinned or cut off" : s.situation == Situation.AtHome ? "at the door" :
                           s.situation == Situation.InSmoke ? "in a smoky room" : s.situation == Situation.BurningRoom ? "in the burning house" :
                           s.situation == Situation.Outdoors ? "outside" : "in the water";
            if (s.IsCritical && tagged) place = "CRITICAL · " + place;
            else if (s.RequiresLine && !s.LineDelivered) place += " · line (" + InputHelper.Key("T", "THROW") + ")";
            where.text = place;
            where.color = s.IsCritical && tagged ? UiTheme.Error : UiTheme.InkSoft;
        }

        /// <summary>A small icon for something they need; packed, or not packed (crossed out in red).</summary>
        void ShowNeed(int index, RescueItemId item)
        {
            while (needIcons.Count <= index)
            {
                var holder = UiKit.Image("Need", needs, UiTheme.White, UiKit.Rounded(UiTheme.RadiusSmall));
                UiKit.Place(holder.rectTransform, UiKit.Left, new Vector2(needIcons.Count * 14f, 0), new Vector2(12, 12));
                var cross = UiKit.Image("Missing", holder.transform, UiTheme.Error);
                UiKit.Place(cross.rectTransform, UiKit.Center, Vector2.zero, new Vector2(15, 1.6f));
                cross.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                needIcons.Add(holder);
                needItems.Add((RescueItemId)(-1));
                needCrosses.Add(cross);
            }
            var box = needIcons[index];
            box.gameObject.SetActive(true);
            if (needItems[index] != item)
            {
                var old = box.transform.Find("Icon");
                if (old != null) Destroy(old.gameObject);
                var icon = UiKit.ItemIcon(box.transform, RescueItems.Get(item));
                UiKit.Inset(icon.rectTransform, 1f);
                icon.transform.SetSiblingIndex(0);
                needItems[index] = item;
            }
            bool packed = LoadoutState.Has(item);
            box.color = packed ? UiTheme.White : UiTheme.Fade(UiTheme.Error, 0.35f);
            needCrosses[index].gameObject.SetActive(!packed);
        }

        readonly List<RescueItemId> needItems = new List<RescueItemId>();
        readonly List<Image> needCrosses = new List<Image>();
    }

    /// <summary>A one-line label over the 3D view, with a coloured edge and an optional progress bar.</summary>
    class Chip : MonoBehaviour
    {
        Image back, edge, bar;
        TMP_Text text;

        public static Chip Create(RectTransform parent)
        {
            var b = UiKit.Panel("Chip", parent, UiTheme.HudPanel, UiTheme.RadiusCard);
            b.raycastTarget = false;
            b.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var c = b.gameObject.AddComponent<Chip>();
            c.back = b;
            c.edge = UiKit.Image("Edge", b.transform, Color.white, UiKit.Rounded(UiTheme.RadiusCard, 0f, 0f, UiTheme.RadiusCard));
            c.edge.rectTransform.anchorMin = Vector2.zero;
            c.edge.rectTransform.anchorMax = new Vector2(0, 1);
            c.edge.rectTransform.pivot = new Vector2(0, 0.5f);
            c.edge.rectTransform.sizeDelta = new Vector2(UiTheme.RadiusCard, 0);
            c.text = UiKit.Label("Text", b.transform, "", UiTheme.HudText, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
            c.text.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Inset(c.text.rectTransform, 9, 0, 5, 0);
            c.bar = UiKit.Image("Bar", b.transform, UiTheme.Notice);
            c.bar.rectTransform.anchorMin = new Vector2(0, 0);
            c.bar.rectTransform.anchorMax = new Vector2(0, 0);
            c.bar.rectTransform.pivot = Vector2.zero;
            return c;
        }

        public void Show(string label, Vector2 at, Color backColour, Color textColour, Color edgeColour, float progress = -1f)
        {
            var rt = (RectTransform)transform;
            rt.anchoredPosition = at;
            text.text = label;
            text.color = textColour;
            back.color = backColour;
            edge.color = edgeColour;
            float w = Mathf.Clamp(text.preferredWidth + 16f, 40f, 220f);
            rt.sizeDelta = new Vector2(w, progress >= 0f ? 18f : 15f);
            rt.anchoredPosition = new Vector2(at.x, Mathf.Min(at.y, BelowStats(rt) - rt.sizeDelta.y * 0.5f));
            bar.gameObject.SetActive(progress >= 0f);
            if (progress >= 0f)
            {
                bar.rectTransform.anchoredPosition = new Vector2(4, 1.5f);
                bar.rectTransform.sizeDelta = new Vector2((w - 8f) * Mathf.Clamp01(progress), 2f);
            }
        }
    }

    /// <summary>
    /// Corner brackets round the person a throw would go to. The new layout adds the Figma frame's ring at their feet,
    /// chevrons, and a pill with the rope and THROW over them.
    /// </summary>
    class TargetFrame : MonoBehaviour
    {
        readonly Image[] corners = new Image[8];
        readonly List<Graphic> tinted = new List<Graphic>();

        public static TargetFrame Create(RectTransform parent, bool classic)
        {
            var rt = UiKit.Rect("ThrowTarget", parent);
            rt.sizeDelta = classic ? new Vector2(26, 26) : new Vector2(60, 34);
            var f = rt.gameObject.AddComponent<TargetFrame>();
            float t = classic ? 1.6f : 2.4f, c = classic ? 7f : 10f;
            var specs = new (Vector2 anchor, Vector2 size)[]
            {
                (UiKit.TopLeft, new Vector2(c, t)), (UiKit.TopLeft, new Vector2(t, c)),
                (UiKit.TopRight, new Vector2(c, t)), (UiKit.TopRight, new Vector2(t, c)),
                (UiKit.BottomLeft, new Vector2(c, t)), (UiKit.BottomLeft, new Vector2(t, c)),
                (UiKit.BottomRight, new Vector2(c, t)), (UiKit.BottomRight, new Vector2(t, c)),
            };
            for (int i = 0; i < specs.Length; i++)
            {
                f.corners[i] = UiKit.Image("Corner", rt, Color.white);
                f.corners[i].raycastTarget = false;
                UiKit.Place(f.corners[i].rectTransform, specs[i].anchor, Vector2.zero, specs[i].size);
                f.tinted.Add(f.corners[i]);
            }
            if (!classic)
            {
                var ring = UiKit.Image("Ring", rt, Color.white, UiKit.Ring(0.1f));
                ring.raycastTarget = false;
                UiKit.Place(ring.rectTransform, UiKit.Center, new Vector2(0, -6), new Vector2(46, 16));
                f.tinted.Add(ring);
                var up = UiKit.Image("Chevron", rt, Color.white, UiKit.Triangle());
                up.raycastTarget = false;
                UiKit.Place(up.rectTransform, UiKit.Top, new Vector2(0, 9), new Vector2(12, 6));
                f.tinted.Add(up);

                // the pill over the brackets: rope in a dark disc, and the word
                var pill = UiKit.Panel("Pill", rt, UiTheme.HudPill, 9f);
                pill.raycastTarget = false;
                UiKit.Place(pill.rectTransform, UiKit.Top, new Vector2(0, 44), new Vector2(66, 19));
                var disc = UiKit.Image("Disc", pill.transform, UiTheme.Ink, UiKit.Circle());
                disc.raycastTarget = false;
                UiKit.Place(disc.rectTransform, UiKit.Left, new Vector2(1, 0), new Vector2(17, 17));
                var rope = UiAssets.Current.FlatItemIcon(RescueItemId.Rope);
                if (rope != null)
                {
                    var icon = UiKit.Image("Icon", disc.transform, Color.white, rope);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    UiKit.Inset(icon.rectTransform, 2.5f);
                }
                var word = UiKit.Label("Text", pill.transform, "THROW", UiTheme.HudText, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
                UiKit.Inset(word.rectTransform, 18, 0, 3, 0);
                var down = UiKit.Image("Chevron", pill.transform, Color.white, UiKit.Triangle());
                down.raycastTarget = false;
                UiKit.Place(down.rectTransform, UiKit.Bottom, new Vector2(0, -7), new Vector2(12, 6));
                down.rectTransform.localRotation = Quaternion.Euler(0, 0, 180f);
                f.tinted.Add(down);
            }
            rt.gameObject.SetActive(false);
            return f;
        }

        public void Show(Vector2 at, Color colour)
        {
            gameObject.SetActive(true);
            ((RectTransform)transform).anchoredPosition = at;
            foreach (var g in tinted) g.color = colour;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
