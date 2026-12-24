using UnityEngine;

/// <summary>The packed stretcher: who lies on it, and who has hold of its two ends.</summary>
public class StretcherProp : MonoBehaviour
{
    /// <summary>Height of the poles while it is carried, and lying on the ground (metres).</summary>
    public const float Carried = 0.72f, Grounded = 0.12f;
    /// <summary>From its middle to where a carrier stands (metres).</summary>
    public const float End = 1.25f;
    const float Grip = 0.27f;

    /// <summary>Makes one from the model, or a plain one if there is none.</summary>
    public static StretcherProp Create(GameObject model)
    {
        var go = new GameObject("Stretcher");
        if (model != null)
        {
            var m = Instantiate(model, go.transform);
            foreach (var c in m.GetComponentsInChildren<Collider>()) c.enabled = false;
        }
        else
        {
            Bar(go.transform, new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.04f, 1.7f), new Color(0.95f, 0.48f, 0.12f));
            Bar(go.transform, new Vector3(-Grip, 0f, 0f), new Vector3(0.04f, 0.04f, 2.2f), new Color(0.75f, 0.77f, 0.78f));
            Bar(go.transform, new Vector3(Grip, 0f, 0f), new Vector3(0.04f, 0.04f, 2.2f), new Color(0.75f, 0.77f, 0.78f));
        }
        go.SetActive(false);
        return go.AddComponent<StretcherProp>();
    }

    static void Bar(Transform on, Vector3 at, Vector3 size, Color colour)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(b.GetComponent<Collider>());
        b.transform.SetParent(on, false);
        b.transform.localPosition = at;
        b.transform.localScale = size;
        b.GetComponent<Renderer>().sharedMaterial = ProceduralArt.Lit(colour);
    }

    /// <summary>Lays a body on it, on their back, head at the front.</summary>
    public void Lay(Transform body, CharacterAnimator anim) => LayDown(body, anim, transform.position + Vector3.up * 0.10f, transform.forward);

    /// <summary>
    /// Somebody flat on their back with the middle of their body at <paramref name="at"/>, their head towards <paramref name="head"/>.
    /// The body's own forward (the face) points up.
    /// </summary>
    public static void LayDown(Transform body, CharacterAnimator anim, Vector3 at, Vector3 head)
    {
        float face = anim != null ? anim.ForwardSign() : 1f;
        body.rotation = Quaternion.LookRotation(Vector3.up * face, head);
        if (anim != null) { anim.transform.localRotation = Quaternion.identity; anim.transform.localPosition = Vector3.zero; }
        body.position = at + Vector3.up * 0.2f - head * 0.85f;      // the origin is at the feet, and the back is this far behind it
    }

    /// <summary>The hands of whoever stands at an end: +1 the front, -1 the back.</summary>
    public void Hold(CharacterAnimator who, int end)
    {
        if (who == null) return;
        Vector3 at = transform.position + transform.forward * (end * (End - 0.2f));
        Vector3 left = at - transform.right * Grip, right = at + transform.right * Grip;
        who.LeftHandPoint = left;
        who.RightHandPoint = right;
        who.Overlays |= PoseOverlay.Carry;
    }
}
