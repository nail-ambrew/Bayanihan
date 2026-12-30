using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The small things of the earthquake's two camps and its street, made here out of boxes and poles: tents, a desk, mats, water
/// jugs, signs, pots. They all share one material with one small sheet of colours, so a whole camp costs a few draw calls.
/// Placeholders until there are modelled ones.
/// </summary>
public sealed class QuakeProps
{
    static string Generated => EarthquakeSceneBuilder.Folder;
    const int Side = 4;
    // Muted, as the art bible asks: the bright colours are kept for people, danger and safety.
    static readonly string[] Sheet =
    {
        "E4E0D4", "5E7E93", "8A4B3C", "7A5A3E", "3F4448", "A9A290", "6D8A66", "C9B48A",
        "B9BEC0", "49637A", "9A6B45", "D8D2C2", "55504A", "8E8A80", "B7793F", "2F3336"
    };
    public const int White = 0, Blue = 1, Red = 2, Wood = 3, Dark = 4, Dust = 5, Green = 6, Straw = 7, Water = 8, Navy = 9, Clay = 10, Cream = 11, Mud = 12, Concrete = 13, Orange = 14, Black = 15;

    static Material shared;

    readonly MapGeometry.MeshBuffers mesh = new MapGeometry.MeshBuffers();

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    static Material Paint()
    {
        // One sheet and one material for every mission on land.
        string own = QuakeRoute.Plan.folder, path = own + "/Props_Palette.png", mat = own + "/Props_Paint.mat";
        if (shared != null) return shared;
        var tex = new Texture2D(Side, Side, TextureFormat.RGB24, false);
        for (int i = 0; i < Sheet.Length; i++) tex.SetPixel(i % Side, i / Side, Hex(Sheet[i]));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var import = (TextureImporter)AssetImporter.GetAtPath(path);
        import.mipmapEnabled = false;
        import.filterMode = FilterMode.Point;
        import.textureCompression = TextureImporterCompression.Uncompressed;
        import.SaveAndReimport();
        shared = AssetDatabase.LoadAssetAtPath<Material>(mat);
        if (shared == null) AssetDatabase.CreateAsset(shared = new Material(Shader.Find("Bayanihan/Surface")), mat);
        shared.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        shared.SetFloat("_Smoothness", 0.15f);
        shared.enableInstancing = true;
        EditorUtility.SetDirty(shared);
        return shared;
    }

    static Vector2 Cell(int colour) => new Vector2((colour % Side + 0.5f) / Side, (colour / Side + 0.5f) / Side);

    public QuakeProps Face(int colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool both = false)
    {
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        int i = mesh.Add(a, n, Cell(colour));
        mesh.Add(b, n, Cell(colour)); mesh.Add(c, n, Cell(colour)); mesh.Add(d, n, Cell(colour));
        mesh.Triangle(i, i + 1, i + 2); mesh.Triangle(i, i + 2, i + 3);
        return both ? Face(colour, d, c, b, a) : this;
    }

    public QuakeProps Box(int colour, Vector3 centre, Vector3 size, Quaternion turn = default)
    {
        if (turn == default) turn = Quaternion.identity;
        Vector3 P(float x, float y, float z) => centre + turn * new Vector3(x * size.x * 0.5f, y * size.y * 0.5f, z * size.z * 0.5f);
        Face(colour, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
        Face(colour, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
        Face(colour, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
        Face(colour, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
        Face(colour, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
        return Face(colour, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
    }

    /// <summary>A round thing standing up, wider or narrower at the top.</summary>
    public QuakeProps Round(int colour, Vector3 foot, float bottom, float top, float height, int sides = 8)
    {
        Vector3 P(int i, float r, float y) { float a = i * Mathf.PI * 2f / sides; return foot + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        for (int i = 0; i < sides; i++)
        {
            Face(colour, P(i, bottom, 0f), P(i, top, height), P(i + 1, top, height), P(i + 1, bottom, 0f));
            Face(colour, P(i, top, height), foot + Vector3.up * height, foot + Vector3.up * height, P(i + 1, top, height));
        }
        return this;
    }

    static readonly HashSet<string> saved = new HashSet<string>();

    /// <summary>A new scene is started: its files may take the names of the last build's.</summary>
    public static void Begin() => saved.Clear();

    /// <summary>Saves it as a mesh and sets one down.</summary>
    public GameObject Make(string name, Transform on, Vector3 at, float yaw, bool solid)
    {
        // A file of its own for each: replacing the first one's would leave that one in the scene without a shape.
        string file = name;
        for (int i = 2; !saved.Add(file); i++) file = name + " no " + i;
        string path = Generated + "/Prop_" + file + ".asset";
        AssetDatabase.DeleteAsset(path);
        var m = mesh.ToMesh(file);
        AssetDatabase.CreateAsset(m, path);
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(on, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.GetComponent<MeshFilter>().sharedMesh = m;
        go.GetComponent<MeshRenderer>().sharedMaterial = Paint();
        if (solid) go.AddComponent<MeshCollider>().sharedMesh = m;
        return go;
    }

    // ------------------------------------------------------------------ the things themselves

    /// <summary>A canopy on four poles, open all round.</summary>
    public static GameObject Tent(Transform on, Vector3 at, float yaw, int colour, float w = 3f, float d = 3f)
    {
        var p = new QuakeProps();
        float x = w * 0.5f, z = d * 0.5f;
        const float eave = 2.25f, top = 2.95f;
        foreach (var c in new[] { new Vector2(-x, -z), new Vector2(x, -z), new Vector2(-x, z), new Vector2(x, z) }) p.Box(Water, new Vector3(c.x, eave * 0.5f, c.y), new Vector3(0.06f, eave, 0.06f));
        var peak = new Vector3(0f, top, 0f);
        Vector3 a = new Vector3(-x, eave, -z), b = new Vector3(x, eave, -z), c1 = new Vector3(x, eave, z), d1 = new Vector3(-x, eave, z);
        foreach (var (l, r) in new[] { (a, b), (b, c1), (c1, d1), (d1, a) })
        {
            p.Face(colour, l, peak, peak, r, true);
            p.Face(White, l + Vector3.down * 0.28f, l, r, r + Vector3.down * 0.28f, true);
        }
        return p.Make("Tent_" + colour, on, at, yaw, true);
    }

    public static GameObject Desk(Transform on, Vector3 at, float yaw)
    {
        var p = new QuakeProps().Box(Wood, new Vector3(0f, 0.74f, 0f), new Vector3(1.5f, 0.05f, 0.65f));
        foreach (var x in new[] { -0.68f, 0.68f }) foreach (var z in new[] { -0.26f, 0.26f }) p.Box(Dark, new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f));
        p.Box(White, new Vector3(-0.25f, 0.775f, 0f), new Vector3(0.3f, 0.02f, 0.22f)).Box(Navy, new Vector3(0.2f, 0.79f, 0.05f), new Vector3(0.24f, 0.05f, 0.32f)).Box(Red, new Vector3(0.52f, 0.86f, 0f), new Vector3(0.3f, 0.2f, 0.18f));
        return p.Make("Desk", on, at, yaw, true);
    }

    /// <summary>Three sleeping mats side by side, one of them with a pillow and a blanket.</summary>
    public static GameObject Mats(Transform on, Vector3 at, float yaw, int colour)
    {
        var p = new QuakeProps();
        for (int i = -1; i <= 1; i++)
        {
            p.Box(i == 0 ? Straw : colour, new Vector3(i * 1.15f, 0.025f, 0f), new Vector3(0.95f, 0.03f, 1.9f));
            p.Box(White, new Vector3(i * 1.15f, 0.08f, -0.72f), new Vector3(0.5f, 0.09f, 0.3f));
        }
        p.Box(Blue, new Vector3(1.15f, 0.07f, 0.35f), new Vector3(0.8f, 0.07f, 0.9f), Quaternion.Euler(0f, 8f, 0f));
        return p.Make("Mats_" + colour, on, at, yaw, false);
    }

    public static GameObject Jugs(Transform on, Vector3 at, float yaw)
    {
        var p = new QuakeProps().Box(Wood, new Vector3(0f, 0.2f, 0f), new Vector3(1.5f, 0.05f, 0.45f)).Box(Wood, new Vector3(-0.6f, 0.09f, 0f), new Vector3(0.08f, 0.18f, 0.4f)).Box(Wood, new Vector3(0.6f, 0.09f, 0f), new Vector3(0.08f, 0.18f, 0.4f));
        for (int i = 0; i < 4; i++) p.Round(Water, new Vector3(-0.54f + i * 0.36f, 0.225f, 0f), 0.14f, 0.14f, 0.34f).Round(Water, new Vector3(-0.54f + i * 0.36f, 0.565f, 0f), 0.14f, 0.03f, 0.1f).Round(Blue, new Vector3(-0.54f + i * 0.36f, 0.66f, 0f), 0.035f, 0.035f, 0.05f, 6);
        return p.Make("Water jugs", on, at, yaw, true);
    }

    /// <summary>A painted board on two legs, with its words on the side that faces +Z.</summary>
    public static GameObject Sign(Transform on, Vector3 at, float yaw, string words, int colour, float w = 2.6f)
    {
        var p = new QuakeProps().Box(Wood, new Vector3(-w * 0.42f, 0.9f, -0.04f), new Vector3(0.07f, 1.8f, 0.07f)).Box(Wood, new Vector3(w * 0.42f, 0.9f, -0.04f), new Vector3(0.07f, 1.8f, 0.07f));
        p.Box(colour, new Vector3(0f, 1.55f, 0f), new Vector3(w, 0.72f, 0.04f)).Box(White, new Vector3(0f, 1.55f, 0.022f), new Vector3(w - 0.12f, 0.6f, 0.01f));
        var go = p.Make("Sign " + words.Split(' ')[0], on, at, yaw, false);      // not solid: with the house beside it, it held vehicles fast
        var text = new GameObject("Words", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        text.transform.SetParent(go.transform, false);
        // Text is read from behind its own forward, so it is turned about to face out of the board.
        text.transform.localPosition = new Vector3(0f, 1.55f, 0.035f);
        text.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        text.rectTransform.sizeDelta = new Vector2(w - 0.25f, 0.56f);
        text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/LilitaOne SDF.asset");
        text.text = words;
        text.color = Hex("2F3336");
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.5f;
        text.fontSizeMax = 4f;
        return go;
    }

    /// <summary>What a family brought out with them: bags, a pot, a basin, one slipper.</summary>
    public static GameObject Belongings(Transform on, Vector3 at, float yaw)
    {
        var p = new QuakeProps().Box(Navy, new Vector3(-0.35f, 0.2f, 0f), new Vector3(0.55f, 0.4f, 0.35f)).Box(Red, new Vector3(0.15f, 0.15f, 0.12f), new Vector3(0.4f, 0.3f, 0.3f), Quaternion.Euler(0f, 30f, 0f));
        p.Round(Water, new Vector3(0.6f, 0f, -0.1f), 0.18f, 0.21f, 0.2f).Round(Blue, new Vector3(0.25f, 0f, -0.45f), 0.2f, 0.3f, 0.14f, 10);
        p.Box(Orange, new Vector3(0.75f, 0.015f, 0.4f), new Vector3(0.1f, 0.025f, 0.25f), Quaternion.Euler(0f, 40f, 0f));
        return p.Make("Belongings", on, at, yaw, false);
    }

    /// <summary>Clay pots, tins and packets thrown out of the shop.</summary>
    public static GameObject Spilled(Transform on, Vector3 at, float yaw)
    {
        var random = new System.Random(11);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var p = new QuakeProps().Round(Clay, new Vector3(-0.8f, 0f, 0.2f), 0.14f, 0.2f, 0.24f).Round(Clay, new Vector3(-0.45f, 0f, 0.6f), 0.12f, 0.17f, 0.2f);
        for (int i = 0; i < 14; i++)
        {
            float s = R(0.08f, 0.17f);
            p.Box(new[] { Red, Cream, Blue, Green, Orange, White }[i % 6], new Vector3(R(-1.2f, 1.3f), s * 0.35f, R(-0.5f, 1f)), new Vector3(s * 1.3f, s * 0.7f, s), Quaternion.Euler(0f, R(0f, 180f), 0f));
        }
        p.Box(Orange, new Vector3(1.4f, 0.015f, 0.9f), new Vector3(0.1f, 0.025f, 0.25f), Quaternion.Euler(0f, 70f, 0f));
        return p.Make("Spilled goods", on, at, yaw, false);
    }

    /// <summary>A slab of the road pushed up at one edge: low enough to walk and drive over.</summary>
    public static GameObject LiftedSlab(Transform on, Vector3 at, float yaw)
        => new QuakeProps().Box(Concrete, new Vector3(0f, 0.02f, 0f), new Vector3(2.6f, 0.14f, 2f), Quaternion.Euler(3.2f, 0f, 1.5f)).Box(Dust, new Vector3(0.3f, 0.01f, 1.25f), new Vector3(2.1f, 0.08f, 0.5f), Quaternion.Euler(-4f, 6f, 0f)).Make("Lifted slab", on, at, yaw, true);

    /// <summary>
    /// A split the shock left across the road: a dark gap that widens and closes again between pale broken edges, with a branch.
    /// Every corner lies on the road as it is there, so it follows a slope. Paint only: nothing to trip or drive over.
    /// </summary>
    public static GameObject Fissure(Transform on, int number, float length)
    {
        var r = new System.Random(number * 7919);
        float Any(float a, float b) => a + (float)r.NextDouble() * (b - a);
        var p = new QuakeProps();
        Vector3 Down(float x, float z)
        {
            Vector3 w = on.TransformPoint(new Vector3(x, 0f, z));
            if (Physics.Raycast(w + Vector3.up * 0.8f, Vector3.down, out var hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) w = hit.point;
            return on.InverseTransformPoint(w + Vector3.up * 0.022f);        // above the painted lines
        }
        void Split(float x, float z, float lean, float far, float widest)
        {
            int steps = Mathf.CeilToInt(far / 0.42f);
            Vector3[] last = null;
            for (int i = 0; i <= steps; i++)
            {
                float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01((i + 0.15f) / (steps + 0.3f)));
                float half = widest * open * Any(0.55f, 1f), chip = 0.02f + 0.09f * open;
                var row = new[] { Down(x - half - chip * Any(0.5f, 1.4f), z), Down(x - half, z), Down(x + half, z), Down(x + half + chip * Any(0.5f, 1.4f), z) };
                if (last != null)
                    for (int k = 0; k < 3; k++) p.Face(k == 1 ? Black : Concrete, last[k], row[k], row[k + 1], last[k + 1]);
                last = row;
                z += 0.42f;
                x += lean * 0.42f + Any(-0.24f, 0.24f);
            }
        }
        Split(0f, -length * 0.5f, Any(-0.35f, 0.35f), length, 0.19f);
        Split(Any(-0.2f, 0.2f), -length * 0.1f, r.Next(2) == 0 ? 0.95f : -0.95f, length * 0.35f, 0.1f);
        var made = p.Make("Fissure " + number, on, Vector3.zero, 0f, false);
        made.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lod = made.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.05f, made.GetComponents<Renderer>()) });
        lod.RecalculateBounds();
        return made;
    }

    /// <summary>
    /// A small room of plastered blocks under a lean-to roof, its doorway open to the street and its back to the houses. The
    /// middle of the doorway is at the origin.
    /// </summary>
    public static GameObject Room(Transform on, float width, bool kitchen)
    {
        const float deep = 2.8f, thick = 0.14f, door = 1.2f, high = 2.4f;
        float side = (width - door) * 0.5f, wing = (width + door) * 0.25f;
        int wall = kitchen ? Cream : Dust;
        var p = new QuakeProps()
            .Box(wall, new Vector3(-wing, high * 0.5f, -thick * 0.5f), new Vector3(side, high, thick)).Box(wall, new Vector3(wing, high * 0.5f, -thick * 0.5f), new Vector3(side, high, thick))
            .Box(wall, new Vector3(0f, high - 0.15f, -thick * 0.5f), new Vector3(door, 0.3f, thick))
            .Box(wall, new Vector3(-width * 0.5f + thick * 0.5f, high * 0.5f, -deep * 0.5f), new Vector3(thick, high, deep)).Box(wall, new Vector3(width * 0.5f - thick * 0.5f, high * 0.5f, -deep * 0.5f), new Vector3(thick, high, deep))
            .Box(wall, new Vector3(0f, high * 0.5f, -deep + thick * 0.5f), new Vector3(width, high, thick))
            .Box(Concrete, new Vector3(0f, 0.02f, -deep * 0.5f), new Vector3(width, 0.06f, deep))
            // Frame, and the roof: sheets sloping to the back, over the door by a hand's breadth.
            .Box(Wood, new Vector3(-door * 0.5f, 1.05f, 0.02f), new Vector3(0.09f, 2.1f, 0.12f)).Box(Wood, new Vector3(door * 0.5f, 1.05f, 0.02f), new Vector3(0.09f, 2.1f, 0.12f)).Box(Wood, new Vector3(0f, 2.12f, 0.02f), new Vector3(door + 0.18f, 0.09f, 0.12f))
            .Box(kitchen ? Red : Navy, new Vector3(0f, high + 0.1f, -deep * 0.5f + 0.2f), new Vector3(width + 0.4f, 0.05f, deep + 0.9f), Quaternion.Euler(-4f, 0f, 0f))
            // The crack the shock left, from the corner of the door up.
            .Box(Dark, new Vector3(wing - 0.25f, 1.95f, 0.004f), new Vector3(0.03f, 0.75f, 0.012f), Quaternion.Euler(0f, 0f, 34f)).Box(Dark, new Vector3(wing + 0.1f, 1.45f, 0.004f), new Vector3(0.025f, 0.5f, 0.012f), Quaternion.Euler(0f, 0f, -22f));
        // Sooty inside, so the flames in the door stand out.
        if (kitchen) p.Box(Dark, new Vector3(0f, high * 0.5f, -deep + thick + 0.01f), new Vector3(width - thick * 2f, high, 0.02f)).Box(Dark, new Vector3(-width * 0.5f + thick + 0.01f, high * 0.5f, -deep * 0.5f), new Vector3(0.02f, high, deep - thick * 2f)).Box(Dark, new Vector3(width * 0.5f - thick - 0.01f, high * 0.5f, -deep * 0.5f), new Vector3(0.02f, high, deep - thick * 2f));
        if (kitchen) p.Box(Dark, new Vector3(-width * 0.5f + 0.45f, 0.4f, -deep + 0.6f), new Vector3(0.6f, 0.8f, 0.9f)).Round(Water, new Vector3(-width * 0.5f + 0.45f, 0.8f, -deep + 0.6f), 0.16f, 0.18f, 0.18f);
        else p.Box(Wood, new Vector3(-door * 0.5f - 0.02f, 1.02f, -0.62f), new Vector3(0.05f, 2f, 1.05f));          // the door, swung in
        return p.Make(kitchen ? "Kitchen" : "Room", on, Vector3.zero, 0f, true);
    }

    // ------------------------------------------------------------------ the fire's street (FireStreet)

    /// <summary>A flat round thing facing along an axis: a wheel, a fan's head, a coil of hose. An even number of sides.</summary>
    public QuakeProps Disc(int colour, Vector3 centre, Vector3 axis, float radius, float thick, int sides = 8)
    {
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(u, axis), h = axis * (thick * 0.5f);
        Vector3 P(int i) { float a = i * Mathf.PI * 2f / sides; return centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius; }
        for (int i = 0; i < sides; i++) Face(colour, P(i) - h, P(i) + h, P(i + 1) + h, P(i + 1) - h);
        for (int i = 0; i < sides; i += 2)
        {
            Face(colour, centre + h, P(i + 2) + h, P(i + 1) + h, P(i) + h);
            Face(colour, centre - h, P(i) - h, P(i + 1) - h, P(i + 2) - h);
        }
        return this;
    }

    QuakeProps Fan(Vector3 at) =>
        Round(Water, at, 0.17f, 0.15f, 0.04f).Box(Water, at + Vector3.up * 0.4f, new Vector3(0.035f, 0.75f, 0.035f))
            .Disc(Water, at + new Vector3(0f, 0.86f, 0.03f), Vector3.forward, 0.2f, 0.08f, 10).Disc(Navy, at + new Vector3(0f, 0.86f, 0.08f), Vector3.forward, 0.06f, 0.04f, 6);

    QuakeProps RiceCooker(Vector3 at) =>
        Round(White, at, 0.15f, 0.16f, 0.2f).Round(Water, at + Vector3.up * 0.2f, 0.16f, 0.07f, 0.05f).Box(Black, at + Vector3.up * 0.27f, new Vector3(0.06f, 0.04f, 0.04f));

    /// <summary>A framed picture leaning back: only the shape of a head and shoulders, nobody's face.</summary>
    QuakeProps Picture(Vector3 foot, float yaw)
    {
        var turn = Quaternion.Euler(-14f, yaw, 0f);
        Vector3 At(float y, float z) => foot + turn * new Vector3(0f, y, z);
        return Box(Wood, At(0.27f, 0f), new Vector3(0.44f, 0.54f, 0.03f), turn).Box(Cream, At(0.27f, 0.016f), new Vector3(0.35f, 0.45f, 0.01f), turn)
            .Box(Mud, At(0.33f, 0.022f), new Vector3(0.11f, 0.14f, 0.01f), turn).Box(Mud, At(0.16f, 0.022f), new Vector3(0.24f, 0.16f, 0.01f), turn);
    }

    /// <summary>What a household carried out of the fire, heaped against a wall that is at its back: a television and a mattress stood on its edge, or the mattress rolled and a bundle.</summary>
    public static GameObject Saved(Transform on, bool television)
    {
        var p = new QuakeProps().Fan(new Vector3(0.25f, 0f, 0.1f)).RiceCooker(new Vector3(0.62f, 0f, 0.2f)).Picture(new Vector3(0.85f, 0f, -0.05f), -12f);
        if (television)
        {
            var lean = Quaternion.Euler(-7f, 0f, 0f);
            p.Box(Cream, new Vector3(0.1f, 0.48f, -0.3f), new Vector3(1.85f, 0.95f, 0.15f), lean);
            foreach (float x in new[] { -0.5f, 0.1f, 0.7f }) p.Box(Blue, new Vector3(x, 0.48f, -0.3f), new Vector3(0.12f, 0.96f, 0.16f), lean);
            p.Box(Wood, new Vector3(-0.55f, 0.21f, 0.05f), new Vector3(0.75f, 0.42f, 0.42f)).Box(Dark, new Vector3(-0.55f, 0.44f, 0.05f), new Vector3(0.3f, 0.04f, 0.2f))
             .Box(Black, new Vector3(-0.55f, 0.69f, 0.05f), new Vector3(0.74f, 0.46f, 0.07f)).Box(Navy, new Vector3(-0.55f, 0.69f, 0.088f), new Vector3(0.67f, 0.39f, 0.01f));
        }
        else
        {
            p.Disc(Cream, new Vector3(-0.35f, 0.25f, -0.12f), Vector3.right, 0.25f, 1f, 10);
            foreach (float x in new[] { -0.65f, -0.05f }) p.Disc(Red, new Vector3(x, 0.25f, -0.12f), Vector3.right, 0.258f, 0.05f, 10);
            p.Round(Navy, new Vector3(-0.65f, 0f, 0.3f), 0.2f, 0.07f, 0.36f, 7).Round(Green, new Vector3(-0.15f, 0f, 0.32f), 0.16f, 0.24f, 0.13f);
        }
        return p.Make(television ? "Saved things and television" : "Saved things and bundle", on, Vector3.zero, 0f, false);
    }

    /// <summary>A plastic drum of water with a dipper on its rim.</summary>
    public static GameObject Drum(Transform on) =>
        new QuakeProps().Round(Blue, Vector3.zero, 0.29f, 0.29f, 0.86f, 10).Round(Navy, new Vector3(0f, 0.3f, 0f), 0.3f, 0.3f, 0.04f, 10).Round(Water, new Vector3(0f, 0.86f, 0f), 0.25f, 0.25f, 0.006f)
            .Round(Red, new Vector3(0.12f, 0.866f, 0.08f), 0.06f, 0.08f, 0.1f, 6).Make("Water drum", on, Vector3.zero, 0f, true);

    /// <summary>Full pails, each at its own place: where the ground is under each is for the caller to say.</summary>
    public static GameObject Buckets(Transform on, string name, IEnumerable<Vector3> places)
    {
        var p = new QuakeProps();
        int n = 0;
        foreach (var at in places) p.Round(new[] { Blue, Green, Cream, Red }[n++ % 4], at, 0.11f, 0.15f, 0.27f).Round(Water, at + Vector3.up * 0.27f, 0.13f, 0.13f, 0.004f, 6);
        return p.Make(name, on, Vector3.zero, 0f, false);
    }

    /// <summary>A bamboo ladder, its foot at the origin and its top leaning to the back.</summary>
    public static GameObject Ladder(Transform on, float length, float lean)
    {
        var p = new QuakeProps();
        var turn = Quaternion.Euler(-lean, 0f, 0f);
        foreach (float x in new[] { -0.21f, 0.21f }) p.Box(Straw, turn * new Vector3(x, length * 0.5f, 0f), new Vector3(0.05f, length, 0.05f), turn);
        for (float y = 0.3f; y < length - 0.1f; y += 0.34f) p.Box(Wood, turn * new Vector3(0f, y, 0.01f), new Vector3(0.44f, 0.035f, 0.035f), turn);
        return p.Make("Ladder", on, Vector3.zero, 0f, false);
    }

    /// <summary>A motorbike and its sidecar under one roof, 1.45 m wide, facing +Z.</summary>
    public static GameObject Tricycle(Transform on, int body, int trim)
    {
        const float bike = -0.42f;
        var p = new QuakeProps()
            .Box(Dark, new Vector3(bike, 0.55f, -0.05f), new Vector3(0.16f, 0.22f, 1.1f)).Box(body, new Vector3(bike, 0.75f, 0.22f), new Vector3(0.24f, 0.2f, 0.42f)).Box(Black, new Vector3(bike, 0.8f, -0.36f), new Vector3(0.26f, 0.1f, 0.7f))
            .Box(Water, new Vector3(bike, 0.62f, 0.68f), new Vector3(0.08f, 0.75f, 0.08f), Quaternion.Euler(-20f, 0f, 0f)).Box(Dark, new Vector3(bike, 1f, 0.52f), new Vector3(0.56f, 0.04f, 0.04f)).Box(Cream, new Vector3(bike, 0.87f, 0.63f), new Vector3(0.17f, 0.17f, 0.1f))
            // The sidecar: open at the side the passengers get in from, which is the front corner.
            .Box(body, new Vector3(0.28f, 0.4f, -0.1f), new Vector3(0.82f, 0.1f, 1.35f)).Box(body, new Vector3(0.28f, 0.68f, 0.55f), new Vector3(0.82f, 0.5f, 0.06f)).Box(trim, new Vector3(0.28f, 0.7f, 0.585f), new Vector3(0.62f, 0.16f, 0.02f))
            .Box(body, new Vector3(0.67f, 0.65f, -0.42f), new Vector3(0.05f, 0.42f, 0.7f)).Box(body, new Vector3(0.28f, 0.82f, -0.75f), new Vector3(0.82f, 0.78f, 0.05f)).Box(Black, new Vector3(0.26f, 0.58f, -0.5f), new Vector3(0.74f, 0.14f, 0.42f))
            .Box(trim, new Vector3(0f, 1.56f, -0.1f), new Vector3(1.42f, 0.05f, 1.6f));
        foreach (var (x, z) in new[] { (0.66f, 0.55f), (-0.1f, 0.55f), (0.66f, -0.75f), (-0.1f, -0.75f) }) p.Box(Water, new Vector3(x, 1.15f, z), new Vector3(0.04f, 0.8f, 0.04f));
        p.Disc(Black, new Vector3(bike, 0.28f, 0.8f), Vector3.right, 0.28f, 0.09f, 10).Disc(Black, new Vector3(bike, 0.28f, -0.72f), Vector3.right, 0.28f, 0.09f, 10).Disc(Black, new Vector3(0.6f, 0.24f, -0.12f), Vector3.right, 0.24f, 0.09f, 10);
        return p.Make("Tricycle_" + body, on, Vector3.zero, 0f, true);
    }

    /// <summary>A vendor's cart under a striped canopy, its goods to the street.</summary>
    public static GameObject Stall(Transform on, int stripe)
    {
        var p = new QuakeProps().Box(Wood, new Vector3(0f, 0.55f, 0f), new Vector3(1.55f, 0.5f, 0.66f)).Box(Cream, new Vector3(0f, 0.82f, 0f), new Vector3(1.65f, 0.05f, 0.76f));
        foreach (float x in new[] { -0.55f, 0.55f }) p.Disc(Dark, new Vector3(x, 0.24f, 0.33f), Vector3.forward, 0.24f, 0.06f);
        foreach (float x in new[] { -0.76f, 0.76f }) foreach (float z in new[] { -0.32f, 0.32f }) p.Box(Wood, new Vector3(x, 1.4f, z), new Vector3(0.05f, 1.15f, 0.05f)).Box(Wood, new Vector3(x, 0.16f, z), new Vector3(0.05f, 0.32f, 0.05f));
        for (int i = 0; i < 4; i++) p.Box(i % 2 == 0 ? stripe : White, new Vector3((i - 1.5f) * 0.45f, 2f, 0f), new Vector3(0.45f, 0.04f, 0.8f), Quaternion.Euler(7f, 0f, 0f));
        int n = 0;
        foreach (float x in new[] { -0.52f, 0f, 0.52f })
        {
            int goods = new[] { Green, Straw, Red }[n++];
            p.Box(Dust, new Vector3(x, 0.88f, 0.05f), new Vector3(0.46f, 0.08f, 0.5f)).Box(goods, new Vector3(x - 0.06f, 0.95f, 0.1f), new Vector3(0.26f, 0.12f, 0.24f), Quaternion.Euler(0f, 25f, 0f)).Box(goods, new Vector3(x + 0.09f, 0.94f, -0.06f), new Vector3(0.2f, 0.1f, 0.2f), Quaternion.Euler(0f, -20f, 0f));
        }
        return p.Make("Stall_" + stripe, on, Vector3.zero, 0f, true);
    }

    /// <summary>
    /// The fire station's one bay, open to the street and empty, for the truck is out: hose, lockers, boots and helmets inside. The
    /// middle of its front is at the origin; its thick sides swallow the ends of the street's walls. The board is a <see cref="Sign"/>.
    /// </summary>
    public static GameObject StationBay(Transform on)
    {
        const float front = 0.3f, deep = 5.7f, middle = front - deep * 0.5f;
        var p = new QuakeProps().Box(Concrete, new Vector3(0f, -0.17f, middle), new Vector3(3.9f, 0.4f, deep)).Box(Dust, new Vector3(0f, 1.75f, front - deep + 0.1f), new Vector3(2.9f, 4.3f, 0.2f))
            .Box(Red, new Vector3(0f, 3.45f, front - 0.25f), new Vector3(2.9f, 0.9f, 0.5f)).Box(Concrete, new Vector3(0f, 3.97f, middle), new Vector3(4.1f, 0.14f, deep + 0.2f)).Box(Water, new Vector3(0f, 2.9f, front - 0.3f), new Vector3(2.9f, 0.22f, 0.3f));
        foreach (float side in new[] { -1f, 1f }) p.Box(Cream, new Vector3(side * 1.7f, 1.75f, middle), new Vector3(0.5f, 4.3f, deep)).Box(Red, new Vector3(side * 1.7f, 0.5f, front + 0.01f), new Vector3(0.52f, 1f, 0.04f));
        foreach (float x in new[] { -1.1f, -0.52f }) p.Box(Navy, new Vector3(x, 0.95f, -4.95f), new Vector3(0.55f, 1.8f, 0.45f));
        p.Box(Wood, new Vector3(0.75f, 0.45f, -4.85f), new Vector3(1.1f, 0.06f, 0.4f)).Box(Dark, new Vector3(0.75f, 0.23f, -4.85f), new Vector3(0.9f, 0.4f, 0.08f));
        for (int i = 0; i < 3; i++)
        {
            float z = -1.6f - i * 0.75f;
            p.Box(Black, new Vector3(-1.28f, 0.2f, z), new Vector3(0.28f, 0.32f, 0.26f)).Round(Red, new Vector3(-1.33f, 1.55f, z), 0.15f, 0.06f, 0.14f, 6);
        }
        foreach (float z in new[] { -1.6f, -2.5f }) p.Disc(Cream, new Vector3(1.4f, 1.4f, z), Vector3.right, 0.32f, 0.12f, 10).Disc(Dark, new Vector3(1.37f, 1.4f, z), Vector3.right, 0.1f, 0.12f, 6);
        return p.Make("Fire station bay", on, Vector3.zero, 0f, true);
    }
}
