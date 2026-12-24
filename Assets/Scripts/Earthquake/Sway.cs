using UnityEngine;

/// <summary>A hanging wire, sign or lamp: it stirs in the wind and swings hard while the ground shakes. Kept with Reduce Motion, where it is what shows the shock.</summary>
public class Sway : MonoBehaviour
{
    public Vector3 axis = Vector3.right;
    [Tooltip("Degrees in the wind, and at the height of the aftershock.")]
    public float still = 1f, shaken = 14f;
    public float rate = 3.2f;

    Quaternion rest;
    float phase;

    void Awake()
    {
        rest = transform.localRotation;
        phase = transform.position.x * 1.7f + transform.position.z;
    }

    void Update()
    {
        if (FootRescuer.Instance != null && (FootRescuer.Instance.transform.position - transform.position).sqrMagnitude > 70f * 70f) return;
        float size = Mathf.Lerp(still, shaken, Aftershock.Strength);
        transform.localRotation = rest * Quaternion.AngleAxis(Mathf.Sin(Time.time * rate + phase) * size, axis);
    }
}
