using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using static QuakeRoute;

/// <summary>
/// Dresses the streets after the shock: the two camps, broken road, leaning poles, spilled goods, neighbours, what the
/// aftershock brings down, and the spots loose pieces fall from. Nothing solid may stand in the protected areas: every solid
/// thing goes through <see cref="Put"/>, which refuses it there.
/// </summary>
public static class QuakeStreet
{
    const string RoadKit = "Assets/3D Models/RoadKit/", Props = "Assets/Prefabs/Props/", AudioFolder = "Assets/Audio/Earthquake/";

    static EarthquakeSceneBuilder.Site site;

    /// <summary>What <see cref="Put"/>, <see cref="Prop"/> and the neighbours are put into from now on.</summary>
    internal static void Use(EarthquakeSceneBuilder.Site at)
    {
        site = at;
        folk = 0;
    }

    public static void Dress(EarthquakeSceneBuilder.Site at)
    {
        Use(at);
        var root = new GameObject("Quake Street").transform;
        Camps(root);
        Road(root);
        Loose(root);
        People(root);
        Events(root);
        Falling(root);
        Smoke(root);
        Sounds();
    }

    /// <summary>A place on the ground for something to stand on. Null (with a warning) in a protected area.</summary>
    internal static Transform Put(Transform root, string name, QuakeRoute.Spot at, bool loose = false)
    {
        if (!loose && site.Protected(site.Flat(at))) { Debug.LogWarning("QuakeStreet: " + name + " would stand on protected ground and was left out."); return null; }
        var t = EarthquakeSceneBuilder.New(name, root);
        site.Place(t, at);
        return t;
    }

    /// <summary>A prop of the map on a place of its own. Null (with a warning) if it is missing or the ground is protected.</summary>
    internal static Transform Prop(Transform root, string prefab, QuakeRoute.Spot at, float scale = 1f)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prefab + ".prefab");
        if (asset == null) { Debug.LogWarning("QuakeStreet: there is no " + prefab + "."); return null; }
        var t = Put(root, prefab, at);
        if (t == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, t);
        go.transform.localScale *= scale;
        return t;
    }

    /// <summary>
    /// Spots all along the loop and the school's street, on one side and then the other, as far out as asked from the sidewalk's
    /// far edge; none on a bridge, at a crossing, on a cleared lot or where the mission has something of its own.
    /// </summary>
    static IEnumerable<Spot> Along(float first, float apart, float fromEdge, float room)
    {
        int n = 0;
        foreach (var way in new[] { Way.Loop, Way.School })
            for (float s = first; s < site.streets[way].Length - 12f; s += apart * (0.8f + n * 7 % 5 * 0.1f))
            {
                float side = (Edge(way, s) + fromEdge) * (n % 2 == 0 ? 1f : -1f);
                var at = new Spot(way, s, side, n * 67 % 360);
                n++;
                if (IsTaken(at, room) || Bridges.Any(b => way == Way.Loop && s > b.from - 4f && s < b.to + 4f)) continue;
                if (Lots.Any(l => l.way == way && s > l.from - 2f && s < l.to + 2f && side * l.near > 0f)) continue;
                Vector2 p = site.Flat(at);
                // The mouth of a street that joins here is somebody's way.
                if (site.layout.roads.Any(r => MapGeometry.DistanceToPolyline(r.points, p, out _) < 2.6f)) continue;
                yield return at;
            }
    }

    // ------------------------------------------------------------------ the camps

    static void Camps(Transform root)
    {
        // On its own cleared lot beside Hebron Street, open to the sidewalk.
        var medical = Put(root, "Field Medical Station", QuakeRoute.Places["Place_Medical"]);
        QuakeProps.Desk(medical, new Vector3(-3.6f, 0f, -0.9f), 0f);
        QuakeProps.Tent(medical, new Vector3(-4.2f, 0f, -1.6f), 0f, QuakeProps.Blue);
        QuakeProps.Tent(medical, new Vector3(4.4f, 0f, -1.6f), 0f, QuakeProps.Cream);
        QuakeProps.Mats(medical, new Vector3(4.4f, 0f, -1.6f), 0f, QuakeProps.Green);
        QuakeProps.Jugs(medical, new Vector3(-6.4f, 0f, -1.2f), 0f);
        QuakeProps.Sign(medical, new Vector3(6.9f, 0f, -0.4f), -12f, "FIELD MEDICAL STATION", QuakeProps.Red);
        foreach (Transform t in medical) site.StepUp(t);

        var field = Put(root, "Evacuation Area", QuakeRoute.Places["Place_Field"]);
        QuakeProps.Sign(field, new Vector3(-4.4f, 0f, 1.6f), 14f, "EVACUATION AREA", QuakeProps.Green);
        QuakeProps.Tent(field, new Vector3(-3.4f, 0f, -5.5f), 6f, QuakeProps.Green, 4f, 3f);
        QuakeProps.Tent(field, new Vector3(3.6f, 0f, -6.2f), -8f, QuakeProps.Cream, 4f, 3f);
        QuakeProps.Mats(field, new Vector3(-3.4f, 0f, -5.5f), 6f, QuakeProps.Blue);
        QuakeProps.Mats(field, new Vector3(3.6f, 0f, -6.2f), -8f, QuakeProps.Green);
        QuakeProps.Mats(field, new Vector3(0f, 0f, -8.6f), 0f, QuakeProps.Straw);
        QuakeProps.Belongings(field, new Vector3(-5.9f, 0f, -4.4f), 40f);
        QuakeProps.Belongings(field, new Vector3(6.3f, 0f, -4.9f), 160f);
        QuakeProps.Jugs(field, new Vector3(6.2f, 0f, -2.2f), -70f);
        Seated(field, "", new Vector3(-4.6f, 0f, -4.7f), 60f);
        Seated(field, "", new Vector3(-2.3f, 0f, -4.6f), -30f);
        Seated(field, "", new Vector3(3.2f, 0f, -5.2f), 10f);
        Seated(field, "", new Vector3(4.8f, 0f, -5.4f), -40f);
        Seated(field, "", new Vector3(0.2f, 0f, -8f), 0f);
        foreach (Transform t in field) site.StepUp(t);      // the lawn is not flat, and the mats lay under it

        var exit = Put(root, "Hospital exit", QuakeRoute.Places["Place_Exit"], true);
        QuakeProps.Sign(exit, new Vector3(3.6f, 0f, 0.4f), -20f, "OSPITAL", QuakeProps.Red, 2f);
        // The road past it is closed to other traffic.
        foreach (float x in new[] { -2.4f, 2.4f }) QuakeStaging.Model(RoadKit + "Props/TrafficCone.glb", exit, new Vector3(x, 0f, -2.6f), 0f, false);
    }

    /// <summary>Who the neighbours are: nobody in orange, which is kept for residents and rescuers, and no resident twice.</summary>
    internal static readonly string[] Folk = { "C16", "C26", "C09", "C47", "C27", "C30", "C08", "C48", "C03", "C50", "C07", "C18" };
    static int folk;

    internal static void Seated(Transform on, string id, Vector3 at, float yaw)
    {
        var n = new GameObject("Neighbour", typeof(Neighbour)).GetComponent<Neighbour>();
        n.transform.SetParent(on, false);
        n.transform.localPosition = at;
        n.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        n.characterId = id != "" ? id : Folk[folk++ % Folk.Length];
        n.sits = true;
    }

    // ------------------------------------------------------------------ the road

    static void Road(Transform root)
    {
        var earth = EarthquakeSceneBuilder.Plain("Earth", new Color32(0x4A, 0x3B, 0x2C, 0xFF));
        void Decal(string name, QuakeRoute.Spot at)
        {
            var t = Put(root, name, at, true);              // paint on the carriageway, nothing that stands
            var made = QuakeStaging.Model(RoadKit + "Damage/" + name + ".glb", t, new Vector3(0f, RoadBuilder.PaintY + 0.01f, 0f), 0f, false);      // the road lies above the ground a place is on
            // The kit's earth is near the orange kept for people once the sun is on it.
            foreach (var r in made.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => m != null && m.name == "Dirt" ? earth : m).ToArray();
        }
        int n = 0;
        foreach (var at in Along(14f, 17f, 0f, 3f))
        {
            // On the carriageway, left, middle or right of it.
            var on = new Spot(at.way, at.s, (n % 3 - 1) * 0.9f, at.turn);
            string name = n % 9 == 4 ? "Decal_Pothole_Large" : n % 9 == 8 ? "Decal_Pothole_Medium" : n % 2 == 0 ? "Decal_Cracks_A" : "Decal_Cracks_B";
            if (site.Protected(site.Flat(on))) continue;
            Decal(name, on);
            if (n++ % 11 != 5) continue;
            var t = Put(root, "Lifted slab", new Spot(at.way, at.s + 3f, -on.side, 8f), true);
            QuakeProps.LiftedSlab(t, new Vector3(0f, RoadBuilder.CarriageY - 0.02f, 0f), 0f);
        }
        // Splits the eye can find on dark asphalt, some along the street and some across it.
        n = 0;
        foreach (var at in Along(9f, 21f, 0f, 1f))
        {
            var on = new Spot(at.way, at.s, (n % 3 - 1) * 1.1f, n % 4 == 0 ? 80f : n * 23 % 50 - 25f);
            if (!site.Protected(site.Flat(on))) QuakeProps.Fissure(Put(root, "Fissure", on, true), n, n % 4 == 0 ? 3.6f : 5f + n % 3);
            n++;
        }
        // Barriers keep people off the live line, on the side the crew comes from.
        foreach (var (at, yaw) in new[] { (C(19.6f, 2.8f, 90f), -6f) })
        {
            var t = Put(root, "Barrier", at);
            if (t == null) continue;
            site.StepUp(t);
            QuakeStaging.Model(RoadKit + "Props/Barrier_Sawhorse.glb", t, Vector3.zero, yaw, true);
        }
    }

    // ------------------------------------------------------------------ rubble, poles, goods

    static void Loose(Transform root)
    {
        // Rubble at the feet of the houses, off the carriageway, and sheets that slid off the roofs.
        int i = 0;
        foreach (var at in Along(30f, 34f, -0.5f, 5f)) if (at.way == Way.Loop) Prop(root, i % 2 == 0 ? "Concrete_Rubble_A" : "Concrete_Rubble_B", at, 0.6f + i++ % 3 * 0.12f);      // the school's street has no room for it
        foreach (var at in Along(46f, 41f, -0.5f, 5f))
        {
            // Lengthwise on the sidewalk: turned any other way they reach over the kerb, and hang there.
            var sheet = Prop(root, "RoofSheet_" + (i++ % 8 + 1).ToString("00"), new Spot(at.way, at.s, at.side, 80f + at.turn % 21f));
            if (sheet != null) site.StepUp(sheet);
        }
        Prop(root, "Concrete_BlockStack_Half", L(201.2f, -9.4f, 25f));
        Prop(root, "Concrete_BlockStack_Low", L(450f, -11f, 70f));

        // Outside a store on J. M. Loyola Street, and by the station.
        var goods = Put(root, "Spilled goods", L(37.5f, -4.6f));
        if (goods != null) QuakeProps.Spilled(goods, Vector3.zero, 0f);
        var bags = Put(root, "Belongings", L(797f, -5.2f));
        if (bags != null) QuakeProps.Belongings(bags, Vector3.zero, 20f);

        // A jeepney with a wall down on its back.
        var jeepney = Prop(root, "Jeepney_jeepney_1_standard_stretched", L(236f, 2.9f, 90f));
        float level = jeepney != null ? jeepney.position.y : 0f;
        if (jeepney != null) site.OnWheels(jeepney);
        var wall = Put(root, "Wall on the jeepney", L(238.1f, 3.6f, 84f));
        if (wall != null)
        {
            if (jeepney != null) wall.position += Vector3.up * (jeepney.position.y - level);
            QuakeStaging.BlockWall(wall, new Vector3(3.2f, 1.9f, 0.15f), new Vector3(0f, 1.75f, 0f), Quaternion.Euler(-58f, 0f, 0f), 9);
        }
        var tricycle = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Cutscenes/Intro/Prefabs/Prop_Tricycle.prefab");
        var stopped = Put(root, "Stopped tricycle", L(498f, -2.4f, 80f));
        if (tricycle != null && stopped != null) PrefabUtility.InstantiatePrefab(tricycle, stopped);

        // Poles that lean, with a wire that stirs.
        foreach (var (at, lean) in new[] { (L(98f, 4.4f, 90f), 9f), (L(172f, -4.4f, 90f), -8f), (L(361f, 3.7f, 90f), 9f), (L(602f, -3.7f, 90f), -8f), (C(22f, 2.7f, 90f), 11f) })
        {
            var t = Put(root, "Leaning pole", at);
            if (t == null) continue;
            var pole = QuakeStaging.Model(RoadKit + "Props/Pole_Utility_Wood.glb", t, new Vector3(0f, -0.15f, 0f), 0f, true);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
            // The live line comes off the pole beside it.
            var top = at.way == QuakeRoute.Way.Capanayan ? GameObject.Find("Obstacles/Live line/Pole top") : null;
            if (top != null) top.transform.position = t.TransformPoint(Quaternion.Euler(0f, 0f, lean) * new Vector3(0.8f, 8.4f, 0f));
            var hang = EarthquakeSceneBuilder.New("Hanging wire", t);
            hang.localPosition = Quaternion.Euler(0f, 0f, lean) * new Vector3(0f, 6.6f, 0f);
            new QuakeProps().Box(QuakeProps.Black, new Vector3(0f, -1.3f, 0f), new Vector3(0.03f, 2.6f, 0.03f)).Make("Wire", hang, Vector3.zero, 0f, false);
            hang.gameObject.AddComponent<Sway>().shaken = 24f;
        }
    }

    // ------------------------------------------------------------------ people

    static void People(Transform root)
    {
        Neighbour Stand(QuakeRoute.Spot at, bool works = false, string who = null)
        {
            var t = Put(root, "Neighbour", at);
            if (t == null) return null;
            var n = t.gameObject.AddComponent<Neighbour>();
            n.works = works;
            n.characterId = who ?? Folk[folk++ % Folk.Length];
            return n;
        }
        // Watching from a safe distance, and one with his hands in the rubble: this is bayanihan.
        Stand(L(774f, -4f));
        Stand(L(775.2f, -4.3f));
        Stand(L(708f, 3.6f, 60f));
        Stand(L(606f, 3.7f, 60f));
        Stand(L(213f, -4.3f, 180f), true);
        Stand(L(60f, -4.3f, 60f));
        Stand(C(5f, 2.4f, -60f));
        // Three pairs who can be asked to lend a hand. Nobody more than stood here before: the budget has no room for it.
        // They carry people, so they are grown-ups, none of them a resident here.
        var adults = new[] { "C13", "C19", "C42", "C43", "C49", "C44" };
        int next = 0;
        foreach (var (street, one, other) in QuakeRoute.Helpers)
        {
            var h = EarthquakeSceneBuilder.New("Helpers of " + street, root).gameObject.AddComponent<Helpers>();
            h.street = street;
            h.first = Stand(one, who: adults[next++ % adults.Length]);
            h.second = Stand(other, who: adults[next++ % adults.Length]);
        }
    }

    // ------------------------------------------------------------------ the aftershock's three events

    static void Events(Transform root)
    {
        // A wall that already leans falls outwards. It ends on the near edge of the street, with the rest of the road open.
        var wall = Put(root, "Aftershock wall", L(540.5f, 4.6f));
        if (wall != null)
        {
            var c = wall.gameObject.AddComponent<Crumble>();
            c.at01 = 0.35f;
            c.piece = EarthquakeSceneBuilder.New("Piece", wall);
            c.piece.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            c.piece.localRotation = Quaternion.Euler(9f, 0f, 0f);
            QuakeStaging.BlockWall(c.piece, new Vector3(3.6f, 2f, 0.15f), new Vector3(0f, 1f, 0f), Quaternion.identity, 21);
            c.endPosition = new Vector3(0f, 0.1f, 0.1f);
            c.endRotation = Quaternion.Euler(87f, 0f, 0f);
        }
        // New smoke, away from the houses anybody has to go into.
        var smoke = Put(root, "Aftershock smoke", L(585f, -26f));
        if (smoke != null)
        {
            var c = smoke.gameObject.AddComponent<Crumble>();
            c.at01 = 0.8f;
            c.smokeAt = smoke;
        }
        Close(root, QuakeRoute.Closed);
        // The last, the tilted house, is a ruin: QuakeRuins sets it.
    }

    /// <summary>
    /// A wall comes down right across a street, and its rubble closes it to vehicles. The far sidewalk stays open: people get past.
    /// </summary>
    static void Close(Transform root, Spot at)
    {
        var t = Put(root, "Closed street", at);
        if (t == null) return;
        var c = t.gameObject.AddComponent<Crumble>();
        c.at01 = 0.5f;
        c.dust = 5f;
        c.piece = EarthquakeSceneBuilder.New("Piece", t);
        c.piece.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        c.piece.localRotation = Quaternion.Euler(7f, 0f, 0f);
        QuakeStaging.BlockWall(c.piece, new Vector3(4.4f, 2.8f, 0.15f), new Vector3(0f, 1.4f, 0f), Quaternion.identity, 33);
        c.endPosition = new Vector3(0f, 0.25f, 0.2f);
        c.endRotation = Quaternion.Euler(80f, 6f, 0f);
        var rubble = EarthquakeSceneBuilder.New("Rubble", t);
        string[] kinds = { "Concrete_Rubble_A", "Concrete_Rubble_B" };
        // From the wall's foot to past the middle: a metre and a half is left on the far side, wide enough for people and too narrow for any vehicle.
        float across = Mathf.Abs(at.side) + 0.6f;
        for (int i = 0; i < 6; i++)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + kinds[i % 2] + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, rubble);
            go.transform.localPosition = new Vector3(i % 2 == 0 ? -0.7f : 0.8f, 0f, 0.7f + (across - 1.2f) * i / 5f);
            go.transform.localRotation = Quaternion.Euler(0f, i * 71f, 0f);
            go.transform.localScale *= 0.95f + i % 3 * 0.15f;
            foreach (var old in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(old);
        }
        // One box over all of it: nobody gets a wheel up on it, and people on foot are led round.
        var box = rubble.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.6f, across * 0.5f);
        box.size = new Vector3(2.6f, 1.2f, across);
        var cut = rubble.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        cut.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        cut.center = box.center;
        cut.size = box.size;
        cut.carving = true;
        rubble.gameObject.SetActive(false);         // or the way would be baked shut from the start
        c.after = rubble.gameObject;

        var closed = t.gameObject.AddComponent<ClosedStreet>();
        closed.fall = c;
        var street = site.streets[at.way];
        Vector3[] Middle(float from, float to) => Enumerable.Range(0, Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 4f))).Select(i => site.On(street.At(Mathf.MoveTowards(from, to, i * 4f)))).ToArray();
        closed.before = Middle(2f, at.s - 3f);
        closed.beyond = Middle(street.Length - 2f, at.s + 3f);
    }

    /// <summary>Where loose pieces fall from: the eaves of the houses along the way, off the middle of the road.</summary>
    static void Falling(Transform root)
    {
        var t = EarthquakeSceneBuilder.New("Loose debris", root);
        var loose = t.gameObject.AddComponent<LooseDebris>();
        loose.pieces = new[] { "Debris_Cinder_Block", "Debris_Metal_Sheet", "Debris_Wood_Beam" }.Select(VehicleImporter.Prefab).Where(p => p != null).ToArray();
        foreach (var at in Along(22f, 24f, 0.1f, 7f))
        {
            var s = Put(t, "Eave", at);
            if (s != null) s.position += Vector3.up * 3.4f;
        }
    }

    /// <summary>Two tall columns on the skyline, far off and only looked at.</summary>
    static void Smoke(Transform root)
    {
        foreach (var at in new[] { L(300f, 150f), L(500f, 130f) })
        {
            var t = Put(root, "Far smoke", at, true);
            t.gameObject.AddComponent<SmokeColumn>().radius = 7f;
        }
    }

    // ------------------------------------------------------------------ sound

    static readonly Dictionary<QuakeSound, string[]> Clips = new Dictionary<QuakeSound, string[]>
    {
        { QuakeSound.Step, new[] { "Step_Dirt_1", "Step_Dirt_2", "Step_Dirt_3", "Step_Dirt_4" } },
        { QuakeSound.Thud, new[] { "Slab_Thud" } },
        { QuakeSound.EngineAmbulance, new[] { "Engine_Ambulance" } },
        { QuakeSound.EngineTruck, new[] { "Engine_FireTruck" } },
        { QuakeSound.EngineTractor, new[] { "Engine_Tractor" } },
        { QuakeSound.Siren, new[] { "Siren_Wail" } },
        { QuakeSound.Hose, new[] { "Hose_Water" } },
        { QuakeSound.Fire, new[] { "Fire_Crackle" } },
        { QuakeSound.Steam, new[] { "Steam_Hiss" } },
        { QuakeSound.Hydraulic, new[] { "Hydraulic_Lift" } },
        { QuakeSound.Rumble, new[] { "Quake_Rumble" } },
        { QuakeSound.Foreshock, new[] { "Quake_Foreshock" } },
        { QuakeSound.Debris, new[] { "Debris_Small_1", "Debris_Small_2", "Debris_Small_3" } },
        { QuakeSound.Trickle, new[] { "Debris_Trickle" } },
        { QuakeSound.Spark, new[] { "Power_Spark" } },
        { QuakeSound.Wind, new[] { "Wind_Dust" } },
        { QuakeSound.Birds, new[] { "Birds_Up" } },
        { QuakeSound.Collapse, new[] { "Sfx_Collapse" } },
        { QuakeSound.Creak, new[] { "Sfx_Creak" } },
        { QuakeSound.Dogs, new[] { "Sfx_DogBark" } },
        { QuakeSound.PowerOut, new[] { "Sfx_PowerOut" } },
        { QuakeSound.BlockIn, new[] { "Kalso_In" } },
        { QuakeSound.Slip, new[] { "Slip_Crack" } },
        { QuakeSound.KnockWood, new[] { "Knock_Wood" } },
        { QuakeSound.KnockMetal, new[] { "Knock_Metal" } },
        { QuakeSound.KnockConcrete, new[] { "Knock_Concrete" } },
    };

    static AudioClip Clip(string name)
    {
        var own = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + name + ".wav") ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fire/" + name + ".wav");
        if (own != null) return own;
        // The four the intro already has.
        var found = AssetDatabase.FindAssets(name + " t:AudioClip").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == name);
        if (found == null) Debug.LogWarning("QuakeStreet: there is no sound called " + name + ".");
        return found != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(found) : null;
    }

    /// <summary>The sounds of the scene. A mission's own set goes on top of the ones they all share.</summary>
    internal static void Sounds(string folder = AudioFolder, Dictionary<QuakeSound, string[]> more = null)
    {
        // One channel, since they are heard from a place; the long ones packed, the short ones ready at once.
        foreach (var path in AssetDatabase.FindAssets("t:AudioClip", new[] { folder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var import = (AudioImporter)AssetImporter.GetAtPath(path);
            if (import.forceToMono) continue;
            import.forceToMono = true;
            var how = import.defaultSampleSettings;
            bool isLong = AssetDatabase.LoadAssetAtPath<AudioClip>(path).length > 2f;
            how.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            how.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            how.quality = 0.55f;
            import.defaultSampleSettings = how;
            import.SaveAndReimport();
        }
        var s = new GameObject("Quake Sounds", typeof(QuakeSounds)).GetComponent<QuakeSounds>();
        foreach (var c in more == null ? Clips : Clips.Concat(more)) s.entries.Add(new QuakeSounds.Entry { sound = c.Key, clips = c.Value.Select(Clip).Where(x => x != null).ToArray() });
    }
}
