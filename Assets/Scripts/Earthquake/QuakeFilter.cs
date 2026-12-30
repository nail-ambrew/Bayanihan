using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The picture's own filter for an earthquake mission, over the look the player picked (<see cref="ColorGrade"/>), which still
/// shows through: warm lights and drained shadows all the time, a tan veil while a dust wave hangs in the air, and a
/// darker, harder picture that comes and goes with the aftershock. Three post-processing volumes whose weights follow the
/// mission. No flashes. Reduce Motion takes the smear at the edges away, and Low also goes without the grain.
/// Made by <see cref="QuakeAtmosphere"/>.
/// </summary>
public class QuakeFilter : MonoBehaviour
{
    const float Always = 0.7f;

    Volume air, dust, shock;
    FilmGrain grain;
    ChromaticAberration smear;

    void Start()
    {
        air = Make("Dusty air", 10f, 0f, -20f, 0.16f, 15f, new Color(1f, 0.975f, 0.94f), 0.32f);
        air.weight = Always;
        var tone = air.profile.Add<SplitToning>();
        tone.shadows.Override(new Color(0.42f, 0.47f, 0.51f));
        tone.highlights.Override(new Color(0.56f, 0.52f, 0.45f));
        var bloom = air.profile.Add<Bloom>();
        bloom.threshold.Override(0.88f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(new Color(1f, 0.9f, 0.74f));
        grain = air.profile.Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Medium2);
        grain.intensity.Override(0.28f);

        dust = Make("Dust wave", 11f, 9f, -34f, 0.1f, 4f, new Color(1f, 0.94f, 0.84f), 0.36f);

        shock = Make("Aftershock", 12f, 2f, -16f, 0.05f, 26f, new Color(1f, 0.96f, 0.92f), 0.38f);
        smear = shock.profile.Add<ChromaticAberration>();
        smear.intensity.Override(0.18f);
        Update();
    }

    Volume Make(string label, float priority, float temperature, float saturation, float exposure, float contrast, Color filter, float edge)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = priority;
        v.weight = 0f;
        var p = v.profile;                      // its own, empty until now
        var colour = p.Add<ColorAdjustments>();
        colour.postExposure.Override(exposure);
        colour.contrast.Override(contrast);
        colour.saturation.Override(saturation);
        colour.colorFilter.Override(filter);
        p.Add<WhiteBalance>().temperature.Override(temperature);
        var vignette = p.Add<Vignette>();
        vignette.color.Override(new Color(0.09f, 0.06f, 0.035f));
        vignette.intensity.Override(edge);
        return v;
    }

    void OnDestroy()
    {
        foreach (var v in new[] { air, dust, shock })
        {
            if (v == null) continue;
            foreach (var part in v.profile.components) Destroy(part);
            Destroy(v.profile);
        }
    }

    void Update()
    {
        dust.weight = QuakeAtmosphere.Instance != null ? QuakeAtmosphere.Instance.Dust : 0f;
        shock.weight = 0.8f * Aftershock.Strength;       // the dust it throws up still shows through
        bool better = GameplayQuality.Applied.msaa;
        grain.active = better;
        smear.active = better && !GameSettings.ReduceMotion;
    }
}
