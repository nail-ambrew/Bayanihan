using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fire as a whole: which homes burn, which is next and when, where the smoke hangs, and what that does to whoever is in it.
/// The player crouches under smoke by themselves; without the Maskara they turn back. Burning doorways are shut to whoever wants
/// in and always open to whoever wants out, so nobody is ever caught inside.
/// </summary>
[DefaultExecutionOrder(-15)]
public class FireGround : MonoBehaviour
{
    [Tooltip("The homes, in the order the fire takes them. The first burns from the start.")]
    public FireUnit[] units = new FireUnit[0];
    public Material flame;
    [Tooltip("Seconds of warning before the next home catches.")]
    public float warnSeconds = 15f;
    [Tooltip("How much each second of water winds the spread back (seconds).")]
    public float windsBack = 5f;
    [Tooltip("The smoke hangs down to this height over a floor (metres).")]
    public float smokeFloor = 1.2f;
    [Tooltip("Crawling under it (m/s), and how long somebody without a Maskara lasts (seconds).")]
    public float crouchSpeed = 1.9f, breath = 3f;

    public static FireGround Instance { get; private set; }

    /// <summary>Seconds the fire has had to itself since it last spread.</summary>
    public float SpreadClock { get; set; }
    public float SpreadIn => Mathf.Max(0f, MissionDefinition.Current.spreadSeconds - SpreadClock);
    /// <summary>The home the fire takes next, or null if there is none left.</summary>
    public FireUnit Next { get { foreach (var u in units) if (!u.Caught) return u; return null; } }
    public bool AnyBurning { get { foreach (var u in units) if (u.Burning) return true; return false; } }
    /// <summary>Something burns or still glows.</summary>
    public bool AnyHot { get { foreach (var u in units) if (u.Heat > 0f) return true; return false; } }
    /// <summary>Homes of the row that can be lived in again: they did not burn down, and they are not burning.</summary>
    public int Saved { get { int n = 0; foreach (var u in units) if (u.rooms.Length > 0 && !u.Lost && !u.Burning) n++; return n; } }
    public int Homes { get { int n = 0; foreach (var u in units) if (u.rooms.Length > 0) n++; return n; } }
    public bool HydrantUsed { get; set; }

    /// <summary>The room the player is in, or null.</summary>
    public FireRoom Room { get; private set; }
    /// <summary>0..1 for the picture: how deep in smoke the player is.</summary>
    public float InSmoke { get; private set; }
    /// <summary>Times the player had to turn back for want of a Maskara.</summary>
    public int TurnedBack { get; private set; }
    /// <summary>What the smoke or the heat says at the bottom of the screen, or null.</summary>
    public string Warning { get; private set; }

    readonly List<(BoxCollider wall, FireUnit unit)> heat = new List<(BoxCollider, FireUnit)>();
    float held, coughAt, hotFor;
    Vector3 clearAir;
    bool warned;
    FireUnit within;

    void OnEnable() => Instance = this;
    void OnDisable() { if (Instance == this) Instance = null; }

    void Start()
    {
        foreach (var u in units)
        {
            foreach (var o in u.openings) if (o.IsDoor) HeatWall(u, o);
            new GameObject("Fire body").AddComponent<FireBody>().Follow(u, flame);
        }
        if (units.Length > 0) { units[0].Ignite(1f); foreach (var r in units[0].rooms) r.smoke = 0.9f; }
        if (FootRescuer.Instance != null) clearAir = FootRescuer.Instance.transform.position;
    }

    /// <summary>Heat in a doorway: solid to whoever comes from outside, while it burns. Eyes, water and the walkers' paths go through.</summary>
    void HeatWall(FireUnit u, FireOpening o)
    {
        var box = new GameObject("Heat").AddComponent<BoxCollider>();
        box.gameObject.layer = 2;
        box.transform.SetParent(u.transform, false);
        box.transform.localPosition = o.at + Vector3.up * o.high * 0.5f + o.facing * 0.35f;
        box.transform.localRotation = Quaternion.LookRotation(o.facing);
        box.size = new Vector3(o.wide + 0.5f, o.high, 0.3f);
        box.enabled = false;
        heat.Add((box, u));
    }

    /// <summary>Your partner calls it out. On screen, since nobody has recorded it.</summary>
    public static void Say(string line) { if (LandMission.Instance != null) LandMission.Instance.SetStatus("Partner: " + line, 4f); }

    /// <summary>Water on a burning home buys the others time.</summary>
    public void Wetted(FireUnit unit, float seconds) { if (unit.Burning) SpreadClock = Mathf.Max(0f, SpreadClock - seconds * (windsBack + 1f)); }

    /// <summary>The room a place is in, whichever home that is.</summary>
    public FireRoom RoomAt(Vector3 world)
    {
        foreach (var u in units) { var r = u.RoomAt(world); if (r != null) return r; }
        return null;
    }

    /// <summary>Smoke hangs so low here that people have to crouch.</summary>
    public static bool IsSmoky(Vector3 at) => Instance != null && Instance.RoomAt(at) is FireRoom r && r.smoke > 0.25f;

    /// <summary>Nobody is in it: neither the player nor anybody who still waits there.</summary>
    public bool IsEmpty(FireUnit unit)
    {
        if (FootRescuer.Instance != null && Beside(unit, FootRescuer.Instance.transform.position)) return false;
        foreach (var c in LandCase.All) if (c.IsOnTheStreet && Beside(unit, c.transform.position)) return false;
        return true;
    }

    static bool Beside(FireUnit unit, Vector3 at)
    {
        foreach (var r in unit.rooms)
        {
            var b = r.area;
            b.Expand(new Vector3(1.5f, 1f, 1.5f));
            if (b.Contains(unit.transform.InverseTransformPoint(at))) return true;
        }
        return false;
    }

    /// <summary>Its roof comes down, after a warning.</summary>
    public void BringDown(FireUnit unit) { if (!falling) StartCoroutine(ComeDown(unit)); }

    bool falling;

    System.Collections.IEnumerator ComeDown(FireUnit unit)
    {
        falling = true;
        Say("The roof of the " + unit.title + " is going - stay clear!");
        QuakeSounds.At(QuakeSound.Creak, unit.transform.TransformPoint(unit.roofAt), 0.9f);
        yield return new WaitForSeconds(3f);
        // Somebody walked in meanwhile: it holds until they are out again. Doused in time, it stays up.
        while (!IsEmpty(unit) && unit.Burning) yield return new WaitForSeconds(1f);
        if (!unit.Burning) { falling = false; yield break; }
        unit.FallIn();
        Vector3 at = unit.transform.TransformPoint(unit.roofAt);
        QuakeSounds.At(QuakeSound.Collapse, at, 1f);
        for (int i = -1; i <= 1; i++) QuakeFx.Puff(at + unit.transform.right * i * 1.4f, 3f);
        falling = false;
    }

    // ------------------------------------------------------------------ each frame

    void Update()
    {
        var mission = RescueManager.Instance;
        if (CutsceneHold.Active || mission == null) return;
        var me = FootRescuer.Instance;
        if (me != null) Player(me);
        if (mission.GameOver) return;
        Spread();
        Residents();
        Account();
    }

    void Spread()
    {
        float every = MissionDefinition.Current.spreadSeconds;
        var next = Next;
        if (every <= 0f || next == null) return;
        if (AnyBurning) SpreadClock += Time.deltaTime;
        bool close = SpreadClock > every - warnSeconds && AnyBurning;
        next.Threatened = close;
        if (close && !warned) Say("Smoke under the roof of the " + next.title + " - it is about to catch! Get water on this.");
        warned = close;
        if (SpreadClock < every) return;
        SpreadClock = 0f;
        warned = false;
        next.Ignite(0.45f);
        Say("The fire has jumped to the " + next.title + "!");
        QuakeSounds.At(QuakeSound.Crackle, next.transform.TransformPoint(next.roofAt), 1f);
    }

    /// <summary>What the place they are in does to those still waiting.</summary>
    void Residents()
    {
        foreach (var c in LandCase.All)
        {
            if (c.State != LandCase.Step.Waiting) continue;
            var r = RoomAt(c.Middle);
            if (r == null)
            {
                // Carried out and set down: the air is clear here.
                c.Survivor.InTheHeat = false;
                if (c.Survivor.situation == Situation.BurningRoom || c.Survivor.situation == Situation.InSmoke) c.Survivor.situation = Situation.Outdoors;
                continue;
            }
            c.Survivor.situation = r.unit.Caught && r.unit.Heat > 0f ? Situation.BurningRoom : r.smoke > 0.2f ? Situation.InSmoke : Situation.AtHome;
            c.Survivor.InTheHeat = r.Heat >= FireUnit.Knocked;
        }
    }

    /// <summary>Clear of the door they came in by.</summary>
    Vector3 WayOut(FireUnit unit)
    {
        Vector3 best = clearAir;
        float least = float.MaxValue;
        foreach (var o in unit.openings)
        {
            Vector3 at = unit.transform.TransformPoint(o.at + o.facing * 1.6f);
            if (!o.IsDoor || Flat(at, clearAir) >= least) continue;
            least = Flat(at, clearAir);
            best = at;
        }
        return best;
    }

    /// <summary>What the crew did about the fire itself, for the report. It gives no points.</summary>
    public List<string> Report()
    {
        var lines = new List<string> { "Homes saved: " + Saved + " of " + Homes };
        foreach (var u in units) if (u.rooms.Length > 0) lines.Add(char.ToUpperInvariant(u.title[0]) + u.title.Substring(1) + ": " + (u.Lost ? "burned down" : u.Burning ? "still burning" : u.Heat > 0f ? "knocked down" : u.Caught ? "put out" : "never caught fire"));
        lines.Add(HydrantUsed ? "Hydrant connected: the water did not run out" : "Hydrant not used: connected, the water does not run out");
        return lines;
    }

    readonly HashSet<LandCase> heard = new HashSet<LandCase>();

    /// <summary>Whoever has been written down at the hall asks after those of their own household whom nobody has found.</summary>
    void Account()
    {
        foreach (var c in LandCase.All)
        {
            if (c.Record == null || !c.Record.IsSafe || !heard.Add(c)) continue;
            foreach (var other in LandCase.All)
            {
                if (other == c || other.Survivor.household != c.Survivor.household || other.Survivor.Discovered || other.Survivor.IsRescued) continue;
                other.AskedFor = true;
                other.NarrowSearch();
                LandMission.Instance.SetStatus(c.FirstName + ": \"Nasaan si " + Elder(c, other) + other.FirstName + "?\"", 5f);
            }
        }
    }

    /// <summary>Children and teenagers do not call an elder by the bare name: "Lola " or "Lolo ", otherwise nothing.</summary>
    static string Elder(LandCase asks, LandCase of)
    {
        if (Who(of) is not { category: CharacterCategory.Elder } elder || Who(asks) is not { category: CharacterCategory.Kid or CharacterCategory.Teen }) return "";
        // shortcut: the character library does not say who is a woman; when it gets that field, use it. These are the ones in people.json.
        return elder.id == "C26" || elder.id == "C28" || elder.id == "C30" ? "Lola " : "Lolo ";
    }

    static CharacterEntry Who(LandCase c) => c.TryGetComponent<SurvivorVisual>(out var v) ? v.Character : null;

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    void Player(FootRescuer me)
    {
        Warning = null;
        Room = me.IsMounted ? null : RoomAt(me.transform.position);
        me.Indoors = Room != null;
        float smoke = Room != null ? Room.smoke : 0f;
        me.Crouches = smoke > 0.25f;
        InSmoke = Mathf.MoveTowards(InSmoke, smoke, Time.deltaTime);
        // Whoever was in stays free to leave until they are clear of the doorway: it must not close on them.
        if (Room != null) within = Room.unit;
        else if (within != null && !heat.Exists(h => h.unit == within && Flat(h.wall.transform.position, me.transform.position) < 1.2f)) within = null;
        foreach (var (wall, unit) in heat) wall.enabled = unit.Burning && unit != within;

        bool masked = LoadoutState.Has(RescueItemId.Mask);
        if (Room == null || smoke < 0.2f)
        {
            if (!me.IsMounted && within == null) clearAir = me.transform.position;
            held = Mathf.MoveTowards(held, 0f, Time.deltaTime * 2f);
            hotFor = 0f;
            foreach (var (wall, unit) in heat)
                if (wall.enabled && !me.IsMounted && Flat(wall.transform.position, me.transform.position) < 1.5f)
                    Warning = "Too hot to go in - knock the fire down first";
            return;
        }
        me.SpeedLimit = Mathf.Min(me.SpeedLimit, crouchSpeed);
        // It flared up around them. Nothing holds them there.
        hotFor = Room.unit.Burning ? hotFor + Time.deltaTime : 0f;
        if (hotFor > 0.5f) Warning = "The fire is back - get out!";
        if (masked)
        {
            if (Time.time > coughAt) { coughAt = Time.time + 4.5f; LoadoutState.RegisterUse(RescueItemId.Mask); }
            return;
        }
        Warning = "Smoke - no Maskara packed";
        me.SpeedLimit = Mathf.Min(me.SpeedLimit, 0.7f);
        held += Time.deltaTime;
        if (Time.time > coughAt) { coughAt = Time.time + 1.4f; QuakeSounds.At(QuakeSound.Cough, me.EyePoint, 0.6f, 20f); }
        if (held < breath || me.WalksBackTo.HasValue) return;
        TurnedBack++;
        LandMission.Instance.SetStatus("You cannot breathe in there. No Maskara packed.", 3f);
        held = 0f;
        me.WalksBackTo = WayOut(Room.unit);
    }
}
