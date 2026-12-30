using UnityEngine;

/// <summary>
/// The Figma "Bayanihan UI" look, in one place: colours, sizes and the design frame every screen is laid out on.
/// Screens are laid out in Figma units (the frames are 852 x 393, a landscape phone) and the canvas scales them to the
/// real screen, so a number here is the number in the Figma file.
/// </summary>
public static class UiTheme
{
    /// <summary>The size of a Figma frame. Every screen is laid out on this and scaled to the device.</summary>
    public static readonly Vector2 Reference = new Vector2(852f, 393f);

    // ------------------------------------------------------------------ palette (read off the Figma frames)
    /// <summary>Buttons, headers, the loading bar: the Bayanihan orange.</summary>
    public static readonly Color Orange      = Hex(0xF0, 0x9A, 0x47);
    public static readonly Color OrangeDeep  = Hex(0xD9, 0x7C, 0x2A);
    /// <summary>Orange words on cream, paper, white or a picked green card (dark enough for 4.5:1 on each), and the logo's dark outline.</summary>
    public static readonly Color OrangeBurnt = Hex(0x8A, 0x43, 0x0E);
    /// <summary>The Equipment panel.</summary>
    public static readonly Color Brown       = Hex(0x9C, 0x62, 0x2F);
    public static readonly Color BrownDark   = Hex(0x6B, 0x41, 0x1E);
    /// <summary>Item cards, the slots, the Dispatch box.</summary>
    public static readonly Color Cream       = Hex(0xF8, 0xD5, 0xA6);
    public static readonly Color CreamLight  = Hex(0xFD, 0xEA, 0xCF);
    /// <summary>The paper of the Loadout panel and the Mission Stats card.</summary>
    public static readonly Color Paper       = Hex(0xF6, 0xE3, 0xC4);
    public static readonly Color Ink         = Hex(0x2E, 0x1F, 0x14);
    public static readonly Color InkSoft     = Hex(0x6B, 0x55, 0x42);
    /// <summary>A picked item and the Launch button.</summary>
    public static readonly Color Green       = Hex(0x8E, 0xE3, 0x6A);
    public static readonly Color GreenDeep   = Hex(0x4E, 0x9C, 0x2C);
    public static readonly Color White       = Color.white;
    public static readonly Color Placeholder = Hex(0x9A, 0x9A, 0x9A);
    public static readonly Color Error       = Hex(0xD2, 0x2E, 0x26);
    public static readonly Color Ok          = Hex(0x3F, 0x8C, 0x25);
    /// <summary>Good news in words on paper, where Ok is too pale to read (3.3:1). Bad news there is Danger.</summary>
    public static readonly Color OkInk       = Hex(0x2C, 0x6A, 0x19);
    /// <summary>The blurred dim behind the pause menu and its dialogs.</summary>
    public static readonly Color Scrim       = new Color(0.08f, 0.06f, 0.05f, 0.72f);
    /// <summary>The see-through orange of the Mission Complete board.</summary>
    public static readonly Color Board       = new Color(0.94f, 0.60f, 0.28f, 0.88f);
    /// <summary>HUD chips and cards over the 3D view.</summary>
    public static readonly Color HudPanel    = new Color(0.17f, 0.11f, 0.07f, 0.78f);
    public static readonly Color Warning     = Hex(0xFF, 0x9A, 0x5C);
    public static readonly Color Notice      = Hex(0xFF, 0xE0, 0x6E);

    // ------------------------------------------------------------------ the new HUD and the selection screens
    // Sampled from the Figma HUD, Category, Missions and Game Mode frames (Assets/UI/Figma/Reference).
    /// <summary>HUD chips, the pause button, RESCUE and THROW, the joystick's thumb: brighter than the menus' orange.</summary>
    public static readonly Color HudOrange   = Hex(0xFC, 0x96, 0x1D);
    /// <summary>Danger: the POWER CUT button and hazard icons. Always shown with an icon, never colour alone.</summary>
    public static readonly Color Danger      = Hex(0xBF, 0x19, 0x28);
    /// <summary>The reticle, ring and chevrons on the target resident.</summary>
    public static readonly Color Target      = Hex(0xFF, 0xC2, 0x1A);
    /// <summary>The resident card over a person in the water (drawn see-through over the world).</summary>
    public static readonly Color CardCream   = Hex(0xFE, 0xEE, 0xD1);
    /// <summary>The dark pill under the minimap (hazard and distance).</summary>
    public static readonly Color HudPill     = new Color(0.10f, 0.07f, 0.06f, 0.85f);
    /// <summary>The title pill and header pill of the selection screens.</summary>
    public static readonly Color TitleOrange = Hex(0xFB, 0x7A, 0x03);
    /// <summary>The panel behind the cards on the selection screens.</summary>
    public static readonly Color SelectPanel = Hex(0xFE, 0xB7, 0x6D);
    /// <summary>A card that is not picked, and its light rim.</summary>
    public static readonly Color CardFill    = Hex(0xFB, 0xB8, 0x73);
    public static readonly Color CardRim     = Hex(0xFD, 0xE8, 0xCF);
    /// <summary>The picked card: light green inside a green rim with a soft glow.</summary>
    public static readonly Color SelectGreen = Hex(0xBB, 0xFE, 0x8B);
    public static readonly Color SelectRim   = Hex(0x3C, 0xC8, 0x1E);
    /// <summary>NEXT (green) and BACK (peach), bottom corners of the selection screens.</summary>
    public static readonly Color NextGreen   = Hex(0x85, 0xFF, 0x58);
    public static readonly Color BackPeach   = Hex(0xFF, 0xBD, 0x7C);
    /// <summary>How tall a thing is under a fingertip where there is room, in Figma units, whatever is drawn there (UiKit.TouchArea).</summary>
    public const float MinTouch = 34f;

    // ------------------------------------------------------------------ type sizes
    // The frame is a phone's screen in points, so these are points on the phone. The Figma file set body text at 8
    // and captions at 6, well under the 11 pt a phone can comfortably be read at; they are raised here.
    public const int LogoSize = 26;
    public const int TitleSize = 22;      // MISSION COMPLETE!, EQUIPMENT, LOADOUT (already big enough)
    public const int MenuSize = 16;       // HOW TO PLAY, PLAY ...
    public const int ButtonSize = 14;
    public const int BodySize = 12;
    public const int SmallSize = 10;

    // ------------------------------------------------------------------ the HUD
    /// <summary>
    /// The HUD and touch controls are drawn this much bigger than the Figma frame (see <see cref="UiZoom"/>), so its
    /// chips read and its buttons take a thumb. The HUD sizes below are in HUD units, before this zoom.
    /// </summary>
    public const float HudZoom = 1.3f;
    public const int HudValue = 12;       // the numbers in the clock, safe, boat and score chips
    public const int HudPrompt = 10;      // what to do next, bottom centre
    public const int HudText = 9;         // card names, marker chips, the roster header
    public const int HudSmall = 8;        // chip captions, roster rows, card details
    public const int HudTiny = 7;         // an item's state under its icon

    // ------------------------------------------------------------------ shapes: one radius per kind of thing
    /// <summary>Boards, the sign-in card, notices: the big outer shapes.</summary>
    public const float RadiusBoard = 10f;
    /// <summary>Paper inside a board, the Equipment and Loadout panels, Dispatch, HUD prompts.</summary>
    public const float RadiusPanel = 8f;
    /// <summary>Item cards, header bars, every HUD chip and card.</summary>
    public const float RadiusCard = 6f;
    /// <summary>Buttons and choice chips.</summary>
    public const float RadiusButton = 4f;
    /// <summary>Slots, fields, badges, thin bars.</summary>
    public const float RadiusSmall = 3f;

    public const float Radius = RadiusPanel;
    public const float SmallRadius = RadiusButton;

    // ------------------------------------------------------------------ lines and edges
    /// <summary>Every divider line: under a card heading, between stat rows, the "or" on the login card, under Dispatch.</summary>
    public const float RuleThickness = 0.8f;
    public static readonly Color Rule = new Color(0x6B / 255f, 0x55 / 255f, 0x42 / 255f, 0.5f);
    /// <summary>The thin brown edge round the cards and panels of the loadout.</summary>
    public static readonly Color CardEdge = new Color(0x6B / 255f, 0x41 / 255f, 0x1E / 255f, 0.45f);
    public static readonly Vector2 EdgeWidth = new Vector2(1f, -1f);

    static Color Hex(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

    /// <summary>A colour with a different alpha.</summary>
    public static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

    /// <summary>Words and icons on a fill: ink or white, whichever reads better. On every orange that is ink (white is under 3.1:1).</summary>
    public static Color On(Color fill) => Contrast(Ink, fill) > Contrast(White, fill) ? Ink : White;

    /// <summary>The WCAG contrast ratio of two solid colours, 1 to 21. Text needs 4.5.</summary>
    public static float Contrast(Color a, Color b)
    {
        float la = Luminance(a), lb = Luminance(b);
        return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
    }

    static float Luminance(Color c)
    {
        c = c.linear;
        return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
