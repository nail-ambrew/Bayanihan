using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts Earthquake Mission 1 itself into its scene: the crew, the three vehicles, the places people are given over to, and what
/// stands between the crew and the residents. Everything is placed by <see cref="QuakeRoute"/>, on the ground it finds there.
/// </summary>
public static class QuakeStaging
{
    const string RoadKit = "Assets/3D Models/RoadKit/";

    public static void Stage(EarthquakeSceneBuilder.Site site)
    {
        Crew(site, "Tractor", "Ambulance", "FireTruck");
        Handovers(site, Place);
        Obstacles(site);
        Rough(site);
    }

    /// <summary>A place of the mission, by its name.</summary>
    internal static Transform Place(string name) => GameObject.Find(EarthquakeSceneBuilder.PlacesName).transform.Find(name);

    /// <summary>The two rescuers, the mission's parts beside the RescueManager, the vehicles where they are parked, and the hydrant.</summary>
    internal static LandMission Crew(EarthquakeSceneBuilder.Site site, params string[] names)
    {
        // ---- the crew
        var rescuer = new GameObject("Rescuer", typeof(CharacterController), typeof(FootRescuer));
        rescuer.transform.SetPositionAndRotation(Place("Start").position + Vector3.up * 0.05f, Place("Start").rotation);
        var partner = new GameObject("Partner", typeof(UnityEngine.AI.NavMeshAgent), typeof(Partner));
        partner.transform.SetPositionAndRotation(Place("Start_Partner").position, Place("Start_Partner").rotation);

        // ---- the mission's own parts, beside the RescueManager
        var manager = Object.FindFirstObjectByType<RescueManager>();
        foreach (var boats in manager.GetComponents<BoatTools>()) Object.DestroyImmediate(boats);
        var land = manager.gameObject.AddComponent<LandMission>();
        land.partner = partner.GetComponent<Partner>();
        land.hydrant = Place("Hydrant");
        land.stretcherModel = VehicleImporter.Prefab("Stretcher");
        land.road = RoadPoints(site).ToArray();
        manager.gameObject.AddComponent<Aftershock>();

        // ---- the vehicles
        var vehicles = new GameObject("Vehicles").transform;
        foreach (var name in names)
        {
            var v = (GameObject)PrefabUtility.InstantiatePrefab(VehicleImporter.Prefab(name), vehicles);
            v.transform.SetPositionAndRotation(Place("Park_" + name).position, Place("Park_" + name).rotation);
        }
        site.StepUp(Place("Hydrant"));          // it stood a third of its height in the sidewalk
        Model(RoadKit + "Props/FireHydrant.glb", Place("Hydrant"), Vector3.zero, 0f, true);
        return land;
    }

    /// <summary>The middle of every street of the mission, a point each four metres: where a stuck vehicle is put back.</summary>
    static IEnumerable<Vector3> RoadPoints(EarthquakeSceneBuilder.Site site)
    {
        foreach (var (way, street) in site.streets)
        {
            var (from, to) = site.plan.used(way, street.Length);
            for (float s = from + 2f; s <= to - 2f; s += 4f) yield return site.On(street.At(s));
        }
    }

    // ------------------------------------------------------------------ where people are given over

    static void Handovers(EarthquakeSceneBuilder.Site site, System.Func<string, Transform> place)
    {
        var medical = Point(place("Place_Medical"), Triage.Yellow, "the Field Medical Station", "MEDICAL", 5);
        medical.staysInSight = true;
        medical.inside = EarthquakeSceneBuilder.New("Mats", medical.transform);
        medical.inside.localPosition = new Vector3(0f, 0f, -4.6f);
        site.StepUp(medical.inside);              // the lawn lies higher than the sidewalk's edge: the patients sank into it
        medical.vehicleRange = 10f;
        medical.staff = new[] { Staff(medical.transform, "C21", new Vector3(-2.6f, 0f, -0.6f)), Staff(medical.transform, "C41", new Vector3(2.6f, 0f, -0.6f)) };

        var field = Point(place("Place_Field"), Triage.Green, "the evacuation area", "FIELD", 6);
        field.staysInSight = true;
        field.vehicleRange = 13f;                 // it lies back from the street
        field.inside = EarthquakeSceneBuilder.New("Mats", field.transform);
        field.inside.localPosition = new Vector3(0f, 0f, -4.5f);
        site.StepUp(field.inside);
        field.staff = new[] { Staff(field.transform, "C40", new Vector3(-2.2f, 0f, 0.4f)), Staff(field.transform, "C45", new Vector3(2.4f, 0f, -0.4f)) };

        var exit = Point(place("Place_Exit"), Triage.Red, "the hospital crew", "HOSPITAL", 3);
        exit.unconfirmedWait = 8f;
        // Beside their ambulance: in the middle of the street they stood where the crew's has to turn round.
        exit.staff = new[] { Staff(exit.transform, "C46", new Vector3(-2.6f, 0f, -4f)), Staff(exit.transform, "C23", new Vector3(2.6f, 0f, -4f)) };
        // The hospital's own ambulance waits with its back to the street. It is only looked at, so it keeps nothing but its shape.
        var other = (GameObject)PrefabUtility.InstantiatePrefab(VehicleImporter.Prefab("Ambulance"), exit.transform);
        PrefabUtility.UnpackPrefabInstance(other, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        other.name = "Hospital ambulance";
        Object.DestroyImmediate(other.GetComponent<RescueVehicle>());
        Object.DestroyImmediate(other.GetComponent<Rigidbody>());
        other.transform.localPosition = new Vector3(0f, 0f, -7.5f);
        other.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        exit.inside = EarthquakeSceneBuilder.New("Inside", exit.transform);
        exit.inside.localPosition = new Vector3(0f, 0f, -4.2f);
    }

    internal static HandoverPoint Point(Transform at, Triage takes, string says, string shortly, int spots)
    {
        var go = new GameObject("Handover " + shortly, typeof(RegistrationDesk), typeof(HandoverPoint));
        go.transform.SetPositionAndRotation(at.position, at.rotation);
        go.transform.SetParent(at, true);
        var h = go.GetComponent<HandoverPoint>();
        h.takes = takes;
        h.displayName = says;
        h.shortName = shortly;
        h.spots = Enumerable.Range(0, spots).Select(i =>
        {
            var s = EarthquakeSceneBuilder.New("Spot " + (i + 1), go.transform);
            s.localPosition = new Vector3((i - (spots - 1) * 0.5f) * 1.1f, 0f, 0.6f);
            return s;
        }).ToArray();
        return h;
    }

    internal static Neighbour Staff(Transform by, string id, Vector3 local)
    {
        var n = new GameObject("Volunteer", typeof(Neighbour)).GetComponent<Neighbour>();
        n.transform.SetParent(by, false);
        n.transform.localPosition = local;
        n.characterId = id;
        n.waves = true;
        return n;
    }

    // ------------------------------------------------------------------ what is in the way

    static void Obstacles(EarthquakeSceneBuilder.Site site)
    {
        var root = new GameObject("Obstacles").transform;

        foreach (var (front, width, kitchen) in QuakeRoute.Rooms)
        {
            var room = EarthquakeSceneBuilder.New(kitchen ? "Lorna's kitchen" : "Ben's room", root);
            site.Place(room, front);
            QuakeProps.Room(room, width, kitchen);
        }

        // Lorna's kitchen door: the fire stands in it, she is behind it.
        var fire = Make<KitchenFire>(site, root, "Kitchen fire", QuakeRoute.Set["Fire"]);
        fire.holds = new[] { "lorna", "ella" };
        fire.comeOutTo = Out(site, fire.transform, QuakeRoute.Set["Fire_Out"]);

        // Ben's door: a slab leaning on it, with a beam across.
        var slab = Lift(site, root, "Slab at the door", QuakeRoute.Set["Slab"], QuakeRoute.Set["Slab_Aside"], "slab");
        slab.holds = new[] { "ben", "kiko" };
        slab.reported = false;                  // nobody has told dispatch: the crew has to hear them
        slab.comeOutTo = Out(site, slab.transform, QuakeRoute.Set["Slab_Out"]);
        Rest(Piece("Debris_Slab_Large", slab.piece, new Vector3(0f, 0.95f, 0f), new Vector3(0f, 90f, 62f), 1f), slab.transform.position.y);
        Rest(Piece("Debris_Wood_Beam", slab.piece, new Vector3(0.1f, 1.15f, 0.35f), new Vector3(35f, 90f, 0f), 1f), slab.transform.position.y);
        Piece("Debris_Slab_Small", slab.piece, new Vector3(-0.8f, 0f, 0.55f), new Vector3(0f, 24f, 0f), 1f);
        slab.grab.localPosition = new Vector3(0f, 1.6f, 0.1f);
        slab.liftHeight = 1.4f;

        // Dodong: a hollow-block wall down on his leg. He can be reached and treated under it, but not moved.
        var wall = Lift(site, root, "Wall on Dodong", QuakeRoute.Set["Wall"], QuakeRoute.Set["Wall_Aside"], "wall");
        wall.holds = new[] { "dodong" };
        wall.shutsThemIn = false;
        wall.needsWedge = true;
        wall.wedgeAt = EarthquakeSceneBuilder.New("Kalso here", wall.transform);
        wall.wedgeAt.localPosition = new Vector3(1.35f, 0f, 0.1f);
        BlockWall(wall.piece, new Vector3(2.4f, 1.7f, 0.15f), new Vector3(0f, 0.42f, -0.6f), Quaternion.Euler(72f, 0f, 0f));      // its broken top lies on his legs: his face and chest are free
        wall.grab.localPosition = new Vector3(0f, 0.72f, 0.1f);          // by its raised edge
        wall.hinge = EarthquakeSceneBuilder.New("Hinge", wall.transform);
        wall.hinge.localPosition = new Vector3(0f, 0.1f, -1.4f);
        // A stack on each side of him, just under the edge.
        wall.stacks = new[] { EarthquakeSceneBuilder.New("Kalso left", wall.transform), EarthquakeSceneBuilder.New("Kalso right", wall.transform) };
        wall.stacks[0].localPosition = new Vector3(-0.9f, 0f, -0.05f);
        wall.stacks[1].localPosition = new Vector3(0.9f, 0f, -0.05f);

        // Mila: light rubble before her gate, which hands can clear.
        var rubble = Make<HandRubble>(site, root, "Rubble at the gate", QuakeRoute.Set["Rubble"]);
        rubble.holds = new[] { "mila" };
        rubble.shutsThemIn = false;
        site.StepUp(rubble.transform);
        rubble.aside = Out(site, rubble.transform, QuakeRoute.Set["Rubble_Aside"]);
        rubble.pieces = new (string prefab, Vector3 at, float yaw, float scale)[]
        {
            ("Debris_Wood_Planks", new Vector3(0.1f, 0.3f, 0.1f), 78f, 0.9f), ("Debris_Slab_Small", new Vector3(0.7f, 0f, 0f), 70f, 1f), ("Debris_Slab_Small", new Vector3(-0.55f, 0f, -0.1f), -25f, 0.9f),
            ("Debris_Cinder_Block", new Vector3(0.1f, 0f, 0.35f), -20f, 1.3f), ("Debris_Bricks", new Vector3(-0.9f, 0f, 0.4f), 0f, 1.1f)
        }.Select(p =>
        {
            var piece = EarthquakeSceneBuilder.New(p.prefab, rubble.transform);
            piece.localPosition = p.at;
            piece.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            Rest(Piece(p.prefab, piece, Vector3.zero, new Vector3(0f, p.yaw, 0f), p.scale), rubble.transform.position.y + p.at.y);
            return piece;
        }).ToArray();

        // Tonyo: a tree right across the street, and a live line lying past it.
        var line = Make<LiveWireZone>(site, root, "Live line", QuakeRoute.Places["Line"]);
        line.onLand = true;
        line.radius = 5f;
        line.cableFrom = EarthquakeSceneBuilder.New("Pole top", line.transform);
        line.cableFrom.localPosition = new Vector3(3.2f, 7.6f, -4.4f);      // QuakeStreet puts it on the pole that leans here
        var tree = Lift(site, root, "Fallen tree", QuakeRoute.Places["Tree"], QuakeRoute.Set["Tree_Aside"], "tree");
        tree.holds = new[] { "tonyo" };
        tree.shutsThemIn = false;
        tree.line = line;
        Piece("Debris_Tree_Trunk", tree.piece, Vector3.zero, Vector3.zero, 2.1f);
        Piece("Debris_Tree_Branches", tree.piece, new Vector3(0.2f, 0.2f, 3.4f), new Vector3(0f, 0f, 0f), 1.9f);
        tree.grab.localPosition = new Vector3(0f, 0.9f, 0f);
    }

    internal static T Make<T>(EarthquakeSceneBuilder.Site site, Transform root, string name, QuakeRoute.Spot at) where T : Component
    {
        var t = EarthquakeSceneBuilder.New(name, root);
        site.Place(t, at);
        return t.gameObject.AddComponent<T>();
    }

    internal static Transform Out(EarthquakeSceneBuilder.Site site, Transform of, QuakeRoute.Spot at)
    {
        var t = EarthquakeSceneBuilder.New("Come out to", of);
        site.Place(t, at);
        site.StepUp(t);
        return t;
    }

    /// <summary>A lift: what moves, where the arm takes it, and where it is put down. Kept out of the walkable bake, since it moves.</summary>
    static LiftTarget Lift(EarthquakeSceneBuilder.Site site, Transform root, string name, QuakeRoute.Spot at, QuakeRoute.Spot aside, string what)
    {
        var l = Make<LiftTarget>(site, root, name, at);
        l.what = what;
        l.piece = EarthquakeSceneBuilder.New("Piece", l.transform);
        l.piece.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        l.grab = EarthquakeSceneBuilder.New("Grab", l.piece);
        l.setDown = EarthquakeSceneBuilder.New("Set down", l.transform);
        site.Place(l.setDown, aside);
        return l;
    }

    internal static GameObject Piece(string prefab, Transform on, Vector3 at, Vector3 turn, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(VehicleImporter.Prefab(prefab), on);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(turn);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    /// <summary>Down until its lowest edge is just in the ground.</summary>
    internal static void Rest(GameObject piece, float ground)
    {
        float low = piece.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);
        piece.transform.position += Vector3.up * (ground - 0.04f - low);
    }

    /// <summary>A panel of hollow blocks that came down in one piece, with its top edge broken in steps.</summary>
    internal static GameObject BlockWall(Transform on, Vector3 size, Vector3 at, Quaternion turn, int seed = 5)
    {
        const float w = 0.4f, h = 0.2f;
        var random = new System.Random(seed);
        var parts = new List<CombineInstance>();
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        int across = Mathf.Max(2, Mathf.RoundToInt(size.x / w)), up = Mathf.Max(2, Mathf.RoundToInt(size.y / h));
        for (int y = 0; y < up; y++)
        {
            // The higher the course, the more of its blocks are gone from the ends.
            int gone = y > up / 2 ? random.Next(0, 1 + (y - up / 2)) : 0;
            float shift = y % 2 == 0 ? 0f : w * 0.5f;
            for (int x = gone / 2; x < across - (gone - gone / 2); x++)
                parts.Add(new CombineInstance
                {
                    mesh = cube,
                    transform = Matrix4x4.TRS(new Vector3((x - (across - 1) * 0.5f) * w + shift - w * 0.25f, (y - (up - 1) * 0.5f) * h, (float)(random.NextDouble() - 0.5) * 0.02f),
                                              Quaternion.identity, new Vector3(w - 0.015f, h - 0.015f, size.z))
                });
        }
        string path = EarthquakeSceneBuilder.Folder + "/BlockWall_" + across + "x" + up + "_" + seed + ".asset";
        AssetDatabase.DeleteAsset(path);
        var mesh = new Mesh { name = "Block wall" };
        mesh.CombineMeshes(parts.ToArray());
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject("Hollow-block wall", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
        go.transform.SetParent(on, false);
        go.transform.localPosition = at;
        go.transform.localRotation = turn;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Generated/Props/Materials/Prop_concrete.mat");
        go.GetComponent<BoxCollider>().size = size;
        return go;
    }

    /// <summary>A model set down as it is.</summary>
    internal static GameObject Model(string path, Transform on, Vector3 at, float yaw, bool solid)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) { Debug.LogWarning("QuakeStaging: " + path + " is missing."); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, on);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        // Some models of the road kit carry an outline box made of lines, for their author's eyes only.
        foreach (var f in go.GetComponentsInChildren<MeshFilter>())
            if (f.sharedMesh != null && f.sharedMesh.GetTopology(0) != MeshTopology.Triangles) f.gameObject.SetActive(false);
        if (solid) BarangayMockBuilder.SolidWhereDrawn(go, BarangayMockBuilder.SlipperySurface());
        return go;
    }

    // ------------------------------------------------------------------ broken road

    /// <summary>Where the road is broken: the fire truck and the ambulance slow down here, and dust follows them.</summary>
    static void Rough(EarthquakeSceneBuilder.Site site)
    {
        var root = new GameObject("Broken road").transform;
        foreach (var at in QuakeRoute.Rough)
        {
            var r = EarthquakeSceneBuilder.New("Broken road", root);
            site.Place(r, at);
            r.gameObject.AddComponent<RoughRoad>().radius = 7f;
        }
    }
}
