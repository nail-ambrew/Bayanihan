using UnityEngine;

/// <summary>
/// The arc of water out of a nozzle. It goes where it is aimed; if a target is near that line, it finds it. Shared by the truck's
/// cannon and by a hose carried by hand.
/// </summary>
public sealed class WaterJet
{
    const float Step = 0.07f, Gravity = 9.8f;

    readonly LineRenderer jet;
    readonly Material material;
    readonly Vector3[] arc;

    /// <summary>Where the water lands.</summary>
    public Vector3 End { get; private set; }
    /// <summary>Which way it leaves the nozzle.</summary>
    public Vector3 Launch { get; private set; }

    public bool On { get => jet != null && jet.enabled; set { if (jet != null) jet.enabled = value; } }

    /// <param name="points">How many steps of 0.07 s the arc is followed for: 18 reach about 19 m at 16 m/s.</param>
    public WaterJet(int points, float thin = 0.10f, float wide = 0.55f)
    {
        arc = new Vector3[points];
        jet = new GameObject("Water jet").AddComponent<LineRenderer>();
        jet.positionCount = points;
        jet.widthCurve = AnimationCurve.EaseInOut(0f, thin, 1f, wide);
        jet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        material = ProceduralArt.Unlit(Color.white, ProceduralArt.SoftDot(64));
        material.renderQueue = 3007;
        jet.sharedMaterial = material;
        jet.startColor = new Color(0.86f, 0.93f, 0.97f, 0.85f);
        jet.endColor = new Color(0.86f, 0.93f, 0.97f, 0.25f);
        jet.textureMode = LineTextureMode.Stretch;
        jet.enabled = false;
    }

    public void Destroy()
    {
        if (material != null) Object.Destroy(material);
        if (jet != null) Object.Destroy(jet.gameObject);
    }

    /// <summary>What is in reach of this nozzle and nearest to where it is aimed, or null.</summary>
    public static WetTarget Best(Vector3 nozzle, Vector3 look)
    {
        WetTarget best = null;
        float least = float.MaxValue;
        Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up);
        foreach (var o in Obstacle.All)
        {
            if (!(o is WetTarget t) || !t.WantsWater) continue;
            Vector3 to = Vector3.ProjectOnPlane(t.AimFrom(nozzle) - nozzle, Vector3.up);
            if (to.magnitude > t.hoseRange) continue;
            float off = Vector3.Angle(flat, to);
            if (off < least) { least = off; best = t; }
        }
        return best;
    }

    /// <summary>One frame of water. Whatever it reaches is wetted. <paramref name="from"/> is what holds the nozzle: water does not stop at it.</summary>
    public void Spray(Vector3 nozzle, Vector3 look, WetTarget target, float speed, float aimHelp, Rigidbody from)
    {
        Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        Launch = (flat + Vector3.up * Mathf.Clamp(look.y + 0.32f, 0.02f, 0.75f)).normalized * speed;
        bool on = false;
        Vector3 aim = target != null ? target.AimFrom(nozzle) : Vector3.zero;
        if (target != null)
        {
            Vector3 to = aim - nozzle;
            Vector3 level = Vector3.ProjectOnPlane(to, Vector3.up);
            if (Vector3.Angle(flat, level) <= aimHelp)
            {
                // The flatter of the two throws that land on it.
                float t = level.magnitude / (speed * 0.95f);
                Launch = level / t + Vector3.up * (to.y / t + 0.5f * Gravity * t);
                on = true;
            }
        }

        Vector3 p = nozzle, v = Launch;
        int last = arc.Length;
        for (int i = 0; i < arc.Length; i++)
        {
            arc[i] = p;
            if (last < arc.Length) continue;
            if (Physics.Linecast(p, p + v * Step, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (from == null || hit.collider.attachedRigidbody != from))
            { p = hit.point; last = i; continue; }
            if (on && (p - aim).sqrMagnitude < 0.6f) { last = i; continue; }
            p += v * Step;
            v += Vector3.down * (Gravity * Step);
        }
        jet.SetPositions(arc);
        End = p;
        QuakeFx.Steam(p, 0.35f);           // spray where it lands
        if (target != null && (p - aim).sqrMagnitude < 1.8f * 1.8f) target.Douse(Time.deltaTime);
    }
}
