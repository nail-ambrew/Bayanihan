using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shapes of the floating wreckage, each within its <see cref="DebrisProps.Size"/>: splintered boards, slatted crates,
/// ribbed drums, broken trunks and bent roofing sheets. All wear the roadside texture sheet, so a whole jam is one material.
/// A few of each are made once and shared.
/// </summary>
public static class DebrisMeshes
{
    const int Looks = 3;
    static readonly Dictionary<(DebrisKind, int), Mesh> made = new Dictionary<(DebrisKind, int), Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { made.Clear(); }

    /// <summary>The shape for a piece; where it is picks which look it gets.</summary>
    public static Mesh Of(DebrisKind kind, Vector3 at)
    {
        int look = Mathf.Abs(Mathf.FloorToInt(at.x * 7.3f + at.z * 11.7f)) % Looks;
        if (kind != DebrisKind.Plank && kind != DebrisKind.Crate && kind != DebrisKind.Drum && kind != DebrisKind.RoofSheet) kind = DebrisKind.Log;
        if (made.TryGetValue((kind, look), out var mesh) && mesh != null) return mesh;
        mesh = Make(kind, look).Finish(kind + " " + look);
        mesh.hideFlags = HideFlags.HideAndDontSave;
        return made[(kind, look)] = mesh;
    }

    /// <summary>Makes one shape: public for the test that checks each fits its box.</summary>
    public static RoadsideMesh Make(DebrisKind kind, int look)
    {
        var m = new RoadsideMesh();
        Vector3 size = DebrisProps.Size(kind), half = size * 0.5f, x = Vector3.right, y = Vector3.up, z = Vector3.forward;
        switch (kind)
        {
            case DebrisKind.Plank:
                // Snapped at both ends: the grain goes at different lengths across its width.
                m.Beam(z * -0.95f, z * 0.88f, x, size.x, size.y * 0.8f, RoadsideBand.Wood, true, look * 0.3f);
                m.Beam(new Vector3(-0.045f, 0f, 0.8f), new Vector3(-0.055f, 0f, half.z), x, 0.10f, 0.042f, RoadsideBand.Wood, true, 0.2f);
                m.Beam(new Vector3(0.06f, 0f, 0.8f), new Vector3(0.065f, 0.004f, 1.03f), x, 0.075f, 0.036f, RoadsideBand.Wood, true, 0.5f);
                m.Beam(new Vector3(0.04f, 0f, -0.9f), new Vector3(0.055f, 0f, -half.z), x, 0.09f, 0.04f, RoadsideBand.Wood, true, 0.7f);
                m.Beam(new Vector3(-0.07f, 0f, -0.9f), new Vector3(-0.07f, 0f, -1.08f), x, 0.06f, 0.036f, RoadsideBand.Wood);
                if (look == 1) m.Beam(new Vector3(-0.1f, 0.004f, 0.35f), new Vector3(0.1f, 0.004f, 0.42f), z, 0.09f, 0.05f, RoadsideBand.Bark);
                break;

            case DebrisKind.Crate:
                m.Beam(y * -0.22f, y * 0.20f, x, 0.60f, 0.60f, RoadsideBand.Dark);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        m.Beam(new Vector3(sx * 0.30f, -half.y, sz * 0.30f), new Vector3(sx * 0.30f, half.y - 0.01f, sz * 0.30f), x, 0.06f, 0.06f, RoadsideBand.Wood, false, 0.1f);
                // Four sides of three slats, only their faces: the dark inside shows between them.
                for (int side = 0; side < 4; side++)
                    for (int row = 0; row < 3; row++)
                    {
                        if (look == 2 && row == 1 && side == 0) continue;            // one crate has lost a slat
                        var turn = Quaternion.Euler(0f, side * 90f, 0f);
                        m.Face(turn * new Vector3(0.345f, -0.25f + row * 0.18f, 0.34f), turn * new Vector3(-0.69f, look == 1 && row == 2 ? 0.03f : 0f, 0f), y * 0.125f,
                               RoadsideBand.Wood, row * 0.31f + side * 0.2f);
                    }
                for (int i = 0; i < 4; i++)
                    if (look != 1 || i != 2) m.Beam(new Vector3(-0.255f + i * 0.17f, 0.245f, -0.34f), new Vector3(-0.255f + i * 0.17f, 0.245f, 0.34f), x, 0.13f, 0.025f, RoadsideBand.Wood, false, i * 0.23f);
                break;

            case DebrisKind.Drum:
                var paint = look == 0 ? RoadsideBand.Blue : look == 1 ? RoadsideBand.Rust : RoadsideBand.Green;
                m.Tube(y * -0.42f, y * 0.42f, 0.272f, 0.272f, 10, paint, 0.12f, 0.23f);
                foreach (float at in new[] { -0.41f, -0.14f, 0.14f, 0.41f })       // the rims and ribs stand out
                    m.Tube(y * (at - 0.015f), y * (at + 0.015f), 0.288f, 0.288f, 10, paint, 0.12f, 0.23f, at);
                foreach (float s in new[] { -1f, 1f }) m.Disc(y * (s * 0.415f), y * s, 0.285f, 10, paint, 0.12f, 0.23f);
                m.Disc(new Vector3(0.15f, 0.424f, 0f), y, 0.035f, 6, RoadsideBand.Zinc, 0.4f, 0.5f);
                break;

            case DebrisKind.RoofSheet:
                // Bent where the wind folded it off its nails.
                var band = look == 0 ? RoadsideBand.Zinc : look == 1 ? RoadsideBand.Rust : RoadsideBand.Blue;
                float[] rise = look == 1 ? new[] { 0.05f, -0.02f, -0.03f, 0.0f, 0.055f } : new[] { -0.03f, 0.03f, 0.05f, 0.02f, -0.04f };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = new Vector3(-half.x, rise[i], -half.z + size.z * i / 4f), b = new Vector3(-half.x, rise[i + 1], -half.z + size.z * (i + 1) / 4f);
                    // The ribs run down its length: seen from above, "up" is along the sheet.
                    m.Face(a, x * size.x, b - a, band, i * size.z / 4f / RoadsideMesh.Repeat, 0f, 1f, true);
                    m.Face(a + x * size.x, x * -size.x, b - a, band, i * size.z / 4f / RoadsideMesh.Repeat, 0f, 1f, true);
                }
                break;

            default:
                // A trunk: thicker at the root, a little bent, broken branches left on it.
                Vector3 root = new Vector3(0f, 0f, -half.z), knee = new Vector3(0.03f, 0.03f, 0.1f), tip = new Vector3(-0.05f + look * 0.04f, 0f, half.z);
                m.Tube(root, knee, 0.19f, 0.155f, 8, RoadsideBand.Bark, 0f, 1f, look * 0.3f);
                m.Tube(knee, tip, 0.155f, 0.105f, 8, RoadsideBand.Bark, 0f, 1f, 0.5f);
                m.Disc(root, -z, 0.19f, 8, RoadsideBand.Wood);
                m.Disc(tip, z, 0.105f, 8, RoadsideBand.Wood);
                float where = 0.35f + look * 0.3f;
                m.Tube(new Vector3(0.05f, 0.05f, where), new Vector3(0.18f, 0.19f, where + 0.28f), 0.05f, 0.025f, 5, RoadsideBand.Bark);
                m.Tube(new Vector3(-0.05f, 0.04f, where - 0.9f), new Vector3(-0.19f, 0.17f, where - 0.7f), 0.045f, 0.02f, 5, RoadsideBand.Bark);
                break;
        }
        return m;
    }
}
