using UnityEngine;

/// <summary>
/// The water cannon on the fire truck. Hold HOSE and look where the water should go; near a fire it helps the aim. The tank
/// holds 25 seconds and fills by itself beside the hydrant at the hall.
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
    /// <summary>The fire in reach, or null.</summary>
    public KitchenFire Fire { get; private set; }

    const int Points = 18;
    const float FillRange = 8f;

    RescueVehicle vehicle;
    LineRenderer jet;
    Material material;
    AudioSource sound;
    readonly Vector3[] arc = new Vector3[Points];

    void Awake() => vehicle = GetComponent<RescueVehicle>();

    void Start()
    {
        var go = new GameObject("Water jet");
        jet = go.AddComponent<LineRenderer>();
        jet.positionCount = Points;
        jet.widthCurve = AnimationCurve.EaseInOut(0f, 0.10f, 1f, 0.55f);
        jet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        material = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3007;
        jet.sharedMaterial = material;
        jet.startColor = new Color(0.86f, 0.93f, 0.97f, 0.85f);
        jet.endColor = new Color(0.86f, 0.93f, 0.97f, 0.25f);
        jet.textureMode = LineTextureMode.Stretch;
        jet.enabled = false;
        sound = QuakeSounds.Loop(QuakeSound.Hose, transform);
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (jet != null) Destroy(jet.gameObject);
    }

    /// <summary>What HOSE says now, or null.</summary>
    public string Prompt(out bool warning)
    {
        warning = false;
        if (IsFilling && Water01 < 1f) return "Filling the tank at the hydrant";
        if (Fire == null) return null;
        if (Water01 <= 0f) { warning = true; return "The tank is empty - fill it at the hydrant on Hebron Street"; }
        return "Hold " + InputHelper.Key("T", "HOSE") + " and aim at the fire";
    }

    void Update()
    {
        Fire = null;
        foreach (var o in Obstacle.All)
            if (o is KitchenFire f && !f.Cleared && Vector3.ProjectOnPlane(f.Centre - tip.position, Vector3.up).magnitude <= f.hoseRange) Fire = f;

        var hydrant = LandMission.Instance != null ? LandMission.Instance.hydrant : null;
        IsFilling = hydrant != null && vehicle.IsStopped && vehicle.DistanceTo(hydrant.position) < FillRange && !IsSpraying;
        if (IsFilling) Water01 = Mathf.Min(1f, Water01 + Time.deltaTime / fillSeconds);

        IsSpraying = vehicle.IsDriven && !InputHelper.GameplayLocked && InputHelper.ThrowHeld() && Water01 > 0f;
        vehicle.IsWorking = IsSpraying;
        jet.enabled = IsSpraying;
        QuakeSounds.Set(sound, IsSpraying ? 0.5f : 0f, 1f);
        if (!IsSpraying) return;
        Water01 = Mathf.Max(0f, Water01 - Time.deltaTime / tankSeconds);
        Spray();
    }

    void Spray()
    {
        Vector3 look = FootRescuer.Instance != null ? FootRescuer.Instance.LookDirection : transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        Vector3 launch = (flat + Vector3.up * Mathf.Clamp(look.y + 0.32f, 0.02f, 0.75f)).normalized * speed;
        bool on = false;
        if (Fire != null)
        {
            Vector3 to = Fire.Centre - tip.position;
            Vector3 level = Vector3.ProjectOnPlane(to, Vector3.up);
            if (Vector3.Angle(flat, level) <= aimHelp)
            {
                // The flatter of the two throws that land on it.
                float t = level.magnitude / (speed * 0.95f);
                launch = level / t + Vector3.up * (to.y / t + 0.5f * 9.8f * t);
                on = true;
            }
        }
        if (mount != null) mount.rotation = Quaternion.Slerp(mount.rotation, Quaternion.LookRotation(launch), 1f - Mathf.Exp(-12f * Time.deltaTime));

        Vector3 p = tip.position, v = launch;
        const float step = 0.07f;
        int last = Points;
        for (int i = 0; i < Points; i++)
        {
            arc[i] = p;
            if (last < Points) continue;
            if (Physics.Linecast(p, p + v * step, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.attachedRigidbody != GetComponent<Rigidbody>())
            { p = hit.point; last = i; continue; }
            if (on && (p - Fire.Centre).sqrMagnitude < 0.6f) { last = i; continue; }
            p += v * step;
            v += Vector3.down * (9.8f * step);
        }
        jet.SetPositions(arc);
        QuakeFx.Steam(p, 0.35f);           // spray where it lands
        if (Fire != null && (p - Fire.Centre).sqrMagnitude < 1.8f * 1.8f) Fire.Douse(Time.deltaTime);
    }
}
