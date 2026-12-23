using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The undergrowth of a map - tall grass, low plants, bushes, vines, bananas: everything that grows but has nothing solid -
/// drawn with GPU instancing instead of a GameObject each. The scene keeps one short line per plant (which species, where,
/// turned and leaning how, how big) rather than a prefab instance, and only the plants near the camera and in its view are
/// drawn. Filled by FoliageBuilder; trees, with their trunks, stay ordinary objects.
/// </summary>
[ExecuteAlways]
public class InstancedFoliage : MonoBehaviour
{
    [Serializable]
    public struct Plant
    {
        public int species;
        public Vector3 position;      // world
        public Vector3 euler;         // lean x, yaw, lean z
        public float scale;
    }

    [Serializable]
    public class Species
    {
        public string name;
        public GameObject prefab;
        [Tooltip("World metres beyond which it is not drawn.")]
        public float drawDistance = 120f;
        public bool shadows;
    }

    public List<Species> species = new List<Species>();
    public List<Plant> plants = new List<Plant>();

    const float Tile = 32f;

    /// <summary>One drawn part of a species: a mesh's submesh, its material, and where it sits in the prefab.</summary>
    struct Part { public Mesh mesh; public int submesh; public Material material; public Matrix4x4 local; public bool shadows; }

    sealed class Bucket
    {
        public Bounds bounds;
        public float reach;
        public readonly Dictionary<int, List<Matrix4x4>> byPart = new Dictionary<int, List<Matrix4x4>>();
    }

    readonly List<Part> parts = new List<Part>();
    readonly Dictionary<Vector2Int, Bucket> tiles = new Dictionary<Vector2Int, Bucket>();
    readonly Plane[] planes = new Plane[6];
    int built = -1;

    /// <summary>What one part draws this frame: its plants from every tile in view, in one go.</summary>
    sealed class Batch { public Matrix4x4[] at = new Matrix4x4[256]; public int count; public Bounds bounds; }

    const int MostPerCall = 1023;
    readonly List<Batch> batches = new List<Batch>();
    readonly List<(float distance, Bucket tile)> inView = new List<(float, Bucket)>();

    public int Count => plants.Count;

    /// <summary>
    /// Multiplies every plant and grass draw distance (here and in <see cref="GrassField"/>). 1 in play; the cinematics
    /// lower it (they show less of the map at once) and bring it back to 1 before handing over.
    /// </summary>
    public static float DistanceScale = 1f;

    /// <summary>
    /// Multiplies every plant and grass draw distance as well, from the GRAPHICS setting (<see cref="GameplayQuality"/>);
    /// kept apart from <see cref="DistanceScale"/> so a cinematic putting that back to 1 does not undo the setting.
    /// </summary>
    public static float QualityScale = 1f;

    /// <summary>
    /// The share of plants and grass tufts drawn (0..1), from the GRAPHICS setting. Each tile's list is shuffled once, so
    /// drawing the first part of it thins the whole tile evenly.
    /// </summary>
    public static float DensityScale = 1f;

    static MaterialPropertyBlock loose;
    /// <summary>Tells the plant shader that these have nothing solid and lie down under the boat; trees do not get it.</summary>
    public static MaterialPropertyBlock Loose
    {
        get
        {
            if (loose == null) { loose = new MaterialPropertyBlock(); loose.SetFloat("_BayanihanLoose", 1f); }
            return loose;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetScale() { DistanceScale = 1f; QualityScale = 1f; DensityScale = 1f; }

    /// <summary>
    /// How many of a tile's <paramref name="count"/> instances of one kind to draw at the current density. Rounded, so a
    /// kind with only one or two in a tile can drop out of it entirely: each kind in a tile is a draw call of its own, and
    /// on Low the draw calls matter more than the plants.
    /// </summary>
    public static int DrawnOf(int count) => DensityScale >= 1f ? count : Mathf.Min(count, Mathf.RoundToInt(count * DensityScale));

    /// <summary>Shuffles a tile's instances the same way every time, so a thinned tile always keeps the same ones.</summary>
    public static void Shuffle(List<Matrix4x4> list, int seed)
    {
        var rng = new System.Random(seed);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    void OnEnable() => built = -1;

    void Build()
    {
        parts.Clear();
        tiles.Clear();
        var partsOf = new List<int>[species.Count];
        for (int s = 0; s < species.Count; s++)
        {
            partsOf[s] = new List<int>();
            var prefab = species[s].prefab;
            if (prefab == null) continue;
            var inverse = prefab.transform.worldToLocalMatrix;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                var mats = mr.sharedMaterials;
                for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
                {
                    if (mats[sub] == null) continue;
                    partsOf[s].Add(parts.Count);
                    parts.Add(new Part { mesh = mf.sharedMesh, submesh = sub, material = mats[sub], local = inverse * mf.transform.localToWorldMatrix, shadows = species[s].shadows });
                }
            }
        }

        foreach (var p in plants)
        {
            if (p.species < 0 || p.species >= species.Count) continue;
            var key = new Vector2Int(Mathf.FloorToInt(p.position.x / Tile), Mathf.FloorToInt(p.position.z / Tile));
            if (!tiles.TryGetValue(key, out var b))
            {
                tiles[key] = b = new Bucket();
                b.bounds = new Bounds(new Vector3((key.x + 0.5f) * Tile, p.position.y + 3f, (key.y + 0.5f) * Tile), new Vector3(Tile + 12f, 14f, Tile + 12f));
            }
            b.reach = Mathf.Max(b.reach, species[p.species].drawDistance);
            var m = Matrix4x4.TRS(p.position, Quaternion.Euler(p.euler), Vector3.one * p.scale);
            foreach (int part in partsOf[p.species])
            {
                if (!b.byPart.TryGetValue(part, out var list)) b.byPart[part] = list = new List<Matrix4x4>();
                list.Add(m * parts[part].local);
            }
        }
        // Every part of a plant gets the same order (same seed and length), so thinning never leaves a trunk without its leaves.
        foreach (var kv in tiles)
            foreach (var list in kv.Value.byPart.Values) Shuffle(list, kv.Key.x * 73856093 ^ kv.Key.y * 19349663);
        built = plants.Count;
    }

    void Update()
    {
        if (plants.Count == 0) return;
        if (built != plants.Count) Build();
        var cam = Camera.main;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null) cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
        if (cam == null) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 eye = cam.transform.position;

        inView.Clear();
        foreach (var t in tiles.Values)
        {
            Vector3 c = t.bounds.center;
            float reach = t.reach * DistanceScale * QualityScale + Tile;
            float away = new Vector2(c.x - eye.x, c.z - eye.z).sqrMagnitude;
            if (away > reach * reach) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, t.bounds)) continue;
            inView.Add((away, t));
        }
        inView.Sort((a, b) => a.distance.CompareTo(b.distance));      // near ones first, so they hide what is behind them

        // A draw call per part and tile was half of the map's draw calls. Only what may cast a shadow still goes tile by
        // tile, so that each shadow cascade can leave out the tiles it does not see.
        while (batches.Count < parts.Count) batches.Add(new Batch());
        foreach (var batch in batches) batch.count = 0;
        var pipeline = UniversalRenderPipeline.asset;
        float shadowReach = (pipeline != null ? pipeline.shadowDistance : 0f) + Tile;
        foreach (var (_, t) in inView)
        {
            bool nearShadows = t.bounds.SqrDistance(eye) < shadowReach * shadowReach;
            foreach (var kv in t.byPart)
            {
                int drawn = DrawnOf(kv.Value.Count);
                if (drawn == 0) continue;
                var part = parts[kv.Key];
                if (part.shadows && nearShadows)
                {
                    var rp = new RenderParams(part.material) { matProps = Loose, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = t.bounds };
                    Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, kv.Value, drawn);
                    continue;
                }
                var batch = batches[kv.Key];
                if (batch.count == 0) batch.bounds = t.bounds; else batch.bounds.Encapsulate(t.bounds);
                if (batch.at.Length < batch.count + drawn) Array.Resize(ref batch.at, Mathf.NextPowerOfTwo(batch.count + drawn));
                kv.Value.CopyTo(0, batch.at, batch.count, drawn);
                batch.count += drawn;
            }
        }
        for (int i = 0; i < parts.Count; i++)
        {
            var rp = new RenderParams(parts[i].material) { matProps = Loose, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = batches[i].bounds };
            for (int from = 0; from < batches[i].count; from += MostPerCall)
                Graphics.RenderMeshInstanced(rp, parts[i].mesh, parts[i].submesh, batches[i].at, Mathf.Min(MostPerCall, batches[i].count - from), from);
        }
    }

    /// <summary>The plants within <paramref name="radius"/> metres (world, flat) of a point.</summary>
    public int CountWithin(Vector2 world, float radius)
    {
        float r2 = radius * radius;
        int n = 0;
        foreach (var p in plants) if ((new Vector2(p.position.x, p.position.z) - world).sqrMagnitude <= r2) n++;
        return n;
    }
}
