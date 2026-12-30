using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>The minimap's drawing, and words that can be read on every fill the interface uses.</summary>
public class HudLookTests
{
    static Color32 At(Color32[] px, int width, Rect region, Vector2 p) =>
        px[Mathf.FloorToInt(p.y - region.yMin) * width + Mathf.FloorToInt(p.x - region.xMin)];

    [Test]
    public void The_minimap_draws_streets_creeks_and_footprints_where_they_are()
    {
        var layout = ScriptableObject.CreateInstance<BarangayLayout>();
        var widths = ScriptableObject.CreateInstance<PlaceholderLibrary>();
        var region = new Rect(-20f, -30f, 40f, 60f);
        // A street along y = 0 that runs off both sides, a creek along y = 20, a school, a home the rows replaced, a landmark.
        layout.roads.Add(new MapRoad { roadClass = RoadClass.Residential, points = { new Vector2(-50, 0), new Vector2(50, 0) } });
        layout.waterways.Add(new MapWaterway { kind = WaterwayKind.Stream, points = { new Vector2(-50, 20), new Vector2(50, 20) } });
        layout.buildings.Add(new MapBuilding { kind = BuildingKind.School, outline = Box(-15, -20, 6) });
        layout.buildings.Add(new MapBuilding { kind = BuildingKind.House, outline = Box(0, -20, 6) });
        layout.landmarks.Add(new MapLandmark { footprint = Box(10, 8, 30) });       // runs off the edge
        var houses = new List<Vector2[]> { Box(5, -12, 6).ToArray() };

        var px = MinimapArt.Draw(layout, region, widths, houses, out int w, out int h);

        Assert.AreEqual((40, 60), (w, h), "one texel a metre");
        Assert.AreEqual(w * h, px.Length);
        void Is(Color32 colour, float x, float y, string what) => Assert.AreEqual(colour, At(px, w, region, new Vector2(x, y)), what);
        Is(MinimapArt.Street, 0.5f, 0.5f, "the street");
        Is(MinimapArt.Street, -19.5f, 0.5f, "the street, to the edge");
        Is(MinimapArt.Ground, 0.5f, 5.5f, "a residential street is 6 m wide");
        Is(MinimapArt.Creek, 0.5f, 20.5f, "the creek");
        Is(MinimapArt.Building, -11.5f, -16.5f, "the school");
        Is(MinimapArt.Building, 8.5f, -8.5f, "a house where it stands");
        Is(MinimapArt.Ground, 3.5f, -16.5f, "not the outline the rows replaced");
        Is(MinimapArt.Building, 19.5f, 29.5f, "a landmark, cut at the corner of the map");
        Object.DestroyImmediate(layout);
        Object.DestroyImmediate(widths);
    }

    static List<Vector2> Box(float x, float y, float size) =>
        new List<Vector2> { new Vector2(x, y), new Vector2(x + size, y), new Vector2(x + size, y + size), new Vector2(x, y + size) };

    [Test]
    public void Words_read_on_every_fill()
    {
        foreach (var fill in new[] { UiTheme.Orange, UiTheme.OrangeDeep, UiTheme.HudOrange, UiTheme.TitleOrange, UiTheme.Board, UiTheme.Green,
                                     UiTheme.GreenDeep, UiTheme.Notice, UiTheme.Danger, UiTheme.Error, UiTheme.HudPill })
            Assert.GreaterOrEqual(UiTheme.Contrast(UiTheme.On(fill), fill), 4.5f, ColorUtility.ToHtmlStringRGB(fill));
        foreach (var fill in new[] { UiTheme.Cream, UiTheme.CreamLight, UiTheme.Paper, UiTheme.White, UiTheme.Green })
            Assert.GreaterOrEqual(UiTheme.Contrast(UiTheme.OrangeBurnt, fill), 4.5f, "orange words on " + ColorUtility.ToHtmlStringRGB(fill));
        foreach (var words in new[] { UiTheme.OkInk, UiTheme.Danger, UiTheme.InkSoft })
            Assert.GreaterOrEqual(UiTheme.Contrast(words, UiTheme.Paper), 4.5f, "the report's lines on paper, " + ColorUtility.ToHtmlStringRGB(words));
        Assert.AreEqual(21f, UiTheme.Contrast(Color.black, Color.white), 0.01f);
    }

    [Test]
    public void Only_the_nearest_few_marks_reach_the_minimaps_rim()
    {
        Assert.AreEqual(float.MaxValue, GameHud.Reach(new List<float> { 90f, 70f }, 2), "room for all");
        Assert.AreEqual(80f, GameHud.Reach(new List<float> { 300f, 80f, 120f, 70f }, 2), "the two nearest: 70 and 80 m");
    }
}
