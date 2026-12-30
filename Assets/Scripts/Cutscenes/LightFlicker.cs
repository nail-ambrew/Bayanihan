using UnityEngine;

/// <summary>A light that wavers like arcing wire (or a failing bulb), slowly enough to be no flash. With Reduce Motion it glows steadily instead.</summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    public float baseIntensity = 2f;
    Light lamp;

    void Awake() => lamp = GetComponent<Light>();

    void Update() => lamp.intensity = baseIntensity * Mathf.Lerp(0.75f, 1.25f, FlashLimiter.Waver(Time.time));
}
