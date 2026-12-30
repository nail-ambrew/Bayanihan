using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Something the player can do right here with RESCUE.</summary>
public struct LandAction
{
    /// <summary>What it does, after "Hold TREAT": "to treat Rosing". Or, if blocked, the whole line saying why not.</summary>
    public string text;
    /// <summary>Seconds to hold. 0 = one press.</summary>
    public float hold;
    /// <summary>It cannot be done yet, and the text says why.</summary>
    public bool blocked;
    /// <summary>If blocked: the vehicle to bring here, for the HUD to point at.</summary>
    public VehicleKind bring;
    /// <summary>Down on one knee for it.</summary>
    public bool kneel;
    /// <summary>Both hands on somebody who stands.</summary>
    public bool hands;
    public Vector3 at;
    public System.Action done;
    /// <summary>What a short tap does instead of the hold, if anything.</summary>
    public System.Action tap;
}

/// <summary>
/// One resident of a mission on land, from waiting to safe: found, checked, treated, freed, then walked, supported or carried
/// to where their tag sends them, and registered there. It sits beside the Survivor, which keeps who they are, their needs
/// and their condition; everything about moving them is here.
/// </summary>
[RequireComponent(typeof(Survivor))]
public class LandCase : MonoBehaviour
{
    public enum Step { Waiting, Following, Supported, OnStretcher, Loaded, GoingIn, HandedOver, Safe, InArms }

    public string id;
    [Tooltip("The id of whoever carries this one.")]
    public string carriedBy;
    public VehicleKind vehicles;
    [Tooltip("The crew has to carry them.")]
    public bool overcome;
    public string note, call;
    [Tooltip("What a check shows (ResidentSpec.signs). Empty = the quick check.")]
    public string[] signs = new string[0];

    [Tooltip("From how far they hear a call and knock back (metres).")]
    public float answersWithin = Listening.Far;

    /// <summary>Nobody has found them yet. A baby in arms is found with whoever carries it.</summary>
    public bool IsUnfound => Carrier == null && !Survivor.Discovered && !Survivor.IsRescued;
    /// <summary>What their knocking sounds like: on a door, on a gate or on concrete.</summary>
    public QuakeSound Knocks => Survivor.situation == Situation.BehindDebris ? QuakeSound.KnockWood : Survivor.situation == Situation.Pinned ? QuakeSound.KnockConcrete : QuakeSound.KnockMetal;
    /// <summary>Until they are found, the crew only knows this circle: they are somewhere in it, never in its middle.</summary>
    public float SearchRadius { get; private set; } = 25f;
    public Vector3 SearchCentre
    {
        get
        {
            int n = 0;
            foreach (char ch in id) n = n * 31 + ch;
            return transform.position + Quaternion.Euler(0f, n % 360, 0f) * Vector3.forward * (SearchRadius * 0.6f);
        }
    }
    /// <summary>The radio knows a little more.</summary>
    public void NarrowSearch() => SearchRadius = 10f;

    /// <summary>Everybody the mission is about.</summary>
    public static readonly List<LandCase> All = new List<LandCase>();

    public Step State { get; private set; } = Step.Waiting;
    public Survivor Survivor { get; private set; }
    public ResidentRecord Record => RescueManager.Instance != null && RescueManager.Instance.Roster != null ? RescueManager.Instance.Roster.Find(Survivor) : null;
    /// <summary>Whoever carries this one in their arms, or null.</summary>
    public LandCase Carrier { get; private set; }
    /// <summary>The crew has reached and checked them.</summary>
    public bool Assessed { get; private set; }
    /// <summary>The player reads three signs and gives the tag. Otherwise a quick check gives it.</summary>
    public bool HasSigns => signs != null && signs.Length == 3 * TagCheck.Signs;
    /// <summary>What this one shows for a tag: 0 walking, 1 breathing, 2 answering.</summary>
    public string Sign(Triage tag, int sign) => signs[(int)tag * TagCheck.Signs + sign];
    /// <summary>The tag the rules give right now, by the most urgent of those who move together.</summary>
    public Triage MostUrgent { get { var most = Triage.Green; foreach (var c in Together()) if (c.Survivor.Triage > most) most = c.Survivor.Triage; return most; } }
    /// <summary>Checked, and not yet moved: they can be checked again and the tag changed.</summary>
    public bool CanRetag => HasSigns && Assessed && State == Step.Waiting && !Survivor.IsRescued;
    /// <summary>While they are being checked: the tag their body shows the signs of.</summary>
    public Triage? Showing { get; set; }
    /// <summary>Where they are to go: by the tag they were given when the crew checked them.</summary>
    public Triage GoesTo { get; private set; }
    /// <summary>The vehicle that freed them, for the report.</summary>
    public VehicleKind FreedBy { get; private set; }
    /// <summary>How they came in, for the report.</summary>
    public VehicleKind CameIn { get; private set; }
    public bool CameByStretcher { get; private set; }
    public string FirstName => Survivor.DisplayName.Split(' ')[0];
    public bool NeedsAmbulance => (vehicles & VehicleKind.Ambulance) != 0 || Survivor.NeedsStretcher || IsCarried;
    /// <summary>They cannot walk, and this mission has no stretcher: the player carries them out in their arms.</summary>
    public bool IsCarried => MissionDefinition.Current.carryInArms && (overcome || Survivor.IsCritical);
    /// <summary>Somebody registered at the hall has asked after them.</summary>
    public bool AskedFor { get; set; }
    /// <summary>Lying hurt, not standing.</summary>
    public bool Lies { get; private set; }
    /// <summary>Where vehicles and falling pieces must not go.</summary>
    public bool IsOnTheStreet => isActiveAndEnabled && Carrier == null && State != Step.Loaded && State != Step.Safe;
    /// <summary>What they are shut in, pinned or cut off by, or null. Whoever has been taken out once stays out, even set down on the street while their home flares up.</summary>
    public Obstacle HeldBy => Survivor.InCare ? null : Obstacle.Holding(id);
    /// <summary>The neighbours who have them just now, or null.</summary>
    public Helpers With
    {
        get => with;
        set
        {
            if (value != null && State == Step.OnStretcher) LetGo();
            with = value;
        }
    }
    Helpers with;
    /// <summary>The ground under them.</summary>
    public Vector3 Feet => Ground(transform.position);
    /// <summary>The crew has them, or the neighbours, and they still have to be given over.</summary>
    public bool InTow => State == Step.Following || State == Step.Supported || State == Step.OnStretcher || State == Step.InArms;

    /// <summary>How near the crew has to be, and how near the ambulance (metres).</summary>
    public const float Reach = 2.3f, AmbulanceNear = 12f, WavedInFrom = 20f;

    readonly List<LandCase> group = new List<LandCase>();
    CharacterAnimator anim;
    NavMeshAgent agent;
    HandoverPoint point;
    Transform spot;
    float nextPlanAt, shown, side = 1f;
    Vector3 last;
    GameObject bundle;

    LandMission Mission => LandMission.Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDestroy() => All.Remove(this);

    void Awake() => Survivor = GetComponent<Survivor>();

    void Start()
    {
        if (!string.IsNullOrEmpty(carriedBy)) Carrier = All.Find(c => c.id == carriedBy);
        group.Add(this);
        foreach (var c in All) if (c != this && c.carriedBy == id) group.Add(c);
        var visual = GetComponent<SurvivorVisual>();
        anim = visual != null ? visual.Animator : null;
        if (Carrier != null)
        {
            transform.SetParent(Carrier.transform, false);
            transform.localPosition = Vector3.zero;
            return;
        }
        if (group.Count > 1) MakeBundle();
        bool hides = HidingPlaces.Conceals(id);
        Lies = Survivor.situation == Situation.Pinned || IsCarried || hides;
        if (Lies)
        {
            StretcherProp.LayDown(transform, anim, hides ? transform.position : Ground(transform.position), transform.forward);
            if (anim != null) anim.Overlays |= PoseOverlay.Limp;       // no waving from the ground
        }
        else Stand();
        last = transform.position;
    }

    /// <summary>This one, and whoever they carry.</summary>
    public List<LandCase> Together() => Carrier != null ? Carrier.group : group;

    /// <summary>A small wrapped bundle in the crook of the arms: there is no baby in the character library, and no body is needed.</summary>
    void MakeBundle()
    {
        var chest = anim != null ? anim.Bone("Chest") : null;
        if (chest == null) return;
        bundle = new GameObject("Bundle");
        var cloth = ProceduralArt.Lit(new Color(0.94f, 0.86f, 0.62f));
        Blob(new Vector3(0f, 0f, 0f), new Vector3(0.17f, 0.34f, 0.17f), 78f, cloth);
        Blob(new Vector3(0.17f, 0.05f, 0f), new Vector3(0.14f, 0.14f, 0.14f), 0f, ProceduralArt.Lit(new Color(0.72f, 0.52f, 0.38f)));
        Blob(new Vector3(0.19f, 0.06f, -0.02f), new Vector3(0.17f, 0.17f, 0.15f), 0f, cloth);
        GameplayQuality.DropFarOff(bundle, 0.004f);
    }

    void Blob(Vector3 at, Vector3 size, float roll, Material material)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(b.GetComponent<Collider>());
        b.transform.SetParent(bundle.transform, false);
        b.transform.localPosition = at;
        b.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        b.transform.localScale = size;
        b.GetComponent<Renderer>().sharedMaterial = material;
    }

    void LateUpdate()
    {
        if (Showing.HasValue && anim != null)
        {
            // Red: quick breaths and the head hanging. Otherwise they lift their head and look at whoever is asking.
            bool red = Showing.Value == Triage.Red;
            anim.Overlays = (anim.Overlays & ~(PoseOverlay.WaveForHelp | PoseOverlay.Limp | PoseOverlay.HeadLook)) | (red ? PoseOverlay.FastBreath | PoseOverlay.Limp : PoseOverlay.HeadLook);
            if (!red) anim.LookTarget = FootRescuer.Instance.EyePoint - Vector3.up * 0.6f;
        }
        if (bundle == null || anim == null) return;
        var chest = anim.Bone("Chest");
        float face = anim.ForwardSign();
        bundle.transform.SetPositionAndRotation(chest.position + anim.transform.forward * (0.2f * face) + Vector3.up * 0.02f, anim.transform.rotation);
        bundle.SetActive(anim.gameObject.activeInHierarchy);
        anim.LeftHandPoint = bundle.transform.position - anim.transform.right * (0.1f * face) - Vector3.up * 0.07f;
        anim.RightHandPoint = bundle.transform.position + anim.transform.right * (0.1f * face) - Vector3.up * 0.07f;
        anim.Overlays = (anim.Overlays | PoseOverlay.HoldOn) & ~PoseOverlay.WaveForHelp;
    }

    // ------------------------------------------------------------------ what the crew can do
    /// <summary>The next thing to do for them, if the crew stands close enough.</summary>
    public bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (State != Step.Waiting || Carrier != null || HidingPlaces.Conceals(id)) return false;
        var held = HeldBy;
        bool shut = held != null && held.shutsThemIn;
        if (shut && !held.Known) return false;          // a door like any other, until somebody answers from behind it
        Vector3 at = shut ? held.StandAt : Middle;
        Vector3 d = by.transform.position - at;
        d.y = 0f;
        float near = shut ? 5f : Reach;
        if (d.sqrMagnitude > near * near) return false;
        a.at = at;

        if (shut) return Block(ref a, held.Hint);
        var restless = Restless.For(id);
        if (restless != null) { a.text = "to stop " + FirstName; a.hold = 0.4f; a.done = restless.Stop; return true; }
        if (!Assessed)
        {
            a.text = "to check on " + FirstName;
            a.hold = 0.8f;
            a.kneel = Lies;
            if (HasSigns) a.done = () => Mission.StartCheck(this);
            else a.done = Assess;
            return true;
        }
        if (Survivor.InLiveWire) return Block(ref a, "Live line - have the power cut first");
        if (held == null && MissionDefinition.Current.carryInArms && Lacks() is string lacks) return Block(ref a, FirstName + " needs the " + lacks + " - none packed");
        // Nobody is treated in the smoke: whoever cannot walk is carried out first.
        if (!(IsCarried && FireGround.IsSmoky(Middle)) && OfferTreatment(ref a)) return true;
        if (held != null) return Block(ref a, held.Hint);
        if (IsCarried)
        {
            a.text = "to carry " + FirstName;
            a.hold = 1.2f;
            a.kneel = true;
            a.done = TakeInArms;
            return true;
        }
        if (Survivor.NeedsStretcher && !LoadoutState.Has(RescueItemId.Stretcher))
            return Block(ref a, FirstName + " cannot be moved without a Stretcher - none packed");

        if (NeedsAmbulance)
        {
            // The neighbours carry a stretcher further than the crew has to.
            float within = Survivor.NeedsStretcher && Helpers.Near(Middle) != null ? Helpers.CarriesUpTo : AmbulanceNear;
            if (LandMission.RideFor(this, Middle, within) == null)
            {
                var full = LandMission.RideFor(this, Middle, AmbulanceNear, true);
                if (full != null) return Block(ref a, "The " + full.displayName + " is full - hand over first, then come back for " + FirstName);
                a.bring = VehicleKind.Ambulance;
                return Block(ref a, FirstName + " cannot walk far - bring the ambulance" + (Survivor.NeedsStretcher ? "" : " or the fire truck") + " closer");
            }
        }
        if (Survivor.NeedsStretcher)
        {
            a.text = "to put " + FirstName + " on the Stretcher";
            a.hold = 2f;
            a.kneel = true;
            a.done = PickUp;
        }
        else if (NeedsAmbulance) { a.text = "to help " + FirstName + " up"; a.hold = 0.8f; a.done = Support; }
        else { a.text = "to lead " + FirstName + " out"; a.hold = 0.5f; a.done = Follow; }
        return true;
    }

    /// <summary>First aid, for whoever is hurt and has not had it. Before or after the tag.</summary>
    public bool OfferTreatment(ref LandAction a)
    {
        if (!(Survivor.Injured || IsCarried) || Survivor.Treated || Survivor.InLiveWire) return false;
        if (!Survivor.Injured && !LoadoutState.Has(RescueItemId.FirstAid)) return false;
        if (!LoadoutState.Has(RescueItemId.FirstAid)) return Block(ref a, FirstName + " is hurt - no Botika packed to treat them");
        a.text = "to treat " + FirstName;
        a.hold = 2.5f;
        a.kneel = Lies;
        a.hands = !Lies;
        a.at = Middle;
        a.done = Treat;
        return true;
    }

    /// <summary>The item of theirs that was not packed, or null.</summary>
    string Lacks()
    {
        foreach (var (need, item) in new[] { (Need.Mask, RescueItemId.Mask), (Need.Crowbar, RescueItemId.Crowbar), (Need.Radio, RescueItemId.Radio), (Need.FirstAid, RescueItemId.FirstAid) })
            if ((Survivor.needs & need) != 0 && !LoadoutState.Has(item)) return RescueItems.Get(item).filipino;
        return null;
    }

    static bool Block(ref LandAction a, string why)
    {
        a.blocked = true;
        a.text = why;
        return true;
    }

    /// <summary>The middle of them: of the body, if they lie down.</summary>
    public Vector3 Middle => Lies ? transform.position + transform.up * 0.85f : transform.position;

    /// <summary>Where to look to look them in the face.</summary>
    public Vector3 Face => anim != null && anim.Bone("Head") is Transform head ? head.position : Middle + Vector3.up * 1.4f;

    /// <summary>The check is over: they hold themselves as before.</summary>
    public void StopShowing()
    {
        Showing = null;
        if (anim == null) return;
        anim.Overlays &= ~(PoseOverlay.FastBreath | PoseOverlay.HeadLook);
        if (Lies || Survivor.Injured) anim.Overlays |= PoseOverlay.Limp;
    }

    /// <summary>The quick check: the tag is the right one.</summary>
    void Assess() => Tag(MostUrgent);

    /// <summary>The tag the player gave after seeing the signs of <paramref name="right"/>.</summary>
    public void TagAfterSigns(Triage given, Triage right)
    {
        var r = Record;
        r.tagged = true;
        r.givenTag = given;
        r.signTag = right;
        r.signsSeen = Sign(right, 0) + ", " + Sign(right, 1) + ", " + Sign(right, 2);
        Tag(given);
    }

    void Tag(Triage given)
    {
        foreach (var c in Together()) { c.Survivor.Discovered = true; c.Assessed = true; c.GoesTo = given; }
        var to = HandoverPoint.For(GoesTo);
        Mission.SetStatus(FirstName + " · " + TriageStyle.Label(GoesTo) + (string.IsNullOrEmpty(note) ? "" : " · " + note)
                          + (to != null ? ". To " + to.displayName : ""), 3.5f);
    }

    void Treat()
    {
        Survivor.Treated = true;
        LoadoutState.RegisterUse(RescueItemId.FirstAid);
        if (anim != null) anim.SpeedScale = 0.85f;
        Mission.SetStatus(FirstName + " is treated and holding on.", 2.5f);
    }

    /// <summary>Whatever held them is out of the way.</summary>
    public void Freed(Obstacle by)
    {
        FreedBy |= by.ClearedBy;
        Survivor.situation = Situation.Outdoors;
        if (by.comeOutTo == null || Carrier != null) return;
        StartCoroutine(ComeOut(by.comeOutTo.position + by.comeOutTo.right * ((id.Length % 2 == 0 ? 0.5f : -0.5f) * (by.holds.Length > 1 ? 1f : 0f)), by.comeOutTo.forward));
    }

    IEnumerator ComeOut(Vector3 to, Vector3 facing)
    {
        yield return new WaitForSeconds(0.6f);
        yield return WalkStraight(to, 1.3f, () => State == Step.Waiting);
        if (State != Step.Waiting) yield break;
        transform.rotation = Quaternion.LookRotation(facing);
        SetAnim(false);
    }

    /// <summary>From lying or hiding, onto their feet.</summary>
    public void GetUp(Vector3 at)
    {
        transform.position = Ground(at);
        Stand();
        if (anim != null) anim.Overlays &= ~PoseOverlay.Limp;
    }

    /// <summary>Runs straight there on their own, while they are nobody's yet.</summary>
    public IEnumerator Run(Vector3 to, float speed, System.Func<bool> goOn) => WalkStraight(to, speed, () => State == Step.Waiting && goOn());

    // ------------------------------------------------------------------ taken along
    void TakeAlong()
    {
        // The most urgent of them first: a mother is not passed over for her own baby.
        var all = new List<LandCase>(Together());
        all.Sort((a, b) => b.Survivor.Triage.CompareTo(a.Survivor.Triage));
        foreach (var c in all) c.Survivor.TakeIntoCare();
        var visual = GetComponent<SurvivorVisual>();
        if (visual != null && visual.Animator != null) visual.Release();
        if (anim != null) anim.Overlays &= ~PoseOverlay.Limp;
        last = transform.position;
    }

    void Go(Step to) { foreach (var c in Together()) c.State = to; }

    /// <summary>On their feet, on level ground, the body facing the way the object does.</summary>
    void Stand()
    {
        Lies = false;
        Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(transform.up, Vector3.up);
        transform.rotation = Quaternion.LookRotation(f);
        if (anim == null) return;
        anim.Rest = RestsOn.Seat;
        anim.transform.localPosition = Vector3.zero;
        anim.transform.localRotation = anim.ForwardSign() < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
    }

    void Follow()
    {
        TakeAlong();
        Go(Step.Following);
        Walk(true);
        Mission.SetStatus(FirstName + " is with you. " + Where + " " + MissionDefinition.Current.ridesNote, 4f);
    }

    void Support()
    {
        TakeAlong();
        Go(Step.Supported);
        var by = FootRescuer.Instance.transform;
        side = Vector3.Dot(transform.position - by.position, by.right) >= 0f ? 1f : -1f;
        Mission.Burden = this;
        Mission.SetStatus("Walk " + FirstName + " to the back of the " + RideName, 3f);
    }

    void PickUp()
    {
        TakeAlong();
        Go(Step.OnStretcher);
        CameByStretcher = true;
        LoadoutState.RegisterUse(RescueItemId.Stretcher);
        var player = FootRescuer.Instance;
        var stretcher = Mission.Stretcher;
        Mission.Burden = this;
        stretcher.gameObject.SetActive(true);
        heading = player.transform.eulerAngles.y;
        Mission.partner.Carrying = stretcher;
        Mission.SetStatus("Carry " + FirstName + " to the back of the " + RideName, 3f);
    }

    void TakeInArms()
    {
        TakeAlong();
        Lies = true;
        Go(Step.InArms);
        Mission.Burden = this;
        Mission.SetStatus(Survivor.Treated ? "Carry " + FirstName + " to the back of the " + RideName : "Carry " + FirstName + " into clear air, set them down and treat them", 4f);
    }

    float heading, height = StretcherProp.Carried;
    string RideName { get { var v = LandMission.RideFor(this, transform.position, Helpers.CarriesUpTo); return v != null ? v.displayName : "ambulance"; } }
    string Where { get { var p = HandoverPoint.For(GoesTo); return p != null ? "Bring them to " + p.displayName + "." : ""; } }

    /// <summary>Set down gently where the crew stands. They keep their tag, their treatment and their place in the queue.</summary>
    public void SetDown()
    {
        bool lies = CameByStretcher || State == Step.InArms;
        LetGo();
        Lies = lies;
        if (Lies) StretcherProp.LayDown(transform, anim, Ground(transform.position), Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized);
        else Stand();
        Go(Step.Waiting);
        SetAnim(false);
    }

    void LetGo()
    {
        if (with != null)
        {
            // The neighbours put them down: nothing of it was in the crew's hands.
            with = null;
            if (anim != null) anim.Overlays &= ~PoseOverlay.Limp;
            return;
        }
        if (Mission.Burden == this) Mission.Burden = null;
        if (State == Step.OnStretcher)
        {
            Mission.Stretcher.gameObject.SetActive(false);
            Mission.partner.Carrying = null;
        }
        if (State == Step.InArms && anim != null) { anim.Overlays &= ~PoseOverlay.Seated; anim.Rest = RestsOn.Seat; }
        if (anim != null) anim.Overlays &= ~(PoseOverlay.Support | PoseOverlay.Limp);
        if (FootRescuer.Instance.Animator != null) FootRescuer.Instance.Animator.Overlays &= ~(PoseOverlay.Support | PoseOverlay.Carry);
    }

    /// <summary>Into a vehicle that carries people.</summary>
    public void Load(RescueVehicle vehicle)
    {
        if (vehicle.IsFull) return;
        bool onStretcher = State == Step.OnStretcher || State == Step.InArms;
        LetGo();
        Walk(false);
        Lies = onStretcher;
        CameIn = vehicle.kind;
        vehicle.Patients.Add(this);
        vehicle.OpenDoors(1.6f);
        Go(Step.Loaded);
        transform.SetParent(vehicle.transform, true);
        ShowBody(false);
        QuakeSounds.At(QuakeSound.Debris, vehicle.RearPoint, 0.4f);
        Mission.SetStatus(FirstName + " is aboard. " + Where, 3f);
    }

    /// <summary>Out of the ambulance or off the crew's hands, at the place that takes them.</summary>
    public void HandOver(HandoverPoint at, RescueVehicle from)
    {
        bool lies = Lies || State == Step.OnStretcher || State == Step.InArms;
        if (from != null)
        {
            from.Patients.Remove(this);
            from.OpenDoors(1.6f);
            transform.SetParent(null, true);
            transform.position = Ground(from.RearPoint);
            transform.rotation = from.transform.rotation;
        }
        else LetGo();
        ShowBody(true);
        point = at;
        spot = at.NextSpot();
        foreach (var c in Together()) RescueManager.Instance.OnDroppedOff(c.Survivor);
        Record.landedAs = transform;
        foreach (var c in Together()) c.Record.landedAs = transform;
        if (lies)
        {
            Go(Step.HandedOver);
            Lies = true;
            StretcherProp.LayDown(transform, anim, Ground(spot.position), spot.forward);
            SetAnim(false);
            at.Receive(this);
            return;
        }
        Stand();
        Lies = false;
        Go(Step.GoingIn);
        // A few steps to a place of their own, so that nobody stands in somebody else at the tailgate; not long enough to matter.
        cameOutOf = from;
        inBy = Time.time + 10f;
        if (Survivor.Injured && anim != null) anim.Overlays |= PoseOverlay.Limp;
        Walk(true);
    }

    static Vector3 Ground(Vector3 p)
    {
        // The nearest first: from inside a home the wide search may answer with its roof.
        foreach (float within in new[] { 0.5f, 1.2f, 4f })
            if (NavMesh.SamplePosition(p, out var hit, within, NavMesh.AllAreas) && (within > 2f || Mathf.Abs(hit.position.y - p.y) < 1f)) return hit.position;
        return p;
    }

    void ShowBody(bool shown)
    {
        if (anim != null) anim.gameObject.SetActive(shown);
        if (bundle != null) bundle.SetActive(shown);
    }

    /// <summary>Their own legs on or off.</summary>
    void Walk(bool on)
    {
        if (!on) { if (agent != null) agent.enabled = false; return; }
        if (agent == null)
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1.6f;
            agent.acceleration = 10f;
            agent.angularSpeed = 420f;
            agent.avoidancePriority = 70;
        }
        agent.enabled = false;
        transform.position = Ground(transform.position);
        agent.enabled = true;
        nextPlanAt = 0f;
    }

    // ------------------------------------------------------------------ each frame
    void Update()
    {
        if (Carrier != null || !Started) return;
        BendLow();
        switch (State)
        {
            case Step.Following: if (!CoverToo()) FollowPlayer(); break;
            case Step.Supported: BesidePlayer(); break;
            case Step.OnStretcher: if (with == null) BetweenThem(); break;
            case Step.InArms: AcrossArms(); break;
            case Step.GoingIn: WalkIn(); break;
            default: return;
        }
        Stride();
    }

    bool Started => group.Count > 0;

    bool low;

    /// <summary>In smoke they keep as low as the crew does.</summary>
    void BendLow()
    {
        if (FireGround.Instance == null || anim == null) return;
        bool want = !Lies && (State == Step.Waiting || State == Step.Following) && FireGround.IsSmoky(transform.position);
        if (want == low) return;
        low = want;
        if (low) anim.Overlays |= PoseOverlay.Crouch; else anim.Overlays &= ~PoseOverlay.Crouch;
        anim.transform.localPosition = Vector3.down * (low ? CharacterPoses.CrouchDrop(anim) : 0f);
    }

    /// <summary>With this much of a gap they follow, and no faster than this: a child holds the player's hand, and age and hurt go slowly.</summary>
    bool HoldsHand => MissionDefinition.Current.carryInArms && Survivor.category == CharacterCategory.Kid && with == null;
    float Fastest => !MissionDefinition.Current.carryInArms ? 3.4f : Survivor.category == CharacterCategory.Elder ? 1.3f : Survivor.Triage != Triage.Green ? 1.6f : 3.4f;

    /// <summary>In the player's arms, close against their chest: one arm under the back, one under the knees.</summary>
    void AcrossArms()
    {
        var player = FootRescuer.Instance;
        player.SpeedLimit = Mathf.Min(player.SpeedLimit, 1.6f);
        var by = player.Animator;
        if (by == null || anim == null) return;
        if (anim.Rest != RestsOn.Arms)
        {
            StretcherProp.LayDown(transform, anim, transform.position, player.transform.right);
            anim.Rest = RestsOn.Arms;
            anim.Overlays |= PoseOverlay.Seated;
            anim.Refresh();
        }
        Transform left = by.Bone("UpperArmL"), right = by.Bone("UpperArmR"), spine = anim.Bone("Spine"), chest = anim.Bone("Chest"),
                  hipL = anim.Bone("ThighL"), hipR = anim.Bone("ThighR"), kneeL = anim.Bone("ShinL"), kneeR = anim.Bone("ShinR");
        if (left == null || right == null || spine == null || chest == null || hipL == null || hipR == null || kneeL == null || kneeR == null) return;

        // The back leans, head up, and the whole body rolls a little towards the chest that carries it.
        const float back = 34f * Mathf.Deg2Rad, roll = 18f * Mathf.Deg2Rad;
        float hers = CharacterPoses.Size(by), theirs = CharacterPoses.Size(anim), face = anim.ForwardSign();
        Vector3 ahead = player.transform.forward, aside = player.transform.right;
        Vector3 along = aside * Mathf.Cos(back) + Vector3.up * Mathf.Sin(back);
        Vector3 looks = (Vector3.up * Mathf.Cos(back) - aside * Mathf.Sin(back)) * Mathf.Cos(roll) - ahead * Mathf.Sin(roll);
        transform.rotation = Quaternion.LookRotation(looks * face, along);
        // From the shoulders that are there now, so it is right standing, walking and bent low under smoke.
        Vector3 at = (left.position + right.position) * 0.5f + (ahead * 0.3f + Vector3.down * 0.19f - aside * 0.05f) * hers;
        transform.position += at - (chest.position + (kneeL.position + kneeR.position) * 0.5f) * 0.5f;

        Vector3 knees = (kneeL.position + kneeR.position) * 0.5f, thighs = (knees - (hipL.position + hipR.position) * 0.5f).normalized;
        Vector3 over = Vector3.ProjectOnPlane(looks, thighs).normalized;
        player.Hands = (knees - (over * 0.085f + thighs * 0.05f) * theirs + ahead * (0.05f * hers),
                        Vector3.Lerp(spine.position, chest.position, 0.65f) - looks * (0.125f * theirs) + ahead * (0.06f * hers) + along * 0.04f);
    }

    bool covering;

    /// <summary>Whoever walks with the crew gets down when it does, and stays down while the ground shakes.</summary>
    bool CoverToo()
    {
        bool covers = with != null ? Aftershock.Shaking : Mission.AllCover;
        if (covers != covering && anim != null)
        {
            covering = covers;
            if (covers) anim.Overlays |= PoseOverlay.Cover; else anim.Overlays &= ~PoseOverlay.Cover;
            anim.transform.localPosition = Vector3.down * (covers ? CharacterPoses.CoverDrop(anim) : 0f);
            if (covers && agent != null && agent.isOnNavMesh) agent.ResetPath();
        }
        return covers;
    }

    void FollowPlayer()
    {
        var player = FootRescuer.Instance;
        var to = HandoverPoint.For(GoesTo);
        // Near their own place somebody waves them in, and they manage the rest alone.
        if (to != null && to.DistanceTo(transform.position) < WavedInFrom)
        {
            point = to;
            spot = to.NextSpot();
            foreach (var c in Together()) RescueManager.Instance.OnDroppedOff(c.Survivor);
            foreach (var c in Together()) c.Record.landedAs = transform;
            Go(Step.GoingIn);
            nextPlanAt = 0f;
            inBy = Time.time + 40f;
            Mission.SetStatus(with != null ? "The neighbours brought " + FirstName + " to " + to.displayName + "." : "A volunteer waves " + FirstName + " in. Go on.", 3f);
            return;
        }
        if (Time.time < nextPlanAt) return;
        nextPlanAt = Time.time + 0.3f;
        if (agent == null || !agent.isOnNavMesh) { Walk(true); return; }
        // They wait where they are while the crew drives off.
        if (player.IsMounted && with == null) { agent.ResetPath(); return; }
        Vector3 d = (with != null ? with.first.transform.position : player.transform.position) - transform.position;
        float away = d.magnitude;
        agent.speed = Aftershock.Shaking ? 0.6f : with != null ? 2.1f : Mathf.Min(Mathf.Clamp(player.Speed + (away > 4f ? 0.8f : 0f), 1.4f, 3.4f), Fastest) + (HoldsHand && away > 1.4f ? 1.2f : 0f);
        if (HoldsHand && (player.Speed > 0.2f || away > 1.1f))
        {
            // Beside the player, on the side they are on, a little ahead of where the hand is now.
            var p = player.transform;
            float side = Vector3.Dot(transform.position - p.position, p.right) >= 0f ? 0.55f : -0.55f;
            agent.SetDestination(p.position + p.right * side + p.forward * (player.Speed * 0.3f));
            return;
        }
        float gap = HoldsHand ? 0.7f : 1.6f;
        if (away > gap + (HoldsHand ? 0.3f : 0.8f)) agent.SetDestination(transform.position + d - d.normalized * gap);
        else agent.ResetPath();
    }

    /// <summary>A vehicle has stopped for them. Whoever is only waiting for the crew steps out of its way, to the side they are nearest to.</summary>
    public void MakeWay(Transform vehicle)
    {
        if (State != Step.Following || agent == null || !agent.isOnNavMesh || Time.time < makingWayUntil) return;
        float side = Vector3.Dot(transform.position - vehicle.position, vehicle.right) >= 0f ? 1f : -1f;
        agent.speed = 2f;
        agent.SetDestination(Ground(transform.position + vehicle.right * (side * 3f)));
        nextPlanAt = makingWayUntil = Time.time + 2f;            // the plan to stand still can wait
    }

    float inBy, makingWayUntil;
    RescueVehicle cameOutOf;

    /// <summary>The next point of the way round a vehicle: one that is being driven makes no hole in the NavMesh.</summary>
    static Vector3 Round(RescueVehicle v, Vector3 from, Vector3 to)
    {
        if (v == null) return to;
        Vector3 half = v.hull.size * 0.5f;
        // Whoever stands closer than that to its side, or has to, must still get away from it.
        float clear = 0.7f * Mathf.Min(0.5f, v.DistanceTo(from), v.DistanceTo(to));
        var box = new Bounds(Vector3.zero, new Vector3(half.x + clear, 1f, half.z + clear) * 2f);
        Vector3 Local(Vector3 world) { Vector3 p = v.transform.InverseTransformPoint(world) - v.hull.center; p.y = 0f; return p; }
        bool Free(Vector3 a, Vector3 b) { Vector3 d = b - a; return d.sqrMagnitude < 0.0001f || !box.IntersectRay(new Ray(a, d), out float at) || at > d.magnitude; }

        Vector3 me = Local(from), goal = Local(to), best = goal;
        if (Free(me, goal)) return to;
        float least = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            var corner = new Vector3((half.x + 0.6f) * (i % 2 == 0 ? 1f : -1f), 0f, (half.z + 0.6f) * (i < 2 ? 1f : -1f));
            if (!Free(me, corner)) continue;
            // A corner from which the place is still hidden is only good for getting to one of the others.
            float far = (corner - me).magnitude + (goal - corner).magnitude + (Free(corner, goal) ? 0f : 100f);
            if (far >= least) continue;
            least = far;
            best = corner;
        }
        if (least == float.MaxValue) return to;
        Vector3 next = v.transform.TransformPoint(best + v.hull.center);
        next.y = from.y;
        return next;
    }

    void WalkIn()
    {
        // Whatever is in the way, they are written down in the end.
        bool late = Time.time > inBy;
        if (!late && (agent == null || !agent.isOnNavMesh)) { Walk(true); return; }
        if (!late) agent.speed = Aftershock.Shaking ? 0.6f : (anim != null && (anim.Overlays & PoseOverlay.Limp) != 0) ? 1.3f : 2.3f;
        Vector3 next = Round(cameOutOf, transform.position, spot.position);
        if (!late && Time.time >= nextPlanAt) { nextPlanAt = Time.time + (cameOutOf != null ? 0.2f : 1f); agent.SetDestination(next); }
        Vector3 d = transform.position - spot.position;
        d.y = 0f;
        bool there = late || d.sqrMagnitude < 0.8f * 0.8f || (next == spot.position && d.sqrMagnitude < 9f && !agent.pathPending && agent.hasPath && agent.velocity.sqrMagnitude < 0.01f && agent.remainingDistance < 0.6f);
        if (!there) return;
        Walk(false);
        Go(Step.HandedOver);
        transform.rotation = spot.rotation;
        SetAnim(false);
        point.Receive(this);
    }

    /// <summary>An arm over the player's shoulder, step for step.</summary>
    void BesidePlayer()
    {
        var player = FootRescuer.Instance;
        player.SpeedLimit = Mathf.Min(player.SpeedLimit, player.supportSpeed);
        Vector3 want = player.transform.position + player.transform.right * (0.48f * side);
        transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-14f * Time.deltaTime));
        transform.rotation = player.transform.rotation;
        CoverToo();
        if (covering) return;
        var neck = player.Animator != null ? player.Animator.Bone("Neck") : null;
        if (anim != null && neck != null) { anim.LookTarget = neck.position; anim.Overlays |= PoseOverlay.Support; }
        var theirs = anim != null ? anim.Bone("Spine") : null;
        if (player.Animator != null && theirs != null) { player.Animator.LookTarget = theirs.position; player.Animator.Overlays |= PoseOverlay.Support; }
    }

    /// <summary>On the stretcher: the player behind, the partner in front.</summary>
    void BetweenThem()
    {
        var player = FootRescuer.Instance;
        var stretcher = Mission.Stretcher;
        player.SpeedLimit = Mathf.Min(player.SpeedLimit, player.carrySpeed);
        heading = Mathf.LerpAngle(heading, player.transform.eulerAngles.y, 1f - Mathf.Exp(-5f * Time.deltaTime));
        Vector3 way = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        Vector3 middle = player.transform.position + way * StretcherProp.End;
        // Taking cover, they set it down and get down at its ends.
        height = Mathf.MoveTowards(height, Mission.AllCover ? StretcherProp.Grounded : StretcherProp.Carried, Time.deltaTime * 1.5f);
        stretcher.transform.SetPositionAndRotation(middle + Vector3.up * height, Quaternion.LookRotation(way));
        stretcher.Hold(player.Animator, -1);
        stretcher.Lay(transform, anim);
        var partner = Mission.partner.transform;
        Vector3 front = Ground(middle + way * StretcherProp.End);
        partner.SetPositionAndRotation(Vector3.Lerp(partner.position, front, 1f - Mathf.Exp(-12f * Time.deltaTime)), Quaternion.LookRotation(way));
    }

    void Stride()
    {
        if (anim == null || Time.deltaTime <= 0f) return;
        float speed = Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude / Time.deltaTime;
        last = transform.position;
        shown = Mathf.Lerp(shown, Mathf.Min(speed, 6f), 1f - Mathf.Exp(-10f * Time.deltaTime));
        bool walks = State != Step.OnStretcher && State != Step.InArms && shown > 0.2f;
        anim.Play(walks ? CharacterPose.Walk : CharacterPose.Idle);
        anim.SpeedScale = walks ? Mathf.Clamp(shown / 1.5f, 0.6f, 2f) : 0.8f;
    }

    void SetAnim(bool walking)
    {
        if (anim == null) return;
        anim.Play(walking ? CharacterPose.Walk : CharacterPose.Idle);
        anim.SpeedScale = walking ? 1f : 0.85f;
    }

    // ------------------------------------------------------------------ in
    /// <summary>The last few steps, once they are on the list: on their own feet, or carried by two of the staff.</summary>
    public IEnumerator GoInto(Vector3 to, HandoverPoint at)
    {
        if (Lies && at.staff.Length >= 2) yield return CarriedIn(to, at.staff[0], at.staff[1]);
        else
        {
            if (Lies) Stand();
            if (anim != null && !Survivor.Injured) { anim.Overlays |= PoseOverlay.WaveForHelp; yield return new WaitForSeconds(0.9f); anim.Overlays &= ~PoseOverlay.WaveForHelp; }
            yield return WalkStraight(to, 1.5f, () => true);
        }
        Go(Step.Safe);
        if (at.staysInSight) { SetAnim(false); if (anim != null && !Lies) anim.SitOnGround(); }
        else ShowBody(false);
    }

    IEnumerator CarriedIn(Vector3 to, Neighbour front, Neighbour back)
    {
        // The one before is still being carried in.
        while (front.Working || back.Working) yield return null;
        front.Working = back.Working = true;
        Vector3 frontHome = front.transform.position, backHome = back.transform.position;
        Quaternion frontFacing = front.transform.rotation, backFacing = back.transform.rotation;
        var stretcher = StretcherProp.Create(Mission.stretcherModel);
        stretcher.gameObject.SetActive(true);
        Vector3 middle = Middle, way = to - middle;
        way.y = 0f;
        float distance = way.magnitude;
        way = distance > 0.1f ? way / distance : transform.forward;
        for (float t = 0f; t < distance; t += 1.4f * Time.deltaTime)
        {
            Vector3 p = middle + way * t;
            stretcher.transform.SetPositionAndRotation(p + Vector3.up * StretcherProp.Carried, Quaternion.LookRotation(way));
            stretcher.Lay(transform, anim);
            Bear(front, stretcher, p + way * StretcherProp.End, way, 1);
            Bear(back, stretcher, p - way * StretcherProp.End, way, -1);
            yield return null;
        }
        Destroy(stretcher.gameObject);
        StretcherProp.LayDown(transform, anim, to, way);        // off it, onto the mat
        foreach (var n in new[] { front, back })
        {
            n.Working = false;
            if (n.Animator == null) continue;
            n.Animator.Overlays &= ~PoseOverlay.Carry;
            n.Animator.Play(CharacterPose.Idle);
        }
        front.transform.SetPositionAndRotation(frontHome, frontFacing);
        back.transform.SetPositionAndRotation(backHome, backFacing);
    }

    /// <summary>On the neighbours' stretcher.</summary>
    public void LieOn(StretcherProp stretcher) => stretcher.Lay(transform, anim);

    /// <summary>Somebody at one end of a stretcher: +1 the front, -1 the back.</summary>
    public static void Bear(Neighbour who, StretcherProp stretcher, Vector3 at, Vector3 way, int end, bool walks = true)
    {
        who.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
        if (who.Animator == null) return;
        who.Animator.Play(walks ? CharacterPose.Walk : CharacterPose.Idle);
        stretcher.Hold(who.Animator, end);
    }

    IEnumerator WalkStraight(Vector3 to, float speed, System.Func<bool> goOn)
    {
        Walk(false);
        SetAnim(true);
        while (goOn())
        {
            Vector3 d = to - transform.position;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            if (flat.sqrMagnitude < 0.0025f) break;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-10f * Time.deltaTime));
            transform.position = Vector3.MoveTowards(transform.position, to, speed * Time.deltaTime);
            yield return null;
        }
        SetAnim(false);
        last = transform.position;
    }
}
