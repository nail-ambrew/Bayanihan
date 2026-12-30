using UnityEngine;

/// <summary>
/// What the player sees while aiming a throw: the arc the line will take and a ring where it will come down, as wide as the
/// throw is forgiving. Orange over open water; green and thicker once somebody would catch it. Owned by <see cref="BoatRescue"/>.
/// </summary>
public class ThrowReticle : MonoBehaviour
{
    const int RingPoints = 40, ArcPoints = 20;

    LineRenderer ring, arc;
    Material material;

    public static ThrowReticle Create()
    {
        var r = new GameObject("Throw reticle").AddComponent<ThrowReticle>();
        r.material = new Material(Shader.Find("Sprites/Default")) { renderQueue = LiveWireZone.OverTheFlood };
        r.ring = r.Line("Ring", RingPoints, 0.12f, loop: true);
        r.arc = r.Line("Arc", ArcPoints, 0.07f, loop: false);
        r.gameObject.SetActive(false);
        return r;
    }

    LineRenderer Line(string label, int points, float width, bool loop)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.loop = loop;
        l.positionCount = points;
        l.widthMultiplier = width;
        l.numCapVertices = 2;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.sharedMaterial = material;
        return l;
    }

    public void Show(Vector3 from, Vector3 at, float radius, Color colour, bool caught)
    {
        gameObject.SetActive(true);
        ring.widthMultiplier = caught ? 0.22f : 0.12f;      // so that it does not take telling green from orange
        ring.startColor = ring.endColor = colour;
        arc.startColor = new Color(colour.r, colour.g, colour.b, 0.25f);     // faint at the hands, so it does not cross the crew
        arc.endColor = colour;

        for (int i = 0; i < RingPoints; i++)
        {
            float a = i * Mathf.PI * 2f / RingPoints;
            Vector3 p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            // Lies on the waves, unless it is up on a roof.
            if (WaterSurface.Instance != null) p.y = Mathf.Max(p.y, WaterSurface.Instance.GetHeight(p));
            p.y += 0.1f;
            ring.SetPosition(i, p);
        }

        float height = RescueLine.ArcHeight(from, at);
        for (int i = 0; i < ArcPoints; i++)
            arc.SetPosition(i, RescueLine.OnArc(from, at, height, i / (ArcPoints - 1f)));
    }

    public void Hide() => gameObject.SetActive(false);

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
