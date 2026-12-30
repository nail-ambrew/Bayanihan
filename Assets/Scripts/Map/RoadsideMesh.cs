using UnityEngine;

/// <summary>The bands of the roadside texture sheet, bottom to top: Docs/Roadside/make_roadside_atlas.py draws them in this order.</summary>
public enum RoadsideBand { Block, Blue, Green, Zinc, Rust, Concrete, Yellow, Dark, Wood, Bark }

/// <summary>
/// Builds shapes that all wear one texture sheet and so one material: the roadside walls, sidewalks, drain covers and wires
/// (RoadsideBuilder) and the floating wreckage (<see cref="DebrisProps"/>). The sheet repeats along its width, 3.2 m.
/// </summary>
public sealed class RoadsideMesh : MapGeometry.MeshBuffers
{
    public const string MaterialPath = "Looks/Roadside";       // in Resources
    public const float Repeat = 3.2f;

    // The same table as the script's BANDS, in pixels.
    static readonly int[] Rows = { 704, 192, 192, 192, 192, 192, 96, 48, 96, 64 };
    const int SheetHeight = 2048, Pad = 4;

    static Material material;
    public static Material Material => material != null ? material : material = Resources.Load<Material>(MaterialPath);

    /// <summary>Where a band's bottom (0) to top (1) is on the sheet.</summary>
    public static float V(RoadsideBand band, float t)
    {
        int y = Pad;
        for (int i = 0; i < (int)band; i++) y += Rows[i] + 2 * Pad;
        return (y + Mathf.Clamp01(t) * Rows[(int)band]) / SheetHeight;
    }

    /// <summary>
    /// A four-sided face, seen from its front: <paramref name="a"/> is its lower left, <paramref name="right"/> and
    /// <paramref name="up"/> its sides. The sheet runs along <paramref name="right"/>, or along <paramref name="up"/> when turned.
    /// </summary>
    public void Face(Vector3 a, Vector3 right, Vector3 up, RoadsideBand band, float u = 0f, float v0 = 0f, float v1 = 1f, bool turned = false)
    {
        Vector3 n = Vector3.Cross(up, right).normalized;
        float u1 = u + (turned ? up : right).magnitude / Repeat, low = V(band, v0), high = V(band, v1);
        int i = Add(a, n, new Vector2(u, low));
        Add(a + up, n, turned ? new Vector2(u1, low) : new Vector2(u, high));
        Add(a + up + right, n, new Vector2(u1, high));
        Add(a + right, n, turned ? new Vector2(u, high) : new Vector2(u1, low));
        Triangle(i, i + 1, i + 2);
        Triangle(i, i + 2, i + 3);
    }

    /// <summary>A face seen from both sides: a roofing sheet.</summary>
    public void Sheet(Vector3 a, Vector3 right, Vector3 up, RoadsideBand band, float u, bool turned = false)
    {
        Face(a, right, up, band, u, 0f, 1f, turned);
        Face(a + right, -right, up, band, u, 0f, 1f, turned);
    }

    /// <summary>A beam, post or slab from one end to the other: <paramref name="w"/> thick along <paramref name="side"/>, <paramref name="h"/> the other way.</summary>
    public void Beam(Vector3 from, Vector3 to, Vector3 side, float w, float h, RoadsideBand band, bool ends = true, float u = 0f)
    {
        Vector3 run = to - from, d = run.normalized;
        Vector3 s = Vector3.Cross(Vector3.Cross(d, side), d).normalized, t = Vector3.Cross(d, s);
        for (int k = 0; k < 4; k++)
        {
            Vector3 n = k == 0 ? s : k == 1 ? -s : k == 2 ? t : -t, e = Vector3.Cross(d, n);
            float reach = k < 2 ? w : h, tall = k < 2 ? h : w;
            Face(from + n * (reach * 0.5f) - e * (tall * 0.5f), run, e * tall, band, u);
        }
        if (!ends) return;
        Face(from - s * (w * 0.5f) - t * (h * 0.5f), s * w, t * h, band, u);
        Face(to + s * (w * 0.5f) - t * (h * 0.5f), -s * w, t * h, band, u);
    }

    /// <summary>A round thing about the line from <paramref name="from"/> to <paramref name="to"/>, its radius going r0 to r1; smooth-shaded.</summary>
    public void Tube(Vector3 from, Vector3 to, float r0, float r1, int sides, RoadsideBand band, float v0 = 0f, float v1 = 1f, float u = 0f)
    {
        Vector3 d = (to - from).normalized, s = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.forward).normalized, t = Vector3.Cross(d, s);
        float u1 = u + Vector3.Distance(from, to) / Repeat;
        int first = VertexCount;
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Vector3 n = s * Mathf.Cos(a) + t * Mathf.Sin(a);
            // Up the band and down again, so there is no seam.
            float v = V(band, Mathf.Lerp(v0, v1, Mathf.PingPong(i * 2f / sides, 1f)));
            Add(from + n * r0, n, new Vector2(u, v));
            Add(to + n * r1, n, new Vector2(u1, v));
        }
        for (int i = 0; i < sides; i++)
        {
            int a = first + i * 2;
            Triangle(a, a + 3, a + 1);
            Triangle(a, a + 2, a + 3);
        }
    }

    /// <summary>A flat round end, facing along <paramref name="n"/>.</summary>
    public void Disc(Vector3 centre, Vector3 n, float radius, int sides, RoadsideBand band, float v0 = 0f, float v1 = 1f)
    {
        Vector3 s = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward).normalized, t = Vector3.Cross(n, s);
        int first = Add(centre, n, new Vector2(radius / Repeat, V(band, (v0 + v1) * 0.5f)));
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Add(centre + (s * Mathf.Cos(a) + t * Mathf.Sin(a)) * radius, n,
                new Vector2((1f + Mathf.Cos(a)) * radius / Repeat, V(band, Mathf.Lerp(v0, v1, 0.5f + 0.5f * Mathf.Sin(a)))));
        }
        for (int i = 1; i <= sides; i++) Triangle(first, first + i, first + i + 1);
    }

    /// <summary>The finished mesh, with the tangents the sheet's bumps need.</summary>
    public Mesh Finish(string name)
    {
        var mesh = ToMesh(name);
        mesh.RecalculateTangents();
        return mesh;
    }
}
