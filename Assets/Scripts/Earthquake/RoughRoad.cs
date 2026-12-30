using System.Collections.Generic;
using UnityEngine;

/// <summary>A stretch of broken road: a circle in which the heavy fire truck slows down and tyres raise dust.</summary>
public class RoughRoad : MonoBehaviour
{
    public float radius = 8f;

    static readonly List<RoughRoad> all = new List<RoughRoad>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => all.Clear();

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    public static bool IsAt(Vector3 p)
    {
        foreach (var r in all)
        {
            Vector3 d = p - r.transform.position;
            if (d.x * d.x + d.z * d.z < r.radius * r.radius) return true;
        }
        return false;
    }
}
