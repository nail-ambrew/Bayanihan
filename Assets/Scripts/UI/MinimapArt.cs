using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The still map under the minimap's marks: creeks, streets and building footprints, north up, one texel a metre. Drawn once,
/// when the HUD is built, and only slid about after that. Streets, creeks, landmarks and big blocks come from the
/// <see cref="BarangayLayout"/>; the houses from where they really stand, because the rows along the streets are not the
/// layout's own outlines.
/// </summary>
public static class MinimapArt
{
    public static readonly Color32 Ground = new Color32(0x4C, 0x5C, 0x38, 255);
    public static readonly Color32 Street = new Color32(0x7B, 0x5B, 0x3E, 255);
    public static readonly Color32 Building = new Color32(0xB0, 0xAB, 0x9E, 255);
    public static readonly Color32 Creek = new Color32(0x3F, 0x6E, 0x8C, 255);

    /// <summary>The open scene's map and the part of the world it covers (x, z); null where there is no layout, as in Manila.</summary>
    public static Texture2D ForScene(out Rect world)
    {
        world = default;
        var info = Object.FindFirstObjectByType<BarangayMockInfo>();
        var settings = info != null ? info.settings : null;
        if (settings == null || settings.library == null || settings.Layout == null) return null;

        var root = info.transform;
        var houses = new List<Vector2[]>();
        foreach (var house in MapGroups.Houses(root))
        {
            // The collider's mesh, not the drawn one: static batching swaps the drawn one for the whole street's.
            var solid = house.GetComponentInChildren<MeshCollider>();
            if (solid == null || solid.sharedMesh == null) continue;
            var b = solid.sharedMesh.bounds;
            Vector2 Corner(float x, float z)
            {
                var p = root.InverseTransformPoint(solid.transform.TransformPoint(b.center + new Vector3(x * b.extents.x, 0f, z * b.extents.z)));
                return new Vector2(p.x, p.z);
            }
            houses.Add(new[] { Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1) });
        }

        Rect region = settings.Region(settings.Layout);
        var pixels = Draw(settings.Layout, region, settings.library, houses, out int width, out int height);
        // Not a 16-bit format: some have no sRGB form, and the colours then come out washed.
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Minimap", wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);         // the CPU copy is not needed again

        var corner = root.TransformPoint(new Vector3(region.xMin, 0f, region.yMin));
        world = new Rect(corner.x, corner.z, width * root.lossyScale.x, height * root.lossyScale.z);
        return tex;
    }

    /// <summary>The map's pixels, bottom row first. <paramref name="region"/> and <paramref name="houses"/> are in the layout's metres.</summary>
    // shortcut: one texel a metre, so a region over 4 km across needs a coarser scale to fit a phone's largest texture.
    public static Color32[] Draw(BarangayLayout layout, Rect region, PlaceholderLibrary widths, List<Vector2[]> houses, out int width, out int height)
    {
        int w = width = Mathf.CeilToInt(region.width), h = height = Mathf.CeilToInt(region.height);
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = Ground;
        var cover = new float[w];           // how much of each texel of one row a shape covers
        var cuts = new List<float>();

        foreach (var creek in layout.waterways) Line(creek.points, widths.WaterWidth(creek.kind) * 0.5f, Creek);
        foreach (var road in layout.roads) Line(road.points, widths.roadWidths.For(road.roadClass) * 0.5f, Street);
        foreach (var b in layout.buildings)
            if (b.kind >= BuildingKind.Commercial && b.kind <= BuildingKind.Religious) Fill(b.outline, Building);     // the rows replaced the houses' outlines
        foreach (var l in layout.landmarks) Fill(l.footprint, Building);
        foreach (var house in houses) Fill(house, Building);
        return px;

        // A box for each stretch, longer by half its width at both ends so the bends close.
        void Line(List<Vector2> points, float half, Color32 colour)
        {
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 along = (points[i + 1] - points[i]).normalized * half, side = MapGeometry.Left(along);
                Vector2 a = points[i] - along, b = points[i + 1] + along;
                Fill(new[] { a - side, b - side, b + side, a + side }, colour);
            }
        }

        // Row by row (thousands of houses, on a phone, while the mission opens): where the outline crosses the middle of
        // each half-row, and how much of each texel lies between two crossings, for a soft edge.
        void Fill(IList<Vector2> ring, Color32 colour)
        {
            if (ring.Count < 3) return;
            Rect box = MapGeometry.BoundsOf(ring);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(box.xMin - region.xMin)), x1 = Mathf.Min(w, Mathf.CeilToInt(box.xMax - region.xMin));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(box.yMin - region.yMin)), y1 = Mathf.Min(h, Mathf.CeilToInt(box.yMax - region.yMin));
            for (int y = y0; y < y1 && x0 < x1; y++)
            {
                System.Array.Clear(cover, x0, x1 - x0);
                for (int half = 0; half < 2; half++)
                {
                    float at = region.yMin + y + 0.25f + half * 0.5f;
                    cuts.Clear();
                    for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
                    {
                        Vector2 a = ring[j], b = ring[i];
                        if ((a.y > at) != (b.y > at)) cuts.Add(a.x + (at - a.y) / (b.y - a.y) * (b.x - a.x) - region.xMin);
                    }
                    cuts.Sort();
                    for (int c = 0; c + 1 < cuts.Count; c += 2)
                        for (int x = Mathf.Max(x0, Mathf.FloorToInt(cuts[c])); x < x1 && x < cuts[c + 1]; x++)
                            cover[x] += 0.5f * (Mathf.Min(cuts[c + 1], x + 1) - Mathf.Max(cuts[c], x));
                }
                for (int x = x0; x < x1; x++)
                    if (cover[x] > 0f) px[y * w + x] = Color32.Lerp(px[y * w + x], colour, cover[x]);
            }
        }
    }
}
