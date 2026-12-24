using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dresses the street after the shock: the two camps, broken road, leaning poles, spilled goods, neighbours, what the
/// aftershock brings down, and the spots loose pieces fall from. Nothing solid may stand in the protected areas: every solid
/// thing goes through <see cref="Put"/>, which refuses it there.
/// </summary>
public static class QuakeStreet
{
    const string RoadKit = "Assets/3D Models/RoadKit/", Props = "Assets/Prefabs/Props/", AudioFolder = "Assets/Audio/Earthquake/";

    static EarthquakeSceneBuilder.Site site;

    static QuakeRoute.Spot B(float s, float side, float turn = 0f) => new QuakeRoute.Spot(false, s, side, turn);
    static QuakeRoute.Spot M(float s, float side, float turn = 0f) => new QuakeRoute.Spot(true, s, side, turn);

    public static void Dress(EarthquakeSceneBuilder.Site at)
    {
        site = at;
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
    static Transform Put(Transform root, string name, QuakeRoute.Spot at, bool loose = false)
    {
        if (!loose && site.Protected(site.Flat(at))) { Debug.LogWarning("QuakeStreet: " + name + " would stand on protected ground and was left out."); return null; }
        var t = EarthquakeSceneBuilder.New(name, root);
        site.Place(t, at);
        return t;
    }

    static void Prop(Transform root, string prefab, QuakeRoute.Spot at, float scale = 1f)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prefab + ".prefab");
        if (asset == null) { Debug.LogWarning("QuakeStreet: there is no " + prefab + "."); return; }
        var t = Put(root, prefab, at);
        if (t == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, t);
        go.transform.localScale *= scale;
    }

    // ------------------------------------------------------------------ the camps

    static void Camps(Transform root)
    {
        // By the hall: everything stands against its front, east of the way in, so the way in and the vehicles stay clear.
        var medical = Put(root, "Field Medical Station", QuakeRoute.Places["Place_Medical"]);
        QuakeProps.Desk(medical, new Vector3(-3.6f, 0f, -0.9f), 0f);
        QuakeProps.Tent(medical, new Vector3(-4.2f, 0f, -1.6f), 0f, QuakeProps.Blue);
        QuakeProps.Tent(medical, new Vector3(4.4f, 0f, -1.6f), 0f, QuakeProps.Cream);
        QuakeProps.Mats(medical, new Vector3(4.4f, 0f, -1.6f), 0f, QuakeProps.Green);
        QuakeProps.Jugs(medical, new Vector3(-6.4f, 0f, -1.2f), 0f);
        QuakeProps.Sign(medical, new Vector3(6.9f, 0f, -0.4f), -12f, "FIELD MEDICAL STATION", QuakeProps.Red);

        var field = Put(root, "Evacuation Area", QuakeRoute.Places["Place_Field"]);
        QuakeProps.Sign(field, new Vector3(-4.4f, 0f, 1.6f), 14f, "EVACUATION AREA", QuakeProps.Green);
        QuakeProps.Tent(field, new Vector3(-3.4f, 0f, -5.5f), 6f, QuakeProps.Green, 4f, 3f);
        QuakeProps.Tent(field, new Vector3(3.6f, 0f, -6.2f), -8f, QuakeProps.Cream, 4f, 3f);
        const float court = 0.12f;             // the slab of the basketball court the mats are laid out on
        QuakeProps.Mats(field, new Vector3(-3.4f, court, -5.5f), 6f, QuakeProps.Blue);
        QuakeProps.Mats(field, new Vector3(3.6f, court, -6.2f), -8f, QuakeProps.Green);
        QuakeProps.Mats(field, new Vector3(0f, court, -8.6f), 0f, QuakeProps.Straw);
        QuakeProps.Belongings(field, new Vector3(-5.9f, 0f, -4.4f), 40f);
        QuakeProps.Belongings(field, new Vector3(6.3f, 0f, -4.9f), 160f);
        QuakeProps.Jugs(field, new Vector3(6.2f, 0f, -2.2f), -70f);
        Seated(field, "", new Vector3(-4.6f, 0f, -4.7f), 60f);
        Seated(field, "", new Vector3(-2.3f, 0f, -4.6f), -30f);
        Seated(field, "", new Vector3(3.2f, 0f, -5.2f), 10f);
        Seated(field, "", new Vector3(4.8f, 0f, -5.4f), -40f);
        Seated(field, "", new Vector3(0.2f, 0f, -8f), 0f);

        var exit = Put(root, "Hospital exit", QuakeRoute.Places["Place_Exit"], true);
        QuakeProps.Sign(exit, new Vector3(3.6f, 0f, 0.4f), -20f, "OSPITAL", QuakeProps.Red, 2f);
        // The road past it is closed to other traffic.
        foreach (float x in new[] { -2.4f, 2.4f }) QuakeStaging.Model(RoadKit + "Props/TrafficCone.glb", exit, new Vector3(x, 0f, -2.6f), 0f, false);
    }

    static void Seated(Transform on, string id, Vector3 at, float yaw)
    {
        var n = new GameObject("Neighbour", typeof(Neighbour)).GetComponent<Neighbour>();
        n.transform.SetParent(on, false);
        n.transform.localPosition = at;
        n.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        n.characterId = id;
        n.sits = true;
    }

    // ------------------------------------------------------------------ the road

    static void Road(Transform root)
    {
        void Decal(string name, QuakeRoute.Spot at)
        {
            var t = Put(root, name, at, true);              // paint on the carriageway, nothing that stands
            QuakeStaging.Model(RoadKit + "Damage/" + name + ".glb", t, new Vector3(0f, RoadBuilder.PaintY + 0.01f, 0f), 0f, false);      // the road lies above the ground a place is on
        }
        foreach (var (s, side, turn) in new[] { (160f, 0.6f, 20f), (118f, -0.8f, 200f), (98f, 0.4f, 70f), (93f, -1.4f, 150f), (68f, 0.8f, 10f), (62f, -0.8f, 95f), (47f, 0.3f, 210f), (41f, -1.2f, 30f), (28f, 0.2f, 120f), (12f, 0.4f, 0f) })
            Decal((int)(s + side) % 2 == 0 ? "Decal_Cracks_A" : "Decal_Cracks_B", B(s, side, turn));
        foreach (var (s, side, turn) in new[] { (176f, 0.5f, 40f), (184f, -0.6f, 100f), (196f, 0.8f, 10f), (205f, -0.5f, 160f), (209f, 0.7f, 80f), (228f, 0f, 60f) })
            Decal((int)s % 2 == 0 ? "Decal_Cracks_A" : "Decal_Cracks_B", M(s, side, turn));
        Decal("Decal_Pothole_Large", B(65f, 1f, 30f));
        Decal("Decal_Pothole_Medium", B(44.5f, -1f, 80f));
        Decal("Decal_Pothole_Medium", M(187f, 1f, 10f));
        Decal("Decal_Pothole_Large", M(206f, -1f, 200f));
        foreach (var at in new[] { B(67f, -1.1f, 8f), M(203f, 1.1f, -10f) })
        {
            var t = Put(root, "Lifted slab", at, true);
            QuakeProps.LiftedSlab(t, new Vector3(0f, RoadBuilder.CarriageY - 0.02f, 0f), 0f);
        }
        // Barriers keep people off the live line, on the side the crew comes from.
        foreach (var (at, yaw) in new[] { (M(211.4f, -3.7f, 90f), -6f) })
        {
            var t = Put(root, "Barrier", at);
            if (t != null) QuakeStaging.Model(RoadKit + "Props/Barrier_Sawhorse.glb", t, Vector3.zero, yaw, true);
        }
    }

    // ------------------------------------------------------------------ rubble, poles, goods

    static void Loose(Transform root)
    {
        // Rubble at the feet of the houses, off the carriageway. (Along the road, to the side, how large.)
        var heaps = new[]
        {
            B(114.5f, -6f, 15f), B(97f, -5.4f, 40f), B(83f, -6.4f, 200f), B(75f, -5.2f, 90f), B(57f, -5.4f, 10f), B(50f, -5.8f, 130f), B(64.5f, -8f, 70f),
            M(187f, 8.2f, 10f), M(229f, -5.6f, 160f), M(243f, 5.8f, 300f)
        };
        for (int i = 0; i < heaps.Length; i++) Prop(root, i % 2 == 0 ? "Concrete_Rubble_A" : "Concrete_Rubble_B", heaps[i], 0.8f + i % 3 * 0.15f);
        Prop(root, "Concrete_BlockStack_Half", B(67.5f, -8.4f, 25f));
        Prop(root, "Concrete_BlockStack_Low", M(193.4f, 7.6f, 70f));
        int sheet = 1;
        foreach (var at in new[] { B(112f, -5f, 60f), B(99.6f, -5.2f, 30f), B(82f, -5.2f, 80f), B(59.5f, -4.9f, 140f), B(22.5f, -4.8f, 200f), B(12.5f, -6.4f, 60f), M(194.2f, 4.1f, 15f), M(224.6f, 3.8f, 250f) })
            Prop(root, "RoofSheet_" + (sheet++).ToString("00"), at);

        // Outside Nida's store.
        var goods = Put(root, "Spilled goods", B(80.5f, -4.9f));
        if (goods != null) QuakeProps.Spilled(goods, Vector3.zero, 0f);
        var bags = Put(root, "Belongings", B(105.5f, -5.6f));
        if (bags != null) QuakeProps.Belongings(bags, Vector3.zero, 20f);

        // A jeepney with a wall down on its back.
        Prop(root, "Jeepney_jeepney_1_standard_stretched", M(198.5f, -2.5f, 90f));
        var wall = Put(root, "Wall on the jeepney", M(200.6f, -3.2f, 84f));
        if (wall != null) QuakeStaging.BlockWall(wall, new Vector3(3.2f, 1.9f, 0.15f), new Vector3(0f, 1.75f, 0f), Quaternion.Euler(-58f, 0f, 0f), 9);
        var tricycle = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Cutscenes/Intro/Prefabs/Prop_Tricycle.prefab");
        var stopped = Put(root, "Stopped tricycle", B(73.5f, -3.4f, 80f));
        if (tricycle != null && stopped != null) PrefabUtility.InstantiatePrefab(tricycle, stopped);

        // Poles that lean, with a wire that stirs.
        foreach (var (at, lean) in new[] { (B(63f, -5.2f, 90f), 9f), (B(47f, -3.9f, 90f), -8f), (M(218.5f, 4f, 90f), 11f) })
        {
            var t = Put(root, "Leaning pole", at);
            if (t == null) continue;
            var pole = QuakeStaging.Model(RoadKit + "Props/Pole_Utility_Wood.glb", t, new Vector3(0f, -0.15f, 0f), 0f, true);
            pole.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
            // The live line comes off the pole beside it.
            var top = at.mapalad ? GameObject.Find("Obstacles/Live line/Pole top") : null;
            if (top != null) top.transform.position = t.TransformPoint(Quaternion.Euler(0f, 0f, lean) * new Vector3(0.8f, 7.1f, 0f));
            var hang = EarthquakeSceneBuilder.New("Hanging wire", t);
            hang.localPosition = Quaternion.Euler(0f, 0f, lean) * new Vector3(0f, 6.6f, 0f);
            new QuakeProps().Box(QuakeProps.Black, new Vector3(0f, -1.3f, 0f), new Vector3(0.03f, 2.6f, 0.03f)).Make("Wire", hang, Vector3.zero, 0f, false);
            hang.gameObject.AddComponent<Sway>().shaken = 24f;
        }
    }

    // ------------------------------------------------------------------ people

    static void People(Transform root)
    {
        void Stand(QuakeRoute.Spot at, bool works = false)
        {
            var t = Put(root, "Neighbour", at);
            if (t != null) t.gameObject.AddComponent<Neighbour>().works = works;
        }
        // Watching from a safe distance, and one with his hands in the rubble: this is bayanihan.
        Stand(B(109f, -5.8f));
        Stand(B(110.2f, -6.2f));
        Stand(B(95.4f, -4.8f, 60f));
        Stand(B(57f, -4.4f, 180f), true);
        Stand(B(40.5f, -3.4f, 60f));
        Stand(B(11f, -5.6f, 60f));
        Stand(M(187.4f, 5.4f, -90f), true);
    }

    // ------------------------------------------------------------------ the aftershock's three events

    static void Events(Transform root)
    {
        // A wall that already leans falls outwards. It ends on the south edge of the street, with the rest of the road open.
        var wall = Put(root, "Aftershock wall", B(66f, -5f));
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
        var smoke = Put(root, "Aftershock smoke", B(60f, -24f));
        if (smoke != null)
        {
            var c = smoke.gameObject.AddComponent<Crumble>();
            c.at01 = 0.8f;
            c.smokeAt = smoke;
        }
        // The third, the tilted house, is a ruin: QuakeRuins sets it.
    }

    /// <summary>Where loose pieces fall from: the eaves of the houses along the way, off the middle of the road.</summary>
    static void Falling(Transform root)
    {
        var t = EarthquakeSceneBuilder.New("Loose debris", root);
        var loose = t.gameObject.AddComponent<LooseDebris>();
        loose.pieces = new[] { "Debris_Cinder_Block", "Debris_Metal_Sheet", "Debris_Wood_Beam" }.Select(VehicleImporter.Prefab).Where(p => p != null).ToArray();
        foreach (var at in new[] { B(96f, -4.4f), B(84f, -4.4f), B(74f, -4.3f), B(65f, -4.3f), B(56f, -4.3f), B(47f, -4.3f), B(33f, -4.3f), M(167f, 4.6f), M(182f, 4.4f), M(196f, 4.6f), M(203f, -4.6f), M(209f, 4.6f), M(229f, 4.6f) })
        {
            var s = Put(t, "Eave", at);
            if (s != null) s.position += Vector3.up * 3.4f;
        }
    }

    /// <summary>Two tall columns on the skyline, far off and only looked at.</summary>
    static void Smoke(Transform root)
    {
        foreach (var at in new[] { B(20f, -105f), M(300f, 60f) })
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
    };

    static AudioClip Clip(string name)
    {
        var own = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + name + ".wav");
        if (own != null) return own;
        // The four the intro already has.
        var found = AssetDatabase.FindAssets(name + " t:AudioClip").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == name);
        if (found == null) Debug.LogWarning("QuakeStreet: there is no sound called " + name + ".");
        return found != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(found) : null;
    }

    static void Sounds()
    {
        // One channel, since they are heard from a place; the long ones packed, the short ones ready at once.
        foreach (var path in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath))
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
        foreach (var c in Clips) s.entries.Add(new QuakeSounds.Entry { sound = c.Key, clips = c.Value.Select(Clip).Where(x => x != null).ToArray() });
    }
}
