using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the sprites picked from the Figma export (Assets/UI/Figma/HUD and Category): Sprite (2D and UI),
/// no mipmaps, high-quality compression. Set on import so a re-export cannot come in with the wrong settings. The
/// Bayanihan &gt; UI &gt; Assign Figma Sprites menu then puts the HUD ones into Resources/UI/UiAssets.
/// </summary>
public class FigmaSpriteImporter : AssetPostprocessor
{
    const string HudFolder = "Assets/UI/Figma/HUD/";
    const string CategoryFolder = "Assets/UI/Figma/Category/";
    const string BackgroundFolder = "Assets/UI/Backgrounds/";       // stills taken in the game itself (film_menu_17.6 of the visual captures)

    void OnPreprocessTexture()
    {
        bool hud = assetPath.StartsWith(HudFolder);
        bool background = assetPath.StartsWith(BackgroundFolder);
        if (!hud && !background && !assetPath.StartsWith(CategoryFolder)) return;

        var t = (TextureImporter)assetImporter;
        t.textureType = TextureImporterType.Sprite;
        t.spriteImportMode = SpriteImportMode.Single;
        t.mipmapEnabled = false;
        t.alphaIsTransparency = true;
        t.textureCompression = TextureImporterCompression.CompressedHQ;
        // Icons are drawn at most ~64 px tall on a phone; the card pictures fill a third of the screen.
        t.maxTextureSize = hud ? 512 : background ? 2048 : 1024;
        // The Figma file exported these two white icons on a black square: their brightness is their shape.
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        t.alphaSource = name == "icon_mask" || name == "icon_wrench"
            ? TextureImporterAlphaSource.FromGrayScale
            : TextureImporterAlphaSource.FromInput;
    }

    static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    /// <summary>Fills the HUD slots of Resources/UI/UiAssets from Assets/UI/Figma/HUD and Category.</summary>
    [MenuItem("Bayanihan/UI/Assign Figma Sprites")]
    public static void Assign()
    {
        var assets = AssetDatabase.LoadAssetAtPath<UiAssets>("Assets/Resources/" + UiAssets.ResourcePath + ".asset");
        if (assets == null) { Debug.LogError("FigmaSpriteImporter: Assets/Resources/UI/UiAssets.asset is missing."); return; }

        assets.background = Load(BackgroundFolder + "storm_team.png");
        assets.clockIcon = Load(HudFolder + "icon_clock.png");
        assets.shieldIcon = Load(HudFolder + "icon_shield.png");
        assets.boatIcon = Load(HudFolder + "icon_boat.png");
        assets.trophyIcon = Load(HudFolder + "icon_trophy.png");
        assets.pauseIcon = Load(HudFolder + "hud_pause.png");
        assets.handshakeIcon = Load(HudFolder + "icon_handshake.png");
        assets.buttonGlow = Load(HudFolder + "hud_glow.png");
        assets.nextArrow = Load(CategoryFolder + "icon_arrow_next.png");
        assets.modeOffline = Load(CategoryFolder + "mode_offline.png");
        assets.modeMultiplayer = Load(CategoryFolder + "mode_multiplayer.png");
        // In the order of RescueItemId: Lifebuoy, FirstAid, Flashlight, Rope, Radio, Raincoat (no flat raincoat in Figma), Stretcher, Wedge, Wrench, Mask, Crowbar.
        assets.flatItemIcons = new[]
        {
            Load(HudFolder + "icon_lifebuoy.png"), Load(HudFolder + "icon_firstaid.png"), Load(HudFolder + "icon_flashlight.png"),
            Load(HudFolder + "icon_rope.png"), Load(HudFolder + "icon_radio.png"), null,
            Load(HudFolder + "icon_stretcher.png"), Load(HudFolder + "icon_wedge.png"), Load(HudFolder + "icon_wrench.png"),
            Load(HudFolder + "icon_mask.png"), Load(HudFolder + "icon_crowbar.png")
        };
        EditorUtility.SetDirty(assets);
        AssetDatabase.SaveAssets();
        Debug.Log("FigmaSpriteImporter: HUD sprites assigned to UiAssets.");
    }
}
