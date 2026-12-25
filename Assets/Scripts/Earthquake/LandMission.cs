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
    /// <summary>0..1 while RESCUE is held.</summary>
    public float HoldProgress01 { get; private set; }
    /// <summary>Whoever the player has an arm round, or on the stretcher.</summary>
    public LandCase Burden { get; set; }
    public StretcherProp Stretcher { get { if (stretcher == null) stretcher = StretcherProp.Create(stretcherModel); return stretcher; } }

    // The same names as BoatTools, which has the boat's version of these.
    public bool FlashlightOn { get; private set; }
    public Survivor PingTarget { get; private set; }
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
    static bool Suits(RescueVehicle v, LandCase who) => v.capacity > 0 && (v.kind == VehicleKind.Ambulance || !who.Survivor.NeedsStretcher);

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
                if (c.State == LandCase.Step.Following && c.Carrier == null && Flat(c.transform.position, player.transform.position) < 8f) return c;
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
    public PromptTone StatusTone => statusIsRadio ? PromptTone.Notice : PromptTone.Normal;

    public void HitByDebris(string text) { DebrisHits++; SetStatus(text, 2.5f); }

    public void Shocked(string text) { Shocks++; SetStatus(text, 3f); }

    /// <summary>What E would do right now ("to treat Rosing"), or null if nothing: the big button takes its name from it.</summary>
    public string MainAction => Action.blocked || Aftershock.Shaking ? null : Action.text;

    /// <summary>One line for the prompt at the bottom of the screen.</summary>
    public string Prompt(out PromptTone tone)
    {
        tone = PromptTone.Normal;
        if (Aftershock.Shaking) { tone = PromptTone.Warning; return "DUCK, COVER, HOLD"; }
        if (player != null && player.IsMounted && player.Vehicle.HeldForPeople) { tone = PromptTone.Warning; return "Somebody is in the way - wait or steer round them"; }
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
            if (!o.Cleared && o.ClearedBy == kind) jobs.Add(new VehicleJob { text = o.Task, before = o.Before, at = o.transform.position });
        if (kind == VehicleKind.Ambulance)
            foreach (var c in LandCase.All)
            {
                if (c.State != LandCase.Step.Waiting || c.Carrier != null || !c.NeedsAmbulance) continue;
                var held = Obstacle.Holding(c.id);
                // Dispatch knows that somebody is hurt there, not who: the name comes with finding them.
                jobs.Add(new VehicleJob { text = "fetch " + (c.Survivor.Discovered ? c.FirstName : "a patient"), before = held != null ? NameOf(held.ClearedBy) + " first" : null, at = c.Middle });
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
            NextJob = new VehicleJob { text = "fill the tank", at = hydrant.position };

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
            brief = "Nothing left for the " + v.displayName + (v.capacity > v.Patients.Count ? ", but it can take passengers." : ".") + others;
        }
        SetStatus(brief, 5f);
    }

    // ------------------------------------------------------------------ each frame
    void Update()
    {
        var mission = RescueManager.Instance;
        if (player == null || mission == null || CutsceneHold.Active) return;
        if (Time.time >= nextLookAt) { nextLookAt = Time.time + 0.2f; Look(); PlanJobs(); }
        if (mission.GameOver) { Action = default; HoldProgress01 = 0f; player.Kneeling = player.Busy = false; return; }

        Tools();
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

        LandAction a;
        foreach (var c in LandCase.All) if (c.Offer(player, out a)) offers.Add(a);
        foreach (var o in Obstacle.All) if (o.Offer(player, out a)) offers.Add(a);
        // Somebody who walks may ride too, in any vehicle that has room.
        foreach (var v in RescueVehicle.All)
        {
            if (v.IsFull || Flat(player.transform.position, v.RearPoint) > 2.2f) continue;
            foreach (var c in LandCase.All)
                if (c.State == LandCase.Step.Following && c.Carrier == null && Flat(c.transform.position, v.RearPoint) < 6f)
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
                if (c.GoesTo != p.takes) continue;
                var who = c;
                var to = p;
                return new LandAction { text = "to hand over " + c.FirstName, hold = 1f, done = () => who.HandOver(to, v) };
            }
        }
        return v.IsWedged ? reset : new LandAction { text = "to get out", done = () => v.Exit(player) };
    }

    LandAction WithSomebody()
    {
        var who = Burden;
        foreach (var p in HandoverPoint.All)
            if (p.takes == who.GoesTo && p.DistanceTo(player.transform.position) < p.footRange)
                return new LandAction { text = "to hand over " + who.FirstName, hold = 1f, done = () => who.HandOver(p, null) };
        foreach (var v in RescueVehicle.All)
        {
            if (!v.IsStopped || v.IsFull || !Suits(v, who) || Flat(player.transform.position, v.RearPoint) > 2.8f) continue;
            var ride = v;
            return new LandAction { text = "to load " + who.FirstName, hold = 1.5f, done = () => who.Load(ride) };
        }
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
        else held = 0f;
        HoldProgress01 = can && Action.hold > 0f ? Mathf.Clamp01(held / Action.hold) : 0f;
        player.Busy = busy;
        player.Kneeling = busy && Action.kneel;
        player.WorkAt = Action.at;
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
            s.InView = (head - eye).sqrMagnitude <= r * r && LineOfSight.Clear(eye, head);
            if (s.InView) s.Discovered = true;
        }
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
        if (PingTarget != null && (PingTarget.IsRescued || Time.time > pingUntil)) PingTarget = null;
        Power();
        if (InputHelper.PowerCutPressed()) TryRequestCut();
    }

    void Ping()
    {
        if (Time.time < radioReadyAt) { SetStatus("Radio recharging - " + Mathf.CeilToInt(RadioCooldownLeft) + "s"); return; }
        Survivor best = null;
        float nearest = float.MaxValue;
        foreach (var s in Survivor.All)
        {
            if (s == null || s.IsRescued || s.Discovered) continue;
            float d = (s.transform.position - player.transform.position).sqrMagnitude;
            if (d < nearest) { nearest = d; best = s; }
        }
        if (best == null) { SetStatus("Radio: every resident is already accounted for."); return; }
        PingTarget = best;
        pingUntil = Time.time + pingDuration;
        radioReadyAt = Time.time + RescueItems.Get(RescueItemId.Radio).cooldown;
        LoadoutState.RegisterUse(RescueItemId.Radio);
        SetStatus("Radio: resident located - follow the marker.");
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
