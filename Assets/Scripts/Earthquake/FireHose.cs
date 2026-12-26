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
    /// <summary>What is in reach and wants water, or null.</summary>
    public WetTarget Fire { get; private set; }
    [Tooltip("How long the arc is followed (steps of 0.07 s): 18 reach a kitchen 15 m off, 26 a house 25 m off.")]
    public int arcPoints = 18;

    const float FillRange = 8f;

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
        if (Water01 <= 0f) { warning = true; return "The tank is empty - fill it at the hydrant " + MissionDefinition.Current.hydrantAt; }
        return "Hold " + InputHelper.Key("T", "HOSE") + " and " + Fire.Aim;
    }

    void Update()
    {
        Vector3 look = FootRescuer.Instance != null ? FootRescuer.Instance.LookDirection : transform.forward;
        Fire = WaterJet.Best(tip.position, look);

        var hydrant = LandMission.Instance != null ? LandMission.Instance.hydrant : null;
        IsFilling = hydrant != null && vehicle.IsStopped && vehicle.DistanceTo(hydrant.position) < FillRange && !IsSpraying;
        if (IsFilling) Water01 = Mathf.Min(1f, Water01 + Time.deltaTime / fillSeconds);

        IsSpraying = vehicle.IsDriven && !InputHelper.GameplayLocked && InputHelper.ThrowHeld() && Water01 > 0f;
        vehicle.IsWorking = IsSpraying;
        jet.On = IsSpraying;
        QuakeSounds.Set(sound, IsSpraying ? 0.5f : 0f, 1f);
        if (!IsSpraying) return;
        Water01 = Mathf.Max(0f, Water01 - Time.deltaTime / tankSeconds);
        jet.Spray(tip.position, look, Fire, speed, aimHelp, vehicle.GetComponent<Rigidbody>());
        if (mount != null) mount.rotation = Quaternion.Slerp(mount.rotation, Quaternion.LookRotation(jet.Launch), 1f - Mathf.Exp(-12f * Time.deltaTime));
    }
}
