using UnityEngine;

/// <summary>
/// The air of a fire mission by day: a pale sun through brown smoke, cool shade, and blue left at the edges of the sky. The
/// nearer the row, the darker and the thicker, as long as something still burns there. It also makes the picture's filter
/// (<see cref="FireFilter"/>), what hangs in the air (<see cref="FireAir"/>) and the tall column over the row.
/// </summary>
public class FireAtmosphere : LandAtmosphere
{
    [Tooltip("The middle of what burns.")]
    public Transform centre;
    [Tooltip("Within the first distance the air is at its thickest; beyond the second nothing of it is left (metres).")]
    public Vector2 reach = new Vector2(8f, 45f);
    [Tooltip("What it adds to the fog right by the fire.")]
    public float smokeDensity = 0.012f;
    [Tooltip("Bayanihan/Shimmer and Bayanihan/WetPatch. Empty = no hot air over the flames, and nothing gets wet.")]
    public Material shimmer, wet;

    /// <summary>The one in the scene, or null.</summary>
    public static new FireAtmosphere Instance => LandAtmosphere.Instance as FireAtmosphere;

    /// <summary>0..1: how deep in the fire's own air the viewer stands.</summary>
    public float Near { get; private set; }
    /// <summary>0..1: how much of the row burns. One home in full flame is 0.75. It follows the fire slowly, as smoke does.</summary>
    public float Blaze { get; private set; }

    /// <summary>Smoke hides more than the earthquake's dust, and the row, crowd and flames need the triangles.</summary>
    public override int LowView => 90;
    protected override string LookName => "Fire";
    protected override float SunLeft => 1f - 0.35f * Near;
    protected override float MoreFog => smokeDensity * Near;
    protected override Color Tint(Color fog) => Color.Lerp(fog, new Color(0.40f, 0.36f, 0.33f), 0.7f * Near);

    SmokeColumn column;
    bool begun;

    protected override void Start()
    {
        base.Start();
        new GameObject("Fire Filter").AddComponent<FireFilter>().transform.SetParent(transform, false);
        new GameObject("Fire Air").AddComponent<FireAir>().transform.SetParent(transform, false);
        var fire = FireGround.Instance;
        if (fire == null || fire.units.Length == 0) return;
        // Over the home that burned first: one column that can be seen from the station, 120 m off.
        column = new GameObject("Smoke over the row").AddComponent<SmokeColumn>();
        column.transform.SetParent(transform, false);
        column.transform.position = fire.units[0].transform.TransformPoint(fire.units[0].roofAt + Vector3.up);
        column.radius = 8.1f;
        column.lasts = new Vector2(15f, 21f);
        column.colour = new Color(0.27f, 0.245f, 0.225f, 0.46f);
        column.rate = GameplayQuality.Applied.foliageDensity < 0.3f ? 2.5f : 4.2f;           // what is kept is 80 puffs at most
        column.picture = FireAir.Billow();
    }

    protected override void Update()
    {
        base.Update();
        float left = 1f;
        if (FireGround.Instance != null)
            foreach (var u in FireGround.Instance.units) left *= 1f - 0.75f * (u.Burning ? Mathf.Lerp(0.5f, 1f, u.Heat) : 0.4f * u.Heat);
        // It has burned for a while when the crew comes.
        Blaze = begun ? Mathf.MoveTowards(Blaze, 1f - left, Time.deltaTime * 0.08f) : 1f - left;
        begun = true;
        if (column != null) column.Strength = Blaze;
        if (cam == null || centre == null) return;
        float away = Vector3.ProjectOnPlane(cam.transform.position - centre.position, Vector3.up).magnitude;
        Near = Mathf.MoveTowards(Near, Mathf.InverseLerp(reach.y, reach.x, away) * Mathf.Clamp01(Blaze * 1.4f), Time.deltaTime);
    }
}
