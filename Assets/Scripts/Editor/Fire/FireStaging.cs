using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts Fire Mission 1 itself into its scene: the crew, the two vehicles, the hall that takes everybody, and what stands between
/// the crew and the residents. Everything is placed by <see cref="FireRoute"/>.
/// </summary>
public static class FireStaging
{
    public static void Stage(EarthquakeSceneBuilder.Site site)
    {
        QuakeStreet.Use(site);
        QuakeStaging.Crew(site, "Ambulance", "FireTruck").partner.characterId = "C23";      // the black helmet: told from the player's yellow at a glance
        var air = new GameObject("Fire Atmosphere").AddComponent<FireAtmosphere>();
        air.look = LightLook.Load("Fire");
        air.centre = QuakeStaging.Place("Row");
        air.shimmer = Effect("Shimmer", "Bayanihan/Shimmer", 3004);
        air.wet = Effect("Wet", "Bayanihan/WetPatch", 3004);
        FireSounds.Make();
        new GameObject("Fire Soundscape").AddComponent<FireSoundscape>();
        Hall();
        Fire(site, new GameObject("Fire Ground").AddComponent<FireGround>());
    }

    /// <summary>The row, what burns, and what else keeps people in their homes.</summary>
    static void Fire(EarthquakeSceneBuilder.Site site, FireGround fire)
    {
        var root = fire.transform;
        fire.gameObject.AddComponent<FireWear>();
        var units = FireRow.Build(site);
        foreach (var u in units) u.hoseRange = FireRoute.HoseReach;
        units[0].holds = new[] { "rico", "bimbo" };
        units[1].holds = new[] { "liza" };
        units[2].holds = new[] { "pacing", "celso" };
        for (int i = 0; i < units.Length; i++) units[i].drift = i == 0 ? 0f : 0.45f;
        units[0].startChar = 0.45f;                 // it has burned for a while before the crew comes
        fire.units = units;
        fire.flame = Effect("Flame", "Bayanihan/Flame", 3006);

        // The truck's own hoses: the cannon reaches as far as the line does, and the hydrant is joined by hand.
        var hose = Object.FindFirstObjectByType<FireHose>();
        hose.connects = true;
        hose.speed = 18f;
        hose.arcPoints = 30;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hose);
        hose.gameObject.AddComponent<HandLine>().reach = FireRoute.HoseReach;

        // Her door, warped into its frame.
        var door = QuakeStaging.Make<JammedDoor>(site, root, "Jammed door", FireRoute.Set["Jammed"]);
        door.transform.position = units[2].transform.TransformPoint(new Vector3(-4.4f, 0f, -0.07f));
        door.holds = new[] { "pacing" };
        door.leaf = EarthquakeSceneBuilder.New("Leaf", door.transform);
        door.leaf.localPosition = new Vector3(-0.52f, 0f, 0f);
        door.leaf.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        new QuakeProps().Box(QuakeProps.Blue, new Vector3(0.52f, 1.03f, 0f), new Vector3(1.04f, 2.04f, 0.05f)).Box(QuakeProps.Navy, new Vector3(0.52f, 1.5f, 0.03f), new Vector3(0.8f, 0.8f, 0.02f))
            .Box(QuakeProps.Navy, new Vector3(0.52f, 0.55f, 0.03f), new Vector3(0.8f, 0.75f, 0.02f)).Box(QuakeProps.Dust, new Vector3(0.94f, 1f, 0.05f), new Vector3(0.05f, 0.14f, 0.06f)).Make("Door", door.leaf, Vector3.zero, 0f, true);

        // A line burnt off its pole hangs over Liza's door.
        var zone = QuakeStaging.Make<LiveWireZone>(site, root, "Live line", FireRoute.Set["Line"]);
        zone.onLand = true;
        zone.radius = 2.2f;
        zone.cableFrom = EarthquakeSceneBuilder.New("Pole top", zone.transform);
        zone.cableFrom.localPosition = new Vector3(3.2f, 6.4f, 0.3f);
        var line = zone.gameObject.AddComponent<DownedLine>();
        line.zone = zone;
        line.holds = new[] { "liza" };

        var tank = QuakeStaging.Make<HotTank>(site, root, "LPG tank", FireRoute.Set["Tank"]);
        tank.hoseRange = FireRoute.HoseReach;
        tank.holds = new[] { "celso" };
        new QuakeProps().Round(QuakeProps.Blue, new Vector3(0f, 0.06f, 0f), 0.17f, 0.17f, 0.52f).Round(QuakeProps.Blue, new Vector3(0f, 0.58f, 0f), 0.17f, 0.07f, 0.1f).Round(QuakeProps.Dust, new Vector3(0f, 0.68f, 0f), 0.03f, 0.03f, 0.08f)
            .Make("Tank", tank.transform, Vector3.zero, 0f, true);

        var store = QuakeStaging.Make<HeatingWall>(site, root, "Store wall", FireRoute.Set["Store"]);
        store.hoseRange = FireRoute.HoseReach;
        store.holds = new[] { "joan" };
        store.comeOutTo = QuakeStaging.Out(site, store.transform, FireRoute.Set["Store_Out"]);
        store.flame = fire.flame;

        Lopez(site, root, units[0]);
        People(site, root);
        Falling(root, units);
    }

    /// <summary>The fourth home the fire can take: the whole house west of the row. Nobody is in it, and nobody goes in.</summary>
    public static void Beyond()
    {
        var fire = Object.FindFirstObjectByType<FireGround>();
        var house = GameObject.Find(FireHouses.RootName + "/" + FireHouses.BeyondName);
        if (house == null) return;
        var row = fire.units[0].transform;
        var u = EarthquakeSceneBuilder.New("Beyond", fire.transform).gameObject.AddComponent<FireUnit>();
        u.transform.SetPositionAndRotation(new Vector3(house.transform.position.x, row.position.y, house.transform.position.z), row.rotation);
        u.title = "white house";
        u.hoseRange = FireRoute.HoseReach;
        u.reported = false;
        u.lostAfter = float.MaxValue;               // it catches a minute before the end at the earliest
        u.outside = house.GetComponentsInChildren<Renderer>();
        // How far it reaches, in the row's frame: the front looks at the street, the east side at the row.
        var box = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var f in house.GetComponentsInChildren<MeshFilter>())
            foreach (var v in f.sharedMesh.vertices) box.Encapsulate(u.transform.InverseTransformPoint(f.transform.TransformPoint(v)));
        Physics.SyncTransforms();
        // On the house itself: the row stands so near that a ray from outside may begin behind the row's wall.
        bool Hits(Vector3 at, Vector3 way, out RaycastHit hit)
        {
            hit = Physics.RaycastAll(u.transform.TransformPoint(at), u.transform.TransformDirection(way), 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(h => h.transform.IsChildOf(house.transform)).OrderBy(h => h.distance).FirstOrDefault();
            return hit.collider != null;
        }
        var soot = new MapGeometry.MeshBuffers();
        FireOpening On(Vector3 at, Vector3 facing, float wide, float high)
        {
            // The soot lies on the wall over the opening, which stands out from the glass, and climbs to the awning or the roof's edge.
            Vector3 head = at + Vector3.up * high, over = head + Vector3.up * 0.15f;
            if (Hits(over + facing * 6f, -facing, out var wall)) head += facing * (6f - wall.distance);
            float top = head.y;
            while (top < box.max.y && Hits(new Vector3(head.x, top + 0.05f, head.z) + facing * 0.2f, -facing, out wall) && wall.distance < 0.25f) top += 0.05f;
            if (Hits(head + facing * 0.05f, Vector3.up, out var awning)) top = Mathf.Min(top, head.y + awning.distance - 0.02f);
            FireRow.Tongue(soot, head, facing, wide, top, facing.z * 0.28f);
            if (Hits(at + Vector3.up * high * 0.5f + facing * 6f, -facing, out wall)) at += facing * (6f - wall.distance);
            return new FireOpening { at = at, facing = facing, wide = wide, high = high };
        }
        u.openings = new[]
        {
            On(new Vector3(1.2f, 1f, 0f), Vector3.forward, 1f, 1.25f), On(new Vector3(-1.75f, 0.1f, 0f), Vector3.forward, 0.95f, 1.95f),
            On(new Vector3(0f, 1f, 0.18f), Vector3.right, 1f, 1.25f), On(new Vector3(0f, 1f, -2.05f), Vector3.right, 0.7f, 1.2f),
        };
        u.soot = new Renderer[] { FireRow.Drawn(u.transform, "White house soot", soot, fire.units[0].soot[0].sharedMaterial) };
        u.soot[0].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        u.roofAt = new Vector3(0f, box.max.y - 0.3f, 0f);
        fire.units = fire.units.Append(u).ToArray();
    }

    /// <summary>Ana, who will not stay outside, and Bimbo, who hides from the fire and has to be looked for.</summary>
    static void Lopez(EarthquakeSceneBuilder.Site site, Transform root, FireUnit home)
    {
        var ana = EarthquakeSceneBuilder.New("Ana's dash", root).gameObject.AddComponent<Restless>();
        ana.id = "ana";
        ana.after = "bimbo";
        ana.tells = "\"Ang anak ko! He is in the back room. He hides when he is scared!\"";
        ana.door = EarthquakeSceneBuilder.New("Door", ana.transform);
        site.Place(ana.door, FireRoute.InRow(-0.7f, -1.3f));
        site.StepUp(ana.door);

        var hiding = EarthquakeSceneBuilder.New("Hiding places", home.transform).gameObject.AddComponent<HidingPlaces>();
        hiding.holds = new[] { "bimbo" };
        hiding.names = new[] { "wardrobe", "curtain", "bed" };
        hiding.hidden = 2;
        // Where the crew stands to look, facing it: the wardrobe on the west wall, the curtain at the back, the bed's open side.
        hiding.places = new[] { (-1.15f, -8.9f, -90f), (-0.6f, -9.7f, 180f), (0.2f, -8.9f, 90f) }.Select((p, i) =>
        {
            var t = EarthquakeSceneBuilder.New(hiding.names[i], hiding.transform);
            t.localPosition = new Vector3(p.Item1, 0f, p.Item2);
            t.localRotation = Quaternion.Euler(0f, p.Item3, 0f);
            return t;
        }).ToArray();
    }

    /// <summary>The crowd with the tanod's rope, and the volunteer who comes later.</summary>
    static void People(EarthquakeSceneBuilder.Site site, Transform root)
    {
        Neighbour Stand(QuakeRoute.Spot at, string who, string name)
        {
            var n = QuakeStaging.Make<Neighbour>(site, root, name, at);
            n.characterId = who;
            return n;
        }
        Transform Spot(Transform on, string name, QuakeRoute.Spot at)
        {
            var t = EarthquakeSceneBuilder.New(name, on);
            site.Place(t, at);
            site.StepUp(t);
            return t;
        }
        var line = EarthquakeSceneBuilder.New("Crowd", root).gameObject.AddComponent<CrowdLine>();
        line.tanod = Stand(FireRoute.Tanod, "C40", "Tanod");
        var who = new[] { "C16", "C47", "C30", "C08", "C03" };
        line.crowd = FireRoute.Crowd.Select((c, i) => Stand(c.stand, who[i], "Neighbour")).ToArray();
        line.back = FireRoute.Crowd.Select(c => Spot(line.transform, "Behind the rope", c.back)).ToArray();
        // Left alone they edge towards the fire, into the carriageway.
        line.drift = FireRoute.Crowd.Select(c => Spot(line.transform, "In the road", FireRoute.M(c.stand.s + 3f, Mathf.Sign(c.stand.side) * 0.9f))).ToArray();
        line.rope = new GameObject("Rope");
        line.rope.transform.SetParent(line.transform, false);
        // One on each side; the lane between them stays open.
        foreach (float side in new[] { 1f, -1f })
        {
            var t = Spot(line.rope.transform, "Rope", FireRoute.M(313.7f, side * 2.9f));
            var p = new QuakeProps();
            foreach (float z in new[] { -0.9f, 0.9f }) p.Round(QuakeProps.Wood, new Vector3(0f, 0f, z), 0.04f, 0.035f, 1.05f, 6);
            p.Box(QuakeProps.Straw, new Vector3(0f, 0.92f, 0f), new Vector3(0.03f, 0.03f, 1.8f)).Box(QuakeProps.White, new Vector3(0f, 0.8f, 0f), new Vector3(0.02f, 0.2f, 0.26f));
            p.Make("Rope and posts " + (side > 0f ? "north" : "south"), t, Vector3.zero, 0f, false);
        }

        var helper = EarthquakeSceneBuilder.New("Volunteer", root).gameObject.AddComponent<Helpers>();
        helper.first = Stand(FireRoute.VolunteerFrom, "C43", "Volunteer");
        helper.arrivesAt = 100f;
        helper.standsAt = Spot(helper.transform, "Stands at", FireRoute.VolunteerAt);
    }

    /// <summary>What the fire loosens: at the eaves over the street and the alley, and from the ceilings.</summary>
    static void Falling(Transform root, FireUnit[] units)
    {
        var t = EarthquakeSceneBuilder.New("Falling pieces", root);
        var loose = t.gameObject.AddComponent<LooseDebris>();
        loose.burning = true;
        loose.range = 14f;
        loose.keepAway = 1.7f;
        loose.every = new Vector2(14f, 24f);
        loose.pieces = new[] { "Debris_Metal_Sheet", "Debris_Wood_Beam" }.Select(VehicleImporter.Prefab).Where(p => p != null).ToArray();
        void Over(FireUnit u, float x, float y, float z, float yaw)
        {
            var s = EarthquakeSceneBuilder.New("Loose", t);
            s.position = u.transform.TransformPoint(new Vector3(x, y, z));
            s.rotation = u.transform.rotation * Quaternion.Euler(0f, yaw, 0f);
        }
        foreach (float x in new[] { -5.9f, -3.1f, -1.9f, 1.4f, 3f, 5.6f }) { Over(units[0], x, 2.95f, 0.5f, 0f); Over(units[0], x, 2.95f, -FireRoute.RowDeep - 0.5f, 180f); }
        foreach (var u in units) foreach (var r in u.rooms) foreach (float side in new[] { -1.2f, 1.2f }) Over(u, r.area.center.x + side, 2.6f, r.area.center.z + side * 0.6f, 0f);
    }

    /// <summary>One of the mission's own effect materials.</summary>
    static Material Effect(string name, string shader, int queue)
    {
        string path = FireRoute.Plan.folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
        m.renderQueue = queue;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>One place for every tag: the medical station and the registration table beside the Barangay Hall.</summary>
    static void Hall()
    {
        var h = QuakeStaging.Point(QuakeStaging.Place("Place_Hall"), Triage.Green, "the Barangay Hall", "HALL", 6);
        h.takesAll = true;
        h.staysInSight = true;
        h.vehicleRange = 13f;
        h.footRange = 7f;                  // from the footpath's end as well as from the street
        h.inside = EarthquakeSceneBuilder.New("Mats", h.transform);
        h.inside.localPosition = new Vector3(-1.6f, 0f, -4.6f);
        // The first beside the board, not before its words.
        h.staff = new[] { QuakeStaging.Staff(h.transform, "C21", new Vector3(-1.3f, 0f, -0.6f)), QuakeStaging.Staff(h.transform, "C41", new Vector3(2.2f, 0f, -0.8f)) };
    }
}
