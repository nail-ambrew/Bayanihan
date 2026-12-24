using UnityEngine;

/// <summary>A tall column of smoke on the skyline, from a fire the crew is not sent to.</summary>
public class SmokeColumn : MonoBehaviour
{
    public float radius = 7f;

    ParticleSystem smoke;

    void Start()
    {
        smoke = Plume.Create(Plume.Kind.Smoke, transform.position, radius, true).GetComponent<ParticleSystem>();
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = smoke.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(13f, 18f);          // tall enough to stand over the roofs
        main.startColor = new Color(0.4f, 0.36f, 0.32f, 0.3f);                  // far off, so most of it is haze
        var emission = smoke.emission;
        emission.rateOverTime = 5f;                                             // as many as are kept, or it comes in puffs
        smoke.Play();
    }

    // Beyond the far clip it would be cut off, so it is drawn nearer and smaller, which looks the same.
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || smoke == null) return;
        Vector3 from = cam.transform.position, to = transform.position - from;
        float far = GameplayQuality.Applied.farClip > 0f ? GameplayQuality.Applied.farClip : cam.farClipPlane;
        float scale = Mathf.Min(1f, far * 0.7f / to.magnitude);
        smoke.transform.position = from + to * scale;
        smoke.transform.localScale = Vector3.one * scale;
    }
}
