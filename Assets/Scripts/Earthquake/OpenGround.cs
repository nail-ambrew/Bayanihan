using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Where it is safe to take cover while the ground shakes: away from walls and poles, from under roofs and hanging wires, and from
/// where something is about to come down. The scene builder uses the same test for the places it marks, so the two cannot disagree.
/// </summary>
public static class OpenGround
{
    /// <summary>From anything that can fall on somebody (metres).</summary>
    public const float Clear = 2.5f;
    /// <summary>From anywhere on the route there is such a place this near, on foot (metres). The scene builder checks it.</summary>
    public const float Reach = 18f;

    /// <summary>What of this point's surroundings is too near, or null if it is open.</summary>
    public static string TooNear(Vector3 at)
    {
        for (int i = 0; i < 20; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 18f, 0f) * Vector3.forward;
            foreach (float up in new[] { 0.9f, 1.9f })
                if (Physics.Raycast(at + Vector3.up * up, way, out var hit, Clear, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Stands(hit.collider)) return hit.collider.name;
        }
        if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.up, out var over, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Stands(over.collider)) return over.collider.name + " overhead";
        foreach (var s in Object.FindObjectsByType<Sway>(FindObjectsSortMode.None)) if (Flat(s.transform.position, at) < Clear) return s.name;
        foreach (var l in Object.FindObjectsByType<LiveWireZone>(FindObjectsSortMode.None)) if ((l.IsLive || !Application.isPlaying) && Flat(l.transform.position, at) < l.radius) return "a live line";
        foreach (var d in Object.FindObjectsByType<LooseDebris>(FindObjectsSortMode.None))
            foreach (Transform spot in d.transform) if (Flat(spot.position, at) < Clear) return "an eave";
        foreach (var c in Object.FindObjectsByType<Crumble>(FindObjectsSortMode.None)) if (!c.Done && c.LandsWithin(at, Clear)) return c.name;
        return null;
    }

    public static bool IsOpen(Vector3 at) => TooNear(at) == null;

    /// <summary>Vehicles and people do not fall on anybody.</summary>
    static bool Stands(Collider c) => !(c is CharacterController) && c.GetComponentInParent<RescueVehicle>() == null;

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static NavMeshPath path;

    /// <summary>The one of <paramref name="places"/> with the shortest way there on foot, and how long that is. False if none can be reached.</summary>
    public static bool Nearest(IReadOnlyList<Vector3> places, Vector3 from, out Vector3 place, out float metres)
    {
        place = from;
        metres = float.MaxValue;
        path ??= new NavMeshPath();
        bool stands = NavMesh.SamplePosition(from, out var start, 3f, NavMesh.AllAreas);
        foreach (var p in places)
        {
            float straight = Flat(p, from);
            if (straight >= metres || straight > Reach * 2f) continue;
            float way = straight;
            if (stands && NavMesh.SamplePosition(p, out var end, 1.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
            {
                way = 0f;
                for (int i = 1; i < path.corners.Length; i++) way += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }
            else if (straight > 4f) continue;       // no way there on foot
            if (way < metres) { metres = way; place = p; }
        }
        return metres < float.MaxValue;
    }
}
