using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The life vest of everybody who is brought aboard: a wrap from the waist to the armpits, a front, a back and two straps over the shoulders,
/// 168 triangles, made to this person's own measure (<see cref="CharacterEntry.torso"/>), so it lies outside a child and outside the largest
/// grown-up. It is rigid and hangs on the Chest bone, in metres.
/// </summary>
public static class LifeVest
{
    /// <summary>Between the clothes and the vest (metres).</summary>
    const float Room = 0.015f;
    /// <summary>Corners of one round, and the rows from the waist to the collar bones. make_characters.py measures with the same corners.</summary>
    const int Round = 12, Rows = 5;

    static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => made.Clear();

    /// <summary>This person's vest, from the Chest bone. <paramref name="facing"/>: +1 or -1, the way they face along Z.</summary>
    public static Mesh For(CharacterEntry who, float facing)
    {
        if (made.TryGetValue(who.id, out var mesh) && mesh != null) return mesh;
        return made[who.id] = Make(who, facing);
    }

    static Mesh Make(CharacterEntry who, float facing)
    {
        var torso = who.Torso;
        float shoulder = who.Shoulder + Room;
        var at = new List<Vector3>();
        for (int r = 0; r < Rows; r++)
            for (int i = 0; i < Round; i++) at.Add(Corner(torso[r], i));

        var sides = new List<int[]>();
        for (int r = 0; r < 3; r++)
            for (int i = 0; i < Round; i++)
            {
                int next = (i + 1) % Round;
                sides.Add(new[] { r * Round + i, r * Round + next, (r + 1) * Round + next, (r + 1) * Round + i });
            }
        const int armpit = 3 * Round, collar = 4 * Round;
        foreach (int i in new[] { 1, 2, 3, 7, 8, 9 }) sides.Add(new[] { armpit + i, armpit + i + 1, collar + i + 1, collar + i });

        float middle = (torso[4].z + torso[4].w) / 2f, deep = (torso[4].z - torso[4].w) / 2f;
        // The two corners in front that a strap comes from, and the two behind that it goes to.
        foreach (var (a, b, c, d) in new[] { (1, 2, 10, 9), (4, 3, 7, 8) })
        {
            int n = at.Count;
            foreach (var (corner, z) in new[] { (a, 0.35f), (b, 0.35f), (c, -0.35f), (d, -0.35f) }) at.Add(new Vector3(at[collar + corner].x, shoulder, middle + deep * z));
            sides.Add(new[] { collar + a, collar + b, n + 1, n });
            sides.Add(new[] { n, n + 1, n + 3, n + 2 });
            sides.Add(new[] { n + 2, n + 3, collar + d, collar + c });
        }

        // Every side looks outwards, and Unity draws the clockwise face.
        var centre = new Vector3(0f, torso[2].x, middle);
        var edges = new HashSet<(int, int)>();
        foreach (var s in sides)
        {
            Vector3 looks = Vector3.Cross(at[s[2]] - at[s[0]], at[s[3]] - at[s[1]]), from = (at[s[0]] + at[s[1]] + at[s[2]] + at[s[3]]) / 4f - centre;
            if (Vector3.Dot(looks, from) < 0f) System.Array.Reverse(s);
            for (int i = 0; i < 4; i++) edges.Add((s[i], s[(i + 1) % 4]));
        }
        // Along each open edge a strip goes in to the body, or one would look between the two.
        foreach (var (a, b) in new List<(int, int)>(edges))
        {
            if (edges.Contains((b, a))) continue;
            int n = at.Count;
            at.Add(at[b]);
            at.Add(at[a]);
            at.Add(Vector3.Lerp(at[a], centre, 0.18f));
            at.Add(Vector3.Lerp(at[b], centre, 0.18f));
            sides.Add(new[] { n, n + 1, n + 2, n + 3 });
        }

        var triangles = new List<int>();
        foreach (var s in sides) triangles.AddRange(new[] { s[0], s[1], s[2], s[0], s[2], s[3] });
        for (int i = 0; i < at.Count; i++) at[i] = new Vector3(at[i].x * facing, at[i].y, at[i].z * facing);
        var mesh = new Mesh { name = "LifeVest_" + who.id };
        mesh.SetVertices(at);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>One corner of a round: between an ellipse and a box, as a chest is.</summary>
    static Vector3 Corner(Vector4 row, int i)
    {
        float angle = (i * 30f + 15f) * Mathf.Deg2Rad, x = Mathf.Cos(angle), z = Mathf.Sin(angle);
        return new Vector3((row.y + Room) * Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.77f), row.x,
                           (row.z + row.w) / 2f + ((row.z - row.w) / 2f + Room) * Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.77f));
    }
}
