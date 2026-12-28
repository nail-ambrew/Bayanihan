using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>How a home of the row stands, as the HUD shows it.</summary>
public enum HomeState { Safe, Threatened, Burning, Smouldering, BurntOut }

/// <summary>
/// The fire's own part of the HUD: under the pause button the homes of the row, west on the left as on the minimap, each with its
/// state (a shape and a sign, not only a colour) and its heat, and the seconds until the fire takes the next one; beside the roster
/// the water, while the player has to do with it. Nothing on it flashes. Made by <see cref="GameHud"/> in a mission with a
/// <see cref="FireGround"/>, and only there. It also words what stands in the crew's way, for the markers over the 3D view.
/// </summary>
public class FireHud : MonoBehaviour
{
    const float Wide = 90f, Tall = 50f, Cell = 27f, FromTop = 46f, Side = 12f;
    /// <summary>How far in from the right edge the homes reach, with a little room (HUD units).</summary>
    public const float Reach = Side + Wide + 6f;
    static readonly Color WaterBlue = new Color(0.22f, 0.55f, 0.95f);

    class Home
    {
        public FireUnit unit;
        public Image house, sign;
        public TMP_Text mark;
        public RectTransform heat;
    }

    readonly List<Home> homes = new List<Home>();
    RectTransform board, water, level;
    Image line, warn;
    TMP_Text spread, waterText;

    public static FireHud Create(RectTransform hud)
    {
        var f = hud.gameObject.AddComponent<FireHud>();
        f.BuildHomes(hud);
        f.BuildWater(hud);
        return f;
    }

    /// <summary>What is on screen now, so nothing is drawn behind it.</summary>
    public IEnumerable<RectTransform> Shown()
    {
        if (board.gameObject.activeSelf) yield return board;
        if (water.gameObject.activeSelf) yield return water;
    }

    void BuildHomes(RectTransform hud)
    {
        var units = new List<FireUnit>();
        foreach (var u in FireGround.Instance.units) if (u.rooms.Length > 0) units.Add(u);
        // All three share the row's own origin: their roofs tell them apart.
        units.Sort((a, b) => East(a).CompareTo(East(b)));

        var back = UiKit.Panel("Homes", hud, UiTheme.HudPill, UiTheme.RadiusCard);
        back.raycastTarget = false;
        board = back.rectTransform;
        UiKit.Place(board, UiKit.TopRight, new Vector2(-Side, -FromTop), new Vector2(Wide, Tall));
        float left = (Wide - Cell * units.Count) * 0.5f;
        for (int i = 0; i < units.Count; i++)
        {
            var cell = UiKit.Rect("Home_" + units[i].title, board);
            UiKit.Place(cell, UiKit.TopLeft, new Vector2(left + Cell * i, -2f), new Vector2(Cell, 32f));
            var h = new Home { unit = units[i], house = Icon("House", cell, UiKit.Top, Vector2.zero, 23f) };
            h.sign = Icon("Sign", h.house.transform, UiKit.Bottom, new Vector2(0f, 2.5f), 12f);
            h.mark = UiKit.Label("Mark", h.house.transform, "!", UiTheme.HudPrompt, UiTheme.Ink, TextAnchor.LowerCenter, heading: true);
            UiKit.Place(h.mark.rectTransform, UiKit.Bottom, new Vector2(0f, 1f), new Vector2(12f, 14f));
            var name = UiKit.Label("Name", cell, units[i].title.Substring(0, 1).ToUpperInvariant(), UiTheme.HudTiny, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
            UiKit.Place(name.rectTransform, UiKit.BottomLeft, Vector2.zero, new Vector2(8f, 8f));
            h.heat = Bar(cell, UiKit.BottomRight, new Vector2(-2f, 2f), new Vector2(16f, 4f), UiTheme.HudOrange);
            homes.Add(h);
        }

        line = UiKit.Panel("Spread", board, UiTheme.Danger, UiTheme.RadiusSmall);
        line.raycastTarget = false;
        UiKit.Place(line.rectTransform, UiKit.Bottom, new Vector2(0f, 2f), new Vector2(Wide - 4f, 13f));
        warn = Icon("Warn", line.transform, UiKit.Left, new Vector2(3f, 0f), 10f);
        warn.sprite = UiKit.Triangle();
        UiKit.Stretch(UiKit.Label("Mark", warn.transform, "!", UiTheme.HudTiny, UiTheme.Danger, TextAnchor.LowerCenter, heading: true).rectTransform);
        spread = UiKit.Label("Text", line.transform, "", UiTheme.HudText, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
        spread.textWrappingMode = TextWrappingModes.NoWrap;
        spread.Shrink(7);
    }

    static float East(FireUnit u) => u.transform.TransformPoint(u.roofAt).x;

    void BuildWater(RectTransform hud)
    {
        var back = UiKit.Panel("Water", hud, UiTheme.HudPill, UiTheme.RadiusCard);
        back.raycastTarget = false;
        water = back.rectTransform;
        Icon("Icon", water, UiKit.Left, new Vector2(5f, 0f), 12f).sprite = QuakeIcons.Drop;
        waterText = UiKit.Label("Text", water, "", UiTheme.HudText, UiTheme.White, TextAnchor.MiddleLeft, heading: true);
        waterText.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Inset(waterText.rectTransform, 20f, 0f, 3f, 5f);
        level = Bar(water, UiKit.BottomLeft, new Vector2(20f, 2f), new Vector2(46f, 3f), WaterBlue);
        water.gameObject.SetActive(false);
    }

    static Image Icon(string name, Transform parent, Vector2 anchor, Vector2 at, float size)
    {
        var icon = UiKit.Image(name, parent, UiTheme.White);
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        UiKit.Place(icon.rectTransform, anchor, at, new Vector2(size, size));
        return icon;
    }

    /// <summary>A level on a pale track. Returns the part that grows.</summary>
    static RectTransform Bar(Transform parent, Vector2 anchor, Vector2 at, Vector2 size, Color colour)
    {
        var track = UiKit.Image("Track", parent, UiTheme.Fade(UiTheme.White, 0.3f));
        track.raycastTarget = false;
        UiKit.Place(track.rectTransform, anchor, at, size);
        var fill = UiKit.Image("Fill", track.transform, colour);
        fill.raycastTarget = false;
        UiKit.Stretch(fill.rectTransform);
        return fill.rectTransform;
    }

    /// <param name="roster">The roster's card: the water stands beside it, folded or open.</param>
    public void Refresh(RectTransform roster)
    {
        var ground = FireGround.Instance;
        if (ground == null) return;
        // The line that says what the tags mean needs the right side while somebody is being checked.
        bool rule = LandMission.Instance != null && LandMission.Instance.Check != null && GameSettings.Side == ControlSide.JoystickLeft;
        board.gameObject.SetActive(!rule);
        foreach (var h in homes) Show(h);
        spread.text = Spread(ground, out bool warns);
        warn.gameObject.SetActive(warns);
        line.color = warns ? UiTheme.Danger : UiTheme.Fade(UiTheme.Danger, 0f);
        UiKit.Inset(spread.rectTransform, warns ? 14f : 2f, 0f, 2f, 0f);

        var me = FootRescuer.Instance;
        var truck = LandMission.Vehicle(VehicleKind.FireTruck);
        bool near = me != null && truck != null && truck.Hose != null
                    && (HandLine.InHand || me.Vehicle == truck || (!me.IsMounted && truck.DistanceTo(me.transform.position) < 4f));
        water.gameObject.SetActive(near);
        if (!near) return;
        UiKit.Place(water, UiKit.TopLeft, roster.anchoredPosition + Vector2.right * (roster.sizeDelta.x + 6f), new Vector2(70f, 18f));
        waterText.text = Water(truck.Hose.Connected, truck.Hose.SecondsLeft);
        waterText.color = truck.Hose.Connected || truck.Hose.SecondsLeft > 0f ? UiTheme.White : UiTheme.Warning;
        level.anchorMax = new Vector2(truck.Hose.Connected ? 1f : truck.Hose.Water01, 1f);
    }

    static void Show(Home h)
    {
        var state = StateOf(h.unit);
        h.house.sprite = h.unit.Lost ? ActionIcons.Ruin : ActionIcons.House;
        h.house.color = state == HomeState.Burning ? UiTheme.Error : state == HomeState.Smouldering ? UiTheme.OrangeDeep : state == HomeState.Threatened ? UiTheme.Notice
                      : state == HomeState.Safe ? UiTheme.Ok : UiTheme.Placeholder;
        h.mark.gameObject.SetActive(state == HomeState.Threatened);
        h.sign.gameObject.SetActive(state != HomeState.Threatened && state != HomeState.BurntOut);
        h.sign.sprite = state == HomeState.Burning ? ActionIcons.Flame : state == HomeState.Smouldering ? ActionIcons.Wisp : ActionIcons.Tick;
        h.sign.color = UiTheme.On(h.house.color);
        h.heat.anchorMax = new Vector2(h.unit.Heat, 1f);
    }

    // ------------------------------------------------------------------ in words

    public static HomeState StateOf(FireUnit u) =>
        u.Burning ? HomeState.Burning : u.Lost ? HomeState.BurntOut : u.Smouldering ? HomeState.Smouldering : u.Threatened ? HomeState.Threatened : HomeState.Safe;

    /// <summary>The line under the homes. <paramref name="warns"/> once the next of them is about to catch.</summary>
    public static string Spread(FireGround ground, out bool warns)
    {
        var next = MissionDefinition.Current.spreadSeconds > 0f ? ground.Next : null;
        warns = ground.AnyBurning && next != null && next.Threatened;
        if (!ground.AnyBurning) return ground.AnyHot ? "HELD" : "OUT";
        return next != null ? "SPREADS " + Mathf.CeilToInt(ground.SpreadIn) + "s" : "BURNING";
    }

    /// <summary>What the water chip says.</summary>
    public static string Water(bool connected, float secondsLeft) => connected ? "HYDRANT" : secondsLeft > 0f ? Mathf.CeilToInt(secondsLeft) + "s" : "EMPTY";

    /// <summary>The nozzle is in somebody's hands: nobody has to be sent to the truck for water.</summary>
    public static bool LineIsOut => HandLine.Instance != null && HandLine.Instance.Held != HandLine.Hands.Nobody;

    /// <summary>
    /// The word on the marker over something in the way: what it takes ("water", "Bareta"). Null = no marker: nothing to do there
    /// now, or, for a room with a hidden child, something the crew has to find out.
    /// </summary>
    public static string Job(Obstacle o)
    {
        if (o is HidingPlaces) return null;
        if (o is CrowdLine crowd) return !crowd.Assigned && RescueManager.Instance != null && RescueManager.Instance.Elapsed >= crowd.driftsAfter ? "tanod" : null;
        if (!o.Wanted) return null;
        if (o is JammedDoor) return With(RescueItemId.Crowbar);
        if (o is DownedLine wire) return wire.zone != null && wire.zone.CutRequested ? null : With(RescueItemId.Radio);
        return Word(o.Task);
    }

    static string With(RescueItemId item) => (LoadoutState.Has(item) ? "" : "no ") + RescueItems.Get(item).filipino;

    // What a task is called on its marker, and its icon there. The first that fits wins: "cool the tank", but the hydrant fills one too.
    static readonly (string has, string word, PromptGlyph glyph)[] Tasks =
    {
        ("hydrant", "hydrant", PromptGlyph.Water),
        ("fill the tank", "hydrant", PromptGlyph.Water),
        ("tank", "tank", PromptGlyph.Water),            // its icon is the cylinder itself: see Icon
        ("wall", "wall", PromptGlyph.Water),
        ("fire", "water", PromptGlyph.Water),
        ("door", "Bareta", PromptGlyph.Crowbar),
        ("power", "Radyo", PromptGlyph.Radio),
        ("lane", "tanod", PromptGlyph.Ask),
        ("patient", "patient", PromptGlyph.Ambulance),
    };

    /// <summary>A task in one word. One it does not know ("fetch Rico") is short already.</summary>
    public static string Word(string task)
    {
        foreach (var t in Tasks) if (task.Contains(t.has)) return t.word;
        return task;
    }

    /// <summary>The icon of a task. The gas tank has its own: a drop there reads as one more fire to put out.</summary>
    public static Sprite Icon(string task)
    {
        foreach (var t in Tasks) if (task.Contains(t.has)) return t.word == "tank" ? Cylinder : GameHud.GlyphSprite(t.glyph);
        return GameHud.GlyphSprite(PromptGlyph.Ambulance);
    }

    /// <summary>An LPG cylinder: a round-shouldered body on a foot, with the guard round its valve.</summary>
    static Sprite Cylinder => TouchControls.Glyph("gas cylinder", new[]
    {
        V(0.32f, 0.02f), V(0.68f, 0.02f), V(0.68f, 0.09f), V(0.76f, 0.12f), V(0.82f, 0.20f), V(0.82f, 0.56f), V(0.76f, 0.66f), V(0.64f, 0.72f), V(0.64f, 0.78f), V(0.72f, 0.78f), V(0.72f, 0.98f), V(0.28f, 0.98f),
        V(0.28f, 0.78f), V(0.40f, 0.78f), V(0.40f, 0.88f), V(0.60f, 0.88f), V(0.60f, 0.78f), V(0.36f, 0.78f), V(0.36f, 0.72f), V(0.24f, 0.66f), V(0.18f, 0.56f), V(0.18f, 0.20f), V(0.24f, 0.12f), V(0.32f, 0.09f)
    });

    static Vector2 V(float x, float y) => new Vector2(x, y);

    /// <summary>A jammed door still shuts this resident in, whatever else is in the way: the first thing may be the fire.</summary>
    public static bool DoorHolds(string id) => Obstacle.All.Exists(o => o is JammedDoor && !o.Cleared && System.Array.IndexOf(o.holds, id) >= 0);

    // ------------------------------------------------------------------ over the 3D view

    /// <summary>A job's marker, before it is known whether it gets words.</summary>
    public struct Tag
    {
        public string text;
        public Sprite icon;
        public Vector2 at;
        public float away;
        /// <summary>What to do next (yellow), and whether it may be left out when there is no room near its place.</summary>
        public bool next, mayHide;
        public string Metres => away.ToString("0") + " m";
    }

    // Asked for in pixels of the 852 x 393 reference; the HUD's own units are HudZoom larger.
    /// <summary>Two markers in words, or one and somebody's card, are a crowd this near to each other: 140 reference pixels.</summary>
    public const float Crowd = 140f / UiTheme.HudZoom;
    /// <summary>What a disc keeps clear of everything else: 12 reference pixels.</summary>
    public const float Gap = 12f / UiTheme.HudZoom;
    /// <summary>Pushed further than this from its place (HUD units), a marker would seem to name something else.</summary>
    public const float Far = 70f;

    /// <summary>One of <paramref name="others"/> is nearer to <paramref name="r"/> than this. In a loop: it is asked many times a frame.</summary>
    static bool Near(Rect r, float gap, List<Rect> others, out Rect other)
    {
        var round = new Rect(r.x - gap, r.y - gap, r.width + 2f * gap, r.height + 2f * gap);
        foreach (var o in others) if (round.Overlaps(o)) { other = o; return true; }
        other = default;
        return false;
    }

    static readonly Vector2[] Ways = { Vector2.up, Vector2.left, Vector2.right, Vector2.down };

    /// <summary>A second marker in words here would crowd the first: beside it, or both of them beside people's cards.</summary>
    public static bool Crowds(Rect second, Rect first, List<Rect> people) =>
        Near(second, Crowd, new List<Rect> { first }, out _) || (Near(second, Crowd, people, out _) && Near(first, Crowd, people, out _));

    /// <summary>
    /// The place for a disc nearest to where it belongs, clear of all that is <paramref name="taken"/>: up or to a side, and down only
    /// if there is none, since what it is about is under it. False if all are further than <paramref name="reach"/>.
    /// </summary>
    public static bool Place(Vector2 at, Vector2 size, Rect room, List<Rect> taken, float reach, out Rect best)
    {
        var start = new Rect(Mathf.Clamp(at.x - size.x * 0.5f, room.xMin, room.xMax - size.x), Mathf.Clamp(at.y - size.y * 0.5f, room.yMin, room.yMax - size.y), size.x, size.y);
        best = start;
        float nearest = reach;
        bool found = false;
        foreach (var way in Ways)
        {
            if (found && nearest < Far && way.y < 0f) break;
            var r = start;
            // A little over the gap each time, so that rounding never leaves it touching what it was moved off.
            for (int tries = 0; tries < taken.Count && Near(r, Gap, taken, out var t); tries++)
            {
                if (way.x == 0f) r.y = way.y > 0f ? t.yMax + Gap + 0.1f : t.yMin - Gap - 0.1f - r.height;
                else r.x = way.x > 0f ? t.xMax + Gap + 0.1f : t.xMin - Gap - 0.1f - r.width;
            }
            float off = Vector2.Distance(r.center, at);
            if (off >= nearest || r.xMin < room.xMin || r.xMax > room.xMax || r.yMin < room.yMin || r.yMax > room.yMax || Near(r, Gap, taken, out _)) continue;
            best = r;
            nearest = off;
            found = true;
        }
        return found;
    }

    /// <summary>The nearest job but this one: the only other that is named in words. -1 if there is none.</summary>
    public static int Nearest(List<Tag> jobs, int but)
    {
        int best = -1;
        for (int i = 0; i < jobs.Count; i++)
            if (i != but && (best < 0 || jobs[i].away < jobs[best].away)) best = i;
        return best;
    }

    /// <summary>A job without words: its icon on a disc, and the metres under it.</summary>
    public class Disc : MonoBehaviour
    {
        const float Round = 18f, Line = 10f;
        Image back, icon, plate;
        TMP_Text metres;

        public static Disc Create(RectTransform parent)
        {
            var rt = UiKit.Rect("JobDisc", parent);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(26f, Round + Line);
            var d = rt.gameObject.AddComponent<Disc>();
            d.back = FireHud.Icon("Back", rt, UiKit.Top, Vector2.zero, Round);
            d.back.sprite = UiKit.Circle();
            d.icon = FireHud.Icon("Icon", d.back.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 12f);
            d.plate = UiKit.Panel("Metres", rt, UiTheme.HudPanel, UiTheme.RadiusSmall);
            d.plate.raycastTarget = false;
            UiKit.Place(d.plate.rectTransform, UiKit.Bottom, Vector2.zero, new Vector2(26f, Line));
            d.metres = UiKit.Label("Text", d.plate.transform, "", UiTheme.HudSmall, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
            d.metres.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Stretch(d.metres.rectTransform);
            return d;
        }

        public void Show(Sprite glyph, string away, Vector2 at, Color colour, Color ink)
        {
            ((RectTransform)transform).anchoredPosition = at;
            back.color = plate.color = colour;
            icon.sprite = glyph;
            icon.color = metres.color = ink;
            metres.text = away;
        }
    }
}
