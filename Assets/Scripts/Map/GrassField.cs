using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The plants without anything solid that cover a map's open ground, stored as a list (where, which way, which mesh and
/// colour) and drawn with GPU instancing: only what is near the camera and in its view, one draw call per plant and version
/// however many there are, so tens of thousands of plants cost a few dozen draw calls. Plants with a middle and a far version
/// change to it as they get further away. No colliders: the boat goes over the plants, which bend down under it (BayanihanHull.hlsl).
/// Filled by GreeneryBuilder (the map's greenery) and FoliageBuilder (the first low grass, which the greenery replaces).
/// </summary>
[ExecuteAlways]
public class GrassField : MonoBehaviour
{
    [Tooltip("The plants' meshes, world-sized: the version seen near.")]
    public Mesh[] patches;
    [Tooltip("The lighter versions, one for each of the above. Empty = the near one everywhere.")]
    public Mesh[] middle, far;
    [Tooltip("The colours a patch may be drawn in (one material each, instancing on).")]
    public Material[] materials;
    [Tooltip("Each plant: x, z (world metres), yaw (degrees), and mesh * number of materials + material in w.")]
    public List<Vector4> instances = new List<Vector4>();
    [Tooltip("World height of the plants' base (the map's ground).")]
    public float groundY = -1f;
    [Tooltip("Where the ground is not flat: each plant's height above groundY, one per instance. Empty = all on groundY.")]
    public List<float> heights = new List<float>();
    [Tooltip("How big each plant is drawn, one per instance. Empty = all as made.")]
    public List<float> sizes = new List<float>();
    [Tooltip("Plants further than this from the camera are not drawn.")]
    public float drawDistance = 170f;
    [Tooltip("The same for each mesh on its own (small plants go sooner). Empty = drawDistance for all.")]
    public float[] reach;
    [Tooltip("Metres from the camera at which the middle and the far versions take over.")]
    public float middleFrom = 24f, farFrom = 62f;

    const float Tile = 16f;
    const int MostPerCall = 1023, Versions = 3;

    sealed class Bucket
    {
        public Bounds bounds;
        public readonly Dictionary<int, List<Matrix4x4>> byKind = new Dictionary<int, List<Matrix4x4>>();
        public readonly Dictionary<int, List<float>> order = new Dictionary<int, List<float>>();
    }

    sealed class Batch { public Matrix4x4[] at = new Matrix4x4[64]; public int count; public Bounds bounds; }

    readonly Dictionary<Vector2Int, Bucket> tiles = new Dictionary<Vector2Int, Bucket>();
    readonly Plane[] planes = new Plane[6];
    Batch[] batches = new Batch[0];
    int built = -1;

    public int Count => instances.Count;

    void OnEnable() => built = -1;

    void Build()
    {
        tiles.Clear();
        int kinds = Mathf.Max(1, (patches?.Length ?? 0) * Mathf.Max(1, materials?.Length ?? 0));
        batches = new Batch[kinds * Versions];
        for (int i = 0; i < batches.Length; i++) batches[i] = new Batch();
        bool sloped = heights != null && heights.Count == instances.Count, sized = sizes != null && sizes.Count == instances.Count;
        var random = new System.Random(instances.Count);
        for (int i = 0; i < instances.Count; i++)
        {
            var v = instances[i];
            var at = new Vector3(v.x, groundY + (sloped ? heights[i] : 0f), v.y);
            var key = new Vector2Int(Mathf.FloorToInt(v.x / Tile), Mathf.FloorToInt(v.y / Tile));
            var room = new Bounds(at + Vector3.up * 1.5f, new Vector3(4.5f, 5f, 4.5f));
            if (!tiles.TryGetValue(key, out var b)) tiles[key] = b = new Bucket { bounds = room };
            else b.bounds.Encapsulate(room);
            int kind = Mathf.Clamp((int)v.w, 0, kinds - 1);
            if (!b.byKind.TryGetValue(kind, out var list)) { b.byKind[kind] = list = new List<Matrix4x4>(); b.order[kind] = new List<float>(); }
            // Each plant draws a lot once. The GRAPHICS setting leaves out those above its share, so what is left is spread
            // evenly and always the same; the list is in that order.
            float lot = (float)random.NextDouble();
            int place = b.order[kind].BinarySearch(lot);
            if (place < 0) place = ~place;
            b.order[kind].Insert(place, lot);
            list.Insert(place, Matrix4x4.TRS(at, Quaternion.Euler(0f, v.z, 0f), Vector3.one * (sized ? sizes[i] : 1f)));
        }
        built = instances.Count;
    }

    static int DrawnOf(List<float> order)
    {
        if (InstancedFoliage.DensityScale >= 1f) return order.Count;
        int n = order.BinarySearch(InstancedFoliage.DensityScale);
        return n < 0 ? ~n : n;
    }

    Mesh Version(int patch, int version)
    {
        var set = version == 0 ? patches : version == 1 ? middle : far;
        return set != null && patch < set.Length && set[patch] != null ? set[patch] : patches[patch];
    }

    void Update()
    {
        if (patches == null || patches.Length == 0 || materials == null || materials.Length == 0) return;
        if (built != instances.Count) Build();
        var cam = Camera.main;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null) cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
        if (cam == null) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 eye = cam.transform.position;
        float scale = InstancedFoliage.DistanceScale * InstancedFoliage.QualityScale;
        int mats = materials.Length;
        bool versions = middle != null && middle.Length > 0;

        foreach (var batch in batches) batch.count = 0;
        foreach (var t in tiles.Values)
        {
            Vector3 c = t.bounds.center;
            float away = new Vector2(c.x - eye.x, c.z - eye.z).magnitude;
            if (away > drawDistance * scale + Tile || !GeometryUtility.TestPlanesAABB(planes, t.bounds)) continue;
            float near = Mathf.Max(0f, away - Tile * 0.5f);
            int version = !versions || near < middleFrom * scale ? 0 : near < farFrom * scale ? 1 : 2;
            foreach (var kv in t.byKind)
            {
                int patch = kv.Key / mats % patches.Length, drawn = DrawnOf(t.order[kv.Key]);
                if (drawn == 0 || reach != null && patch < reach.Length && near > reach[patch] * scale) continue;
                var batch = batches[kv.Key * Versions + version];
                if (batch.count == 0) batch.bounds = t.bounds; else batch.bounds.Encapsulate(t.bounds);
                if (batch.at.Length < batch.count + drawn) System.Array.Resize(ref batch.at, Mathf.NextPowerOfTwo(batch.count + drawn));
                kv.Value.CopyTo(0, batch.at, batch.count, drawn);
                batch.count += drawn;
            }
        }
        for (int i = 0; i < batches.Length; i++)
        {
            if (batches[i].count == 0) continue;
            int kind = i / Versions;
            var rp = new RenderParams(materials[kind % mats]) { matProps = InstancedFoliage.Loose, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = batches[i].bounds };
            var mesh = Version(kind / mats % patches.Length, i % Versions);
            for (int from = 0; from < batches[i].count; from += MostPerCall)
                Graphics.RenderMeshInstanced(rp, mesh, 0, batches[i].at, Mathf.Min(MostPerCall, batches[i].count - from), from);
        }
    }

    /// <summary>Is there a plant whose middle is within <paramref name="radius"/> metres (world) of this point?</summary>
    public bool AnyWithin(Vector2 world, float radius)
    {
        float r2 = radius * radius;
        foreach (var v in instances) if ((new Vector2(v.x, v.y) - world).sqrMagnitude <= r2) return true;
        return false;
    }
}
