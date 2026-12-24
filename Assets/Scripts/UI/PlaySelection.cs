using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What PLAY opens on the main menu, from the Figma Game Mode, Category and Missions frames
/// (Assets/UI/Figma/Reference): Game Mode (Offline / Multiplayer) → Category (Flood, Earthquake, Fire) → Mission
/// (two per category). Tap a card to pick it (green), NEXT to go on; BACK, Esc or Android's Back go one step back.
/// The categories and missions are data (<see cref="DisasterCategory"/>, <see cref="MissionEntry"/>): a mission with a
/// scene opens it, one without opens a blank page with only BACK, as does Multiplayer. Less text than Figma: no
/// subtitle and no description under the cards, one word on each.
/// </summary>
public class PlaySelection : MonoBehaviour
{
    enum Step { Mode, Category, Mission, Blank }

    RectTransform root;
    System.Action onExit;
    Step step, blankFrom;
    int picked;
    DisasterCategory category;
    DisasterCategory[] categories;
    GameObject page;

    /// <summary>The current step's name, for tests: Mode, Category, Mission or Blank.</summary>
    public string Current => step.ToString();

    /// <summary>Opens the Game Mode screen over <paramref name="safe"/>; <paramref name="onExit"/> runs when BACK leaves it.</summary>
    public static PlaySelection Open(RectTransform safe, System.Action onExit)
    {
        var rt = UiKit.Rect("PlaySelection", safe);
        UiKit.Stretch(rt);
        var s = rt.gameObject.AddComponent<PlaySelection>();
        s.root = rt;
        s.onExit = onExit;
        s.categories = DisasterCategory.All();
        s.Show(Step.Mode);
        return s;
    }

    /// <summary>One step back: BACK, Esc and Android's Back.</summary>
    public void Back()
    {
        switch (step)
        {
            case Step.Mode: Close(); break;
            case Step.Category: Show(Step.Mode); break;
            case Step.Mission: Show(Step.Category, IndexOf(category)); break;
            default: Show(blankFrom, blankFrom == Step.Mission ? picked : 0); break;
        }
    }

    void Close()
    {
        Destroy(gameObject);
        onExit?.Invoke();
    }

    int IndexOf(DisasterCategory c) => Mathf.Max(0, System.Array.IndexOf(categories, c));

    // ------------------------------------------------------------------ steps
    void Show(Step next, int select = 0, bool slide = true)
    {
        if (page != null) Destroy(page);
        step = next;
        picked = select;
        var art = UiAssets.Current;
        switch (next)
        {
            case Step.Mode:
                page = Board(false, "GAME MODE", false, new Vector2(550, 277), new Vector2(255, 205),
                    new[] { ("OFFLINE", art.modeOffline), ("MULTIPLAYER", art.modeMultiplayer) }, Next);
                break;
            case Step.Category:
                var items = new (string, Sprite)[categories.Length];
                for (int i = 0; i < categories.Length; i++) items[i] = (categories[i].displayName, categories[i].image);
                page = Board(true, "SELECT DISASTER CATEGORY", true, new Vector2(663, 280), new Vector2(176, 176), items, Next);
                break;
            case Step.Mission:
                var missions = category.missions;
                var cards = new (string, Sprite)[missions.Length];
                for (int i = 0; i < missions.Length; i++)
                    cards[i] = (missions[i].displayName, missions[i].image != null ? missions[i].image : category.image);
                page = Board(true, category.displayName + " MISSIONS", true, new Vector2(663, 280), new Vector2(300, 200), cards, Next);
                break;
            default:
                page = Blank();
                break;
        }
        // In from the right, like the menu's pages (Reduce Motion: at once); not when only the picked card changed.
        if (slide) UiMotion.Of(page).Enter(slideFrom: new Vector2(40f, 0f));
    }

    void Next()
    {
        switch (step)
        {
            case Step.Mode:
                if (picked == 0) Show(Step.Category);
                else { blankFrom = Step.Mode; Show(Step.Blank); }
                break;
            case Step.Category:
                if (categories.Length == 0) return;
                category = categories[picked];
                Show(Step.Mission);
                break;
            case Step.Mission:
                var mission = category.missions[picked];
                if (mission.IsPlaceholder) { blankFrom = Step.Mission; Show(Step.Blank, picked); }
                else
                {
                    MapChoice.SelectForMission(mission.mapId);      // before the loading screen, whose tip is the mission's
                    SceneFlow.Load(mission.scene);
                }
                break;
        }
    }

    // ------------------------------------------------------------------ building
    /// <summary>
    /// A Figma selection frame: the orange title pill (not on Game Mode), the cream panel with its orange header
    /// pill, a row of picture cards, BACK bottom left and NEXT bottom right.
    /// </summary>
    GameObject Board(bool titled, string header, bool grid, Vector2 panelSize, Vector2 cardSize,
                     (string name, Sprite image)[] cards, System.Action next)
    {
        var rt = UiKit.Rect("Page_" + step, root);
        UiKit.Stretch(rt);

        if (titled)
        {
            var title = UiKit.Panel("Title", rt, UiTheme.TitleOrange, 9f);
            UiKit.Place(title.rectTransform, UiKit.Top, new Vector2(0, -20), new Vector2(462, 31));
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.25f);
            var boat = UiAssets.Current.boatIcon;
            if (boat != null)
            {
                var icon = UiKit.Image("Icon", title.transform, UiTheme.On(UiTheme.TitleOrange), boat);
                icon.preserveAspect = true;
                UiKit.Place(icon.rectTransform, UiKit.Left, new Vector2(62, 0), new Vector2(26, 22));
            }
            var t = UiKit.Label("Label", title.transform, "BAYANIHAN: DISASTER RESCUE", UiTheme.TitleSize - 4, UiTheme.On(UiTheme.TitleOrange), TextAnchor.MiddleCenter, heading: true);
            UiKit.Inset(t.rectTransform, 50, 0, 10, 0);
        }

        var panel = UiKit.Panel("Panel", rt, UiTheme.SelectPanel, UiTheme.RadiusBoard);
        UiKit.Place(panel.rectTransform, UiKit.Center, new Vector2(0, -5), panelSize);
        panel.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.25f);

        var head = UiKit.Panel("Header", panel.transform, UiTheme.TitleOrange, UiTheme.RadiusBoard);
        var headText = UiKit.Label("Label", head.transform, header, UiTheme.TitleSize - 2, UiTheme.On(UiTheme.TitleOrange), TextAnchor.MiddleLeft, heading: true);
        headText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        float textLeft = grid ? 46f : 16f;
        UiKit.Place(head.rectTransform, UiKit.TopLeft, Vector2.zero, new Vector2(headText.preferredWidth + textLeft + 22f, 34));
        UiKit.Inset(headText.rectTransform, textLeft, 0, 6, 0);
        // The four-square grid icon. Placeholder: Figma has it only baked into its header pill.
        if (grid)
            for (int i = 0; i < 4; i++)
            {
                var square = UiKit.Panel("Grid", head.transform, UiTheme.On(UiTheme.TitleOrange), 2f);
                UiKit.Place(square.rectTransform, UiKit.Left, new Vector2(16 + (i % 2) * 11, i < 2 ? 5.5f : -5.5f), new Vector2(9, 9));
            }

        // The cards, centred in a row under the header.
        var row = UiKit.Rect("Cards", panel.transform);
        const float gap = 22f;
        float width = cards.Length * cardSize.x + (cards.Length - 1) * gap;
        UiKit.Place(row, UiKit.Top, new Vector2(0, -52 - (panelSize.y - 52 - cardSize.y) * 0.5f + 6f), new Vector2(width, cardSize.y));
        for (int i = 0; i < cards.Length; i++)
            Card(row, i, cards[i].name, cards[i].image, cardSize, i * (cardSize.x + gap));

        Corner(rt, "BACK", UiTheme.BackPeach, UiKit.BottomLeft, new Vector2(7, 10), Back, back: true);
        Corner(rt, "NEXT", UiTheme.NextGreen, UiKit.BottomRight, new Vector2(-7, 10), next, back: false);
        return rt.gameObject;
    }

    /// <summary>A picture card: cream with a light rim, or green with a green rim and a soft glow when it is picked.</summary>
    void Card(RectTransform row, int index, string name, Sprite image, Vector2 size, float x)
    {
        bool on = index == picked;
        var holder = UiKit.Rect("Card_" + name, row);
        UiKit.Place(holder, UiKit.Left, new Vector2(x, 0), size);
        if (on)
        {
            var glow = UiKit.Panel("Glow", holder, UiTheme.Fade(new Color(0.89f, 0.95f, 0.43f), 0.7f), 14f);
            UiKit.Inset(glow.rectTransform, -5f);
            glow.raycastTarget = false;
        }
        var rim = UiKit.Panel("Rim", holder, on ? UiTheme.SelectRim : UiTheme.CardRim, 11f);
        UiKit.Stretch(rim.rectTransform);
        var fill = UiKit.Panel("Fill", rim.transform, on ? UiTheme.SelectGreen : UiTheme.CardFill, 9f);
        UiKit.Inset(fill.rectTransform, on ? 3.5f : 2.5f);

        // The picture, cropped to the card's top by a rounded mask.
        float pictureHeight = size.y * 0.62f;
        var mask = UiKit.Panel("Picture", fill.transform, Color.white, 7f);
        UiKit.Place(mask.rectTransform, UiKit.Top, new Vector2(0, -5), new Vector2(size.x - 14f, pictureHeight));
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        if (image != null)
        {
            var pic = UiKit.Image("Image", mask.transform, Color.white, image);
            pic.raycastTarget = false;
            var fit = pic.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = image.rect.width / Mathf.Max(1f, image.rect.height);
        }

        var label = UiKit.Label("Name", fill.transform, name, UiTheme.TitleSize, UiTheme.Ink, TextAnchor.MiddleCenter, heading: true);
        label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        label.Shrink(12);
        UiKit.Inset(label.rectTransform, 6, pictureHeight + 6f, 6, 4);

        var button = rim.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        UiKit.PressFeedback(button);
        button.onClick.AddListener(() =>
        {
            UiSound.Play(UiSoundKind.Click);
            if (picked == index) return;
            Show(step, index, slide: false);      // rebuilt with this card picked
        });
    }

    /// <summary>BACK (peach, arrow left) or NEXT (green, arrow right), in a bottom corner.</summary>
    static void Corner(RectTransform parent, string word, Color colour, Vector2 corner, Vector2 pos, System.Action onClick, bool back)
    {
        var b = UiKit.Button(parent, word, back ? ButtonStyle.Secondary : ButtonStyle.Go, () => onClick(), out var label, UiTheme.MenuSize);
        var img = (Image)b.targetGraphic;
        img.color = colour;
        label.color = UiTheme.Ink;
        UiKit.Place((RectTransform)b.transform, corner, pos, new Vector2(94, 34));
        var arrow = UiAssets.Current.nextArrow;
        if (arrow == null) return;
        var icon = UiKit.Image("Arrow", b.transform, UiTheme.Ink, arrow);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        UiKit.Place(icon.rectTransform, back ? UiKit.Left : UiKit.Right, Vector2.zero, new Vector2(18, 18));
        // turned about its middle (not the edge it is anchored by), so BACK's arrow stays inside the button
        icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        icon.rectTransform.anchoredPosition = new Vector2(back ? 17 : -17, 0);
        if (back) icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 180f);
        UiKit.Inset(label.rectTransform, back ? 28 : 6, 0, back ? 6 : 28, 0);
    }

    /// <summary>The blank page a mission (or Multiplayer) opens until it is made: the background and BACK, nothing else.</summary>
    GameObject Blank()
    {
        var rt = UiKit.Rect("Page_Blank", root);
        UiKit.Stretch(rt);
        Corner(rt, "BACK", UiTheme.BackPeach, UiKit.BottomLeft, new Vector2(7, 10), Back, back: true);
        return rt.gameObject;
    }

}
