using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Swaps houses along the route for ruined ones out of the kit (<see cref="RuinKitBuilder"/>): about 45% cracked, 25% broken
/// and 12% collapsed within 32 m, the same every time. Nothing in the protected areas is touched.
/// </summary>
public static class QuakeRuins
{
    const float Reach = 32f, Apart = 25f;
    /// <summary>Two ruins of one kind and grade nearer than this look like copies (metres).</summary>
    internal const float Twins = 10f;

    public static void Place(EarthquakeSceneBuilder.Site site)
    {
        if (RuinKitBuilder.All().Count == 0) RuinKitBuilder.BuildAll();
        var kit = RuinKitBuilder.All();
        var groups = new[] { MapGroups.Residential, MapGroups.Commercial }.Select(n => site.map.Find(n)).Where(g => g != null).ToList();
        if (kit.Count == 0 || groups.Count == 0) { Debug.LogWarning("QuakeRuins: there is no ruin kit, or no houses."); return; }

        var root = new GameObject("Ruins").transform;
        var houses = new List<Transform>();
        foreach (var t in groups.SelectMany(g => g.Cast<Transform>()))
        {
            if (!t.name.StartsWith("House ")) continue;
            var at = Flat(t.position);
            if (site.FromRoute(at) <= Reach && !Touches(site, t)) houses.Add(t);
        }
        // Along the street, so that neighbours are looked at one after the other.
        houses = houses.OrderBy(h => Along(site, h.position)).ThenBy(h => h.name, System.StringComparer.Ordinal).ToList();

        var random = new System.Random(7);
        var placed = new List<(Vector2 at, GameObject prefab, int grade)>();
        var count = new int[4];
        foreach (var (spot, kind, hit) in QuakeRoute.Houses)
        {
            var some = kit.Where(k => k.grade == hit && k.prefab.name.Contains(kind)).ToList();
            if (some.Count == 0 || site.Protected(site.Flat(spot))) { site.notes.Add("No ruin for the house of kind " + kind + "."); continue; }
            var it = some[random.Next(some.Count)];
            var made = (GameObject)PrefabUtility.InstantiatePrefab(it.prefab, root);
            site.Place(made.transform, spot);
            made.name += " (set)";
            placed.Add((site.Flat(spot), it.prefab, hit));
        }
        foreach (var house in houses)
        {
            var at = Flat(house.position);
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(house.gameObject);
            int grade = Grade(random, at, placed);
            // A house somebody waits beside still stands, or its rubble would bury them.
            if (grade == 3 && QuakeRoute.Residents.Values.Any(r => (site.Flat(r) - at).sqrMagnitude < 10f * 10f)) grade = 1;
            // One of its own kind first; a neighbour's kind of the same size if the kit has none.
            var fits = RuinKitBuilder.For(source).Where(r => r.grade == grade).ToList();
            if (fits.Count == 0 && grade > 0) fits = SameSize(kit, house, grade);
            bool Again(RuinKitBuilder.Ruin r) => placed.Any(p => p.prefab == r.prefab && (p.at - at).sqrMagnitude <= Apart * Apart);
            fits = fits.Where(r => !Again(r)).ToList();
            if (grade == 0 || fits.Count == 0) { count[0]++; continue; }

            var pick = fits[random.Next(fits.Count)];
            // The same house broken in the same way twice in a row is seen at once: another, if there is one that is as detailed.
            if (Twin(pick))
                pick = fits.Concat(SameSize(kit, house, grade)).FirstOrDefault(r => !Twin(r) && !Again(r) && r.prefab.name.Contains("Out_Street") == pick.prefab.name.Contains("Out_Street")) ?? pick;
            bool Twin(RuinKitBuilder.Ruin r) => placed.Any(p => Kind(p.prefab.name) == Kind(r.prefab.name) && (p.at - at).sqrMagnitude < Twins * Twins);
            var ruin = (GameObject)PrefabUtility.InstantiatePrefab(pick.prefab, root);
            ruin.transform.SetPositionAndRotation(house.position, house.rotation);
            if (InTheWay(site, ruin)) { Object.DestroyImmediate(ruin); count[0]++; continue; }
            var held = site.HeldUp(house);
            Object.DestroyImmediate(house.gameObject);
            Physics.SyncTransforms();
            // The ruin has not the roof and the walls that everything stood on.
            foreach (var prop in held) if (NeedsHold(prop) && On(prop) == null) Object.DestroyImmediate(prop.gameObject);
            placed.Add((at, pick.prefab, grade));
            count[grade]++;
        }
        TiltedHouse(site, root);
        int twins = placed.Where((p, i) => placed.Take(i).Any(q => Kind(q.prefab.name) == Kind(p.prefab.name) && (q.at - p.at).sqrMagnitude < Twins * Twins)).Count();
        int all = Mathf.Max(1, houses.Count);
        site.notes.Add("Houses within " + Reach + " m: " + houses.Count + ", of them " + string.Join(", ", new[] { "standing", "cracked", "broken", "collapsed" }.Select((n, i) => count[i] + " " + n + " (" + 100 * count[i] / all + "%)")) + "; " + twins + " have one of the same kind and grade within " + Twins + " m.");
    }

    /// <summary>Whether what fell off a house lies where vehicles drive. (High up it may reach out over the street.)</summary>
    static bool InTheWay(EarthquakeSceneBuilder.Site site, GameObject ruin)
    {
        foreach (var c in ruin.GetComponentsInChildren<MeshCollider>())
            foreach (var v in c.sharedMesh != null ? c.sharedMesh.vertices : new Vector3[0])
            {
                Vector3 p = c.transform.TransformPoint(v);
                if (p.y < ruin.transform.position.y + 2.6f && site.FromRoute(Flat(p)) < 2.6f) return true;
            }
        return false;
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    /// <summary>A ruin's name without its number: what it was, and how badly it was hit.</summary>
    internal static string Kind(string ruin) => ruin.Substring(0, ruin.LastIndexOf('_'));

    /// <summary>Pails on roofs and spare sheets against walls. Blocks and rubble lie on the ground.</summary>
    static bool NeedsHold(Transform prop) => prop.parent.name is "Buckets" or "Roof sheets";

    /// <summary>What a pail stands on or a spare roof sheet leans against. Null if it hangs in the air.</summary>
    public static Transform On(Transform prop)
    {
        // A sheet stands on its short edge, its top against the wall behind it. Neither stands on others of its own.
        bool leans = prop.parent.name == "Roof sheets";
        Vector3 from = leans ? prop.position + prop.forward * 0.8f + prop.up * 0.3f : prop.position + Vector3.up * 0.15f;
        return Physics.RaycastAll(from, leans ? -prop.up : Vector3.down, leans ? 0.8f : 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Select(h => h.transform).FirstOrDefault(t => !t.IsChildOf(prop.parent));
    }

    static float Along(EarthquakeSceneBuilder.Site site, Vector3 p)
    {
        float nearest = float.MaxValue, along = 0f;
        foreach (var (way, street) in site.streets)
        {
            float s = street.Project(Flat(p), out float away);
            if (away < nearest) { nearest = away; along = 1000f * (int)way + s; }
        }
        return along;
    }

    /// <summary>Any corner of it on protected ground.</summary>
    static bool Touches(EarthquakeSceneBuilder.Site site, Transform house)
    {
        var r = house.GetComponentsInChildren<Renderer>();
        if (r.Length == 0) return true;
        var b = r[0].bounds;
        foreach (var x in r) b.Encapsulate(x.bounds);
        foreach (var p in new[] { b.min, b.max, new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.max.x, 0f, b.min.z), b.center })
            if (site.Protected(Flat(p))) return true;
        return false;
    }

    /// <summary>
    /// Neighbours tell one story: beside a collapsed house the others are cracked or broken, and no more than two fell side by side.
    /// </summary>
    static int Grade(System.Random random, Vector2 at, List<(Vector2 at, GameObject prefab, int grade)> placed)
    {
        int fallen = placed.Count(p => p.grade == 3 && (p.at - at).sqrMagnitude < 9f * 9f);
        double d = random.NextDouble();
        if (d < 0.14) return fallen >= 2 ? 2 : 3;
        if (d < 0.41) return 2;
        if (d < 0.88 || fallen > 0) return 1;
        return 0;
    }

    static List<RuinKitBuilder.Ruin> SameSize(List<RuinKitBuilder.Ruin> kit, Transform house, int grade)
    {
        var f = house.GetComponentInChildren<MeshFilter>();
        if (f == null || f.sharedMesh == null) return new List<RuinKitBuilder.Ruin>();
        var turn = house.rotation;
        house.rotation = Quaternion.identity;
        var r = house.GetComponentsInChildren<Renderer>();
        var b = r[0].bounds;
        foreach (var x in r) b.Encapsulate(x.bounds);
        house.rotation = turn;
        // Never larger than what stood there by more than a hand, so it cannot reach into the street or the next house.
        return kit.Where(k => k.grade == grade && k.size.x <= b.size.x + 0.5f && k.size.z <= b.size.z + 0.5f && k.size.x > b.size.x * 0.65f && k.size.z > b.size.z * 0.55f).ToList();
    }

    /// <summary>The house that finishes falling in the aftershock: the broken one nearest Lorna's that nobody waits beside.</summary>
    static void TiltedHouse(EarthquakeSceneBuilder.Site site, Transform root)
    {
        Transform best = null;
        float nearest = float.MaxValue;
        var street = Object.FindObjectsByType<KitchenFire>(FindObjectsSortMode.None).FirstOrDefault();
        if (street == null) return;
        foreach (Transform t in root)
        {
            if (!t.name.StartsWith("Ruin_G2") || t.name.EndsWith("(set)")) continue;
            float d = (t.position - street.transform.position).sqrMagnitude;
            // Not one that somebody waits beside.
            if (d < 14f * 14f || d >= nearest) continue;
            if (Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None).Any(o => (o.StandAt - t.position).sqrMagnitude < 11f * 11f)) continue;
            nearest = d;
            best = t;
        }
        if (best == null) { Debug.LogWarning("QuakeRuins: no house to bring down in the aftershock."); return; }
        // What is on it would stay in the air when it falls.
        foreach (var prop in site.HeldUp(best)) if (NeedsHold(prop) && On(prop) is Transform on && on.IsChildOf(best)) Object.DestroyImmediate(prop.gameObject);
        var holder = new GameObject("Aftershock house").transform;
        holder.SetParent(root, false);
        holder.SetPositionAndRotation(best.position, best.rotation);
        var c = holder.gameObject.AddComponent<Crumble>();
        best.SetParent(holder, true);
        foreach (var t in best.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);      // or it is drawn where it stood
        c.at01 = 0.55f;
        c.seconds = 2.2f;
        c.dust = 6f;
        c.piece = best;
        // It leans back, away from the street, and settles.
        c.endPosition = new Vector3(0f, -0.7f, -0.35f);
        c.endRotation = Quaternion.Euler(-13f, 0f, 4f);
    }
}
