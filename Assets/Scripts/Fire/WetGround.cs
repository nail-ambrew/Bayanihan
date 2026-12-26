using UnityEngine;

/// <summary>
/// What the fire hose leaves behind: mist round the end of the jet, dark streaks that run down walls, and puddles on the road
/// that dry in two or three minutes. A fixed number of patches in one mesh, so one draw, and one more for the mist; the driest
/// patch gives way to a new one. Only in a fire mission: anywhere else both calls do nothing.
/// </summary>
public class WetGround : MonoBehaviour
{
    struct Patch
    {
        public Vector3 at, normal;
        public float wet, size, run, seed;
        public bool wall, stopped;
    }

    const float Dries = 150f, Widest = 1.5f, Longest = 2.6f, Lift = 0.015f;

    static WetGround instance;

    Patch[] patches;
    Mesh mesh;
    MeshRenderer drawn;
    Vector3[] points, normals;
    Vector4[] uvs;
    Color[] colours;
    ParticleSystem mist;
    Material soft;
    float drawAt;
    bool changed;

    static WetGround Instance
    {
        get
        {
            if (instance == null && FireAtmosphere.Instance != null) instance = new GameObject("Wet ground").AddComponent<WetGround>();
            return instance;
        }
    }

    /// <summary>How many patches are wet now.</summary>
    public static int Wet { get { int n = 0; if (instance != null) foreach (var p in instance.patches) if (p.wet > 0f) n++; return n; } }

    /// <summary>Water lands here. <paramref name="amount"/> is in seconds of it; a zero <paramref name="normal"/> = in mid-air, so only the ground below gets wet.</summary>
    public static void At(Vector3 point, Vector3 normal, float amount)
    {
        if (amount <= 0f || Instance == null || FireAtmosphere.Instance.wet == null) return;
        bool landed = normal.sqrMagnitude > 0.25f;
        if (landed && normal.y > -0.6f) instance.Soak(point, normal.normalized, amount);        // a ceiling only drips
        if (landed && normal.y > 0.6f) return;
        // What runs down a wall or falls out of the air lies on the ground below.
        if (Physics.Raycast(point + normal * 0.3f, Vector3.down, out var floor, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.6f && !Moves(floor.collider))
            instance.Soak(floor.point, floor.normal, amount * 0.6f);
    }

    /// <summary>Mist and drops round the end of a jet, for as long as this is called every frame. <paramref name="flying"/> is how fast the water goes there.</summary>
    public static void Mist(Vector3 at, Vector3 flying)
    {
        if (Instance == null) return;
        float share = GameplayQuality.Applied.foliageDensity;
        for (float owed = Mathf.Lerp(6f, 16f, share) * Time.deltaTime; Random.value < owed; owed -= 1f)
            instance.Spray(at - flying * Random.Range(0f, 0.22f), flying * 0.12f + Random.insideUnitSphere * 0.5f, Random.Range(0.5f, 1.1f), Random.Range(0.6f, 1.2f), 0.15f);
        for (float owed = Mathf.Lerp(6f, 40f, share) * Time.deltaTime; Random.value < owed; owed -= 1f)
            instance.Spray(at, Random.insideUnitSphere * 1.8f - flying * 0.06f + Vector3.up * 1.4f, Random.Range(0.04f, 0.09f), Random.Range(0.4f, 0.8f), 0.8f);
    }

    static bool Moves(Collider c) => c.attachedRigidbody != null || c is CharacterController || c is CapsuleCollider;

    void Awake()
    {
        float share = GameplayQuality.Applied.foliageDensity;
        patches = new Patch[Mathf.RoundToInt(Mathf.Lerp(14f, 56f, share))];
        points = new Vector3[patches.Length * 4];
        normals = new Vector3[points.Length];
        uvs = new Vector4[points.Length];
        colours = new Color[points.Length];
        var corners = new int[patches.Length * 6];
        for (int i = 0; i < patches.Length; i++)
        {
            int c = i * 6, v = i * 4;
            corners[c] = v; corners[c + 1] = v + 1; corners[c + 2] = v + 2;
            corners[c + 3] = v; corners[c + 4] = v + 2; corners[c + 5] = v + 3;
        }
        mesh = new Mesh { name = "Wet ground", hideFlags = HideFlags.HideAndDontSave };
        mesh.MarkDynamic();
        mesh.vertices = points;
        mesh.triangles = corners;
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = drawn = gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = FireAtmosphere.Instance.wet;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;

        soft = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        soft.renderQueue = 3007;
        mist = StormEffects.Make("Mist", transform, soft, Mathf.RoundToInt(Mathf.Lerp(20f, 90f, share)), Color.white, 1f, 1f, 1f, 1f);
        var shape = mist.shape;
        shape.enabled = false;
        var main = mist.main;
        main.startSpeed = 0f;
        main.gravityModifier = 0.35f;
        var fade = mist.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (soft != null) { Destroy(soft.mainTexture); Destroy(soft); }
    }

    void Spray(Vector3 at, Vector3 speed, float size, float lasts, float thick) => mist.Emit(new ParticleSystem.EmitParams
    { position = at, velocity = speed, startSize = size, startLifetime = lasts, startColor = new Color(0.90f, 0.94f, 0.96f, thick) }, 1);

    // ------------------------------------------------------------------ the patches

    void Soak(Vector3 point, Vector3 normal, float amount)
    {
        changed = true;
        bool wall = normal.y < 0.6f;
        int into = 0;
        for (int i = 0; i < patches.Length; i++)
        {
            ref var p = ref patches[i];
            if (p.wet < patches[into].wet) into = i;
            if (p.wet <= 0f || p.wall != wall || Vector3.Dot(p.normal, normal) < 0.9f) continue;
            Vector3 off = point - p.at;
            if (Mathf.Abs(Vector3.Dot(off, normal)) > 0.25f) continue;
            float across = wall ? Vector3.ProjectOnPlane(off, Vector3.up).magnitude : off.magnitude;
            if (across > p.size * 0.7f || wall && (off.y > 0.35f || off.y < -p.run)) continue;
            p.wet = Mathf.Min(1f, p.wet + amount * 0.7f);
            if (!wall) p.size = Mathf.Min(Widest, p.size + amount * 0.14f);
            else if (!p.stopped) Run(ref p, amount);
            return;
        }
        // Not on people or vehicles, and not on the air beside a wall.
        if (!Under(point, normal, out var on) || Moves(on)) return;
        var fresh = new Patch { at = point, normal = normal, wall = wall, wet = Mathf.Min(0.35f, 0.15f + amount), size = 0.6f, run = 0.7f, seed = Random.value };
        if (wall)
        {
            Vector3 side = Vector3.Cross(Vector3.up, normal).normalized * fresh.size;
            if (!Under(point + side, normal, out _) || !Under(point - side, normal, out _)) fresh.size = 0.25f;
        }
        patches[into] = fresh;
    }

    /// <summary>It runs further down, as far as there is a wall to run down.</summary>
    static void Run(ref Patch p, float amount)
    {
        float next = Mathf.Min(Longest, p.run + amount * 0.45f);
        if (Mathf.FloorToInt(next / 0.3f) != Mathf.FloorToInt(p.run / 0.3f) && !Under(p.at + Vector3.down * next, p.normal, out _)) { p.stopped = true; return; }
        p.run = next;
    }

    static bool Under(Vector3 at, Vector3 normal, out Collider what)
    {
        bool hit = Physics.Raycast(at + normal * 0.25f, -normal, out var h, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        what = h.collider;
        return hit;
    }

    void LateUpdate()
    {
        for (int i = 0; i < patches.Length; i++) patches[i].wet = Mathf.Max(0f, patches[i].wet - Time.deltaTime / Dries);
        // Drying is slow: only what is being wetted is drawn anew each frame.
        if (!changed && Time.time < drawAt) return;
        changed = false;
        drawAt = Time.time + 0.5f;
        // One that is gone folds up in a place that is wet, so that the bounds stay small.
        int some = System.Array.FindIndex(patches, p => p.wet > 0f);
        drawn.enabled = some >= 0;
        if (some < 0) return;
        for (int i = 0; i < patches.Length; i++) Draw(i, patches[some].at);
        mesh.vertices = points;
        mesh.normals = normals;
        mesh.colors = colours;
        mesh.SetUVs(0, uvs);
        mesh.RecalculateBounds();
    }

    void Draw(int i, Vector3 fold)
    {
        var p = patches[i];
        int v = i * 4;
        if (p.wet <= 0f)
        {
            for (int k = 0; k < 4; k++) points[v + k] = fold;
            return;
        }
        Vector3 across, up, middle = p.at + p.normal * Lift;
        float high = p.size;
        if (p.wall)
        {
            across = Vector3.Cross(Vector3.up, p.normal).normalized;
            up = Vector3.Cross(p.normal, across);
            high = (p.run + 0.35f) * 0.5f;
            middle += up * (0.35f - high);
        }
        else
        {
            across = Vector3.ProjectOnPlane(Quaternion.Euler(0f, p.seed * 360f, 0f) * Vector3.right, p.normal).normalized;
            up = Vector3.Cross(p.normal, across);
        }
        for (int k = 0; k < 4; k++)
        {
            float x = k < 2 ? -1f : 1f, y = k == 0 || k == 3 ? -1f : 1f;
            points[v + k] = middle + across * (x * p.size) + up * (y * high);
            normals[v + k] = p.normal;
            uvs[v + k] = new Vector4(x, y, p.size, high * 2f);
            colours[v + k] = new Color(p.wall ? 1f : 0f, p.seed, 0f, p.wet);
        }
    }
}
