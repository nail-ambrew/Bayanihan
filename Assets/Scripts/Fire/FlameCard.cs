using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One body of fire: an upright card with the mission's flame material that turns to the viewer (Bayanihan/Flame). On Low only
/// the four nearest in front of the viewer burn, whoever they belong to.
/// </summary>
public sealed class FlameCard
{
    static readonly int HeatId = Shader.PropertyToID("_Heat"), SpeedId = Shader.PropertyToID("_Speed"), SeedId = Shader.PropertyToID("_Seed"), OutId = Shader.PropertyToID("_Out");
    static Mesh card;
    static MaterialPropertyBlock block;
    static readonly List<FlameCard> all = new List<FlameCard>();
    static int pickedAt = -1;
    const int MostOnLow = 4;

    readonly MeshRenderer r;
    readonly Vector3 outward;
    readonly float wide, high, seed;
    float asked, shown, away;
    bool allowed = true;

    /// <param name="outward">Which way it licks out of its opening, in the parent's frame. Zero = straight up.</param>
    public FlameCard(Transform on, Material with, Vector3 foot, Vector3 outward, float wide, float high)
    {
        if (card == null) card = Card();
        var go = new GameObject("Flame", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(on, false);
        go.transform.localPosition = foot;
        go.GetComponent<MeshFilter>().sharedMesh = card;
        r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = with;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.enabled = false;
        this.outward = outward;
        this.wide = wide;
        this.high = high;
        seed = foot.x * 3.1f + foot.z * 1.7f + foot.y;
        all.Add(this);
    }

    /// <summary>Once a frame: which of them may be seen, from what they asked for the frame before.</summary>
    static void Pick()
    {
        pickedAt = Time.frameCount;
        all.RemoveAll(c => c.r == null);
        var cam = Camera.main;
        bool few = GameplayQuality.Applied.foliageDensity < 0.3f && cam != null;
        foreach (var c in all)
        {
            c.allowed = !few;
            if (!few) continue;
            Vector3 to = c.r.transform.position - cam.transform.position;
            c.away = c.asked <= 0.02f || Vector3.Dot(to, cam.transform.forward) < -3f ? float.MaxValue : to.sqrMagnitude;
        }
        if (!few) return;
        all.Sort((a, b) => a.away.CompareTo(b.away));
        for (int i = 0; i < all.Count && i < MostOnLow; i++) all[i].allowed = all[i].away < float.MaxValue;
    }

    /// <summary>0 = nothing, a little = embers low in the doorway, 1 = as high as it gets.</summary>
    public void Show(float heat)
    {
        if (pickedAt != Time.frameCount) Pick();
        asked = heat;
        // It grows out of nothing, but one too many is gone at once.
        shown = allowed ? Mathf.MoveTowards(shown, heat, Time.deltaTime * 2.5f) : 0f;
        heat = shown;
        bool on = heat > 0.02f;
        if (r.enabled != on) r.enabled = on;
        if (!on) return;
        if (block == null) block = new MaterialPropertyBlock();
        r.transform.localScale = new Vector3(wide * Mathf.Lerp(0.6f, 1f, heat), high * Mathf.Lerp(0.25f, 1f, heat), 1f);
        r.GetPropertyBlock(block);
        block.SetFloat(HeatId, Mathf.Lerp(0.45f, 1f, heat));
        // Reduce Motion: it still moves, or it would look like a picture of a fire, but slowly.
        block.SetFloat(SpeedId, GameSettings.ReduceMotion ? 0.3f : 1f);
        block.SetFloat(SeedId, seed);
        block.SetVector(OutId, r.transform.parent.TransformDirection(outward) * (0.55f * heat));
        r.SetPropertyBlock(block);
    }

    /// <summary>One metre wide and high, its foot at the origin. The bounds leave room for turning and leaning.</summary>
    static Mesh Card()
    {
        var m = new Mesh { name = "Flame card", hideFlags = HideFlags.HideAndDontSave };
        const int steps = 5;            // so that it can bend with the wind
        var p = new Vector3[(steps + 1) * 2];
        var uv = new Vector2[p.Length];
        var t = new List<int>();
        for (int i = 0; i <= steps; i++)
        {
            float y = i / (float)steps;
            p[i * 2] = new Vector3(-0.5f, y, 0f); p[i * 2 + 1] = new Vector3(0.5f, y, 0f);
            uv[i * 2] = new Vector2(0f, y); uv[i * 2 + 1] = new Vector2(1f, y);
            if (i < steps) t.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
        }
        m.vertices = p;
        m.uv = uv;
        m.SetTriangles(t, 0);
        m.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.4f, 2f));
        return m;
    }
}
