using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The picture's own filter for a fire mission, over the look the player picked (<see cref="ColorGrade"/>), which still shows
/// through: a little colour gone from everything and a glow round what burns, darker near the row, and dark edges in thick smoke.
/// It never turns the houses orange, which is kept for people. No flashes: each weight follows something slow.
/// Made by <see cref="FireAtmosphere"/>.
/// </summary>
public class FireFilter : MonoBehaviour
{
    Volume air, near, smoke, eyes;
    ColorAdjustments sight;

    void Start()
    {
        air = Make("Smoky air", 10f, -14f, 0.04f, 10f, new Color(1f, 0.985f, 0.965f), 0.26f);
        air.weight = 0.65f;
        var tone = air.profile.Add<SplitToning>();
        tone.shadows.Override(new Color(0.45f, 0.48f, 0.51f));
        tone.highlights.Override(new Color(0.53f, 0.51f, 0.48f));
        var bloom = air.profile.Add<Bloom>();
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.65f);
        bloom.scatter.Override(0.62f);
        near = Make("By the fire", 11f, -22f, -0.24f, 16f, new Color(1f, 0.97f, 0.94f), 0.36f);
        smoke = Make("In the smoke", 12f, -30f, -0.2f, 12f, new Color(1f, 0.98f, 0.96f), 0.5f);
        // Under a roof that casts a shadow the floor is all but black, until the eyes are used to it.
        eyes = new GameObject("Eyes used to the dark").AddComponent<Volume>();
        eyes.transform.SetParent(transform, false);
        eyes.isGlobal = true;
        eyes.priority = 13f;
        eyes.weight = 0f;
        sight = eyes.profile.Add<ColorAdjustments>();
        Update();
    }

    Volume Make(string label, float priority, float saturation, float exposure, float contrast, Color filter, float edge)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = priority;
        v.weight = 0f;
        var colour = v.profile.Add<ColorAdjustments>();     // its own profile, empty until now
        colour.postExposure.Override(exposure);
        colour.contrast.Override(contrast);
        colour.saturation.Override(saturation);
        colour.colorFilter.Override(filter);
        var vignette = v.profile.Add<Vignette>();
        vignette.color.Override(new Color(0.055f, 0.05f, 0.045f));
        vignette.intensity.Override(edge);
        return v;
    }

    void Update()
    {
        near.weight = FireAtmosphere.Instance != null ? FireAtmosphere.Instance.Near : 0f;
        smoke.weight = FireGround.Instance != null ? FireGround.Instance.InSmoke : 0f;
        // Low draws no shadows, so its rooms start out lighter.
        sight.postExposure.Override(GameplayQuality.Applied.shadows ? 1.6f : 0.6f);
        eyes.weight = Mathf.MoveTowards(eyes.weight, FireGround.Instance != null && FireGround.Instance.Room != null ? 1f : 0f, Time.deltaTime * 0.8f);
    }

    void OnDestroy()
    {
        foreach (var v in new[] { air, near, smoke, eyes })
        {
            if (v == null) continue;
            foreach (var part in v.profile.components) Destroy(part);
            Destroy(v.profile);
        }
    }
}
