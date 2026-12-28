using System.Collections.Generic;
using UnityEngine;

/// <summary>Something left to do for one kind of vehicle, for the clue on the HUD.</summary>
public struct VehicleJob
{
    /// <summary>"lift the slab", "fetch Rosing". Null = no job.</summary>
    public string text;
    /// <summary>What has to be done first, or null.</summary>
    public string before;
    public Vector3 at;
}

/// <summary>
/// Runs a mission on land beside the RescueManager: works out the one thing RESCUE would do right now (check, treat, lead out,
/// load, hand over, get in or out), runs the hold, and keeps the crew's tools (finding people, the flashlight, the Radyo and
/// the power cut), the messages and the marks against a clean run. The HUD reads it the way it reads the boat. A scene without
/// one is the flood, and nothing here runs.
/// </summary>
[DefaultExecutionOrder(-20)]
public class LandMission : MonoBehaviour
{
    [Header("Placed by the builder")]
    public Partner partner;
    public Transform hydrant;
    [Tooltip("The carried stretcher's model. Empty = a plain one.")]
    public GameObject stretcherModel;
    [Tooltip("Points along the middle of the mission's streets, a metre or two apart: where a wedged vehicle is put back.")]
    public Vector3[] road = new Vector3[0];

    [Header("Finding people")]
    public float discoverRadius = 24f;
    public float pingDuration = 8f;
    [Tooltip("The Radyo speaks up about a live line from this far off (metres).")]
    public float warnRange = 45f;

    public static LandMission Instance { get; private set; }

    /// <summary>What RESCUE does now. Text is null if nothing.</summary>
    public LandAction Action { get; private set; }
    /// <summary>Where the vehicle the player drives is needed next. Text is null on foot, with a full ambulance, and when nothing is left for it.</summary>
    public VehicleJob NextJob { get; private set; }
    /// <summary>What the crew decided, for the report.</summary>
    public CrewDecisions Decisions { get; } = new CrewDecisions();
    readonly HashSet<string> taught = new HashSet<string>();

    /// <summary>One line, the first time something new comes up; never again in this mission.</summary>
    public void Teach(string line, float seconds = 4f) { if (taught.Add(line)) SetStatus(line, seconds); }

    /// <summary>The check of somebody hurt that is going on, or null.</summary>
    public TagCheck Check { get; private set; }
    /// <summary>Somebody in reach who has a tag and has not been moved: THROW checks them again. Null if nobody.</summary>
    public LandCase CheckAgain { get; private set; }
    [Tooltip("Places along the route that are clear of walls, poles and wires. Set by the builder.")]
    public Vector3[] openGround = new Vector3[0];
    /// <summary>From the warning until the shaking stops, on foot: the nearest open ground. Null otherwise.</summary>
    public Vector3? SafeSpot { get; private set; }
    /// <summary>How far that is to walk (metres), and whether the player is in the open where they are.</summary>
    public float SafeMetres { get; private set; }
    public bool InTheOpen { get; private set; }
    /// <summary>Down and covered where nothing can fall on them.</summary>
    public bool IsCovered => player != null && player.Covers && InTheOpen;
    /// <summary>Whoever goes with the player gets down too.</summary>
    public bool AllCover => Aftershock.Shaking || (player != null && player.Covers);
    /// <summary>0..1 while RESCUE is held.</summary>
    public float HoldProgress01 { get; private set; }
    /// <summary>Whoever the player has an arm round, or on the stretcher.</summary>
    public LandCase Burden { get; set; }
    public StretcherProp Stretcher { get { if (stretcher == null) stretcher = StretcherProp.Create(stretcherModel); return stretcher; } }

    // The same names as BoatTools, which has the boat's version of these.
    public bool FlashlightOn { get; private set; }
    /// <summary>Whoever the radio last spoke of. It only knows the circle they are in (<see cref="LandCase.SearchCentre"/>).</summary>
    public LandCase PingCase { get; private set; }
    /// <summary>Calling out and listening for an answer.</summary>
    public Listening Listening { get; } = new Listening();
    /// <summary>THROW on foot is CALL: there is somebody left to find, and the crew's hands are free.</summary>
    public bool CanCall { get; private set; }
    public LiveWireZone ZoneToCut { get; private set; }
    public string PowerPrompt { get; private set; }
    public bool PowerPromptIsWarning { get; private set; }
    public float RadioCooldownLeft => Mathf.Max(0f, radioReadyAt - Time.time);
    public float RadioCooldown01 { get { float all = RescueItems.Get(RescueItemId.Radio).cooldown; return all > 0f ? Mathf.Clamp01(RadioCooldownLeft / all) : 0f; } }

    /// <summary>Marks against a clean run.</summary>
    public int DebrisHits { get; private set; }
    public int Shocks { get; private set; }
    public int HardStrikes { get { int n = 0; foreach (var v in RescueVehicle.All) n += v.HardStrikes; return n; } }

    /// <summary>Somebody given over is still on the way in: the report waits for them.</summary>
    public bool Busy
    {
        get
        {
            foreach (var h in HandoverPoint.All) if (h.Busy) return true;
            foreach (var c in LandCase.All) if (c.State == LandCase.Step.GoingIn) return true;
            return false;
        }
    }

    /// <summary>The desk that is writing somebody down now, or any one with somebody waiting. Null if all are idle.</summary>
    public RegistrationDesk ActiveDesk
    {
        get
        {
            foreach (var h in HandoverPoint.All) if (h.Desk.Current != null) return h.Desk;
            return null;
        }
    }

    FootRescuer player;
    StretcherProp stretcher;
    float held, statusUntil, radioReadyAt, pingUntil, nextLookAt, lockedUntil;
    string status;
    bool statusIsRadio, letGo = true;
    Light torch;
    readonly List<LandAction> offers = new List<LandAction>();
    RescueVehicle briefed;
    int jobsLeft;
    bool briefDue;
    string brief;

    // Statics do not survive a script reload in Play mode; OnEnable runs again afterwards and Awake does not.
    void OnEnable() => Instance = this;
    void OnDisable() { if (Instance == this) Instance = null; }

    void Start()
    {
        player = FindFirstObjectByType<FootRescuer>();
        if (LoadoutState.Has(RescueItemId.Flashlight) && player != null)
        {
            torch = new GameObject("Flashlight").AddComponent<Light>();
            torch.transform.SetParent(player.transform, false);
            torch.type = LightType.Spot;
            torch.range = 30f;
            torch.spotAngle = 55f;
            torch.intensity = 12f;
            torch.color = new Color(1f, 0.96f, 0.86f);
            torch.enabled = false;
        }
    }

    public static RescueVehicle Vehicle(VehicleKind kind)
    {
        foreach (var v in RescueVehicle.All) if (v.kind == kind) return v;
        return null;
    }

    /// <summary>Whoever lies down needs the ambulance; everybody else can sit in the fire truck too. The tractor has no seat for anybody.</summary>
    static bool Suits(RescueVehicle v, LandCase who) => v.capacity > 0 && (v.kind == VehicleKind.Ambulance || !(who.Survivor.NeedsStretcher || who.IsCarried));

    /// <summary>The nearest vehicle that can take them and has a seat free (or, if asked, has none), or null.</summary>
    public static RescueVehicle RideFor(LandCase who, Vector3 from, float within, bool full = false)
    {
        RescueVehicle best = null;
        foreach (var v in RescueVehicle.All)
        {
            if (!Suits(v, who) || v.IsFull != full) continue;
            float d = v.DistanceTo(from);
            if (d <= within) { within = d; best = v; }
        }
        return best;
    }

    /// <summary>Somebody the crew has with them, on foot: held, carried, or walking along within a few steps. Null if nobody.</summary>
    public LandCase WithUs
    {
        get
        {
            if (Burden != null) return Burden;
            foreach (var c in LandCase.All)
                if (c.State == LandCase.Step.Following && c.Carrier == null && c.With == null && Flat(c.transform.position, player.transform.position) < 8f) return c;
            return null;
        }
    }

    // ------------------------------------------------------------------ what is said
    public void SetStatus(string text, float seconds = 2.5f)
    {
        status = text;
        statusIsRadio = false;
        statusUntil = Time.time + seconds;
    }

    /// <summary>Something heard over the radio, in words: every line of it is on screen.</summary>
    public void Radio(string text, float seconds)
    {
        SetStatus("Radio: " + text, seconds);
        statusIsRadio = true;
    }

    /// <summary>The message on show, or null.</summary>
    public string Status => Time.time < statusUntil ? status : null;
    /// <summary>The line on screen is the one about the jobs of the vehicle they are in.</summary>
    public bool IsBriefing => Status != null && status == brief;
    public PromptTone StatusTone => statusIsRadio ? PromptTone.Notice : PromptTone.Normal;

    public void HitByDebris(string text) { DebrisHits++; SetStatus(text, 2.5f); }

    public void Shocked(string text) { Shocks++; SetStatus(text, 3f); }

    /// <summary>What E would do right now ("to treat Rosing"), or null if nothing: the big button takes its name from it.</summary>
    public string MainAction => Action.blocked || (Aftershock.Shaking && !SafeSpot.HasValue) ? null : Action.text;

    /// <summary>One line for the prompt at the bottom of the screen.</summary>
    public string Prompt(out PromptTone tone)
    {
        tone = PromptTone.Normal;
        if (SafeSpot.HasValue)
        {
            tone = PromptTone.Warning;
            if (player.Covers) return InTheOpen ? "Stay down until it stops" : "Too close to a wall or a wire";
            return InTheOpen || Aftershock.Shaking ? InputHelper.Hold("E", "COVER") + " to take cover" : "Open ground is " + Mathf.CeilToInt(SafeMetres) + " m away";
        }
        if (Aftershock.CoverTime && player != null && player.IsMounted) { tone = PromptTone.Warning; return player.Vehicle.IsStopped ? "Stay inside until it stops" : "Stop in the open and stay inside"; }
        if (player != null && player.IsMounted && player.Vehicle.HeldForPeople) { tone = PromptTone.Warning; return "Somebody is in the way - wait or steer round them"; }
        if (player != null && player.IsMounted && player.Vehicle.Tied) { tone = PromptTone.Warning; return "The hose is out - get out and take it in before you drive off"; }
        if (FireGround.Instance != null && FireGround.Instance.Warning != null && (Action.text == null || Action.blocked)) { tone = PromptTone.Warning; return FireGround.Instance.Warning; }
        if (Action.text == null) return null;
        if (Action.blocked) { tone = PromptTone.Warning; return Action.text; }
        string button = HudShortPrompt.Button(Action.text, out _);
        return (Action.hold > 0f ? InputHelper.Hold("E", button) : InputHelper.Press("E", button)) + " " + Action.text;
    }

    /// <summary>What the THROW button does now: HOSE or LIFT, and the line that goes with it. Null if nothing.</summary>
    public string WorkPrompt(out bool warning)
    {
        warning = false;
        var v = player != null ? player.Vehicle : null;
        if (HandLine.InHand) return HandLine.Instance.Prompt(out warning);
        if (v == null) return null;
        if (v.Hose != null) return v.Hose.Prompt(out warning);
        if (v.Arm != null) return v.Arm.Prompt(out warning);
        if (NextJob.text == null || NextJob.before != null || v.DistanceTo(NextJob.at) > LandCase.AmbulanceNear) return null;
        return (v.IsStopped ? "Get out and " : "Stop here to ") + NextJob.text;
    }

    // ------------------------------------------------------------------ what each vehicle is for
    /// <summary>Everything left for this kind of vehicle: what can be done now before what has to wait, and the nearest first.</summary>
    public static List<VehicleJob> JobsFor(VehicleKind kind, Vector3 from)
    {
        var jobs = new List<VehicleJob>();
        foreach (var o in Obstacle.All)
            if (o.Wanted && o.ClearedBy == kind && o.Known) jobs.Add(new VehicleJob { text = o.Task, before = o.Before, at = o.JobAt });
        if (kind == VehicleKind.Ambulance)
            foreach (var c in LandCase.All)
            {
                if (c.State != LandCase.Step.Waiting || c.Carrier != null || !c.NeedsAmbulance) continue;
                var held = Obstacle.Holding(c.id);
                if (held != null && !held.Known) held = null;
                // Dispatch knows that somebody is hurt round there, not who nor where: both come with finding them.
                bool found = c.Survivor.Discovered;
                jobs.Add(new VehicleJob { text = found ? "fetch " + c.FirstName : "look for a patient", before = held != null ? held.First : null, at = found ? c.Middle : c.SearchCentre });
            }
        jobs.Sort((a, b) => a.before == null != (b.before == null) ? (a.before == null ? -1 : 1) : Flat(a.at, from).CompareTo(Flat(b.at, from)));
        return jobs;
    }

    /// <summary>As the HUD calls it: "fire truck".</summary>
    public static string NameOf(VehicleKind kind) { var v = Vehicle(kind); return v != null ? v.displayName : ""; }

    /// <summary>Finds the next job of the vehicle being driven, and says it on getting in and after each job done.</summary>
    void PlanJobs()
    {
        var v = player.Vehicle;
        var jobs = v != null ? JobsFor(v.kind, v.transform.position) : null;
        int left = jobs != null ? jobs.Count : 0;
        if (v != briefed)
        {
            briefDue = v != null;
            if (status == brief) statusUntil = 0f;          // out of it again: that line no longer concerns them
        }
        else if (left < jobsLeft) briefDue = true;
        briefed = v;
        jobsLeft = left;

        NextJob = left > 0 && !(v.kind == VehicleKind.Ambulance && v.IsFull) ? jobs[0] : default;
        var hose = v != null ? v.Hose : null;
        if (left > 0 && hose != null && hydrant != null && (hose.Water01 <= 0f || hose.IsFilling && hose.Water01 < 1f))
            NextJob = new VehicleJob { text = hose.connects ? "connect the hydrant" : "fill the tank", at = hydrant.position };

        // Whatever was just said is read first; and with a full ambulance the way to hand over is on screen, so the next job waits.
        if (!briefDue || Status != null || (left > 0 && NextJob.text == null)) return;
        briefDue = false;
        string name = char.ToUpperInvariant(v.displayName[0]) + v.displayName.Substring(1);
        if (NextJob.text != null)
            brief = name + ": " + left + (left == 1 ? " job. " : " jobs. ") + (NextJob.before != null ? "Waiting" : "Next") + ": " + NextJob.text
                      + (NextJob.before != null ? " (" + NextJob.before + ")" : "") + ", " + Mathf.RoundToInt(Flat(NextJob.at, v.transform.position)) + " m";
        else
        {
            string others = "";
            foreach (var other in RescueVehicle.All)
            {
                int n = JobsFor(other.kind, other.transform.position).Count;
                if (n > 0) others += (others == "" ? " Still needed: " : ", ") + other.displayName + " (" + n + ")";
            }
            brief = (Unfound != null ? "Nothing more that we know of for the " : "Nothing left for the ") + v.displayName + (v.capacity > v.Patients.Count ? ", but it can take passengers." : ".") + others;
        }
        SetStatus(brief, 5f);
    }

    // ------------------------------------------------------------------ each frame
    void Update()
    {
        var mission = RescueManager.Instance;
        if (player == null || mission == null || CutsceneHold.Active) return;
        if (Time.time >= nextLookAt) { nextLookAt = Time.time + 0.2f; Look(); PlanJobs(); }
        if (mission.GameOver) { EndCheck(); Listening.Stop(); Action = default; HoldProgress01 = 0f; player.Kneeling = player.Busy = false; return; }

        Tools();
        if (TakeCover()) return;
        Tagging();
        Hear();
        var before = Action.text;
        Action = Best();
        if (Action.text != before) held = 0f;               // one job's hold never counts towards the next
        Interact();
    }

    /// <summary>The nearest thing that can be done, what the player faces first, and only if there is none, the nearest reason why not.</summary>
    LandAction Best()
    {
        offers.Clear();
        if (Aftershock.Shaking || player.IsStumbling) return default;
        if (player.IsMounted) return InVehicle(player.Vehicle);
        if (Burden != null) return WithSomebody();

        LandAction a = default;
        var line = HandLine.Instance;
        if (HandLine.InHand) return line.Offer(player, out a) ? a : default;             // it takes both hands
        if (line != null && line.Offer(player, out a)) offers.Add(a);
        var truck = Vehicle(VehicleKind.FireTruck);
        if (truck != null && truck.Hose != null && truck.Hose.CanConnect && Flat(player.transform.position, hydrant.position) < 2.4f) offers.Add(Connecting(truck.Hose));
        if (Check != null) return Check.Who.OfferTreatment(ref a) && !a.blocked ? a : default;       // hands on the one they are kneeling by
        foreach (var c in LandCase.All) if (c.Offer(player, out a)) offers.Add(a);
        foreach (var o in Obstacle.All) if (o.Offer(player, out a)) offers.Add(a);
        foreach (var h in Helpers.All) if (h.Offer(player, out a)) offers.Add(a);
        // Somebody who walks may ride too, in any vehicle that has room.
        foreach (var v in RescueVehicle.All)
        {
            if (v.IsFull || Flat(player.transform.position, v.RearPoint) > 2.2f) continue;
            foreach (var c in LandCase.All)
                if (c.State == LandCase.Step.Following && c.Carrier == null && c.With == null && Flat(c.transform.position, v.RearPoint) < 6f)
                {
                    var rider = c;
                    var ride = v;
                    offers.Add(new LandAction { text = "to load " + c.FirstName, hold = 1f, at = v.RearPoint, done = () => rider.Load(ride) });
                    break;
                }
        }

        bool found = false;
        float best = float.MaxValue;
        LandAction chosen = default;
        foreach (var o in offers)
        {
            // Of two people side by side, the one the player faces: up to a metre and a half in it.
            float facing = Vector3.Dot(player.transform.forward, Vector3.ProjectOnPlane(o.at - player.transform.position, Vector3.up).normalized);
            float d = Flat(o.at, player.transform.position) - facing * 0.75f + (o.blocked ? 100f : 0f);
            if (d < best) { best = d; chosen = o; found = true; }
        }
        // Getting in is always possible beside a vehicle, unless somebody nearer needs something that can be done.
        if (!found || chosen.blocked)
            foreach (var v in RescueVehicle.All)
                if (v.DistanceTo(player.transform.position) < 1.7f && Mathf.Abs(v.transform.position.y - player.transform.position.y) < 1.5f)
                {
                    var ride = v;
                    return new LandAction { text = "to drive the " + v.displayName, at = v.transform.position, done = () => ride.Enter(player) };
                }
        return chosen;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    LandAction InVehicle(RescueVehicle v)
    {
        var reset = new LandAction { text = "to reset the " + v.displayName, hold = 1.5f, done = v.PutBack };
        if (!v.IsStopped || v.IsWorking) return v.IsWedged ? reset : default;
        foreach (var p in HandoverPoint.All)
        {
            if (p.DistanceTo(v.transform.position) > p.vehicleRange) continue;
            foreach (var c in v.Patients)
            {
                if (!p.Takes(c.GoesTo)) continue;
                var who = c;
                var to = p;
                return new LandAction { text = "to hand over " + c.FirstName, hold = 1f, done = () => who.HandOver(to, v) };
            }
        }
        if (v.Hose != null && v.Hose.CanConnect)
        {
            // The way out of the cab stays open beside the hydrant.
            var a = Connecting(v.Hose);
            a.text += " - tap to get out";
            a.tap = () => v.Exit(player);
            return a;
        }
        return v.IsWedged ? reset : new LandAction { text = "to get out", done = () => v.Exit(player) };
    }

    LandAction Connecting(FireHose hose) => new LandAction { text = "to connect the hydrant", hold = 3f, at = hydrant.position, done = hose.Connect };

    LandAction WithSomebody()
    {
        var who = Burden;
        // Carried out of the smoke, they are treated before anything else.
        if (who.State == LandCase.Step.InArms && !who.Survivor.Treated && LoadoutState.Has(RescueItemId.FirstAid))
            return new LandAction { text = "to set " + who.FirstName + " down", hold = 0.8f, done = who.SetDown };
        foreach (var p in HandoverPoint.All)
            if (p.Takes(who.GoesTo) && p.DistanceTo(player.transform.position) < p.footRange)
                return new LandAction { text = "to hand over " + who.FirstName, hold = 1f, done = () => who.HandOver(p, null) };
        foreach (var v in RescueVehicle.All)
        {
            if (!v.IsStopped || v.IsFull || !Suits(v, who) || Flat(player.transform.position, v.RearPoint) > 2.8f) continue;
            var ride = v;
            return new LandAction { text = "to load " + who.FirstName, hold = 1.5f, done = () => who.Load(ride) };
        }
        foreach (var h in Helpers.All) if (h.Offer(player, out var ask)) return ask;
        return new LandAction { text = "to set " + who.FirstName + " down", hold = 1.2f, done = who.SetDown };
    }

    void Interact()
    {
        bool down = InputHelper.InteractHeld() && !InputHelper.GameplayLocked;
        if (!down) letGo = true;
        bool can = Action.text != null && !Action.blocked && letGo && Time.time >= lockedUntil;
        bool busy = false;
        if (can && Action.hold <= 0f)
        {
            held = 0f;
            if (InputHelper.InteractPressed()) Do();
        }
        else if (can && down)
        {
            held += Time.deltaTime;
            busy = !player.IsMounted;
            if (held >= Action.hold) { busy = false; Do(); }
        }
        else
        {
            bool tapped = can && held > 0f && held < 0.35f;
            held = 0f;
            if (tapped && Action.tap != null) { letGo = false; Action.tap(); return; }
        }
        HoldProgress01 = can && Action.hold > 0f ? Mathf.Clamp01(held / Action.hold) : 0f;
        player.Busy = busy;
        // Nobody kneels to somebody who stands: they are seen to on their feet.
        player.Kneeling = Check != null && Check.Who.Lies || (busy && Action.kneel);
        player.WorkAt = Check != null ? Check.Who.Middle : Action.at;
        if (!busy || !Action.hands) return;
        Vector3 to = Vector3.ProjectOnPlane(Action.at - player.transform.position, Vector3.up), way = to.normalized;
        if (Vector3.Dot(way, player.transform.forward) < 0.5f) return;          // not behind their own back
        Vector3 on = player.transform.position + way * Mathf.Clamp(to.magnitude - 0.2f, 0.25f, 0.5f) + Vector3.up * 1.15f, apart = Vector3.Cross(Vector3.up, way) * 0.1f;
        player.Hands = (on - apart, on + apart);
    }

    void Do()
    {
        var done = Action.done;
        held = 0f;
        letGo = false;                  // the same press never runs on into the next thing
        lockedUntil = Time.time + 0.25f;
        Action = default;
        done?.Invoke();
    }

    // ------------------------------------------------------------------ taking cover
    /// <summary>On their feet or under something for longer than this while it shakes, and it costs them (seconds). The first second is for getting down.</summary>
    const float TooLongUp = 1.5f, FirstSecond = 1f;
    float upFor, lookedAt;
    LineRenderer ring;

    /// <summary>From the warning on, the big button is COVER. Returns true while that is all the player can do.</summary>
    bool TakeCover()
    {
        var was = Decisions.shelter;
        if (Aftershock.CoverTime) { Listening.Stop(); CanCall = false; }
        else
        {
            if (!SafeSpot.HasValue) return false;
            SafeSpot = null;
            player.Covers = player.Busy = false;
            letGo = false;                          // still holding E: that press was for COVER
            lockedUntil = Time.time + 0.25f;
            ShowRing();
            return false;
        }
        if (player.IsMounted)
        {
            SafeSpot = null;
            player.Covers = false;
            ShowRing();
            if (Aftershock.Shaking && was == CrewDecisions.Shelter.None) Decisions.shelter = CrewDecisions.Shelter.StayedInVehicle;
            return false;
        }

        if (!SafeSpot.HasValue || Time.time >= lookedAt)
        {
            lookedAt = Time.time + 0.3f;
            InTheOpen = OpenGround.IsOpen(player.transform.position);
            SafeSpot = OpenGround.Nearest(openGround, player.transform.position, out var place, out float metres) ? place : player.transform.position;
            SafeMetres = metres < float.MaxValue ? metres : 0f;
            ShowRing();
        }
        EndCheck();
        CheckAgain = null;
        HoldProgress01 = held = 0f;
        player.Kneeling = false;
        player.Covers = player.Busy = InputHelper.InteractHeld() && !player.IsStumbling && !InputHelper.GameplayLocked;
        Action = new LandAction { text = "to take cover", at = player.transform.position, hold = 1f };
        if (!Aftershock.Shaking) return true;

        float since = MissionDefinition.Current.aftershockSeconds - Aftershock.SecondsLeft;
        if (since > FirstSecond && Aftershock.SecondsLeft > 1f && !IsCovered) upFor += Time.deltaTime;
        if (was < CrewDecisions.Shelter.NotCovered && upFor > TooLongUp)
        {
            Decisions.shelter = player.Covers ? CrewDecisions.Shelter.UnderSomething : CrewDecisions.Shelter.NotCovered;
            SetStatus(player.Covers ? "Too close to a wall! Go to open ground." : "It threw you off your feet! Get down and cover your head.", 3f);
            player.Covers = player.Busy = false;
            player.Stumble(1.2f);
        }
        else if (was == CrewDecisions.Shelter.None && IsCovered) Decisions.shelter = CrewDecisions.Shelter.Covered;
        return true;
    }

    /// <summary>A green ring on the road round the open ground, over the paint. It stays still, for Reduce Motion.</summary>
    void ShowRing()
    {
        if (ring == null)
        {
            if (!SafeSpot.HasValue) return;
            ring = new GameObject("Open ground").AddComponent<LineRenderer>();
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.alignment = LineAlignment.TransformZ;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 32;
            ring.widthMultiplier = 0.22f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.sharedMaterial = ProceduralArt.Unlit(UiTheme.Green);
            for (int i = 0; i < 32; i++) ring.SetPosition(i, new Vector3(Mathf.Cos(i * Mathf.PI / 16f), Mathf.Sin(i * Mathf.PI / 16f), 0f) * 1.5f);
        }
        ring.gameObject.SetActive(SafeSpot.HasValue);
        if (SafeSpot.HasValue) ring.transform.position = SafeSpot.Value + Vector3.up * 0.14f;
    }

    // ------------------------------------------------------------------ giving the tag
    /// <summary>Kneels by somebody who lies there, or stands before them, and looks: the signs come up, then the tags.</summary>
    public void StartCheck(LandCase who)
    {
        EndCheck();
        Check = new TagCheck(who, player.transform.position);
        foreach (var c in who.Together()) c.Survivor.Discovered = true;
        who.Showing = Check.Right;
        player.LookCloseAt(who.Middle);
        if (who.Lies || player.Animator == null) return;
        player.Animator.LookTarget = who.Face;
        player.Animator.Overlays |= PoseOverlay.HeadLook;
    }

    void EndCheck()
    {
        if (Check == null) return;
        if (Check.Who != null) Check.Who.StopShowing();
        Check = null;
        player.LookAway();
        if (player.Animator != null) player.Animator.Overlays &= ~PoseOverlay.HeadLook;
    }

    void Tagging()
    {
        bool onFoot = !player.IsMounted && Burden == null && !HandLine.InHand && !Aftershock.Shaking && !player.IsStumbling;
        CheckAgain = null;
        if (onFoot && Check == null)
            foreach (var c in LandCase.All)
                if (c.CanRetag && Flat(c.Middle, player.transform.position) < LandCase.Reach) CheckAgain = c;
        if (CheckAgain != null && InputHelper.ThrowPressed()) { StartCheck(CheckAgain); return; }
        if (Check == null) return;
        // Walking off, or anything that throws them off it, leaves the tag as it was.
        if (!onFoot || Check.LeftBy(player.transform.position)) { EndCheck(); return; }
        if (!Check.Ready) return;
        for (var tag = Triage.Green; tag <= Triage.Red; tag++)
        {
            if (!InputHelper.TagPressed(tag)) continue;
            Check.Who.TagAfterSigns(tag, Check.Right);
            EndCheck();
            return;
        }
    }

    // ------------------------------------------------------------------ the crew's tools
    void Look()
    {
        float r = discoverRadius * (FlashlightOn ? 1.5f : 1f);
        Vector3 eye = player != null ? player.EyePoint : transform.position;
        foreach (var s in Survivor.All)
        {
            if (s == null) continue;
            if (s.IsRescued) { s.InView = false; continue; }
            Vector3 head = s.SightPoint;
            s.InView = (head - eye).sqrMagnitude <= r * r && LineOfSight.Clear(eye, head) && !Hides(s);
            if (s.InView) s.Discovered = true;
        }
        if (player == null || player.IsMounted) return;
        foreach (var c in LandCase.All)
            if (c.IsUnfound && c.answersWithin > 0f && Flat(c.SearchCentre, player.transform.position) < c.SearchRadius)
                Teach("Somebody is near here. " + InputHelper.Press("T", "CALL") + ", then stand still and listen.", 5f);
    }

    static bool Hides(Survivor s) => FireGround.Instance != null && s.TryGetComponent<LandCase>(out var c) && HidingPlaces.Conceals(c.id);

    /// <summary>The nearest person nobody has found yet, or null if everybody is.</summary>
    LandCase Unfound
    {
        get
        {
            LandCase best = null;
            float nearest = float.MaxValue;
            foreach (var c in LandCase.All)
            {
                if (!c.IsUnfound) continue;
                float d = Flat(c.SearchCentre, player.transform.position);
                if (d < nearest) { nearest = d; best = c; }
            }
            return best;
        }
    }

    void Hear()
    {
        CanCall = !player.IsMounted && Burden == null && !HandLine.InHand && Check == null && CheckAgain == null && !player.IsStumbling && Unfound != null;
        if (CanCall && InputHelper.ThrowPressed())
        {
            if (Listening.ReadyIn > 0f) SetStatus("Give them time to answer - " + Mathf.CeilToInt(Listening.ReadyIn) + " s", 1.5f);
            else Listening.Call(this, player.transform.position);
        }
        Listening.Tick(this, player.transform.position, !player.IsMounted && Burden == null && Check == null && !player.IsStumbling);
        player.Calls = Listening.Calling;
    }

    /// <summary>Somebody knocked close by: everybody within reach of the ear is found, and what shuts them in is known.</summary>
    public void FoundByListening(Vector3 at, float within)
    {
        var names = new List<string>();
        Obstacle shut = null;
        foreach (var c in new List<LandCase>(LandCase.All))
        {
            if (!c.IsUnfound || Vector3.Distance(c.transform.position, at) > within || HidingPlaces.Conceals(c.id)) continue;
            foreach (var one in c.Together()) one.Survivor.Discovered = true;
            names.Add(c.FirstName);
            Decisions.heard.Add(c.FirstName);
            if (Obstacle.Holding(c.id) is Obstacle o && o.shutsThemIn) shut = o;
        }
        string who = names.Count > 1 ? string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1] : names[0];
        SetStatus("You found " + who + "!" + (shut != null ? " " + shut.Hint : ""), 5f);
    }

    void Tools()
    {
        if (torch != null) torch.transform.SetPositionAndRotation(player.EyePoint, Quaternion.LookRotation(player.LookDirection));
        if (InputHelper.FlashlightPressed())
        {
            if (player.IsMounted) player.Vehicle.ToggleHeadlights();
            else if (torch != null)
            {
                FlashlightOn = !FlashlightOn;
                if (FlashlightOn) LoadoutState.RegisterUse(RescueItemId.Flashlight);
            }
        }
        if (torch != null) torch.enabled = FlashlightOn && !player.IsMounted;
        if (LoadoutState.Has(RescueItemId.Radio) && InputHelper.RadioPressed()) Ping();
        if (PingCase != null && (!PingCase.IsUnfound || Time.time > pingUntil)) PingCase = null;
        Power();
        if (InputHelper.PowerCutPressed()) TryRequestCut();
    }

    void Ping()
    {
        if (Time.time < radioReadyAt) { SetStatus("Radio recharging - " + Mathf.CeilToInt(RadioCooldownLeft) + "s"); return; }
        var best = Unfound;
        if (best == null) { SetStatus("Radio: every resident is already accounted for."); return; }
        PingCase = best;
        best.NarrowSearch();
        pingUntil = Time.time + pingDuration;
        radioReadyAt = Time.time + RescueItems.Get(RescueItemId.Radio).cooldown;
        LoadoutState.RegisterUse(RescueItemId.Radio);
        var room = FireGround.Instance != null ? FireGround.Instance.RoomAt(best.Middle) : null;
        SetStatus(room != null ? "Radio: somebody is in the " + room.name + " of the " + room.unit.title + "." : "Radio: somebody is inside the small circle. Go there and call.", 4f);
    }

    void Power()
    {
        ZoneToCut = null;
        PowerPrompt = null;
        PowerPromptIsWarning = false;
        LiveWireZone zone = null;
        float edge = warnRange;
        foreach (var z in LiveWireZone.All)
        {
            if (z == null || !z.IsLive) continue;
            float d = z.DistanceToEdge(player.EyePoint);
            if (d <= edge) { edge = d; zone = z; }
        }
        if (zone == null) return;
        if (zone.CutRequested) PowerPrompt = "Power company: the line will be cut in " + Mathf.CeilToInt(zone.CutTimeLeft) + " s - keep clear";
        else if (!LoadoutState.Has(RescueItemId.Radio))
        {
            PowerPrompt = "Live wire ahead - no Radio packed to have the power cut. Keep clear of it";
            PowerPromptIsWarning = true;
        }
        else if (edge > zone.requestRange) PowerPrompt = "Live wire " + Mathf.RoundToInt(edge) + " m off - close in to radio it";
        else
        {
            PowerPrompt = "Live wire - " + (InputHelper.TouchActive ? "tap POWER CUT" : "press C") + " to have the power cut (Radio)";
            ZoneToCut = zone;
        }
    }

    /// <summary>Asks for the nearest live line in reach of the Radyo to be cut.</summary>
    public bool TryRequestCut()
    {
        if (ZoneToCut == null || !ZoneToCut.RequestCut()) return false;
        LoadoutState.RegisterUse(RescueItemId.Radio);
        Radio("power company notified - the line will be cut in " + Mathf.CeilToInt(ZoneToCut.cutDelay) + " s.", 3f);
        return true;
    }

    /// <summary>The crew is on its way to this place with somebody it takes.</summary>
    public bool HasSomebodyFor(Vector3 at)
    {
        foreach (var c in LandCase.All)
            if (c.State == LandCase.Step.GoingIn || c.InTow) { if (Flat(c.transform.position, at) < 26f) return true; }
            else if (c.State == LandCase.Step.Loaded && Flat(c.transform.position, at) < 26f) return true;
        return false;
    }
}
