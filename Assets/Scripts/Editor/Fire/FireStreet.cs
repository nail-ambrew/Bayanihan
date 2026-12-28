using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using static FireRoute;
using Spot = QuakeRoute.Spot;

/// <summary>
/// Dresses the street, the fire station and the hall of Fire Mission 1: pails in a line from a drum, what people saved in heaps,
/// a neighbour wetting a roof, tricycles and stalls pushed aside. Between the houses the street is walled at 3.2 m, so all of it
/// stands on the sidewalks, clear of the 3.5 m the fire truck needs. Runs after <see cref="FireStaging"/> and the burnt houses.
/// </summary>
public static class FireStreet
{
    /// <summary>Where everything stands. What is solid is solid by its own making; the rest is small and walked over.</summary>
    static readonly (string name, Spot at, Func<Transform, GameObject> make)[] Things =
    {
        // From the drum to the kerb where Jomar gave up, on the side the truck does not park on.
        ("Water drum",      M(341.7f, 2.88f),       QuakeProps.Drum),
        ("Bucket line",     M(341.7f, 2.85f),       t => QuakeProps.Buckets(t, "Buckets", Enumerable.Range(0, 7).Select(i => Under(t, new Vector3(0.7f + i * 1.02f, 0f, i % 2 * 0.14f))))),
        // Beside Joan's store, and past the walled shed by the hydrant.
        ("Saved",           M(330.4f, 2.8f, 6f),    t => QuakeProps.Saved(t, false)),
        ("Saved",           M(357.2f, 2.8f, -5f),   t => QuakeProps.Saved(t, true)),
        ("Ladder",          M(358.7f, -2.75f),      t => QuakeProps.Ladder(t, 3f, 13f)),
        // East of the fire only: to the west people are walked to the hall.
        ("Stall",           M(367f, 2.7f, 5f),      t => QuakeProps.Stall(t, QuakeProps.Blue)),
        ("Tricycle",        M(374.5f, -2.6f, 86f),  t => QuakeProps.Tricycle(t, QuakeProps.Navy, QuakeProps.Cream)),
        ("Tricycle",        M(403f, 2.6f, 93f),     t => QuakeProps.Tricycle(t, QuakeProps.Green, QuakeProps.White)),
        ("Stall",           M(431f, -2.7f, -6f),    t => QuakeProps.Stall(t, QuakeProps.Red)),
    };

    /// <summary>Nobody in orange, no resident and nobody of the crowd twice.</summary>
    static readonly (Spot at, string who, bool sits, bool onRoof)[] People =
    {
        (M(358.6f, 2.85f, -15f), "C28", true, false), (M(359.7f, 2.8f, 40f), "C29", false, false),      // with what they saved
        (M(359.7f, -4.4f, 150f), "C11", false, true),                                                      // up on the shack, with a pail
    };

    /// <summary>The pole the live line came off, past the mouth of the passage beside the row, and how far it leans to the row.</summary>
    static readonly Spot Pole = M(345.7f, -2.9f);
    const float Lean = 6f;
    const int MostTriangles = 500;

    public const string PathName = "Footpath to the hall";
    /// <summary>Where feet have worn the grass away: from under the sidewalk through the marked footpath, between the hall's two staff to the front of the registration table.</summary>
    static readonly Spot[] Worn =
    {
        M(275.4f, 2.6f), M(275.4f, 5f), M(275.2f, 11f), M(272.4f, 17.5f), B(116f, -14f), B(115.2f, -9.5f), B(113.9f, -6.3f), B(112.3f, -4.7f), B(109.6f, -5.1f)
    };
    /// <summary>Metres from the path's middle that no plant reaches into.</summary>
    const float Bare = 0.8f;

    static EarthquakeSceneBuilder.Site site;

    internal static void Dress(EarthquakeSceneBuilder.Site at)
    {
        site = at;
        QuakeStreet.Use(at);
        Physics.SyncTransforms();
        var root = new GameObject("Fire Street").transform;
        foreach (var (name, spot, make) in Things)
        {
            var t = QuakeStreet.Put(root, name, spot);
            if (t == null) continue;
            site.StepUp(t);
            Settle(make(t));
        }
        foreach (var p in People) Person(root, p.at, p.who, p.sits, p.onRoof);
        LinePole(root);
        Station(root);
        Hall(root);
        Footpath(root);
    }

    static void Person(Transform root, Spot at, string who, bool sits, bool onRoof)
    {
        var t = QuakeStreet.Put(root, "Neighbour", at);
        if (t == null) return;
        var n = t.gameObject.AddComponent<Neighbour>();
        n.characterId = who;
        n.sits = sits;
        n.works = onRoof;
        if (!onRoof) return;                     // the scene's last step puts the others onto the sidewalk
        t.position = t.TransformPoint(Under(t, Vector3.zero, 5f));
        if (t.position.y - site.Ground(site.Flat(at)) < 1.5f) site.notes.Add("!! there is no roof under the neighbour with the pail");
        Settle(QuakeProps.Buckets(t, "Roof pail", new[] { Under(t, new Vector3(0.5f, 0f, 0.2f), 2f) }));
    }

    static void LinePole(Transform root)
    {
        var t = QuakeStreet.Put(root, "Leaning pole", Pole);
        if (t == null) return;
        var pole = QuakeStaging.Model("Assets/3D Models/RoadKit/Props/Pole_Utility_Wood.glb", t, new Vector3(0f, -0.15f, 0f), 0f, true);
        if (pole != null) pole.transform.localRotation = Quaternion.Euler(0f, 0f, Lean);
        // The line hangs from the end of the crossarm that is nearer the door.
        var top = GameObject.Find("Fire Ground/Live line/Pole top");
        if (top != null) top.transform.position = t.TransformPoint(Quaternion.Euler(0f, 0f, Lean) * new Vector3(-1f, 9.7f, 0f));
        else site.notes.Add("!! FireStreet found no live line to hang on its pole");
    }

    static void Station(Transform root)
    {
        var t = QuakeStreet.Put(root, "Fire station", Places["Station"]);
        if (t == null) return;
        // Level with the sidewalk before it, so there is no step at the gate.
        t.position += Vector3.up * Under(t, new Vector3(0f, 0f, 0.6f)).y;
        Settle(QuakeProps.StationBay(t));
        // The sign's two legs are the brackets on the posts.
        Settle(QuakeProps.Sign(t, new Vector3(0f, 1.9f, 0.4f), 0f, "FIRE STATION", QuakeProps.Red, 3.7f));
    }

    /// <summary>All of it west of the way from the footpath to the street, and behind the places where people are handed over.</summary>
    static void Hall(Transform root)
    {
        var t = QuakeStreet.Put(root, "Hall camp", Places["Place_Hall"]);
        if (t == null) return;
        // The lawn is not flat: each stands on what is under it.
        Vector3 On(float x, float z) => Under(t, new Vector3(x, 0f, z)) + Vector3.up * 0.02f;
        Settle(QuakeProps.Desk(t, On(-4.1f, -0.9f), 0f));
        Settle(QuakeProps.Sign(t, On(-4.6f, -2f), 6f, "FIELD MEDICAL STATION \u00b7 REGISTRATION", QuakeProps.Red, 3.2f));
        Settle(QuakeProps.Mats(t, On(-1.9f, -4.9f), 0f, QuakeProps.Green));
        Settle(QuakeProps.Tent(t, On(-1.9f, -4.9f), 0f, QuakeProps.Blue, 4f, 3f));
        Settle(QuakeProps.Jugs(t, On(-4.6f, -3.6f), 90f));
    }

    /// <summary>A strip of bare earth 1.5 m wide, its edges uneven, and no plant left on it.</summary>
    static void Footpath(Transform root)
    {
        const float Half = 0.75f, Soft = 0.2f;
        List<Vector2> line = Worn.Select(site.Flat).ToList();
        var area = MapGeometry.BoundsOf(line);
        area = Rect.MinMaxRect(area.xMin - 1.5f, area.yMin - 1.5f, area.xMax + 1.5f, area.yMax + 1.5f);
        // Seen as #7E6D50: the fire's light is orange and turns that very colour into brick, so it is painted greener and paler.
        Color earth = new Color32(0x82, 0x78, 0x5B, 0xFF);
        Settle(FireHouses.OnTheGround(site, root, PathName, "Path", area, 16f, p =>
        {
            float aside = MapGeometry.DistanceToPolyline(line, p + new Vector2(FireRow.Noise(p.x / 24f, p.y / 24f, 6) - 0.5f, FireRow.Noise(p.y / 24f, p.x / 24f, 6) - 0.5f) * 0.6f, out _);
            return FireHouses.Frayed(earth * Mathf.Lerp(0.78f, 1.2f, FireHouses.Grain(p, 3)), p, (Half - aside + (FireHouses.Grain(p, 7) - 0.5f) * 0.6f) / Soft, 0.97f);
        }));

        var field = site.map.Find(FoliageBuilder.GroupName + "/" + GreeneryBuilder.FieldName).GetComponent<GrassField>();
        int before = field.Count;
        for (int i = before - 1; i >= 0; i--)
        {
            if (MapGeometry.DistanceToPolyline(line, new Vector2(field.instances[i].x, field.instances[i].y), out _) > Bare + HalfWide(field, i)) continue;
            field.instances.RemoveAt(i);
            field.heights.RemoveAt(i);
            field.sizes.RemoveAt(i);
        }
        UnityEditor.EditorUtility.SetDirty(field);
        site.notes.Add(before - field.Count + " plants taken off the footpath.");
    }

    /// <summary>How far one plant of the field reaches from its own middle.</summary>
    public static float HalfWide(GrassField field, int i) => GreeneryPlants.All[(int)field.instances[i].w / field.materials.Length].width * 0.5f * field.sizes[i];

    /// <summary>What is underfoot at a place beside this one, in its own frame. As it was if there is nothing.</summary>
    static Vector3 Under(Transform t, Vector3 local, float from = 0.8f)
    {
        Vector3 w = t.TransformPoint(local);
        return Physics.Raycast(w + Vector3.up * from, Vector3.down, out var hit, from + 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? t.InverseTransformPoint(hit.point) : local;
    }

    /// <summary>Not drawn from far off, out of the walkable bake if it is not solid, and inside the budget.</summary>
    static void Settle(GameObject made)
    {
        var lod = made.AddComponent<LODGroup>();
        lod.SetLODs(new[] { new LOD(0.015f, made.GetComponentsInChildren<Renderer>()) });
        lod.RecalculateBounds();
        if (made.GetComponent<Collider>() == null) made.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        int triangles = made.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
        if (triangles > MostTriangles) site.notes.Add("!! " + made.name + " has " + triangles + " triangles");
    }
}
