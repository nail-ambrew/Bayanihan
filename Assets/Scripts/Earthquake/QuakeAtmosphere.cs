using UnityEngine;

/// <summary>
/// The air of an earthquake mission: the pale, dusty sun, the hazy sky and the tan fog of the Earthquake look. No rain, no wet,
/// only a light breeze. It also makes the picture's filter (<see cref="QuakeFilter"/>) and what hangs in the air
/// (<see cref="QuakeAir"/>).
/// </summary>
public class QuakeAtmosphere : LandAtmosphere
{
    [Tooltip("What a full dust wave (Dust = 1) adds to the fog.")]
    public float dustDensity = 0.022f;

    /// <summary>The one in the scene, or null.</summary>
    public static new QuakeAtmosphere Instance => LandAtmosphere.Instance as QuakeAtmosphere;

    /// <summary>0..1: how much of a dust wave hangs in the air. It thins out by itself (<see cref="Raise"/>).</summary>
    public float Dust { get; private set; }

    protected override string LookName => "Earthquake";
    protected override float SunLeft => 1f - 0.35f * Dust;
    protected override float MoreFog => dustDensity * Dust;

    float dustFade = 20f;

    protected override void Start()
    {
        base.Start();
        new GameObject("Quake Filter").AddComponent<QuakeFilter>().transform.SetParent(transform, false);
        new GameObject("Quake Air").AddComponent<QuakeAir>().transform.SetParent(transform, false);
    }

    /// <summary>A wave of dust goes up, and thins out over <paramref name="seconds"/>.</summary>
    public void Raise(float amount, float seconds)
    {
        Dust = Mathf.Max(Dust, Mathf.Clamp01(amount));
        dustFade = Mathf.Max(0.1f, seconds);
    }

    protected override void Update()
    {
        Dust = Mathf.MoveTowards(Dust, 0f, Time.deltaTime / dustFade);
        base.Update();
    }
}
