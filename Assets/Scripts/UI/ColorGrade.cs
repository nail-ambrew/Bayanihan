using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The looks a player can pick for the mission in Settings, applied to the global post-processing Volume of whatever
/// scene is loaded (the gameplay maps have one; the menus do not, so they are left alone). Each look sets the same
/// overrides, so switching between them in the pause menu changes the picture at once and leaves nothing behind.
/// </summary>
public static class ColorGrade
{
    /// <summary>What the Settings page offers, in order. Index 0 is the default.</summary>
    public static readonly string[] Names = { "DEFAULT", "VIBRANT", "STORMY" };

    /// <summary>A look to use instead of the player's own, without saving it (the visual captures). Null = the player's.</summary>
    public static int? Override;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOverride() => Override = null;

    struct Look
    {
        public float exposure, contrast, saturation, temperature, vignette, toning;       // toning: cool shadows against warm lights, 0..1
        public Color filter;
    }

    static readonly Look[] looks =
    {
        // DEFAULT: nearly neutral. The mood comes from the light looks (LightLook); this only adds depth.
        new Look { exposure = 0.2f, contrast = 20f, saturation = 10f, temperature = 0f, vignette = 0.28f, toning = 0.6f, filter = Color.white },
        // VIBRANT: bolder colour and contrast, for small screens and bright rooms.
        new Look { exposure = 0.35f, contrast = 26f, saturation = 45f, temperature = 6f, vignette = 0.24f, toning = 0.4f, filter = new Color(1f, 0.985f, 0.96f) },
        // STORMY: the darkest and coldest, with the warm light left in.
        new Look { exposure = -0.1f, contrast = 24f, saturation = -4f, temperature = -5f, vignette = 0.34f, toning = 0.8f, filter = Color.white },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyToScene();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyToScene();

    /// <summary>Puts the chosen look on every global Volume that is loaded. Safe to call when there is none.</summary>
    public static void ApplyToScene()
    {
        if (!Application.isPlaying) return;      // edits the Volumes' runtime copies, never the profile assets
        var look = looks[Override ?? GameSettings.ColorGrade];
        foreach (var volume in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            if (volume.isGlobal && volume.GetComponentInParent<QuakeFilter>() == null && volume.GetComponentInParent<FireFilter>() == null       // the missions' own lie over the player's look
                && (volume.HasInstantiatedProfile() || volume.sharedProfile != null))
                Apply(volume.profile, look);      // .profile is the Volume's own runtime copy
    }

    static void Apply(VolumeProfile profile, Look look)
    {
        if (!profile.TryGet<ColorAdjustments>(out var colour)) colour = profile.Add<ColorAdjustments>();
        colour.active = true;
        colour.postExposure.Override(look.exposure);
        colour.contrast.Override(look.contrast);
        colour.saturation.Override(look.saturation);
        colour.colorFilter.Override(look.filter);

        if (!profile.TryGet<WhiteBalance>(out var balance)) balance = profile.Add<WhiteBalance>();
        balance.active = true;
        balance.temperature.Override(look.temperature);

        if (!profile.TryGet<Vignette>(out var vignette)) vignette = profile.Add<Vignette>();
        vignette.active = true;
        vignette.intensity.Override(look.vignette);

        if (!profile.TryGet<SplitToning>(out var tone)) tone = profile.Add<SplitToning>();
        tone.active = true;
        tone.shadows.Override(Color.Lerp(Color.gray, new Color(0.36f, 0.49f, 0.60f), look.toning));
        tone.highlights.Override(Color.Lerp(Color.gray, new Color(0.62f, 0.51f, 0.38f), look.toning));

        if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>();
        bloom.active = true;
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.45f);
        bloom.scatter.Override(0.62f);
    }
}
