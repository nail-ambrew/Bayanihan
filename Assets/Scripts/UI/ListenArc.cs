using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An arc round the view on the side a sound comes from: thicker the nearer it is, and wide while only the side can be told.
/// It never pulses, with or without Reduce Motion.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ListenArc : MaskableGraphic
{
    const float Across = 205f, Up = 90f;
    const int Parts = 28;
    float middle, span, thick;

    public static ListenArc Create(Transform hud)
    {
        var arc = UiKit.Rect("Listen Arc", hud).gameObject.AddComponent<ListenArc>();
        arc.raycastTarget = false;
        arc.color = UiTheme.Notice;             // as the line of text that goes with it
        UiKit.Edge(arc, UiTheme.BrownDark);     // over sunlit walls as well
        UiKit.Place(arc.rectTransform, UiKit.Center, new Vector2(0f, 14f), new Vector2(Across, Up) * 2f);
        arc.gameObject.SetActive(false);
        return arc;
    }

    /// <summary>Shows the answer to a call, or hides.</summary>
    public void Show(Listening heard)
    {
        gameObject.SetActive(heard.Shown);
        if (!heard.Shown) return;
        middle = heard.Bearing;
        span = heard.IsClear ? 34f : 84f;
        thick = Mathf.Lerp(5f, 17f, heard.Strength);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        for (int i = 0; i <= Parts; i++)
        {
            float t = i / (float)Parts, a = (middle + (t - 0.5f) * span) * Mathf.Deg2Rad;
            var way = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            var on = new Vector2(way.x * Across, way.y * Up);
            // Pointed at both ends, so that it reads as coming from its middle.
            Vector2 half = way * (thick * 0.5f * Mathf.Sqrt(Mathf.Max(0.06f, 1f - Mathf.Pow(2f * t - 1f, 2f))));
            vh.AddVert(on - half, color, Vector2.zero);
            vh.AddVert(on + half, color, Vector2.zero);
            if (i > 0) { int v = i * 2; vh.AddTriangle(v - 2, v - 1, v + 1); vh.AddTriangle(v - 2, v + 1, v); }
        }
    }
}
