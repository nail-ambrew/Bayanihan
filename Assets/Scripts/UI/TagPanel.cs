using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What the player reads while somebody is being checked (<see cref="TagCheck"/>): the three signs beside the person, each an icon
/// and a few words, and over the tag buttons the one line that says what the tags mean. Made and placed by <see cref="GameHud"/>;
/// the tag buttons themselves are in <see cref="TouchControls"/>.
/// </summary>
public class TagPanel : MonoBehaviour
{
    const float Width = 138f, Row = 19f;
    // Less see-through than the prompts: they are read against sunlit walls.
    static Color Backing => UiTheme.Fade(UiTheme.HudPanel, 0.92f);

    readonly RectTransform[] rows = new RectTransform[TagCheck.Signs];
    readonly TMP_Text[] words = new TMP_Text[TagCheck.Signs];
    RectTransform rule;

    public static readonly Vector2 Size = new Vector2(Width, Row * TagCheck.Signs + 6f);

    /// <param name="over">The layer over the 3D view, for the signs.</param>
    /// <param name="hud">The layer of the fixed parts, for the line over the buttons.</param>
    public static TagPanel Create(RectTransform over, RectTransform hud)
    {
        var back = UiKit.Panel("Signs", over, Backing, UiTheme.RadiusPanel);
        back.raycastTarget = false;
        back.rectTransform.sizeDelta = Size;
        var p = back.gameObject.AddComponent<TagPanel>();
        var icons = new[] { ActionIcons.Walk, QuakeIcons.Breath, QuakeIcons.Answer };
        for (int i = 0; i < p.rows.Length; i++)
        {
            var row = UiKit.Rect("Sign" + i, back.transform);
            UiKit.Place(row, UiKit.TopLeft, new Vector2(6f, -3f - Row * i), new Vector2(Width - 10f, Row));
            var icon = UiKit.Image("Icon", row, UiTheme.Notice, icons[i]);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UiKit.Place(icon.rectTransform, UiKit.Left, Vector2.zero, new Vector2(15, 15));
            p.words[i] = UiKit.Label("Words", row, "", UiTheme.HudPrompt, UiTheme.White, TextAnchor.MiddleLeft, heading: true);
            p.words[i].textWrappingMode = TextWrappingModes.NoWrap;
            p.words[i].Shrink(7);
            UiKit.Inset(p.words[i].rectTransform, 20f, 0f, 0f, 0f);
            p.rows[i] = row;
        }

        var line = UiKit.Panel("Tag rule", hud, Backing, UiTheme.RadiusPanel);
        line.raycastTarget = false;
        p.rule = line.rectTransform;
        // A line for each tag reads quicker than one that wraps.
        var text = UiKit.Label("Text", p.rule, TagCheck.Rule.Replace(". ", ".\n"), UiTheme.HudSmall, UiTheme.White, TextAnchor.MiddleLeft);
        text.Shrink(6);
        UiKit.Inset(text.rectTransform, 8f, 3f, 6f, 3f);
        p.Hide();
        return p;
    }

    public void Show(TagCheck check, Vector2 at)
    {
        gameObject.SetActive(true);
        ((RectTransform)transform).anchoredPosition = at;
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].gameObject.SetActive(i < check.Shown);
            words[i].text = check.Words(i);
        }
        rule.gameObject.SetActive(check.Ready);
        bool right = GameSettings.Side == ControlSide.JoystickLeft;
        UiKit.Place(rule, right ? UiKit.BottomRight : UiKit.BottomLeft, new Vector2(right ? -16f : 16f, TouchControls.TagsTop + 6f), new Vector2(214f, 38f));
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        rule.gameObject.SetActive(false);
    }
}
