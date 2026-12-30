using UnityEngine;

/// <summary>
/// A rising plume in the art bible's colours: grey-brown smoke, or low tan dust. For the earthquake missions, and for the
/// fire missions when they are made. Leans with the wind the storm shaders use.
/// </summary>
public class Plume : MonoBehaviour
{
    public enum Kind { Smoke, Dust }

    ParticleSystem particles;
    Material material;

    /// <summary>Starts a plume over a patch <paramref name="radius"/> metres wide, or one that has been <paramref name="standing"/> there for a while. Destroy its object to end it.</summary>
    public static Plume Create(Kind kind, Vector3 at, float radius, bool standing = false)
    {
        var plume = new GameObject(kind.ToString()).AddComponent<Plume>();
        plume.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
        plume.Build(kind == Kind.Smoke, radius, standing);
        return plume;
    }

    void Build(bool smoke, float radius, bool standing)
    {
        material = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3005;                        // after the water, like the storm's mist
        particles = gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = particles.main;
        main.loop = true;
        main.prewarm = standing;
        main.maxParticles = 80;                             // big soft sprites: overdraw is what costs on a phone
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = smoke ? new Color(0.27f, 0.24f, 0.22f, 0.4f) : new Color(0.72f, 0.61f, 0.45f, 0.3f);
        main.startLifetime = smoke ? new ParticleSystem.MinMaxCurve(4f, 7f) : new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSpeed = smoke ? new ParticleSystem.MinMaxCurve(1.5f, 3f) : new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.8f, radius * 1.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = particles.emission;
        emission.rateOverTime = (smoke ? 10f : 14f) * Mathf.Lerp(0.75f, 1f, GameplayQuality.Applied.foliageDensity);
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = smoke ? 8f : 60f;
        shape.radius = radius * 0.5f;

        var grow = particles.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, smoke ? 2.2f : 1.3f));
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        Vector4 wind = Shader.GetGlobalVector("_BayanihanWind");
        var lean = particles.forceOverLifetime;
        lean.enabled = true;
        lean.space = ParticleSystemSimulationSpace.World;
        lean.x = wind.x * 0.4f;
        lean.z = wind.z * 0.4f;

        var r = GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        particles.Play();
    }

    void OnDestroy()
    {
        if (material == null) return;
        Destroy(material.mainTexture);
        Destroy(material);
    }
}
