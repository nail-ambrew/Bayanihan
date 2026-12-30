using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The mesh work behind the ruined houses: breaks a house along an uneven surface and keeps one side of it. A piece that is a
/// closed, thin solid (a roof sheet, a post, a wall panel) gets its cut face filled in its own colour. The body of a house is a
/// shell with nothing behind it, so <see cref="Line"/> first stands hollow-block walls, a floor and a ceiling inside it: those
/// are closed solids too, and where they are cut they show their courses.
/// Everything works on <see cref="Shape"/>, plain triangles, so nothing is lost to welding between one step and the next. Unity's
/// winding: the front of a triangle a, b, c is the side Cross(b - a, c - a) points to.
/// </summary>
public static class RuinCutter
{
    /// <summary>Stands for the kit's one broken-concrete material in <see cref="Face.material"/>. The house's own count from 0.</summary>
    public const int Concrete = -1;
    /// <summary>The side of an inner wall that lies against the house's own skin: needed to cut it, never drawn.</summary>
    const int Unseen = -2;
    /// <summary>Points closer than this are the same point (metres).</summary>
    const float Same = 0.0015f;
    /// <summary>How thick the walls, floors and ceilings put inside a shell are.</summary>
    public const float Wall = 0.13f;

    // The concrete texture: four columns, each running on without end along v, so a wall may be as long as it likes.
    /// <summary>Broken hollow block, interior plaster, the face of a block wall.</summary>
    public const int Broken = 0, Plaster = 1, Blocks = 2;
    /// <summary>The plain colours in the fourth column.</summary>
    public const int Dark = 0, Rust = 1, Wood = 2, DarkWood = 3, Cloth = 4, Metal = 5, Rubble = 6, Pale = 7;
    /// <summary>Metres of wall in one turn of the texture along v.</summary>
    public const float Turn = 1.6f;

    /// <summary>A place in one of the first three columns: across it (0 to 1) and metres along it.</summary>
    public static Vector2 Uv(int column, float across, float metres) => new Vector2((column + 0.06f + 0.88f * Mathf.Clamp01(across)) * 0.25f, metres / Turn);
    /// <summary>A plain colour.</summary>
    public static Vector2 Uv(int swatch) => new Vector2(0.875f, (swatch + 0.5f) / 8f);

    /// <summary>One corner of a triangle.</summary>
    public struct Corner
    {
        public Vector3 p, n;
        public Vector2 uv;
        public Corner(Vector3 p, Vector3 n, Vector2 uv) { this.p = p; this.n = n; this.uv = uv; }

        internal static Corner Between(Corner a, Corner b, float t) =>
            new Corner(a.p + (b.p - a.p) * t, (a.n + (b.n - a.n) * t).normalized, a.uv + (b.uv - a.uv) * t);
    }

    /// <summary>A triangle, its material and the piece of the model it belongs to.</summary>
    public struct Face
    {
        public Corner a, b, c;
        public int material, part;
        public Vector3 Cross => Vector3.Cross(b.p - a.p, c.p - a.p);
        public Vector3 Middle => (a.p + b.p + c.p) / 3f;
    }

    /// <summary>A piece that hangs together. A solid one is closed and thin, so a cut through it can be filled.</summary>
    public sealed class Part
    {
        public bool solid, body;
        public Vector3 min, max;
        public Vector3 Size => max - min;
    }

    /// <summary>The inside of one storey of a house. Lined: its walls are a shell with nothing behind them.</summary>
    public struct Room
    {
        public Vector3 min, max;
        public bool lined;
        public Vector3 Size => max - min;
        public Vector3 Middle => (min + max) * 0.5f;
    }

    /// <summary>A house, or a part of one, as loose triangles.</summary>
    public sealed class Shape
    {
        public readonly List<Face> faces = new List<Face>();
        public readonly List<Part> parts = new List<Part>();
        /// <summary>Where concrete was cut and which way the cut looks: reinforcing bars stick out here.</summary>
        public readonly List<(Vector3 at, Vector3 way)> ends = new List<(Vector3, Vector3)>();
        /// <summary>Cuts whose outline did not close, so a face is missing. Should stay 0.</summary>
        public int unfilled;

        public Shape Copy()
        {
            var s = new Shape { unfilled = unfilled };
            s.faces.AddRange(faces);
            s.parts.AddRange(parts);
            s.ends.AddRange(ends);
            return s;
        }

        public void Add(Shape other)
        {
            int first = parts.Count;
            foreach (var f in other.faces) { var g = f; g.part += first; faces.Add(g); }
            parts.AddRange(other.parts);
            ends.AddRange(other.ends);
            unfilled += other.unfilled;
        }

        public Bounds Bounds
        {
            get
            {
                if (faces.Count == 0) return default;
                Vector3 min = faces[0].a.p, max = min;
                foreach (var f in faces)
                {
                    min = Vector3.Min(min, Vector3.Min(f.a.p, Vector3.Min(f.b.p, f.c.p)));
                    max = Vector3.Max(max, Vector3.Max(f.a.p, Vector3.Max(f.b.p, f.c.p)));
                }
                return new Bounds((min + max) * 0.5f, max - min);
            }
        }

        /// <summary>Moves every corner; the shading turns with its triangle.</summary>
        public void Bend(Func<Vector3, Vector3> to)
        {
            for (int i = 0; i < faces.Count; i++)
            {
                var f = faces[i];
                Vector3 before = f.Cross.normalized;
                f.a.p = to(f.a.p); f.b.p = to(f.b.p); f.c.p = to(f.c.p);
                Vector3 turned = f.Cross.normalized - before;
                f.a.n = (f.a.n + turned).normalized; f.b.n = (f.b.n + turned).normalized; f.c.n = (f.c.n + turned).normalized;
                faces[i] = f;
            }
            for (int i = 0; i < ends.Count; i++) ends[i] = (to(ends[i].at), ends[i].way);
        }

        /// <summary>A new piece of the shape; what is added next belongs to it.</summary>
        public int NewPart(bool solid)
        {
            parts.Add(new Part { solid = solid });
            return parts.Count - 1;
        }

        /// <summary>A flat triangle. Turned round if it does not face <paramref name="outward"/>.</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc, int part, int material = Concrete)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n = n.normalized;
            if (Vector3.Dot(n, outward) < 0f) { n = -n; (b, c) = (c, b); (ub, uc) = (uc, ub); }
            faces.Add(new Face { a = new Corner(a, n, ua), b = new Corner(b, n, ub), c = new Corner(c, n, uc), material = material, part = part });
        }

        /// <summary>A flat four-sided face, corners in order round it.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int part, int material = Concrete)
        {
            Triangle(a, b, c, outward, ua, ub, uc, part, material);
            Triangle(a, c, d, outward, ua, uc, ud, part, material);
        }
    }

    // ------------------------------------------------------------------ in and out of Unity's meshes

    /// <summary>Adds one submesh, moved by <paramref name="m"/>. A mirroring matrix turns the triangles round, so they still face outward.</summary>
    public static void Add(Shape to, IList<Vector3> v, IList<Vector3> n, IList<Vector2> uv, IList<int> triangles, Matrix4x4 m, int material)
    {
        Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2);
        // The cofactors turn normals right under any scale, and carry the mirror's sign.
        Vector3 cx = Vector3.Cross(y, z), cy = Vector3.Cross(z, x), cz = Vector3.Cross(x, y);
        bool mirrored = Vector3.Dot(x, cx) < 0f;
        Corner At(int i, Vector3 flat)
        {
            Vector3 own = n != null && n.Count > i ? n[i] : flat;
            Vector3 turned = (cx * own.x + cy * own.y + cz * own.z).normalized;
            return new Corner(m.MultiplyPoint3x4(v[i]) + Vector3.zero, mirrored ? -turned : turned, uv != null && uv.Count > i ? uv[i] : Vector2.zero);
        }
        for (int i = 0; i + 2 < triangles.Count; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            Vector3 flat = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
            if (mirrored) (b, c) = (c, b);
            var f = new Face { a = At(a, flat), b = At(b, flat), c = At(c, flat), material = material };
            if (f.Cross.sqrMagnitude > 1e-14f) to.faces.Add(f);
        }
    }

    /// <summary>Adds a mesh asset with its submeshes counted from <paramref name="firstMaterial"/>. Read/Write need not be on.</summary>
    public static void Add(Shape to, Mesh mesh, Matrix4x4 m, int firstMaterial = 0)
    {
        // Imported models are not readable; this is the editor's way in, and it does not mind.
        using var all = MeshUtility.AcquireReadOnlyMeshData(mesh);
        var data = all[0];
        T[] Read<T>(bool has, Action<Unity.Collections.NativeArray<T>> get) where T : struct
        {
            if (!has) return null;
            using var into = new Unity.Collections.NativeArray<T>(data.vertexCount, Unity.Collections.Allocator.Temp);
            get(into);
            return into.ToArray();
        }
        var v = Read<Vector3>(true, a => data.GetVertices(a));
        var n = Read<Vector3>(data.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal), a => data.GetNormals(a));
        var uv = Read<Vector2>(data.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0), a => data.GetUVs(0, a));
        for (int s = 0; s < data.subMeshCount; s++)
        {
            if (data.GetSubMesh(s).topology != MeshTopology.Triangles) continue;
            using var tris = new Unity.Collections.NativeArray<int>(data.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp);
            data.GetIndices(tris, s);
            Add(to, v, n, uv, tris.ToArray(), m, firstMaterial + s);
        }
    }

    /// <summary>
    /// The shape as a mesh. <paramref name="materials"/> names what each submesh is drawn with, in order: the house's own materials
    /// that are left, then <see cref="Concrete"/>.
    /// </summary>
    public static Mesh ToMesh(Shape s, string name, out List<int> materials)
    {
        materials = Materials(s);
        var corners = new Dictionary<Corner, int>();
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tris = materials.Select(_ => new List<int>()).ToList();
        int Index(Corner c)
        {
            if (corners.TryGetValue(c, out int i)) return i;
            corners[c] = v.Count;
            v.Add(c.p);
            n.Add(c.n);
            uv.Add(c.uv);
            return v.Count - 1;
        }
        foreach (var f in s.faces)
        {
            if (f.material == Unseen) continue;
            var into = tris[materials.IndexOf(f.material)];
            into.Add(Index(f.a));
            into.Add(Index(f.b));
            into.Add(Index(f.c));
        }
        var mesh = new Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = tris.Count;
        for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();             // the street models have normal maps
        return mesh;
    }

    /// <summary>The materials a shape is drawn with, in the order of <see cref="ToMesh"/>'s submeshes.</summary>
    public static List<int> Materials(Shape s) =>
        s.faces.Select(f => f.material).Where(m => m != Unseen).Distinct().OrderBy(m => m == Concrete ? int.MaxValue : m).ToList();

    /// <summary>The triangles that are drawn.</summary>
    public static int Triangles(Shape s) => s.faces.Count(f => f.material != Unseen);

    /// <summary>
    /// Cuts a mesh along an uneven surface and keeps the near side, with inner walls and filled edges. The submeshes keep their
    /// order; <paramref name="materials"/> says which are left, and ends with <see cref="Concrete"/>.
    /// </summary>
    public static Mesh CutMesh(Mesh source, Break at, string name, out List<int> materials)
    {
        var s = new Shape();
        Add(s, source, Matrix4x4.identity);
        FindParts(s);
        Line(s, Rooms(s));
        return ToMesh(Cut(s, at), name, out materials);
    }

    // ------------------------------------------------------------------ what the model is made of

    /// <summary>Sorts the triangles into pieces that hang together, and finds out which are closed and thin. Call it once, after the last <see cref="Add(Shape, Mesh, Matrix4x4, int)"/>.</summary>
    public static void FindParts(Shape s)
    {
        var ids = new Dictionary<Vector3Int, int>();
        var root = new List<int>();
        int Id(Vector3 p)
        {
            var key = new Vector3Int((int)Math.Round(p.x * 5000d), (int)Math.Round(p.y * 5000d), (int)Math.Round(p.z * 5000d));
            if (!ids.TryGetValue(key, out int i)) { ids[key] = i = root.Count; root.Add(i); }
            return i;
        }
        int Root(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }

        var points = s.faces.Select(f => (a: Id(f.a.p), b: Id(f.b.p), c: Id(f.c.p))).ToList();
        foreach (var t in points) { root[Root(t.a)] = Root(t.b); root[Root(t.b)] = Root(t.c); }

        s.parts.Clear();
        var partOf = new Dictionary<int, int>();
        var edges = new List<Dictionary<(int, int), int>>();
        var volume = new List<float>();
        var area = new List<float>();
        for (int i = 0; i < s.faces.Count; i++)
        {
            var f = s.faces[i];
            int r = Root(points[i].a);
            if (!partOf.TryGetValue(r, out int p))
            {
                partOf[r] = p = s.NewPart(false);
                s.parts[p].min = s.parts[p].max = f.a.p;
                edges.Add(new Dictionary<(int, int), int>());
                volume.Add(0f);
                area.Add(0f);
            }
            f.part = p;
            s.faces[i] = f;
            var part = s.parts[p];
            part.min = Vector3.Min(part.min, Vector3.Min(f.a.p, Vector3.Min(f.b.p, f.c.p)));
            part.max = Vector3.Max(part.max, Vector3.Max(f.a.p, Vector3.Max(f.b.p, f.c.p)));
            volume[p] += Vector3.Dot(f.a.p, Vector3.Cross(f.b.p, f.c.p)) / 6f;
            area[p] += f.Cross.magnitude * 0.5f;
            foreach (var (x, y) in new[] { (points[i].a, points[i].b), (points[i].b, points[i].c), (points[i].c, points[i].a) })
            {
                // Each edge has to be walked once each way for the piece to be closed.
                bool back = x > y;
                var e = back ? (y, x) : (x, y);
                edges[p].TryGetValue(e, out int balance);
                edges[p][e] = balance + (back ? -1 : 1);
            }
        }
        for (int p = 0; p < s.parts.Count; p++)
        {
            var part = s.parts[p];
            bool closed = edges[p].Values.All(b => b == 0);
            bool thin = 2f * volume[p] / Mathf.Max(area[p], 1e-6f) < 0.35f;         // volume over half the surface: about how thick it is
            part.body = part.Size.x > 2f && part.Size.z > 2f && part.Size.y > 1.6f;
            part.solid = closed && thin && volume[p] > 1e-6f && !part.body;
        }
    }

    /// <summary>The storeys of a house, lowest first: inside its body or, when it is made of panels, on top of its floor slab.</summary>
    public static List<Room> Rooms(Shape s)
    {
        var rooms = new List<Room>();
        foreach (var body in s.parts.Where(p => p.body).OrderBy(p => p.min.y).ThenByDescending(p => p.Size.x * p.Size.z))
        {
            // A box inside another body is what is seen through its window, not a storey.
            if (rooms.Any(r => body.min.y < r.max.y - 0.6f && body.max.y > r.min.y + 0.6f)) continue;
            rooms.Add(new Room { min = body.min, max = body.max, lined = true });
        }
        if (rooms.Count == 0)
        {
            var slab = s.parts.Where(p => p.solid && p.max.y < 1.3f && p.Size.y < 0.4f).OrderByDescending(p => p.Size.x * p.Size.z).FirstOrDefault();
            if (slab == null) return rooms;
            var all = s.Bounds;
            rooms.Add(new Room { min = new Vector3(slab.min.x + 0.12f, slab.max.y, slab.min.z + 0.12f), max = new Vector3(slab.max.x - 0.12f, all.max.y, slab.max.z - 0.12f) });
        }

        var split = new List<Room>();
        foreach (var r in rooms)
        {
            // The ceiling hangs under the lowest thing overhead, so it never shows above a sloping roof.
            var room = r;
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3(Mathf.Lerp(r.min.x + 0.2f, r.max.x - 0.2f, i % 4 / 3f), r.min.y + 1.5f, Mathf.Lerp(r.min.z + 0.2f, r.max.z - 0.2f, i / 4 / 3f));
                if (Hit(s, p, Vector3.up, 20f, out float up, out _)) room.max.y = Mathf.Min(room.max.y, p.y + up);
            }
            if (room.Size.y < 1.8f) room.max.y = r.max.y;
            float middle = (room.min.y + room.max.y) * 0.5f;
            if (room.Size.y < 4.2f) { split.Add(room); continue; }
            var upper = room;
            room.max.y = upper.min.y = middle;
            split.Add(room);
            split.Add(upper);
        }
        // Between two storeys there may be a band of wall that belongs to neither; the lower one takes it, or it would be open inside.
        for (int i = 0; i + 1 < split.Count; i++)
        {
            float gap = split[i + 1].min.y - split[i].max.y;
            if (gap <= 0f || gap > 1.2f) continue;
            var r = split[i];
            r.max.y = split[i + 1].min.y;
            split[i] = r;
        }
        return split;
    }

    /// <summary>
    /// Stands walls, floors and ceilings of concrete inside the shells, and gives what is above the ceiling an inner side. From
    /// outside an uncut house looks the same.
    /// </summary>
    public static void Line(Shape s, List<Room> rooms)
    {
        if (!rooms.Any(r => r.lined)) return;
        // The boxes that stood for the dark behind a window would stand in the middle of the room. A side of one that lies in the
        // wall may be all there is of that wall, so it stays.
        for (int p = 0; p < s.parts.Count; p++)
        {
            var part = s.parts[p];
            if (part.solid || part.Size.x < 1.5f || part.Size.z < 1.5f || part.Size.y < 0.8f) continue;
            var round = s.parts.FirstOrDefault(o => o != part && o.body && Inside(part, o));
            if (round == null) continue;
            for (int i = s.faces.Count - 1; i >= 0; i--)
            {
                var f = s.faces[i];
                if (f.part != p) continue;
                // How far the side is from the wall it may stand for. It moves out to there, to lie against the lining.
                Vector3 n = f.Cross.normalized, wall = new Vector3(n.x > 0f ? round.max.x : round.min.x, 0f, n.z > 0f ? round.max.z : round.min.z);
                float inside = Mathf.Abs(n.x) > 0.9f ? Mathf.Abs(wall.x - f.Middle.x) : Mathf.Abs(n.z) > 0.9f ? Mathf.Abs(wall.z - f.Middle.z) : 1f;
                if (inside > 0.1f) { s.faces.RemoveAt(i); continue; }
                Vector3 step = n * inside;
                f.a.p += step; f.b.p += step; f.c.p += step;
                s.faces[i] = f;
            }
            part.body = false;
        }

        // A stall is modelled as a block with a hollow for its counter: the hollow's own floor would hang in the room.
        foreach (var r in rooms)
            if (r.lined)
                s.faces.RemoveAll(f => s.parts[f.part].body && f.Middle.x > r.min.x + 0.2f && f.Middle.x < r.max.x - 0.2f && f.Middle.y > r.min.y + 0.2f && f.Middle.y < r.max.y - 0.2f &&
                                       f.Middle.z > r.min.z + 0.2f && f.Middle.z < r.max.z - 0.2f);

        float top = rooms.Max(r => r.max.y);
        foreach (var f in s.faces.ToList())
        {
            if (s.parts[f.part].solid || f.Middle.y < top - 0.05f || f.Cross.magnitude < 0.3f) continue;
            Vector3 n = f.Cross.normalized, inward = n * -0.02f;
            if (n.y > 0.5f) continue;
            var a = Uv(Plaster, 0.9f, f.a.p.x + f.a.p.z);
            s.Triangle(f.a.p + inward, f.b.p + inward, f.c.p + inward, -n, a, Uv(Plaster, 0.6f, f.b.p.x + f.b.p.z), Uv(Plaster, 0.9f, f.c.p.x + f.c.p.z), f.part);
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            var r = rooms[i];
            if (!r.lined) continue;
            bool under = rooms.Any(o => Mathf.Abs(o.min.y - r.max.y) < 0.3f);
            // Right against the walls, so no look slips in between at a broken edge; a little under what lies on top.
            const float gap = 0.004f;
            Vector3 lo = r.min + Vector3.up * gap, hi = r.max - Vector3.up * gap;
            float ground = lo.y + Wall * 0.8f, roof = hi.y - (under ? 0f : Wall * 0.8f);
            Slab(s, lo, new Vector3(hi.x, ground, hi.z), r);
            if (!under) Slab(s, new Vector3(lo.x, roof, lo.z), hi, r);
            Slab(s, new Vector3(lo.x, ground, lo.z), new Vector3(lo.x + Wall, roof, hi.z), r);
            Slab(s, new Vector3(hi.x - Wall, ground, lo.z), new Vector3(hi.x, roof, hi.z), r);
            Slab(s, new Vector3(lo.x + Wall, ground, lo.z), new Vector3(hi.x - Wall, roof, lo.z + Wall), r);
            Slab(s, new Vector3(lo.x + Wall, ground, hi.z - Wall), new Vector3(hi.x - Wall, roof, hi.z), r);
        }
    }

    static bool Inside(Part a, Part b) =>
        a.min.x > b.min.x - 0.01f && a.min.y > b.min.y - 0.01f && a.min.z > b.min.z - 0.01f && a.max.x < b.max.x + 0.01f && a.max.y < b.max.y + 0.01f && a.max.z < b.max.z + 0.01f;

    /// <summary>A plastered slab between two corners. The sides that lie against the walls or the ground of its room are not drawn.</summary>
    static void Slab(Shape s, Vector3 lo, Vector3 hi, Room room)
    {
        int first = s.faces.Count;
        int part = Box(s, (lo + hi) * 0.5f, hi - lo, Quaternion.identity, Plaster, -1, true);
        for (int i = first; i < s.faces.Count; i++)
        {
            var f = s.faces[i];
            Vector3 n = f.a.n, p = f.Middle;
            const float near = 0.01f;
            if ((n.x < -0.9f && p.x < room.min.x + near) || (n.x > 0.9f && p.x > room.max.x - near) || (n.z < -0.9f && p.z < room.min.z + near) || (n.z > 0.9f && p.z > room.max.z - near) ||
                (n.y < -0.9f && p.y < room.min.y + near)) f.material = Unseen;
            s.faces[i] = f;
        }
        s.parts[part].min = lo;
        s.parts[part].max = hi;
    }

    // ------------------------------------------------------------------ the uneven surface

    /// <summary>
    /// An uneven surface to cut along: a plane whose height changes along one direction, in steps like the courses of a hollow-block
    /// wall. What lies past it, on the side of <see cref="away"/>, falls.
    /// </summary>
    public sealed class Break
    {
        public readonly Vector3 point, away, along, across;
        /// <summary>The surface at <c>at[i]</c> metres along lies <c>reach[i]</c> metres further out than the plane; straight between.</summary>
        public readonly float[] at, reach;

        public Break(Vector3 point, Vector3 away, Vector3 along, float[] at, float[] reach)
        {
            this.point = point;
            this.away = away.normalized;
            this.along = (along - this.away * Vector3.Dot(along, this.away)).normalized;
            across = Vector3.Cross(this.along, this.away);
            this.at = at;
            this.reach = reach;
        }

        /// <summary>
        /// Steps of whole courses, two at least, reaching up to <paramref name="rough"/> metres in or out, over <paramref name="length"/>
        /// metres round the point. A longer cut gets longer steps, not more: every step costs triangles.
        /// </summary>
        public static Break Jagged(Vector3 point, Vector3 away, Vector3 along, float length, float rough, System.Random random)
        {
            var at = new List<float>();
            var reach = new List<float>();
            float u = -length * 0.5f, r = Range(random, -rough, rough) * 0.5f;
            while (u < length * 0.5f)
            {
                at.Add(u);
                reach.Add(r);
                u += 0.2f * Mathf.Max(2f, Mathf.Round(length / 7f / 0.2f * Range(random, 0.6f, 1.4f))) + 0.003f;
                at.Add(u);
                reach.Add(r + Range(random, -0.04f, 0.04f));
                // Always a real step, never past the limit: away from the side it is on.
                r += (r > 0f ? -1f : 1f) * Range(random, 0.35f, 1.2f) * rough;
                u += 0.03f;
            }
            return new Break(point, away, along, at.ToArray(), reach.ToArray());
        }

        /// <summary>The same surface seen from the other side: keeps what this one drops.</summary>
        public Break Other() => new Break(point, -away, along, at, reach.Select(r => -r).ToArray());

        internal float U(Vector3 p) => Vector3.Dot(p - point, along);
        internal float Out(Vector3 p) => Vector3.Dot(p - point, away);

        /// <summary>How far a point lies past the surface; below 0 it stays.</summary>
        public float Past(Vector3 p)
        {
            float u = U(p);
            int i = 0;
            while (i < at.Length && at[i] < u) i++;
            float r = i == 0 ? reach[0] : i == at.Length ? reach[i - 1] : Mathf.Lerp(reach[i - 1], reach[i], (u - at[i - 1]) / (at[i] - at[i - 1]));
            return Out(p) - r;
        }
    }

    /// <summary>A number between two others.</summary>
    public static float Range(System.Random random, float from, float to) => from + (to - from) * (float)random.NextDouble();

    // ------------------------------------------------------------------ cutting

    struct Cutline { public Corner from, to; public int strip; }

    /// <summary>
    /// Keeps the near side of a shape. Solids get their cut faces filled, shells stay open (see <see cref="Line"/>), and small
    /// or narrow things that the cut would slice (a pot, an air conditioner, a post) fall whole.
    /// </summary>
    public static Shape Cut(Shape s, Break cut)
    {
        var made = new Shape { unfilled = s.unfilled };
        made.parts.AddRange(s.parts);
        made.ends.AddRange(s.ends.Where(e => cut.Past(e.at) < 0f));
        float lowest = cut.reach.Min(), highest = cut.reach.Max();
        int strips = cut.at.Length + 1;
        var lines = new Dictionary<int, List<Cutline>>();
        var materialOf = new Dictionary<int, int>();

        var falls = new HashSet<int>();
        foreach (var f in s.faces)
        {
            var size = s.parts[f.part].Size;
            bool post = size.x < 0.2f && size.z < 0.2f;          // sliced along its length it would leave splinters in the air
            if (size == Vector3.zero || (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 1.3f && !post)) continue;
            if (cut.Past(f.a.p) > 0f || cut.Past(f.b.p) > 0f || cut.Past(f.c.p) > 0f) falls.Add(f.part);
        }

        var polygon = new List<Corner>();
        var clipped = new List<Corner>();
        var outline = new List<Cutline>();
        foreach (var f in s.faces)
        {
            if (falls.Contains(f.part)) continue;
            float da = cut.Out(f.a.p), db = cut.Out(f.b.p), dc = cut.Out(f.c.p);
            if (Mathf.Max(da, Mathf.Max(db, dc)) < lowest) { made.faces.Add(f); continue; }
            if (Mathf.Min(da, Mathf.Min(db, dc)) > highest) continue;

            Vector3 facing = f.Cross;
            float ua = cut.U(f.a.p), ub = cut.U(f.b.p), uc = cut.U(f.c.p);
            float first = Mathf.Min(ua, Mathf.Min(ub, uc)), last = Mathf.Max(ua, Mathf.Max(ub, uc));
            outline.Clear();
            for (int i = 0; i < strips; i++)
            {
                float lo = i == 0 ? float.NegativeInfinity : cut.at[i - 1], hi = i == strips - 1 ? float.PositiveInfinity : cut.at[i];
                if (last <= lo || first >= hi) continue;
                polygon.Clear();
                polygon.Add(f.a);
                polygon.Add(f.b);
                polygon.Add(f.c);
                if (first < lo) Clip(polygon, clipped, p => lo - cut.U(p), out _, out _);
                if (last > hi) Clip(polygon, clipped, p => cut.U(p) - hi, out _, out _);
                bool crossed = Clip(polygon, clipped, p => cut.Out(p) - Reach(cut, i, cut.U(p)), out var leaves, out var enters);
                for (int k = 0; k < polygon.Count; k++) outline.Add(new Cutline { from = polygon[k], to = polygon[(k + 1) % polygon.Count] });
                if (!crossed || !s.parts[f.part].solid) continue;
                if (!lines.TryGetValue(f.part, out var list)) lines[f.part] = list = new List<Cutline>();
                // What is kept walks from leaves to enters, so its new neighbour, the cut face, walks back.
                list.Add(new Cutline { from = enters, to = leaves, strip = i });
                if (f.material != Unseen || !materialOf.ContainsKey(f.part)) materialOf[f.part] = f.material;
            }
            // The strips go together again before they become triangles, or a wall would cost twice as many.
            Vector3 flat = facing.normalized;
            var kept = Loops(outline);
            if (kept == null) { made.unfilled++; continue; }
            foreach (var loop in kept)
                foreach (var (a, b, c) in Triangulate(loop, flat))
                    made.faces.Add(new Face { a = a, b = b, c = c, material = f.material, part = f.part });
        }
        foreach (var part in lines) Fill(made, cut, part.Key, part.Value, materialOf[part.Key]);
        return made;
    }

    /// <summary>The surface over one strip, as a straight line that also holds outside it.</summary>
    static float Reach(Break cut, int strip, float u)
    {
        if (strip == 0) return cut.reach[0];
        if (strip == cut.at.Length) return cut.reach[strip - 1];
        return cut.reach[strip - 1] + (cut.reach[strip] - cut.reach[strip - 1]) * (u - cut.at[strip - 1]) / (cut.at[strip] - cut.at[strip - 1]);
    }

    /// <summary>Keeps the part of a convex polygon where <paramref name="past"/> is not above 0. True if its outline was cut: where it leaves and enters again.</summary>
    internal static bool Clip(List<Corner> polygon, List<Corner> into, Func<Vector3, float> past, out Corner leaves, out Corner enters)
    {
        leaves = enters = default;
        bool left = false, entered = false;
        into.Clear();
        for (int i = 0; i < polygon.Count; i++)
        {
            Corner a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            float da = past(a.p), db = past(b.p);
            if (da <= 0f) into.Add(a);
            if (da <= 0f == db <= 0f) continue;
            // Always worked out from the same end, so two triangles that share an edge get the same point.
            var c = da <= 0f ? Corner.Between(a, b, da / (da - db)) : Corner.Between(b, a, db / (db - da));
            into.Add(c);
            if (da <= 0f) { leaves = c; left = true; }
            else { enters = c; entered = true; }
        }
        polygon.Clear();
        polygon.AddRange(into);
        return left && entered;
    }

    // ------------------------------------------------------------------ filling the cut

    static void Fill(Shape made, Break cut, int part, List<Cutline> lines, int material)
    {
        // One direction for the whole cut of a piece, so the block courses run on from strip to strip.
        float ulo = lines.Min(l => cut.U(l.from.p)), uhi = lines.Max(l => cut.U(l.from.p));
        float wlo = lines.Min(l => Vector3.Dot(l.from.p, cut.across)), whi = lines.Max(l => Vector3.Dot(l.from.p, cut.across));
        bool concrete = material == Concrete || material == Unseen;
        bool lengthwise = uhi - ulo > whi - wlo;

        foreach (var strip in lines.GroupBy(l => l.strip))
        {
            int i = strip.Key;
            float slope = i == 0 || i == cut.at.Length ? 0f : (cut.reach[i] - cut.reach[i - 1]) / (cut.at[i] - cut.at[i - 1]);
            Vector3 n = (cut.away - cut.along * slope).normalized;
            Corner Dressed(Corner c)
            {
                if (concrete)
                {
                    // Down a step the surface runs along away, not along: measure along both, or the courses would smear there.
                    float u = cut.U(c.p) + cut.Out(c.p) * 0.5f, w = Vector3.Dot(c.p, cut.across);
                    c.uv = lengthwise ? Uv(Broken, (w - wlo) / Mathf.Max(whi - wlo, 0.25f), u) : Uv(Broken, (u - ulo) / Mathf.Max(uhi - ulo, 0.25f), w);
                }
                c.n = n;
                return c;
            }

            var loops = Loops(strip.ToList(), cut, i);
            if (loops == null) { made.unfilled++; continue; }
            foreach (var loop in loops)
                foreach (var (a, b, c) in Triangulate(loop, n))
                {
                    var f = new Face { a = Dressed(a), b = Dressed(b), c = Dressed(c), material = concrete ? Concrete : material, part = part };
                    made.faces.Add(f);
                    if (concrete && f.Cross.magnitude > 0.012f) made.ends.Add((f.Middle, n));
                }
        }
    }

    /// <summary>
    /// Strings lines into closed outlines, or null if they do not close. Two lines that run the same way back and forth cancel. With
    /// <paramref name="cut"/>, the lines are the cut through a solid in one strip, and are closed along the strip's edges.
    /// </summary>
    static List<List<Corner>> Loops(List<Cutline> lines, Break cut = null, int strip = 0)
    {
        var nodes = new List<Corner>();
        int Node(Corner c)
        {
            for (int i = 0; i < nodes.Count; i++) if ((nodes[i].p - c.p).sqrMagnitude < Same * Same) return i;
            nodes.Add(c);
            return nodes.Count - 1;
        }
        var next = new List<(int from, int to)>();
        foreach (var l in lines)
        {
            int a = Node(l.from), b = Node(l.to);
            if (a != b && !next.Remove((b, a))) next.Add((a, b));
        }
        // Where the piece goes on into the next strip, the outline is closed along the line between the two.
        var open = new int[nodes.Count];                // above 0: a line ends here and none goes on
        foreach (var (from, to) in next) { open[from]--; open[to]++; }
        for (int side = 0; side < 2 && cut != null; side++)
        {
            int knot = strip - 1 + side;
            if (knot < 0 || knot >= cut.at.Length) continue;
            var ends = Enumerable.Range(0, nodes.Count).Where(i => open[i] != 0 && Mathf.Abs(cut.U(nodes[i].p) - cut.at[knot]) < Same * 2f)
                                 .OrderBy(i => Vector3.Dot(nodes[i].p, cut.across)).ToList();
            for (int i = 0; i + 1 < ends.Count; i += 2)
            {
                int a = ends[i], b = ends[i + 1];
                if (open[a] == 1 && open[b] == -1) next.Add((a, b));
                else if (open[a] == -1 && open[b] == 1) next.Add((b, a));
                else return null;
                open[a] = open[b] = 0;
            }
        }
        if (open.Any(o => o != 0)) return null;

        var loops = new List<List<Corner>>();
        while (next.Count > 0)
        {
            var loop = new List<Corner>();
            int start = next[0].from, at = start;
            do
            {
                int i = next.FindIndex(e => e.from == at);
                if (i < 0) return null;
                loop.Add(nodes[at]);
                at = next[i].to;
                next.RemoveAt(i);
            } while (at != start);
            if (loop.Count > 2) loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Cuts a flat outline into triangles by taking its ears off. Outlines that run the wrong way round (holes) give nothing.</summary>
    static IEnumerable<(Corner, Corner, Corner)> Triangulate(List<Corner> outline, Vector3 n)
    {
        var p = new List<Corner>(outline);
        float Bend(Corner a, Corner b, Corner c) => Vector3.Dot(Vector3.Cross(b.p - a.p, c.p - b.p), n);
        // Corners on a straight line add triangles and nothing else.
        for (int i = p.Count - 1; i >= 0 && p.Count > 3; i--)
        {
            Corner a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
            if (Mathf.Abs(Bend(a, b, c)) < 1e-4f * (c.p - a.p).magnitude && Vector3.Dot(b.p - a.p, c.p - b.p) > 0f) p.RemoveAt(i);
        }
        while (p.Count > 2)
        {
            int ear = -1;
            for (int i = 0; i < p.Count && ear < 0; i++)
            {
                Corner a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                if (Bend(a, b, c) <= 1e-9f) continue;
                bool clear = true;
                foreach (var q in p)
                {
                    if ((q.p - a.p).sqrMagnitude < 1e-10f || (q.p - b.p).sqrMagnitude < 1e-10f || (q.p - c.p).sqrMagnitude < 1e-10f) continue;
                    if (Bend(a, b, q) > 0f && Bend(b, c, q) > 0f && Bend(c, a, q) > 0f) { clear = false; break; }
                }
                if (clear) ear = i;
            }
            if (ear < 0) yield break;
            yield return (p[(ear + p.Count - 1) % p.Count], p[ear], p[(ear + 1) % p.Count]);
            p.RemoveAt(ear);
        }
    }

    // ------------------------------------------------------------------ looking for things on the model

    /// <summary>The first triangle a ray meets, from either side: how far, and which.</summary>
    public static bool Hit(Shape s, Vector3 from, Vector3 way, float reach, out float far, out int face)
    {
        far = reach;
        face = -1;
        for (int i = 0; i < s.faces.Count; i++)
        {
            var f = s.faces[i];
            Vector3 e = f.b.p - f.a.p, g = f.c.p - f.a.p, h = Vector3.Cross(way, g);
            float det = Vector3.Dot(e, h);
            if (Mathf.Abs(det) < 1e-9f) continue;
            Vector3 o = from - f.a.p, q = Vector3.Cross(o, e);
            float u = Vector3.Dot(o, h) / det, v = Vector3.Dot(way, q) / det, t = Vector3.Dot(g, q) / det;
            if (u < 0f || v < 0f || u + v > 1f || t < 0f || t >= far) continue;
            far = t;
            face = i;
        }
        return face >= 0;
    }

    /// <summary>A window, a door or a shop's opening in an outer wall.</summary>
    public struct Opening
    {
        public Vector3 middle, outward;
        public float width, height;
        /// <summary>To the right, seen from outside.</summary>
        public Vector3 Right => Vector3.Cross(outward, Vector3.up);
        public bool Door => height > 1.7f;
    }

    /// <summary>The windows and doors in the front and the two sides, the front's first. They are what lies a little in front of or behind the wall.</summary>
    public static List<Opening> Openings(Shape s, List<Room> rooms)
    {
        var found = new List<Opening>();
        foreach (var r in rooms)
            foreach (var way in new[] { Vector3.forward, Vector3.right, Vector3.left })
            {
                float side = way.z > 0f ? r.max.z : way.x > 0f ? r.max.x : -r.min.x;
                var flat = s.faces.Where(f => f.material >= 0 && Vector3.Dot(f.a.n, way) > 0.98f && Mathf.Abs(Vector3.Dot(f.a.p, way) - side) < 0.2f &&
                                              f.Middle.y > r.min.y && f.Middle.y < r.max.y).ToList();
                if (flat.Count == 0) continue;
                float wall = flat.GroupBy(f => Mathf.Round(Vector3.Dot(f.a.p, way) * 100f)).OrderByDescending(g => g.Sum(f => f.Cross.magnitude)).First().Key / 100f;
                foreach (var f in flat)
                {
                    float depth = Vector3.Dot(f.a.p, way);
                    if (Mathf.Abs(depth - wall) < 0.014f) continue;
                    Vector3 lo = Vector3.Min(f.a.p, Vector3.Min(f.b.p, f.c.p)), hi = Vector3.Max(f.a.p, Vector3.Max(f.b.p, f.c.p));
                    float w = Mathf.Max(hi.x - lo.x, hi.z - lo.z), h = hi.y - lo.y;
                    if (w < 0.45f || w > 2.7f || h < 0.45f || h > 2.3f || w > h * 4f) continue;
                    // Half of a square: the triangle fills half its box.
                    if (Mathf.Abs(f.Cross.magnitude - w * h) > 0.05f * w * h) continue;
                    Vector3 middle = (lo + hi) * 0.5f;
                    if (found.Any(o => (o.middle - middle).magnitude < 0.5f * (w + h) * 0.7f)) continue;
                    found.Add(new Opening { middle = middle, outward = way, width = w, height = h });
                }
            }
        return found.OrderByDescending(o => o.outward.z).ThenByDescending(o => o.width * o.height).ToList();
    }

    // ------------------------------------------------------------------ building blocks

    /// <summary>A turn about an axis, in degrees.</summary>
    public static Quaternion Turned(Vector3 axis, float degrees)
    {
        float half = degrees * Mathf.Deg2Rad * 0.5f;
        axis = axis.normalized * Mathf.Sin(half);
        return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(half));
    }

    static readonly int[,] Sides = { { 0, 1, 3, 2 }, { 4, 5, 7, 6 }, { 0, 1, 5, 4 }, { 2, 3, 7, 6 }, { 0, 2, 6, 4 }, { 1, 3, 7, 5 } };

    /// <summary>
    /// A box in the concrete material, textured with a column or, with <paramref name="swatch"/> 0 or more, in one plain colour.
    /// With <paramref name="random"/> its corners are knocked about, for rubble. Without <paramref name="bottom"/> the side it stands on is left out.
    /// </summary>
    public static int Box(Shape s, Vector3 centre, Vector3 size, Quaternion turn, int column, int swatch, bool bottom, System.Random random = null)
    {
        int part = s.NewPart(true);
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            var at = new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f);
            if (random != null) at = Vector3.Scale(at, new Vector3(Range(random, 0.55f, 1.05f), Range(random, 0.55f, 1.05f), Range(random, 0.55f, 1.05f)));
            c[i] = centre + turn * Vector3.Scale(at, size);
        }
        for (int i = 0; i < 6; i++)
        {
            Vector3 p0 = c[Sides[i, 0]], p1 = c[Sides[i, 1]], p2 = c[Sides[i, 2]], p3 = c[Sides[i, 3]];
            Vector3 outward = (p0 + p1 + p2 + p3) * 0.25f - centre;
            if (!bottom && i == 2) continue;
            Vector2 At(Vector3 p)
            {
                if (swatch >= 0) return Uv(swatch);
                // The column runs up a wall and across a floor; along it the texture never ends.
                float across = i < 2 || i > 3 ? (p.y - centre.y) / Mathf.Max(size.y, 0.8f) + 0.5f : (p.z - centre.z) / Mathf.Max(size.z, 0.8f) + 0.5f;
                return Uv(column, across, i < 2 ? p.x : i > 3 ? p.z : p.x);
            }
            s.Quad(p0, p1, p2, p3, outward, At(p0), At(p1), At(p2), At(p3), part);
        }
        return part;
    }

    /// <summary>A bent bar through some points: a reinforcing bar, a gutter, a table leg.</summary>
    public static void Bar(Shape s, IList<Vector3> points, float radius, int sides, int swatch)
    {
        int part = s.NewPart(true);
        var uv = Uv(swatch);
        Vector3[] Ring(int i)
        {
            Vector3 along = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 x = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(along, x);
            return Enumerable.Range(0, sides).Select(k => (k + 0.5f) * 2f * Mathf.PI / sides).Select(a => points[i] + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius).ToArray();
        }
        var before = Ring(0);
        for (int i = 1; i < points.Count; i++)
        {
            var now = Ring(i);
            Vector3 core = (points[i] + points[i - 1]) * 0.5f;
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                s.Quad(before[k], before[j], now[j], now[k], (before[k] + before[j] + now[j] + now[k]) * 0.25f - core, uv, uv, uv, uv, part);
            }
            before = now;
        }
    }
}
