using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The moment a resident is safe: their name, RESCUED! and what it earned, with confetti and a chime.
/// One at a time, in the order they went in; the rest wait their turn, and each is shorter while others are waiting. With
/// Reduce Motion it only fades, and there is no confetti. Made by <see cref="GameHud"/>, and stops with it on pause.
/// </summary>
public class RescueBanner : MonoBehaviour
{
    const float Alone = 2.6f, Queued = 1.6f;        // seconds on screen
    const float In = 0.25f, Out = 0.3f;
    const int Pieces = 28;
    const float ChipsEnd = 296f, PauseStarts = 58f; // the HUD's top row: where the chips end, and the pause button from the right

    readonly Queue<(string name, int points, string thanks)> waiting = new Queue<(string, int, string)>();
    readonly List<RectTransform> confetti = new List<RectTransform>();
    readonly Vector2[] velocity = new Vector2[Pieces];
    CanvasGroup group;
    RectTransform card, confettiRoot;
    TMP_Text title, detail;
    float shown = -1f, lasts;                       // seconds since it came up; below 0 = nothing up

    /// <summary>One is on the screen or waiting to be.</summary>
    public bool Busy => shown >= 0f || waiting.Count > 0;
    /// <summary>What it says now, for the tests. Null when nothing is up.</summary>
    public string Showing => shown >= 0f ? title.text : null;

    public static RescueBanner Create(RectTransform parent)
    {
        var rt = UiKit.Rect("RescueBanner", parent);
                var b = rt.gameObject.AddComponent<RescueBanner>();
        b.group = rt.gameObject.AddComponent<CanvasGroup>();
        b.group.blocksRaycasts = false;             // the player may be dragging the view under it
        b.group.alpha = 0f;

        b.confettiRoot = UiKit.Rect("Confetti", rt);
        UiKit.Stretch(b.confettiRoot);
        var colours = new[] { UiTheme.Green, UiTheme.HudOrange, UiTheme.Notice, UiTheme.White };
        for (int i = 0; i < Pieces; i++)
        {
            var piece = UiKit.Image("Piece", b.confettiRoot, colours[i / 2 % colours.Length]);
            UiKit.Place(piece.rectTransform, UiKit.Center, Vector2.zero, i % 2 == 0 ? new Vector2(8, 5) : new Vector2(5, 8));
            b.confetti.Add(piece.rectTransform);
        }

        var back = UiKit.Panel("Card", rt, UiTheme.BrownDark, UiTheme.RadiusCard);      // solid: it has to read over anything
        b.card = back.rectTransform;
        UiKit.Stretch(b.card);
        // A strip rather than an outline, which would show through the card as it fades.
        var strip = UiKit.Image("Strip", b.card, UiTheme.Green, UiKit.Rounded(UiTheme.RadiusCard, 0f, 0f, UiTheme.RadiusCard));
        UiKit.Stretch(strip.rectTransform);
        strip.rectTransform.anchorMax = new Vector2(0f, 1f);
        strip.rectTransform.pivot = new Vector2(0f, 0.5f);
        strip.rectTransform.sizeDelta = new Vector2(UiTheme.RadiusCard, 0f);
        b.title = UiKit.Label("Name", b.card, "", UiTheme.MenuSize, UiTheme.Green, TextAnchor.MiddleCenter, heading: true);
        b.title.textWrappingMode = TextWrappingModes.NoWrap;
        b.title.Shrink(9);
        UiKit.Inset(b.title.rectTransform, 10, 5, 10, 22);
        b.detail = UiKit.Label("Detail", b.card, "", UiTheme.HudPrompt, UiTheme.White, TextAnchor.MiddleCenter, heading: true);
        b.detail.Shrink(7);
        UiKit.Inset(b.detail.rectTransform, 10, 28, 10, 4);
        return b;
    }

    /// <summary>Somebody has gone in, and who else lent a hand, if anybody. Shown at once, or after those already waiting.</summary>
    public void Add(string who, int points, string thanks = null) => waiting.Enqueue((who, points, thanks));

    void Update()
    {
        if (shown < 0f)
        {
            if (waiting.Count == 0) return;
            var next = waiting.Dequeue();
            title.text = next.name.ToUpperInvariant() + " RESCUED!";
            detail.text = "+" + next.points + " points" + (next.thanks != null ? "\n" + next.thanks : "");
            float more = next.thanks != null ? 14f : 0f;
            UiKit.Inset(title.rectTransform, 10, 5, 10, 22 + more);
            Settle(50f + more);
            lasts = waiting.Count > 0 ? Queued : Alone;
            shown = 0f;
            Scatter();
            UiSound.Play(UiSoundKind.Celebrate);
        }

        shown += Time.deltaTime;
        if (shown >= lasts) { shown = -1f; group.alpha = 0f; return; }

        group.alpha = Mathf.Min(Mathf.Clamp01(shown / In), Mathf.Clamp01((lasts - shown) / Out));
        if (GameSettings.ReduceMotion) { card.localScale = Vector3.one; return; }

        // Up a little past its size and back: a small jump for joy.
        float t = Mathf.Clamp01(shown / (In * 1.6f));
        card.localScale = Vector3.one * (Mathf.Lerp(0.6f, 1f, t) + 0.14f * Mathf.Sin(t * Mathf.PI));
        for (int i = 0; i < Pieces; i++)
        {
            velocity[i].y -= 260f * Time.deltaTime;
            confetti[i].anchoredPosition += velocity[i] * Time.deltaTime;
            confetti[i].Rotate(0f, 0f, (i % 2 == 0 ? 300f : -240f) * Time.deltaTime);
        }
    }

    /// <summary>
    /// Between the chips and the pause button, clear of the people and the door it is about; on a screen too narrow for
    /// that, under the chips.
    /// </summary>
    void Settle(float tall)
    {
        var rt = (RectTransform)transform;
        float room = ((RectTransform)rt.parent).rect.width - ChipsEnd - (FireGround.Instance != null ? FireHud.Reach : PauseStarts);
        if (room >= 170f) UiKit.Place(rt, UiKit.TopLeft, new Vector2(ChipsEnd, -8f), new Vector2(Mathf.Min(room, 232f), tall));
        else UiKit.Place(rt, UiKit.Top, new Vector2(0f, -46f), new Vector2(232f, tall));
    }

    void Scatter()
    {
        confettiRoot.gameObject.SetActive(!GameSettings.ReduceMotion);
        for (int i = 0; i < Pieces; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            confetti[i].anchoredPosition = new Vector2(side * Random.Range(60f, 125f), Random.Range(-10f, 15f));
            velocity[i] = new Vector2(side * Random.Range(10f, 70f), Random.Range(20f, 130f));
        }
    }
}
