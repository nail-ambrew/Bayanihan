using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// How much the missions draw, from the GRAPHICS setting (Low, Medium, High). Each phone build has only one Unity quality
/// level (Mobile) and each PC build only one (PC), so the setting does its work here, at run time: a shorter view and
/// thicker fog, fewer shadows, a harder house cull and less grass and undergrowth on Low. High changes almost nothing, so the
/// PC picture is the one the map was built for: only the LOD bias is 0.65 rather than the PC level's 2: in the
/// storm nothing further out can be told apart, and it draws far fewer objects. Change the numbers here to retune a preset (see "Running on phones" in
/// Docs/Project/Overview.md for what each one costs).
/// </summary>
public struct GameplayQuality
{
    /// <summary>Camera far clip in metres; 0 leaves the camera's own.</summary>
    public float farClip;
    /// <summary>The least fog density (exponential squared) while the far clip is short, so the map fades out before it is cut off; 0 = the weather's own.</summary>
    public float fogFloor;
    /// <summary>Whether the gameplay camera draws shadows.</summary>
    public bool shadows;
    /// <summary>The LOD bias (0 = the quality level's own: 1 on phones, 2 on PC; High sets 0.65). Lower drops the row houses and other LOD-culled objects out nearer.</summary>
    public float lodBias;
    /// <summary>Multiplies every grass and undergrowth draw distance.</summary>
    public float foliageDistance;
    /// <summary>The share of grass tufts and plants drawn (0..1); the rest are skipped evenly, not by area.</summary>
    public float foliageDensity;
    /// <summary>Whether the gameplay camera may use MSAA.</summary>
    public bool msaa;
    /// <summary>Whether the flood mirrors the houses (it always mirrors the sky). Needs the PC level's depth and colour textures.</summary>
    public bool reflections;
    /// <summary>Whether a phone's gameplay camera keeps its depth, for the foam where the flood meets walls and people. PC always does.</summary>
    public bool waterline;

    public static readonly GameplayQuality Low = new GameplayQuality
    { farClip = 140f, fogFloor = 0.0125f, shadows = false, lodBias = 0.27f, foliageDistance = 0.25f, foliageDensity = 0.2f, msaa = false };

    public static readonly GameplayQuality Medium = new GameplayQuality
    { farClip = 280f, fogFloor = 0.0062f, shadows = true, lodBias = 0.5f, foliageDistance = 0.5f, foliageDensity = 0.65f, msaa = true, waterline = true };

    public static readonly GameplayQuality High = new GameplayQuality
    { farClip = 0f, fogFloor = 0f, shadows = true, lodBias = 0.65f, foliageDistance = 1f, foliageDensity = 1f, msaa = true, reflections = true, waterline = true };

    public static GameplayQuality For(int setting) => setting <= 0 ? Low : setting == 1 ? Medium : High;

    public static GameplayQuality Current => For(GameSettings.Quality).At(GameSettings.RenderDistance);

    /// <summary>
    /// This preset with the view cut off at <paramref name="metres"/> instead (the RENDER DISTANCE setting; 0 = as it is). The
    /// fog closes in to match, so the map always fades out before it is cut. Seeing further than the preset also keeps the
    /// houses further out, up to High's, or they would vanish in plain sight.
    /// </summary>
    public GameplayQuality At(int metres)
    {
        if (metres <= 0) return this;
        var q = this;
        if (farClip > 0f && metres > farClip) q.lodBias = Mathf.Min(High.lodBias, lodBias * metres / farClip);
        q.farClip = metres;
        q.fogFloor = 1.75f / metres;            // as on Low and Medium: about 95 % fog at the far clip
        return q;
    }

    /// <summary>The widest lens the missions have before the FOV setting moves it: on foot and in the water, in degrees.</summary>
    const float WidestOwnLens = 65f;

    /// <summary>
    /// What the LOD bias is multiplied by for a lens this wide. A wide lens makes everything smaller on the screen, so houses
    /// were dropped 26 m away at 110 degrees. Keeping them as far out as before would draw half as much again, over the
    /// budgets in Docs/ART_BIBLE.md, because more of the map is in view: this keeps the same area of it, sides and all.
    /// </summary>
    public static float WideView(float degrees, float aspect)
    {
        if (degrees <= WidestOwnLens) return 1f;
        float tall = Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad), own = Mathf.Tan(WidestOwnLens * 0.5f * Mathf.Deg2Rad);
        return tall / own * Mathf.Sqrt(Mathf.Atan(own * aspect) / Mathf.Atan(tall * aspect));
    }

    // ------------------------------------------------------------------ applying it

    static GameplayQuality applied = High;
    static float baseLodBias = -1f;
    static int baseLevel = -1;
    static readonly HashSet<Camera> shadowsOff = new HashSet<Camera>();
    static readonly HashSet<Camera> msaaOff = new HashSet<Camera>();
    static readonly int DepthId = Shader.PropertyToID("_BayanihanDepth");
    static readonly Dictionary<Camera, (float own, float set)> farOwn = new Dictionary<Camera, (float own, float set)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        applied = High;
        baseLodBias = -1f;
        baseLevel = -1;
        shadowsOff.Clear();
        msaaOff.Clear();
        farOwn.Clear();
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        Application.onBeforeRender -= BeforeRender;
        Application.onBeforeRender += BeforeRender;
        Application.quitting -= Restore;
        Application.quitting += Restore;
    }

    /// <summary>Puts the current preset into effect (GameSettings.Apply calls this when the game starts and when the setting changes).</summary>
    public static void Apply() => Apply(Current);

    /// <summary>Puts a preset into effect: the global parts now, the per-camera parts as each camera renders.</summary>
    public static void Apply(GameplayQuality q)
    {
        applied = q;
        // Only in play: QualitySettings changed in the Editor are saved with the project. Even in Play mode they outlive
        // it, so the level's own bias is remembered (again whenever the level changes) and put back on quit.
        if (!Application.isPlaying) return;
        int level = QualitySettings.GetQualityLevel();
        if (baseLodBias < 0f || level != baseLevel) { baseLodBias = QualitySettings.lodBias; baseLevel = level; }
        QualitySettings.lodBias = q.lodBias > 0f ? q.lodBias : baseLodBias;
        InstancedFoliage.QualityScale = q.foliageDistance;
        InstancedFoliage.DensityScale = q.foliageDensity;
    }

    /// <summary>The least fog density the mission's weather may set now (0 = no floor): the preset's, in a mission.</summary>
    public static float FogFloor => RescueManager.Instance != null ? Applied.fogFloor : 0f;

    /// <summary>The preset in effect now, in the air there is now.</summary>
    public static GameplayQuality Applied =>
        applied.farClip == Low.farClip && GameSettings.RenderDistance <= 0 && LandAtmosphere.Instance != null ? applied.At(LandAtmosphere.Instance.LowView) : applied;

    /// <summary>Stops drawing something once it covers less than <paramref name="share"/> of the screen's height (sooner on lower presets, by their LOD bias).</summary>
    public static void DropFarOff(GameObject thing, float share)
    {
        var group = thing.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(share, thing.GetComponentsInChildren<Renderer>()) });
        group.RecalculateBounds();
    }

    static void Restore()
    {
        if (baseLodBias >= 0f && QualitySettings.GetQualityLevel() == baseLevel) QualitySettings.lodBias = baseLodBias;
        baseLodBias = -1f;
        InstancedFoliage.QualityScale = 1f;
        InstancedFoliage.DensityScale = 1f;
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        Application.onBeforeRender -= BeforeRender;
    }

    // The fog is read for the frame before any camera starts (too late in BeforeCamera). The weather applies the floor
    // itself (TyphoonWeather); this covers a mission without weather, just before the frame is drawn.
    static void BeforeRender()
    {
        var q = Applied;
        if (q.fogFloor > 0f && RescueManager.Instance != null && RenderSettings.fog
            && RenderSettings.fogMode == FogMode.ExponentialSquared && RenderSettings.fogDensity < q.fogFloor)
            RenderSettings.fogDensity = q.fogFloor;
    }

    // Apart from telling the flood whether this camera has depth: only the game's main camera in a mission. The menu, the loadout stage and the Scene view keep their own settings,
    // and the cinematics have CinematicQuality. Cinemachine writes the lens every LateUpdate, so the clamp runs every frame.
    static void BeforeCamera(ScriptableRenderContext context, Camera cam)
    {
        if (cam.cameraType != CameraType.Game) return;
        var data = cam.GetComponent<UniversalAdditionalCameraData>();
        bool gameplay = RescueManager.Instance != null && cam.CompareTag("MainCamera");
        // By the lens as it is, so that the FOV setting works at once and the films keep to their own.
        if (baseLodBias >= 0f)
        {
            float bias = (applied.lodBias > 0f ? applied.lodBias : baseLodBias) * (gameplay ? WideView(cam.fieldOfView, cam.aspect) : 1f);
            if (!Mathf.Approximately(QualitySettings.lodBias, bias)) QualitySettings.lodBias = bias;
        }
        if (gameplay && data != null) data.requiresDepthOption = applied.waterline ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;
        if (data != null) Shader.SetGlobalFloat(DepthId, data.requiresDepthTexture ? 1f : 0f);      // the flood reads it only from a camera that has it
        if (!gameplay) return;
        var q = Applied;

        // Cinemachine sets the lens again every frame. A camera without it would keep the clamped value, so the clip it had
        // is remembered while it is clamped, to give it back when the setting goes up.
        float own = cam.farClipPlane;
        if (farOwn.TryGetValue(cam, out var was) && Mathf.Approximately(cam.farClipPlane, was.set)) own = was.own;
        float target = q.farClip > 0f ? Mathf.Min(own, q.farClip) : own;
        cam.farClipPlane = target;
        if (target < own) farOwn[cam] = (own, target); else farOwn.Remove(cam);

        if (data != null)
        {
            if (!q.shadows && data.renderShadows) { data.renderShadows = false; shadowsOff.Add(cam); }
            else if (q.shadows && shadowsOff.Remove(cam)) data.renderShadows = true;
        }
        if (!q.msaa && cam.allowMSAA) { cam.allowMSAA = false; msaaOff.Add(cam); }
        else if (q.msaa && msaaOff.Remove(cam)) cam.allowMSAA = true;
    }
}
