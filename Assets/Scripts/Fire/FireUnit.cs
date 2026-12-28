using System;
using UnityEngine;

/// <summary>One room of a house in the fire: where it is in the row's own frame, and what share of the house's heat it gets.</summary>
[Serializable]
public class FireRoom
{
    public string name;
    public Bounds area;
    [Range(0f, 1f)] public float share = 1f;
    /// <summary>0..1: how thick the smoke hangs under its ceiling.</summary>
    [NonSerialized] public float smoke;
    [NonSerialized] public FireUnit unit;
    /// <summary>0..1.</summary>
    public float Heat => unit.Heat * share;
}

/// <summary>A door or a window: smoke, flames and soot come out here, and water goes in.</summary>
[Serializable]
public struct FireOpening
{
    [Tooltip("The middle of its sill, and which way it looks, in the row's own frame.")]
    public Vector3 at, facing;
    public float wide, high;
    public bool IsDoor => high > 1.8f;
}

/// <summary>
/// One home in the fire, a unit of the row or a house beside it. Its heat runs from 0 to 1. Burning, it chars, and it can spread
/// (<see cref="FireGround"/>). Under <see cref="Knocked"/> it is knocked down: embers, and people can go in; left without water for
/// 45 seconds it flares up. At 0 it is out for good. While it burns it holds whoever is inside.
/// </summary>
public class FireUnit : WetTarget
{
    public string title = "house";
    public FireRoom[] rooms = new FireRoom[0];
    public FireOpening[] openings = new FireOpening[0];
    [Tooltip("What goes black on it: walls outside, rooms inside, the roof, what is left of the roof, and the soot laid over the walls.")]
    public Renderer[] outside = new Renderer[0], inside = new Renderer[0], roof = new Renderer[0], burntRoof = new Renderer[0], soot = new Renderer[0];
    [Tooltip("Where flames come through the roof, in this object's frame.")]
    public Vector3 roofAt;
    [Tooltip("Heat and char when the crew arrives.")]
    [Range(0f, 1f)] public float startHeat, startChar;
    [Tooltip("Smoke that drifts in from next door while something burns.")]
    [Range(0f, 1f)] public float drift;

    /// <summary>Under this heat the flames are down to embers and a doorway can be passed.</summary>
    public const float Knocked = 0.35f;
    [Tooltip("Seconds of water from full heat to knocked down, and from there to out.")]
    public float knockSeconds = 6f, outSeconds = 30f;
    [Tooltip("Seconds without water before a knocked-down fire flares up, and how long it then takes to burn in full.")]
    public float flareAfter = 45f, flareSeconds = 12f;
    [Tooltip("Seconds of burning before its roof comes down.")]
    public float lostAfter = 210f;

    public float Heat { get; private set; }
    /// <summary>0..1: how black it is. It never goes back.</summary>
    public float Char { get; private set; }
    /// <summary>Flames: nobody goes in, and it can spread.</summary>
    public bool Burning => Heat >= Knocked;
    /// <summary>Down to embers, and it will flare up again without water.</summary>
    public bool Smouldering => Heat > 0f && Heat < Knocked;
    /// <summary>It caught fire at some time.</summary>
    public bool Caught { get; private set; }
    /// <summary>Its roof has come down.</summary>
    public bool Lost { get; private set; }
    /// <summary>Seconds until embers flare up, if nothing is done.</summary>
    public float FlaresIn { get; private set; }
    /// <summary>The next to catch, seconds from now: smoke curls out under its roof.</summary>
    public bool Threatened { get; set; }
    float burnt;

    public override bool Blocks => Burning;
    public override bool Wanted => Burning;
    public override bool WantsWater => Heat > 0f;
    public override string Task => "knock down the fire in the " + title;
    public override string Hint => "Fire fills the " + title + " - knock it down with water first";
    public override string Aim => Burning ? "aim at the fire" : "soak the embers";
    public override Vector3 JobAt => openings.Length > 0 ? World(openings[0].at + openings[0].facing * 0.8f) : World(roofAt);
    /// <summary>Outside whichever of its openings the crew is nearest to.</summary>
    public override Vector3 StandAt
    {
        get
        {
            Vector3 best = JobAt;
            if (FootRescuer.Instance == null) return best;
            Vector3 me = FootRescuer.Instance.transform.position;
            foreach (var o in openings)
            {
                Vector3 at = World(o.at + o.facing * 0.8f);
                if ((at - me).sqrMagnitude < (best - me).sqrMagnitude) best = at;
            }
            return best;
        }
    }

    Vector3 World(Vector3 local) => transform.TransformPoint(local);

    void Awake() { foreach (var r in rooms) r.unit = this; }

    void Start()
    {
        if (startHeat > 0f) Ignite(startHeat);
        Char = Mathf.Max(Char, startChar);
        foreach (var r in rooms) r.smoke = Caught ? 0.9f : drift;         // it has burned for a while before the crew comes
        Look();
    }

    /// <summary>It catches fire.</summary>
    public void Ignite(float heat)
    {
        if (Lost || (Caught && Heat <= 0f)) return;         // what is out is soaked, and stays out
        Caught = true;
        Threatened = false;
        Heat = Mathf.Max(Heat, heat);
        FlaresIn = flareAfter;
        Char = Mathf.Max(Char, 0.2f);                       // soot shows over the openings as soon as flames do
    }

    /// <summary>Embers burn up at once.</summary>
    public void Flare() { if (Heat > 0f) Heat = Mathf.Max(Heat, 0.6f); }

    // ------------------------------------------------------------------ water

    /// <summary>The room this place is in, or null.</summary>
    public FireRoom RoomAt(Vector3 world)
    {
        Vector3 p = transform.InverseTransformPoint(world);
        foreach (var r in rooms) if (r.area.Contains(p)) return r;
        return null;
    }

    /// <summary>From outside, into the nearest opening on that side. From inside, at the foot of the fire in the hottest room in reach.</summary>
    public override Vector3 AimFrom(Vector3 nozzle)
    {
        Vector3 p = transform.InverseTransformPoint(nozzle);
        foreach (var r in rooms) if (r.area.Contains(p)) return World(new Vector3(r.area.center.x, 0.8f, r.area.center.z) + (r.area.center - p).normalized * 0.4f);
        float least = float.MaxValue;
        Vector3 best = roofAt;
        foreach (var o in openings)
        {
            Vector3 middle = o.at + Vector3.up * o.high * 0.55f, to = p - middle;
            float away = to.magnitude + (Vector3.Dot(to, o.facing) < 0f ? 100f : 0f);
            if (away < least) { least = away; best = middle; }
        }
        return World(best);
    }

    public override void Douse(float seconds)
    {
        if (Heat <= 0f) return;
        bool was = Burning;
        Heat = Burning ? Mathf.Max(Knocked - 0.001f, Heat - seconds * (1.002f - Knocked) / knockSeconds) : Mathf.Max(0f, Heat - seconds * Knocked / outSeconds);
        FlaresIn = flareAfter;
        if (FireGround.Instance != null) FireGround.Instance.Wetted(this, seconds);
        if (was && !Burning)
        {
            LandMission.Instance.SetStatus("Knocked down! The " + title + " can be entered. Keep it wet or it flares up.", 4f);
            QuakeSounds.At(QuakeSound.Steam, World(roofAt), 0.8f);
            Clear();
        }
        if (Heat > 0f) return;
        LandMission.Instance.SetStatus("The fire in the " + title + " is out.", 3f);
        QuakeSounds.At(QuakeSound.Steam, World(roofAt), 0.9f);
    }

    // ------------------------------------------------------------------ time

    void Update()
    {
        if (CutsceneHold.Active || (RescueManager.Instance != null && RescueManager.Instance.GameOver)) return;
        float dt = Time.deltaTime;
        if (Smouldering)
        {
            FlaresIn -= dt;
            if (FlaresIn <= 0f)
            {
                Heat = Mathf.Min(1f, Heat + dt / flareSeconds);
                if (Burning) FireGround.Say("The " + title + " has flared up again!");
            }
        }
        else if (Burning)
        {
            // Once it burns it only grows; water has to be quicker than this.
            Heat = Mathf.Min(1f, Heat + dt / 25f);
            burnt += dt * Heat;
            Char = Mathf.Min(1f, Char + dt * Heat / 110f);
            if (!Lost && burnt > lostAfter && FireGround.Instance != null && FireGround.Instance.IsEmpty(this)) FireGround.Instance.BringDown(this);
        }
        foreach (var r in rooms)
        {
            bool near = FireGround.Instance != null && FireGround.Instance.AnyBurning;
            float want = Lost ? 0.1f : Mathf.Max(Burning ? Mathf.Lerp(0.8f, 1f, r.Heat) : Smouldering ? 0.45f : Caught ? 0.12f : 0f, near ? drift : 0f, Threatened ? 0.3f : 0f);
            r.smoke = Mathf.MoveTowards(r.smoke, want, dt / (want > r.smoke ? 6f : 9f));
        }
        Look();
    }

    /// <summary>The roof comes down. Everybody is out of it by then.</summary>
    public void FallIn()
    {
        Lost = true;
        Char = 1f;
        shownChar = -1f;            // the rooms go darker still, even if it was black already
        foreach (var r in roof) r.gameObject.SetActive(false);
        foreach (var r in burntRoof) r.gameObject.SetActive(true);
        BurnFront();
        Look();
    }

    /// <summary>The washing before it is gone; its plants, meter and sign are black. All homes of the row share one mesh for these, so this home's part of a copy is changed.</summary>
    void BurnFront()
    {
        var front = transform.parent != null ? transform.parent.Find("Row front") : null;
        if (front == null || rooms.Length == 0) return;
        float a = rooms[0].area.min.x, b = rooms[0].area.max.x;
        var mesh = front.GetComponent<MeshFilter>().mesh;
        var points = mesh.vertices;
        var uv = mesh.uv;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            if (p.x < a || p.x > b) continue;
            if (p.y > 1.5f && p.z > 0.5f) points[i] = new Vector3((a + b) * 0.5f, 0f, 0f);        // folded up in one point
            // FireRow's sheet has its plain colours in the seventh of eight columns; the eighth of sixteen is charcoal.
            else if (Mathf.Abs(uv[i].x - 6.5f / 8f) < 0.01f) uv[i].y = 7.5f / 16f;
        }
        mesh.vertices = points;
        mesh.uv = uv;
        var words = transform.parent.Find("Sign");
        if (words != null && words.localPosition.x > a && words.localPosition.x < b) words.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ how it looks

    static readonly int ColourId = Shader.PropertyToID("_BaseColor");
    static MaterialPropertyBlock block;
    float shownChar = -1f;

    void Look()
    {
        if (Mathf.Abs(shownChar - Char) < 0.004f && !(Char >= 1f && shownChar < 1f)) return;
        shownChar = Char;
        Tint(outside, Color.Lerp(Color.white, new Color(0.50f, 0.46f, 0.43f), Char));
        // As long as people may be in there the rooms can be read: black only once the roof is down.
        Tint(inside, Color.Lerp(Color.white, Lost ? new Color(0.15f, 0.135f, 0.125f) : new Color(0.45f, 0.42f, 0.40f), Mathf.Clamp01(Char * 1.3f)));
        Tint(roof, Color.Lerp(Color.white, new Color(0.40f, 0.33f, 0.30f), Char));
        Tint(burntRoof, new Color(0.42f, 0.34f, 0.31f));
        Tint(soot, new Color(1f, 1f, 1f, Mathf.Clamp01(Char * 1.35f)));
    }

    static void Tint(Renderer[] of, Color with)
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (var r in of)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(ColourId, with);
            r.SetPropertyBlock(block);
            if (with.a <= 0f) r.enabled = false; else if (!r.enabled) r.enabled = true;
        }
    }
}
