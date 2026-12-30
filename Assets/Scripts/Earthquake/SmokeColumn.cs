using UnityEngine;

/// <summary>A tall column of smoke on the skyline: from a fire the crew is not sent to, or over the one they fight (<see cref="FireAtmosphere"/>).</summary>
public class SmokeColumn : MonoBehaviour
{
    public float radius = 7f;
    [Tooltip("How long a puff lasts, and so how tall the column stands (seconds).")]
    public Vector2 lasts = new Vector2(13f, 18f);                               // tall enough to stand over the roofs
    public Color colour = new Color(0.4f, 0.36f, 0.32f, 0.3f);                  // far off, so most of it is haze
    [Tooltip("Puffs a second.")]
    public float rate = 5f;                                                     // as many as are kept, or it comes in puffs

    /// <summary>What a puff looks like. Null = a soft dot. The column destroys it.</summary>
    [System.NonSerialized] public Texture2D picture;
    /// <summary>0..1: thinner as what is under it goes out.</summary>
    public float Strength { get; set; } = 1f;

    ParticleSystem smoke;
    float shown = 1f;

    void Start()
    {
        smoke = Plume.Create(Plume.Kind.Smoke, transform.position, radius, true).GetComponent<ParticleSystem>();
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (picture != null)
        {
            var material = smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            Destroy(material.mainTexture);
            material.mainTexture = picture;
        }
        var main = smoke.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lasts.x, lasts.y);
        main.startColor = colour;
        var emission = smoke.emission;
        emission.rateOverTime = rate;
        smoke.Play();
    }

    // Beyond the far clip it would be cut off, so it is drawn nearer and smaller, which looks the same.
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || smoke == null) return;
        if (Mathf.Abs(shown - Strength) > 0.01f || shown != Strength && Strength <= 0f)
        {
            shown = Strength;
            var emission = smoke.emission;
            emission.rateOverTime = rate * Mathf.Sqrt(shown);
            var main = smoke.main;
            var c = colour;
            c.a *= Mathf.Lerp(0.4f, 1f, shown);
            main.startColor = c;
        }
        Vector3 from = cam.transform.position, to = transform.position - from;
        float far = GameplayQuality.Applied.farClip > 0f ? GameplayQuality.Applied.farClip : cam.farClipPlane;
        float scale = Mathf.Min(1f, far * 0.7f / to.magnitude);
        smoke.transform.position = from + to * scale;
        smoke.transform.localScale = Vector3.one * scale;
    }
}
