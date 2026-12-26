using UnityEngine;

/// <summary>
/// The water cannon on the fire truck. Hold HOSE and look where the water should go; near a fire it helps the aim. The tank
/// holds 25 seconds and fills by itself beside the hydrant.
/// </summary>
[RequireComponent(typeof(RescueVehicle))]
public class FireHose : MonoBehaviour
{
    public float tankSeconds = 25f, fillSeconds = 12f;
    [Tooltip("The part that swings with the aim, and the tip the water leaves (set by the importer).")]
    public Transform mount;
    public Transform tip;
    [Tooltip("How fast the water leaves (m/s): this decides how far it reaches.")]
    public float speed = 16f;
    [Tooltip("Within this many degrees of a fire, the water finds it.")]
    public float aimHelp = 16f;

    /// <summary>0..1.</summary>
    public float Water01 { get; private set; } = 1f;
    public bool IsSpraying { get; private set; }
    public bool IsFilling { get; private set; }
    /// <summary>Litres are no use to a driver: seconds of water left.</summary>
    public float SecondsLeft => Water01 * tankSeconds;
    /// <summary>Where the water lands.</summary>
    public Vector3 WaterAt => jet.End;
    /// <summary>What is in reach and wants water, or null.</summary>
    public WetTarget Fire { get; private set; }
    [Tooltip("How long the arc is followed (steps of 0.07 s): 18 reach a kitchen 15 m off, 26 a house 25 m off.")]
    public int arcPoints = 18;

    [Tooltip("The hydrant is joined by hand, and from then on the water does not run out. Otherwise the tank fills by itself beside it.")]
    public bool connects;
    /// <summary>Joined to the hydrant.</summary>
    public bool Connected { get; private set; }
    /// <summary>It stands near enough to be joined to the hydrant, and is not yet.</summary>
    public bool CanConnect => connects && !Connected && vehicle.IsStopped && Hydrant != null && vehicle.DistanceTo(Hydrant.position) < FillRange;
    static Transform Hydrant => LandMission.Instance != null ? LandMission.Instance.hydrant : null;
    /// <summary>What to do when there is no water left.</summary>
    public string Dry => connects ? (CanConnect ? "The tank is empty - connect the hydrant" : "The tank is empty - park by the hydrant " + MissionDefinition.Current.hydrantAt)
                                  : "The tank is empty - fill it at the hydrant " + MissionDefinition.Current.hydrantAt;

    const float FillRange = 8f;
    Vector3 connectedAt;
    float shockedUntil;

    /// <summary>The hydrant's hose goes on. Driving off pulls it off again.</summary>
    public void Connect()
    {
        Connected = true;
        connectedAt = transform.position;
        if (FireGround.Instance != null) FireGround.Instance.HydrantUsed = true;
        QuakeSounds.At(QuakeSound.Thud, Hydrant.position, 0.4f);
        LandMission.Instance.SetStatus("Hydrant connected. The water will not run out here.", 3f);
    }

    /// <summary>This many seconds of water leave the tank.</summary>
    public void Use(float seconds) { if (!Connected) Water01 = Mathf.Max(0f, Water01 - seconds / tankSeconds); }

    RescueVehicle vehicle;
    WaterJet jet;
    AudioSource sound;

    void Awake() => vehicle = GetComponent<RescueVehicle>();

    void Start()
    {
        jet = new WaterJet(arcPoints);
        sound = QuakeSounds.Loop(QuakeSound.Hose, transform);
    }

    void OnDestroy() => jet?.Destroy();

    /// <summary>What HOSE says now, or null.</summary>
    public string Prompt(out bool warning)
    {
        warning = false;
        if (IsFilling && Water01 < 1f) return "Filling the tank at the hydrant";
        if (Fire == null) return null;
        if (Water01 <= 0f) { warning = true; return Dry; }
        if (connects && !vehicle.IsStopped) return "Stop the truck to spray";
        return "Hold " + InputHelper.Key("T", "HOSE") + " and " + Fire.Aim;
    }

    void Update()
    {
        Vector3 look = FootRescuer.Instance != null ? FootRescuer.Instance.LookDirection : transform.forward;
        Fire = WaterJet.Best(tip.position, look);

        var hydrant = Hydrant;
        if (Connected && (transform.position - connectedAt).sqrMagnitude > 1.5f * 1.5f)
        {
            Connected = false;
            LandMission.Instance.SetStatus("You drove off: the hydrant is disconnected.", 3f);
        }
        IsFilling = connects ? Connected && Water01 < 1f : hydrant != null && vehicle.IsStopped && vehicle.DistanceTo(hydrant.position) < FillRange && !IsSpraying;
        if (IsFilling) Water01 = Mathf.Min(1f, Water01 + Time.deltaTime / fillSeconds);

        IsSpraying = vehicle.IsDriven && !InputHelper.GameplayLocked && InputHelper.ThrowHeld() && Water01 > 0f
                     && (!connects || vehicle.IsStopped && !vehicle.Tied && Time.time > shockedUntil);
        vehicle.IsWorking = IsSpraying;
        jet.On = IsSpraying;
        QuakeSounds.Set(sound, IsSpraying ? 0.5f : 0f, 1f);
        if (!IsSpraying) return;
        Use(Time.deltaTime);
        jet.Spray(tip.position, look, Fire, speed, aimHelp, vehicle.GetComponent<Rigidbody>());
        if (connects && jet.Shocks)
        {
            shockedUntil = Time.time + 1.5f;
            QuakeSounds.At(QuakeSound.Spark, jet.End, 0.9f);
            LandMission.Instance.Shocked("Shocked! Never put water on a live line. Have the power cut first.");
        }
        if (mount != null) mount.rotation = Quaternion.Slerp(mount.rotation, Quaternion.LookRotation(jet.Launch), 1f - Mathf.Exp(-12f * Time.deltaTime));
    }
}
