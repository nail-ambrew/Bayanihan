using UnityEngine;

/// <summary>A tall column of smoke on the skyline, from a fire the crew is not sent to.</summary>
public class SmokeColumn : MonoBehaviour
{
    public float radius = 7f;

    void Start() => Plume.Create(Plume.Kind.Smoke, transform.position, radius);
}
