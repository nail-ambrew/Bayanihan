using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The boat's side of a throw rescue. Reach, throw, row, go: the safest way to get somebody is the one that keeps
/// the boat and its crew out of the water. THROW is aimed: hold it and drag (hold T and move the mouse) to put a ring where
/// the line should come down, up to about 12 m off, and let go to throw. Somebody inside the ring catches the Floatie or the
/// Rope - whichever they need - and is brought in to the side of the boat; then E takes them aboard, as it does for anyone
/// within reach. A miss is hauled back in and costs only the time. Letting go in the middle of the stick throws nothing.
///
/// A throw needs a clear line to them, a boat that is nearly still beside them, the item they need packed and not
/// already out, and room on the boat for them. When it cannot be done, the prompt says why.
///
/// Added to the boat automatically by SimpleBoat.
/// </summary>
[RequireComponent(typeof(SimpleBoat))]
public class BoatRescue : MonoBehaviour
{
    [Header("Throwing")]
    [Tooltip("How far a ring or a rope can be thrown, in metres from the crew member who throws it.")]
    public float throwRange = 12f;
    [Tooltip("The boat has to be slower than this, relative to the person in the water, to throw accurately (m/s).")]
    public float maxThrowSpeed = 4f;
    [Tooltip("How fast the ring or rope flies (m/s).")]
    public float throwSpeed = 16f;
    [Tooltip("Seconds before another throw, while the crew get the line ready.")]
    public float throwCooldown = 0.8f;
    [Tooltip("Somebody this close to where the line comes down can take hold of it (metres). The ring is drawn this big.")]
    public float catchRadius = 1.5f;
    [Tooltip("How fast a line nobody caught is hauled back (m/s).")]
    public float haulSpeed = 7f;

    [Header("Bringing them in")]
    [Tooltip("How fast somebody in the water is pulled to the boat (m/s).")]
    public float pullSpeed = 1.8f;
    [Tooltip("How fast somebody on a roof walks to the edge (m/s).")]
    public float roofWalkSpeed = 1f;
    [Tooltip("How fast somebody comes down the line from a roof (m/s).")]
    public float descendSpeed = 1.5f;
    [Tooltip("In the water, if the boat is further than this from them the line goes taut and they let go (metres).")]
    public float maxLineLength = 16f;
    [Tooltip("In the water, if the boat is going faster than this they lose their grip (m/s).")]
    public float maxLineSpeed = 4f;

    public SimpleBoat Boat { get; private set; }
    /// <summary>The nearest person in reach of a throw, who the prompt is about. Whether it gets to them is up to the aim.</summary>
    public Survivor Target { get; private set; }
    /// <summary>What the prompt says: how to throw, or why not. Null when there is nobody to throw to.</summary>
    public string Prompt { get; private set; }
    public bool PromptIsWarning { get; private set; }

    /// <summary>THROW is held down and a throw is being lined up.</summary>
    public bool Aiming { get; private set; }
    /// <summary>The mouse is moving the aim, so it must not turn the view as well.</summary>
    public bool AimingWithMouse => Aiming && !(aimingByTouch && InputHelper.TouchActive);
    /// <summary>How far the mouse moves for a full-length throw (pixels, at normal look speed).</summary>
    public const float PixelsForFullAim = 220f;
    /// <summary>Where the THROW stick is, -1..1 each way; up is away from the camera.</summary>
    public Vector2 Stick => aim;
    /// <summary>Who would catch the line if THROW were let go now. Null when it would miss.</summary>
    public Survivor AimedAt { get; private set; }
    /// <summary>Where the line would come down.</summary>
    public Vector3 AimPoint { get; private set; }

    /// <summary>Lines thrown and lost, for the report.</summary>
    public int Throws { get; private set; }
    public int LinesLost { get; private set; }
    public IReadOnlyList<RescueLine> Lines => lines;

    public bool LifebuoyOut { get; private set; }
    public bool RopeOut { get; private set; }

    /// <summary>The lifebuoy lying in the boat, if there is one. It is hidden while a copy is out.</summary>
    public Transform DeckLifebuoy { get; private set; }

    /// <summary>Where a throw starts from: the bow lookout's hands.</summary>
    public Vector3 ThrowOrigin
    {
        get
        {
            Vector3 at = passengers != null ? passengers.LookoutWorldPosition : transform.position;
            return at + Vector3.up * 1.4f;
        }
    }

    readonly List<RescueLine> lines = new List<RescueLine>();
    BoatPassengers passengers;
    Camera cam;
    float nextLookAt, nextThrowAt;

    // aiming
    const float AimDeadZone = 0.2f;             // of the stick's travel: letting go inside it throws nothing
    const float NearestThrow = 1.5f;            // metres, with the stick just outside the dead zone
    ThrowReticle reticle;
    Vector2 aim;
    bool aimingByTouch;

    void Awake()
    {
        Boat = GetComponent<SimpleBoat>();
        passengers = GetComponent<BoatPassengers>();
    }

    void Start()
    {
        DeckLifebuoy = CharacterRig.FindDeep(transform, "lifebuoy");
    }

    void Update()
    {
        if (!Boat.IsPlayerAboard)
        {
            StopAiming();
            Target = null;
            Prompt = null;
            return;
        }

        if (Time.time >= nextLookAt)
        {
            nextLookAt = Time.time + 0.1f;
            LookForSomebody();
        }

        if (InputHelper.GameplayLocked) StopAiming();            // paused or over: the throw is called off, not made
        else if (InputHelper.ThrowPressed())
        {
            Aiming = true;
            aimingByTouch = TouchInput.Pressed(TouchAction.Throw);
            aim = Vector2.zero;
        }
        if (!Aiming) return;

        AimThrow();
        BuildPrompt();
        if (!InputHelper.ThrowHeld()) LetFly();
    }

    void OnDisable() => StopAiming();

    // Losing the window lets go of every key and finger, which would otherwise read as making the throw.
    void OnApplicationFocus(bool focused) { if (!focused) StopAiming(); }

    void OnDestroy()
    {
        if (reticle != null) Destroy(reticle.gameObject);
    }

    // ------------------------------------------------------------------ aiming
    /// <summary>
    /// The way the stick has to be pushed for the line to come down at <paramref name="point"/>. The opposite of what
    /// aiming does with it; for the tests and the bot, which have no thumb.
    /// </summary>
    public Vector2 StickFor(Vector3 point)
    {
        Vector3 to = point - ThrowOrigin;
        to.y = 0f;
        float reach = Mathf.InverseLerp(NearestThrow, throwRange, to.magnitude);
        Vector3 local = Quaternion.Inverse(ViewYaw()) * to.normalized;
        return new Vector2(local.x, local.z) * Mathf.Lerp(AimDeadZone + 0.01f, 1f, reach);
    }

    /// <summary>Up on the stick is away from the camera, so the ring goes the way the thumb does whatever the boat is doing.</summary>
    Quaternion ViewYaw()
    {
        if (cam == null) cam = Camera.main;
        Vector3 ahead = cam != null ? cam.transform.forward : Boat.HeadingForward;
        // Looking almost straight down, "ahead" is the top of the screen.
        if (cam != null && Mathf.Abs(ahead.y) > 0.98f) ahead = cam.transform.up;
        ahead.y = 0f;
        return Quaternion.LookRotation(ahead.sqrMagnitude > 0.0001f ? ahead : Vector3.forward);
    }

    void AimThrow()
    {
        aim = aimingByTouch ? TouchInput.Aim : aim + InputHelper.AimDelta() / PixelsForFullAim;
        aim = Vector2.ClampMagnitude(aim, 1f);
        AimedAt = null;
        if (aim.magnitude < AimDeadZone)
        {
            if (reticle != null) reticle.Hide();
            return;
        }

        Vector3 origin = ThrowOrigin;
        float metres = Mathf.Lerp(NearestThrow, throwRange, Mathf.InverseLerp(AimDeadZone, 1f, aim.magnitude));
        Vector3 point = origin + ViewYaw() * new Vector3(aim.x, 0f, aim.y).normalized * metres;

        float nearest = catchRadius;
        foreach (var s in Survivor.All)
        {
            if (s == null || s.IsRescued || s.IsHeld || !NeedsThrow(s)) continue;
            Vector3 gap = s.transform.position - point;
            gap.y = 0f;
            if (gap.magnitude > nearest) continue;
            if (Vector3.Distance(origin, s.SightPoint) > throwRange || !LineOfSight.Clear(origin, s.SightPoint)) continue;
            nearest = gap.magnitude;
            AimedAt = s;
        }

        if (AimedAt != null) point.y = AimedAt.transform.position.y;
        else
        {
            // A wall in the way: it comes down at the foot of it. Otherwise on the water, or on whatever stands out of it there.
            Vector3 level = new Vector3(point.x, origin.y, point.z);
            if (Physics.Linecast(origin, level, out var wall, ~0, QueryTriggerInteraction.Ignore) && wall.rigidbody == null)
                point = wall.point + (origin - level).normalized * 0.3f;
            point.y = WaterSurface.Instance != null ? WaterSurface.Instance.GetHeight(point) : 0f;
            if (Physics.Raycast(new Vector3(point.x, origin.y, point.z), Vector3.down, out var under, 4f, ~0, QueryTriggerInteraction.Ignore)
                && under.rigidbody == null)
                point.y = Mathf.Max(point.y, under.point.y);
        }
        AimPoint = point;

        if (reticle == null) reticle = ThrowReticle.Create();
        bool blocked = AimedAt != null && PromptIsWarning;
        reticle.Show(origin, point, catchRadius, blocked ? UiTheme.Warning : AimedAt != null ? UiTheme.Green : UiTheme.HudOrange, !blocked && AimedAt != null);
    }

    void StopAiming()
    {
        Aiming = false;
        AimedAt = null;
        if (reticle != null) reticle.Hide();
    }

    /// <summary>THROW was let go: to whoever is in the ring, or into the water.</summary>
    void LetFly()
    {
        var who = AimedAt;
        bool aimed = aim.magnitude >= AimDeadZone;
        StopAiming();

        if (!aimed)
            Boat.SetStatus(InputHelper.TouchActive ? "Hold THROW and drag to aim, then let go." : "Hold T and move the mouse to aim, then let go.", 2.5f);
        else if (who != null) Throw(who);
        else ThrowAt(AimPoint);
        BuildPrompt();
    }

    /// <summary>A throw nobody will catch: it splashes down there and is hauled back in. Returns whether a line went out.</summary>
    public bool ThrowAt(Vector3 point)
    {
        if (Time.time < nextThrowAt) return false;

        // What the person it was meant for needs; a rope if there is nobody. Failing that, whatever is packed.
        bool lifebuoy = false, rope = true;
        if (Target != null) WhatToThrow(Target, out lifebuoy, out rope);
        lifebuoy &= LoadoutState.Has(RescueItemId.Lifebuoy);
        rope &= LoadoutState.Has(RescueItemId.Rope);
        if (!lifebuoy && !rope)
        {
            rope = LoadoutState.Has(RescueItemId.Rope);
            lifebuoy = !rope && LoadoutState.Has(RescueItemId.Lifebuoy);
        }
        string block = !lifebuoy && !rope ? "Nothing to throw - no Rope or Floatie packed."
                     : (lifebuoy && LifebuoyOut) || (rope && RopeOut) ? "The line is already out." : null;
        if (block != null)
        {
            Boat.SetStatus(block, 2.5f);
            return false;
        }

        SendOut(RescueLine.LaunchAt(this, point, lifebuoy, rope), lifebuoy, rope);
        return true;
    }

    void SendOut(RescueLine line, bool lifebuoy, bool rope)
    {
        lines.Add(line);
        LifebuoyOut |= lifebuoy;
        RopeOut |= rope;
        if (lifebuoy && DeckLifebuoy != null) DeckLifebuoy.gameObject.SetActive(false);
        Throws++;
        nextThrowAt = Time.time + throwCooldown;
    }

    // ------------------------------------------------------------------ who can be thrown to
    void LookForSomebody()
    {
        Vector3 origin = ThrowOrigin;
        if (cam == null) cam = Camera.main;

        Survivor best = null;
        float bestScore = float.MaxValue;
        foreach (var s in Survivor.All)
        {
            if (s == null || s.IsRescued || s.IsHeld) continue;
            if (!NeedsThrow(s)) continue;

            Vector3 head = s.SightPoint;
            float distance = Vector3.Distance(origin, head);
            if (distance > throwRange) continue;
            if (!LineOfSight.Clear(origin, head)) continue;

            // Nearer the middle of the screen wins, then nearer to the boat.
            float score = distance;
            if (cam != null)
            {
                float facing = Vector3.Dot(cam.transform.forward, (head - cam.transform.position).normalized);
                score += facing < 0.2f ? 100f : -facing * 6f;
            }
            if (score < bestScore) { bestScore = score; best = s; }
        }

        Target = best;
        BuildPrompt();
    }

    /// <summary>
    /// A line is the way to somebody who cannot be reached by hand: up on a roof, behind debris, or in the water but
    /// out of reach. Somebody within arm's length of the boat, who needs no line, is simply taken aboard.
    /// </summary>
    bool NeedsThrow(Survivor s)
    {
        if (s.RequiresLine) return true;
        if (s.LineDelivered) return false;
        bool wantsGear = (s.needs & (Need.Lifebuoy | Need.Rope)) != 0;
        return wantsGear && !Boat.IsInReach(s);
    }

    /// <summary>
    /// Could the crew have reached this person with a line from where the boat is? In range, in view, and nothing
    /// missing from the pack. A swim rescue where this is true was not the last resort it should be.
    /// </summary>
    public bool CouldThrowTo(Survivor s)
    {
        if (s == null || s.InLiveWire || !s.HasRequiredItems) return false;
        Vector3 origin = ThrowOrigin;
        return Vector3.Distance(origin, s.SightPoint) <= throwRange && LineOfSight.Clear(origin, s.SightPoint);
    }

    /// <summary>What has to go out to them: the ring if they need it, the rope if they need it, a rope if they need nothing but are out of reach.</summary>
    void WhatToThrow(Survivor s, out bool lifebuoy, out bool rope)
    {
        lifebuoy = (s.needs & Need.Lifebuoy) != 0;
        rope = (s.needs & Need.Rope) != 0;
        if (!lifebuoy && !rope) rope = true;        // somebody on a roof who needs nothing in particular still needs a line
    }

    /// <summary>Null if a throw can go ahead; otherwise why it cannot.</summary>
    string ThrowBlock(Survivor s, bool lifebuoy, bool rope)
    {
        if (s.InLiveWire) return "live wire in the water - get the power cut first (" + InputHelper.Key("C", "POWER CUT") + ")";

        if (lifebuoy && !LoadoutState.Has(RescueItemId.Lifebuoy)) return "needs a Floatie - not packed";
        if (rope && !LoadoutState.Has(RescueItemId.Rope)) return "needs a Rope - not packed";
        if (s.NeedsFirstAidKit && !LoadoutState.Has(RescueItemId.FirstAid)) return "needs a First-Aid Kit - not packed";

        if (lifebuoy && LifebuoyOut) return "the Floatie is already out";
        if (rope && RopeOut) return "the Rope is already out";

        int comingIn = 0;
        foreach (var l in lines) if (l.Target != null) comingIn++;      // a line that missed brings nobody
        if (Boat.Passengers + comingIn >= Boat.capacity) return "the boat is full";
        if (Boat.SpeedRelativeTo(s) > maxThrowSpeed) return "too fast to throw - ease off";
        return null;
    }

    void BuildPrompt()
    {
        Prompt = null;
        PromptIsWarning = false;
        var to = Aiming ? AimedAt : Target;
        if (to == null)
        {
            if (Aiming) Prompt = aim.magnitude < AimDeadZone ? "Drag to aim - let go in the middle to call it off"
                                                             : "Nobody there - aim the ring at them";
            return;
        }

        WhatToThrow(to, out bool lifebuoy, out bool rope);
        string block = ThrowBlock(to, lifebuoy, rope);
        string who = to.DisplayName;
        float distance = Vector3.Distance(ThrowOrigin, to.SightPoint);

        if (block != null)
        {
            Prompt = who + ": " + block;
            PromptIsWarning = true;
        }
        else if (Time.time < nextThrowAt)
        {
            Prompt = "Getting the line ready...";
        }
        else if (Aiming)
        {
            Prompt = "On target - let go to throw to " + who;
        }
        else
        {
            Prompt = InputHelper.Hold("T", "THROW") + " and aim · throw the " + ItemNames(lifebuoy, rope) + " to " + who + " (" + distance.ToString("0") + " m)";
        }
    }

    static string ItemNames(bool lifebuoy, bool rope)
    {
        if (lifebuoy && rope) return "Floatie and Rope";
        return lifebuoy ? "Floatie" : "Rope";
    }

    // ------------------------------------------------------------------ the throw
    /// <summary>Throws what they need to them, if that can be done. Returns whether a line went out.</summary>
    public bool Throw(Survivor s)
    {
        if (Time.time < nextThrowAt) return false;

        WhatToThrow(s, out bool lifebuoy, out bool rope);
        string block = ThrowBlock(s, lifebuoy, rope);
        if (block != null)
        {
            Boat.SetStatus(s.DisplayName + ": " + block, 2.5f);
            return false;
        }

        SendOut(RescueLine.Launch(this, s, lifebuoy, rope), lifebuoy, rope);
        Boat.SetStatus("Throwing the " + ItemNames(lifebuoy, rope) + " to " + s.DisplayName + "...", 2f);
        return true;
    }

    // ------------------------------------------------------------------ told by the lines
    public void OnLineHeld(RescueLine line)
    {
        Boat.SetStatus(line.Target.DisplayName + " has the line - hold the boat steady and bring them in.", 3f);
    }

    public void OnLineAlongside(RescueLine line)
    {
        Boat.SetStatus(line.Target.DisplayName + " is alongside. " + (line.Target.RequiresStabilise ? InputHelper.Hold("E", "TREAT") : InputHelper.Press("E", "RESCUE")) + " to bring them aboard.", 3f);
    }

    /// <summary>It came down with nobody near enough to take it. Not a lost line: nobody was let go of, so it costs no score.</summary>
    public void OnLineMissed() => Boat.SetStatus("Missed - hauling the line back in.", 2f);

    public void OnLineLost(RescueLine line, string why)
    {
        LinesLost++;
        Boat.SetStatus(line.Target.DisplayName + ": " + why, 3f);
    }

    /// <summary>A line is finished with, one way or another: the ring and the rope are back aboard.</summary>
    public void OnLineDone(RescueLine line)
    {
        lines.Remove(line);

        bool lifebuoy = false, rope = false;
        foreach (var l in lines) { lifebuoy |= l.CarriesLifebuoy; rope |= l.CarriesRope; }
        LifebuoyOut = lifebuoy;
        RopeOut = rope;

        if (!lifebuoy && DeckLifebuoy != null) DeckLifebuoy.gameObject.SetActive(LoadoutState.Has(RescueItemId.Lifebuoy));
    }

}
