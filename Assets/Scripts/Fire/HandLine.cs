using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The hose carried by hand, from the parked fire truck: the main tool of a fire. The player takes the nozzle at the back of the
/// truck and walks up to 25 m with it, or hands it to their partner, who keeps that fire down while the player goes in. It drinks
/// from the same tank and hydrant as the cannon (<see cref="FireHose"/>). While it is out the truck stays where it is.
/// </summary>
[RequireComponent(typeof(FireHose))]
public class HandLine : MonoBehaviour
{
    public enum Hands { Nobody, Player, Partner }

    [Tooltip("How far from the truck it reaches, and how far the water flies from the nozzle (metres).")]
    public float reach = 25f, throwsTo = 13f;
    [Tooltip("With the nozzle in both hands (m/s).")]
    public float walkSpeed = 2.4f;

    public static HandLine Instance { get; private set; }
    /// <summary>The player has the nozzle in their hands.</summary>
    public static bool InHand => Instance != null && Instance.Held == Hands.Player;

    public Hands Held { get; private set; }
    public bool IsSpraying { get; private set; }
    /// <summary>What the player's water would go to, or null.</summary>
    public WetTarget Target { get; private set; }
    /// <summary>Where the water lands.</summary>
    public Vector3 WaterAt => jet.End;
    /// <summary>What the partner keeps wet, or null.</summary>
    public WetTarget On { get; private set; }
    /// <summary>Whether it was ever used, for the report.</summary>
    public bool Used { get; private set; }

    const float Speed = 14f, AimHelp = 20f;

    RescueVehicle truck;
    FireHose hose;
    WaterJet jet;
    LineRenderer line;
    Transform nozzle;
    AudioSource sound;
    readonly List<Vector3> laid = new List<Vector3>();
    float drySaidAt = -100f, wasted;

    LandMission Mission => LandMission.Instance;
    static FootRescuer Me => FootRescuer.Instance;
    Partner Mate => Mission.partner;

    void OnEnable() => Instance = this;
    void OnDisable() { if (Instance == this) Instance = null; }

    void Start()
    {
        truck = GetComponent<RescueVehicle>();
        hose = GetComponent<FireHose>();
        jet = new WaterJet(20, 0.10f, 0.42f, 0.5f);
        sound = QuakeSounds.Loop(QuakeSound.Hose, transform);

        line = new GameObject("Hose on the ground").AddComponent<LineRenderer>();
        line.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        line.alignment = LineAlignment.TransformZ;
        line.widthMultiplier = 0.085f;
        line.numCornerVertices = 3;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.sharedMaterial = ProceduralArt.Unlit(new Color(0.76f, 0.70f, 0.55f));
        line.enabled = false;

        nozzle = new GameObject("Nozzle").transform;
        var brass = ProceduralArt.Lit(new Color(0.55f, 0.47f, 0.30f));
        foreach (var (z, length, thick) in new[] { (0f, 0.26f, 0.055f), (0.2f, 0.16f, 0.04f) })
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(nozzle, false);
            part.transform.localPosition = Vector3.forward * z;
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            part.transform.localScale = new Vector3(thick, length * 0.5f, thick);
            part.GetComponent<Renderer>().sharedMaterial = brass;
        }
        nozzle.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        jet?.Destroy();
        if (line != null) { Destroy(line.sharedMaterial); Destroy(line.gameObject); }
        if (nozzle != null) Destroy(nozzle.gameObject);
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ------------------------------------------------------------------ the big button

    /// <summary>Take it, give it to the partner, or put it down.</summary>
    public bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        a.at = by.transform.position;
        a.hold = 0.4f;
        if (Held == Hands.Player)
        {
            var to = WaterJet.Best(by.transform.position, by.LookDirection, throwsTo);
            // Aimed at the fire, the partner can take over. Somebody who needs both hands comes first; turned away, it is put down.
            if (to != null && Off(by, to) < 35f && !SomebodyNear(by.transform.position) && Flat(Mate.transform.position, by.transform.position) < 12f)
            {
                a.text = "to give your partner the nozzle";
                a.done = () => Assign(to);
            }
            else { a.text = "to release the nozzle"; a.done = PutDown; }
            return true;
        }
        if (Held == Hands.Partner)
        {
            if (Flat(Mate.transform.position, by.transform.position) > 1.9f) return false;
            a.at = Mate.transform.position;
            a.text = "to take the nozzle back";
            a.done = Take;
            return true;
        }
        if (truck.IsDriven || Flat(truck.RearPoint, by.transform.position) > 2.3f || Mission.WithUs != null) return false;
        a.at = truck.RearPoint;
        a.text = "to take the nozzle";
        a.done = Take;
        return true;
    }

    static float Off(FootRescuer by, WetTarget to) =>
        Vector3.Angle(Vector3.ProjectOnPlane(by.LookDirection, Vector3.up), Vector3.ProjectOnPlane(to.AimFrom(by.transform.position) - by.transform.position, Vector3.up));

    static bool SomebodyNear(Vector3 at)
    {
        foreach (var c in LandCase.All) if (c.State == LandCase.Step.Waiting && Flat(c.Middle, at) < LandCase.Reach && Obstacle.Holding(c.id) == null) return true;
        return false;
    }

    void Take()
    {
        if (Held == Hands.Nobody) { laid.Clear(); laid.Add(Ground(truck.RearPoint)); }
        Free();
        On = null;
        Held = Hands.Player;
        Used = true;
        truck.Tied = true;
        Mission.Teach("Hold " + InputHelper.Key("T", "HOSE") + " to spray. It reaches " + Mathf.RoundToInt(reach) + " m from the truck.", 4f);
    }

    void Assign(WetTarget to)
    {
        On = to;
        Held = Hands.Partner;
        Mate.Post = Me.transform.position;
        Mission.SetStatus("Partner: \"Ako na dito!\" I'll keep it down. Go!", 3f);
    }

    /// <summary>Put down where they stand. Whoever parked the truck can drive it again.</summary>
    public void PutDown()
    {
        if (Held == Hands.Partner) Free();
        Held = Hands.Nobody;
        On = Target = null;
        truck.Tied = false;
        laid.Clear();
    }

    /// <summary>The partner's hands are empty again, and they come along.</summary>
    void Free()
    {
        Mate.Post = null;
        if (Mate.Animator != null) Mate.Animator.Overlays &= ~PoseOverlay.HoldOn;
    }

    /// <summary>What HOSE says now, while the player has it.</summary>
    public string Prompt(out bool warning)
    {
        warning = false;
        if (hose.Water01 <= 0f) { warning = true; return hose.Dry; }
        if (Me.Leash.HasValue && Flat(Me.transform.position, transform.position) > reach - 0.4f) { warning = true; return "The hose is at its end - park the truck closer"; }
        return Target != null ? "Hold " + InputHelper.Key("T", "HOSE") + " and " + Target.Aim : null;
    }

    // ------------------------------------------------------------------ each frame

    void Update()
    {
        if (Me == null || Mission == null) return;
        bool over = RescueManager.Instance != null && RescueManager.Instance.GameOver;
        if (Held == Hands.Player && (Me.IsMounted || over)) PutDown();
        IsSpraying = false;
        Me.Leash = null;
        Me.Aims = false;
        if (Held == Hands.Player) InPlayersHands();
        else if (Held == Hands.Partner) InPartnersHands();
        jet.On = IsSpraying;
        QuakeSounds.Set(sound, IsSpraying ? 0.45f : 0f, 1f);
        if (sound != null && Held != Hands.Nobody) sound.transform.position = nozzle.position;
        if (nozzle.gameObject.activeSelf != (Held != Hands.Nobody)) nozzle.gameObject.SetActive(Held != Hands.Nobody);
        Lay();
    }

    void InPlayersHands()
    {
        Me.Leash = (transform.position, reach);
        Me.SpeedLimit = Mathf.Min(Me.SpeedLimit, walkSpeed);
        Vector3 look = Me.LookDirection;
        Target = WaterJet.Best(Me.transform.position, look, throwsTo);
        bool wants = InputHelper.ThrowHeld() && !InputHelper.GameplayLocked && !Me.IsStumbling;
        Me.Aims = wants;
        Hold(null, Me.transform, wants ? Vector3.ProjectOnPlane(look, Vector3.up).normalized : Me.transform.forward, Me.Crouches);
        Me.Hands = (nozzle.position + nozzle.forward * 0.04f, nozzle.position - nozzle.forward * 0.1f);
        if (!wants || hose.Water01 <= 0f) return;
        Spray(look, Target);
        if (!jet.Shocks) return;
        Me.Stumble(1.2f, -Vector3.ProjectOnPlane(look, Vector3.up).normalized * 0.6f);
        QuakeSounds.At(QuakeSound.Spark, jet.End, 0.9f);
        Mission.Shocked("Shocked! Never put water on a live line. Have the power cut first.");
    }

    void InPartnersHands()
    {
        // Out: they come along again. Another thing that burns in reach is theirs too.
        if (On == null || !On.WantsWater) On = WaterJet.Best(Mate.transform.position, Mate.transform.forward, throwsTo);
        if (On == null) { PutDown(); Mission.SetStatus("Partner: \"Patay na!\" It is out. I'm with you.", 3f); return; }
        if (Flat(Me.transform.position, Mate.transform.position) > Mate.leash) { PutDown(); Mission.SetStatus("Your partner leaves the hose and comes after you.", 3f); return; }
        if (Mate.Vehicle != null || !Mate.Post.HasValue) { PutDown(); return; }
        Vector3 at = On.AimFrom(Mate.transform.position + Vector3.up), to = Vector3.ProjectOnPlane(at - Mate.transform.position, Vector3.up).normalized;
        Hold(Mate.Animator, Mate.transform, to, false);
        if (Flat(Mate.transform.position, Mate.Post.Value) > 1f) return;
        Mate.transform.rotation = Quaternion.Slerp(Mate.transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (hose.Water01 <= 0f)
        {
            if (Time.time > drySaidAt + 15f) { drySaidAt = Time.time; Mission.SetStatus("Partner: \"Wala nang tubig!\" No water! " + hose.Dry, 4f); }
            return;
        }
        // They know better than to spray a live line.
        if (WaterJet.OnLiveLine(at)) return;
        Spray(to, On);
        // Something solid is between them and it: they do not empty the tank on a wall.
        wasted = (jet.End - at).magnitude < 2f ? 0f : wasted + Time.deltaTime;
        if (wasted < 4f) return;
        wasted = 0f;
        PutDown();
        Mission.SetStatus("Partner: \"I can't reach it from here.\"", 3f);
    }

    void Spray(Vector3 look, WetTarget at)
    {
        IsSpraying = true;
        hose.Use(Time.deltaTime);
        jet.Spray(nozzle.position + nozzle.forward * 0.25f, look, at, Speed, AimHelp, null);
    }

    /// <summary>The nozzle at the hip, both hands on it. The player's is further out: straight behind them their own back hides the water.</summary>
    void Hold(CharacterAnimator who, Transform body, Vector3 way, bool low)
    {
        Vector3 at = body.position + Vector3.up * (low ? 0.72f : 1.08f) + way * 0.34f + Vector3.Cross(Vector3.up, way) * (who == null ? 0.32f : 0.12f);
        nozzle.SetPositionAndRotation(at, Quaternion.LookRotation(way + Vector3.up * 0.12f));
        if (who == null) return;
        who.LeftHandPoint = at + nozzle.forward * 0.16f;
        who.RightHandPoint = at - nozzle.forward * 0.1f;
        who.Overlays |= PoseOverlay.HoldOn;
    }

    static Vector3 Ground(Vector3 p) => (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas) ? hit.position : p) + Vector3.up * 0.05f;

    /// <summary>The hose lies the way it was walked; going back over it takes it in again.</summary>
    void Lay()
    {
        if (line.enabled != (Held != Hands.Nobody)) line.enabled = Held != Hands.Nobody;
        if (Held == Hands.Nobody) return;
        Vector3 feet = (Held == Hands.Player ? Me.transform : Mate.transform).position;
        for (int i = 0; i < laid.Count - 2; i++)
            if (Flat(laid[i], feet) < 0.9f && Mathf.Abs(laid[i].y - feet.y) < 1f) { laid.RemoveRange(i + 1, laid.Count - i - 1); break; }
        if (laid.Count == 0 || Flat(laid[laid.Count - 1], feet) > 0.7f) laid.Add(Ground(feet));
        line.positionCount = laid.Count + 2;
        line.SetPosition(0, truck.RearPoint + Vector3.up * 0.75f);
        for (int i = 0; i < laid.Count; i++) line.SetPosition(i + 1, laid[i]);
        line.SetPosition(laid.Count + 1, nozzle.position - nozzle.forward * 0.13f);
    }
}
