using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

/// <summary>
/// Bayanihan > Cutscenes > Build Menu Cinematic: Scene_MenuCinematic, the main menu's looping storm. It copies a slice
/// of the real Mabuhay map round the boat's start (houses, walls, trees, props, roads, the live wire; every mesh and
/// material is the map's own asset, referenced, not duplicated), the flood, the storm, the sky and light, adds the crew
/// as character spots, and writes a ~20 s Timeline of five shots that loops with a crossfade from the last into the
/// first. MabuhayGameplay is only read.
/// </summary>
public static class MenuCinematicBuilder
{
    public const string Folder = CutsceneKit.Root + "/MainMenu";
    public const string ScenePath = Folder + "/Scene_MenuCinematic.unity";
    public const string TimelinePath = Folder + "/Timelines/Cut_Menu_Loop.playable";
    public const string SignalFolder = CutsceneKit.Root + "/Intro/Signals";
    const string MapScene = "Assets/Scenes/Maps/MabuhayGameplay.unity";

    public const double Length = 20.0;
    /// <summary>The still frame Reduce Motion holds on: the team against the break in the clouds.</summary>
    public const double StillFrame = 17.6;

    /// <summary>The five shots (seconds): retime here. The loop-in (19.2..20) is the first shot's opening frame.</summary>
    public static readonly (string name, double start, double end)[] Shots =
    {
        ("Cut_Menu_01_RainOverRooftops", 0.0, 4.0),
        ("Cut_Menu_02_BoatInFloodedStreet", 4.0, 8.0),
        ("Cut_Menu_03_FlashlightRescue", 8.0, 12.0),
        ("Cut_Menu_04_LiveWireStop", 12.0, 16.0),
        ("Cut_Menu_05_TeamCloudBreak", 16.0, 20.0),
    };

    // Chosen on the map when it was drawn at twice real size; moved with it (MabuhayGameplayBuilder.MapScale).
    static readonly Vector3 Centre = new Vector3(-140f * MabuhayGameplayBuilder.MapScale / 2f, 0f, -40f * MabuhayGameplayBuilder.MapScale / 2f);
    // How far round the centre houses, trees and props are copied, and how far the flat layers (ground, roads, lot
    // tints) are cut out to: the storm's fog hides what lies past them. At real size a slice holds four times the
    // houses it did at twice real size, so it is smaller than the 85 m it was then.
    const float Radius = 51f;
    const float FlatRadius = 130f;
    const string SliceMeshes = Folder + "/Models/MapSlice_Meshes.asset";
    // Paths under the map's root (MapGroups). The landmarks without their floating name signs; the roads' surfaces
    // without their street furniture, which is copied near the centre like the houses.
    static readonly string[] CopyGroups = { MapGroups.Residential, MapGroups.Commercial, MapGroups.Landmarks, MapGroups.CompoundWalls,
                                            MapGroups.StreetFurniture, "Foliage", "Props" };
    static readonly string[] CopyWhole = { MapGroups.Ground, MapGroups.Terrain + "/Areas", MapGroups.Roads };
    static readonly string[] SkipInGroups = { "Signs", "Compound Walls", "Street Furniture" };

    [MenuItem("Bayanihan/Cutscenes/Build Menu Cinematic", false, 62)]
    public static void BuildFromMenu() => Debug.Log("MenuCinematicBuilder: " + Build());

    public static string Build()
    {
        if (EditorApplication.isPlaying) return "stop Play mode first";
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
        CutsceneKit.EnsureFolder(Folder + "/Timelines");

        var map = EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Single);
        var boat = Object.FindFirstObjectByType<SimpleBoat>();
        var boatStart = boat != null ? boat.transform.position : new Vector3(-160f, 0f, -37f);
        var tessa = GameObject.Find("Anchor_tessa")?.transform.position ?? new Vector3(-67f, 5f, -43f);
        var wireZone = Object.FindObjectsByType<LiveWireZone>(FindObjectsSortMode.None)
                             .OrderBy(z => Vector3.Distance(z.transform.position, Centre)).FirstOrDefault();
        var wire = wireZone != null ? wireZone.transform.position : new Vector3(-123f, 0f, -22f);
        var lighting = (sky: RenderSettings.skybox, fog: RenderSettings.fog, fogColor: RenderSettings.fogColor, fogMode: RenderSettings.fogMode,
                        fogDensity: RenderSettings.fogDensity, ambientMode: RenderSettings.ambientMode, ambientIntensity: RenderSettings.ambientIntensity,
                        ambientLight: RenderSettings.ambientLight, sunName: RenderSettings.sun != null ? RenderSettings.sun.name : null);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var root = new GameObject("MenuCinematic").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        sliceBundle = null;
        var world = new GameObject("MapSlice").transform;
        world.SetParent(root, false);

        // ---------------- the slice of the map
        int copied = 0, tris = 0;
        var mock = GameObject.Find("BarangayMock").transform;
        foreach (var path in CopyWhole.Concat(CopyGroups))
        {
            var group = mock.Find(path);
            if (group == null) continue;
            bool whole = CopyWhole.Contains(path);
            var holder = new GameObject(path.Replace('/', ' ')).transform;
            holder.SetParent(world, false);
            foreach (Transform piece in group)
            {
                if (SkipInGroups.Contains(piece.name)) continue;
                if (whole) CopyCropped(piece, holder, ref copied, ref tris);
                else CopyNear(piece, holder, ref copied, ref tris, single: true);
            }
        }
        // the live wire and its posts (the hazard's own art)
        if (wireZone != null)
        {
            var w = Object.Instantiate(wireZone.gameObject, world);
            w.name = "LiveWire";
            w.transform.SetPositionAndRotation(wireZone.transform.position, wireZone.transform.rotation);
            Strip(w);
        }
        foreach (var name in new[] { "Water", "Typhoon", "Directional Light", "Global Volume", "Main Camera" })
        {
            var src = GameObject.Find(name);
            if (src == null) continue;
            var copy = Object.Instantiate(src, root);
            copy.name = name;
            copy.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            if (name == "Water") foreach (var c in copy.GetComponents<Collider>()) Object.DestroyImmediate(c);
        }
        var weather = root.Find("Typhoon")?.GetComponent<TyphoonWeather>();
        var mainCam = root.Find("Main Camera");
        var brain = mainCam != null ? mainCam.GetComponent<CinemachineBrain>() : null;
        if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        // boat
        var boatRig = new GameObject("BoatRig").transform;
        boatRig.SetParent(root, false);
        if (boat != null)
        {
            var b = Object.Instantiate(boat.gameObject, boatRig);
            b.name = "Boat";
            b.transform.localPosition = Vector3.zero;
            b.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(boat.LocalBow));      // the bow along the rig's +Z, whichever way the model is made
            Strip(b);
        }
        boatRig.gameObject.AddComponent<FloatOnWater>().offset = (boat != null ? boatStart.y : 0.05f) - 0.25f;      // a hull with its crew sits in the water, not on it

        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = lighting.sky;
        RenderSettings.fog = lighting.fog;
        RenderSettings.fogColor = lighting.fogColor;
        RenderSettings.fogMode = lighting.fogMode;
        RenderSettings.fogDensity = lighting.fogDensity;
        RenderSettings.ambientMode = lighting.ambientMode;
        RenderSettings.ambientIntensity = lighting.ambientIntensity;
        RenderSettings.ambientLight = lighting.ambientLight;
        var sun = root.Find("Directional Light")?.GetComponent<Light>();
        if (sun != null) RenderSettings.sun = sun;

        // ---------------- director
        var directorGo = new GameObject("MenuDirector");
        directorGo.transform.SetParent(root, false);
        var director = directorGo.AddComponent<PlayableDirector>();
        director.playOnAwake = false;
        var manager = directorGo.AddComponent<CutsceneManager>();
        manager.cutsceneName = "Cut_Menu_Loop";
        manager.loop = true;
        manager.letterbox = false;
        manager.skippable = false;
        manager.playOnStart = false;
        manager.stillFrame = StillFrame;
        manager.overlayOrder = -10;
        directorGo.AddComponent<CutsceneCueReceiver>().weather = weather;
        var cinematic = directorGo.AddComponent<MenuCinematic>();
        cinematic.manager = manager;
        cinematic.weather = weather;
        cinematic.skybox = lighting.sky;
        cinematic.fog = lighting.fog;
        cinematic.fogColor = lighting.fogColor;
        cinematic.fogMode = lighting.fogMode;
        cinematic.fogDensity = lighting.fogDensity;
        cinematic.ambientMode = lighting.ambientMode;
        cinematic.ambientIntensity = lighting.ambientIntensity;
        cinematic.ambientLight = lighting.ambientLight;
        cinematic.sun = sun;
        AssetDatabase.DeleteAsset(TimelinePath);
        var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, TimelinePath);
        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        timeline.fixedDuration = Length;
        director.playableAsset = timeline;

        // ---------------- the boat's run and the crew
        var heading = boat != null ? boat.HeadingForward : Vector3.back;  // up the open street, the way the mission starts
        var right = Vector3.Cross(Vector3.up, heading);
        var p1 = boatStart - heading * 2f;
        var p2 = boatStart + heading * 14f;
        var boatMove = boatRig.gameObject.AddComponent<ShotMove>();
        boatMove.director = director;
        boatMove.start = 3.6; boatMove.end = 8.2;
        boatMove.fromPosition = new Vector3(p1.x, 0f, p1.z); boatMove.toPosition = new Vector3(p2.x, 0f, p2.z);
        boatMove.fromEuler = boatMove.toEuler = Quaternion.LookRotation(heading).eulerAngles;
        boatMove.ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
        boatRig.position = boatMove.fromPosition;
        boatRig.rotation = Quaternion.LookRotation(heading);

        var crew = new GameObject("Crew").transform;
        crew.SetParent(root, false);
        CharacterSpot Spot(string name, Transform parent, Vector3 local, Vector3 lookDir, string id, CharacterPose pose, PoseOverlay o, bool world = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (world) { go.transform.position = local; go.transform.rotation = Quaternion.LookRotation(lookDir); }
            else { go.transform.localPosition = local; go.transform.localRotation = Quaternion.LookRotation(lookDir); }
            var s = go.AddComponent<CharacterSpot>();
            s.id = id; s.pose = pose; s.overlays = o;
            return s;
        }
        Transform Mark(string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(boatRig, false);
            t.localPosition = local;
            return t;
        }
        // On the Timeline from one time to another only.
        void Between(string name, GameObject go, double from, double to)
        {
            var track = timeline.CreateTrack<ActivationTrack>(null, name);
            track.postPlaybackState = ActivationTrack.PostPlaybackState.Inactive;
            director.SetGenericBinding(track, go);
            var clip = track.CreateDefaultClip(); clip.start = from; clip.duration = to - from;
        }

        // The boat's own measures, bow to +Z (from the model): the deck is at 0.30, the tubes are 0.66 high, 0.76 from the middle on the
        // inside and 1.27 on the outside; the bench is at z -0.30 to 0.04, the lifebuoy in front of it, and the tiller ends at (-0.40, 0.665, -1.19).
        // The pilot sits low on a box beside the tiller: from up on the tube an arm does not reach it.
        CutsceneKit.Part(boatRig, PrimitiveType.Cube, new Vector3(-0.57f, 0.41f, -1.46f), new Vector3(0.24f, 0.22f, 0.3f), CutsceneKit.Lit("Mat_GearCrate", new Color(0.3f, 0.33f, 0.28f)));
        var pilot = Spot("Pilot_C21", boatRig, new Vector3(-0.62f, 0.52f, -1.46f), Vector3.forward, "C21", CharacterPose.Idle, PoseOverlay.Seated | PoseOverlay.HoldTiller);
        pilot.thighBend = 112f; pilot.shinBend = 108f;
        pilot.tillerHand = Mark("Tiller", new Vector3(-0.4f, 0.68f, -1.2f));

        // A rescuer on her knees at the tube, behind the bench: under way with both hands on it, then leaning out to the child.
        const float at = -0.66f;                                                  // how far along the boat the two meet
        const double arrives = 8.0;                                               // the cut to the rescue
        var face = Mark("ChildFace", new Vector3(-1.5f, 0.68f, at));
        CharacterSpot Kneels(string name, Transform left, Transform right2, Transform look)
        {
            var s = Spot(name, boatRig, new Vector3(-0.66f, 0.3f, at), Vector3.left, "C24", CharacterPose.Idle, PoseOverlay.HoldOn);
            s.onKnees = true; s.lean = 26f;
            s.leftHand = left; s.rightHand = right2; s.lookAt = look;
            return s;
        }
        var rides = Kneels("Rescuer_C24_UnderWay", Mark("TubeL", new Vector3(-1.06f, 0.74f, at - 0.17f)), Mark("TubeR", new Vector3(-1.06f, 0.74f, at + 0.17f)),
                           Mark("Ahead", new Vector3(-3f, 1f, 3f)));
        var reaches = Kneels("Rescuer_C24", Mark("ReachL", new Vector3(-1.33f, 0.84f, at - 0.13f)), Mark("ReachR", new Vector3(-1.33f, 0.84f, at + 0.13f)), face);
        Between("Rescuer under way", rides.gameObject, 0, arrives);
        Between("Rescuer reaches", reaches.gameObject, arrives, Length);

        // The child waves until the boat is there, then has hold of both her hands: wrists a hand apart, so that the hands meet. Then he moves
        // with the boat, or the waves would pull the two apart.
        var waves = Spot("Child_C03_Waving", root, p2 - right * 1.9f, right, "C03", CharacterPose.Float, PoseOverlay.WaveForHelp, world: true);
        waves.floatOnWater = true;
        waves.floatOffset = -0.6f;
        var child = Spot("Child_C03", boatRig, new Vector3(-1.52f, -0.285f, at), Vector3.right, "C03", CharacterPose.Float, PoseOverlay.HoldOn);
        child.leftHand = Mark("ChildHandL", new Vector3(-1.41f, 0.755f, at + 0.13f));
        child.rightHand = Mark("ChildHandR", new Vector3(-1.41f, 0.755f, at - 0.13f));
        child.lookAt = Mark("RescuerFace", new Vector3(-1.07f, 1.4f, at));
        Between("Child waves", waves.gameObject, 0, arrives);
        Between("Child is held", child.gameObject, arrives, Length);

        // the lamp on her helmet, on the child
        var torch = new GameObject("Flashlight").AddComponent<Light>();
        torch.transform.SetParent(boatRig, false);
        torch.transform.localPosition = new Vector3(-0.95f, 1.6f, at);
        torch.transform.localRotation = Quaternion.LookRotation(face.localPosition - torch.transform.localPosition);
        torch.type = LightType.Spot; torch.color = new Color(1f, 0.93f, 0.78f); torch.intensity = 6f; torch.range = 14f; torch.spotAngle = 40f;      // half as bright as from arm's length: it is nearer
        torch.shadows = LightShadows.None;

        // at the wire: a rescuer in the water, arm up, warning the boat off
        var warnAt = wire + new Vector3(-6f, 0f, -4.5f);
        var warn = Spot("Warning_C22", root, Street(warnAt), Flat(boatStart - warnAt), "C22", CharacterPose.Idle, PoseOverlay.WaveForHelp, world: true);
        var fx = new GameObject("Effects").transform; fx.SetParent(root, false);
        var add = CutsceneKit.ParticleMaterial("Mat_ParticleAdd", additive: true);
        var soft = CutsceneKit.ParticleMaterial("Mat_ParticleSoft");
        var toCam = Flat(wire - warnAt);
        var sparkAt = new Vector3(warnAt.x, 0f, warnAt.z) + toCam * 2.6f + Vector3.Cross(Vector3.up, toCam) * 0.8f;
        var poleAt = sparkAt + Vector3.Cross(Vector3.up, toCam) * 4.5f + toCam * 1.0f;
        var concrete = CutsceneKit.Lit("Mat_PoleConcrete", new Color(0.62f, 0.62f, 0.6f));
        var cableMat = CutsceneKit.Lit("Mat_Cable", new Color(0.05f, 0.05f, 0.05f), 0.5f);
        var cable = new GameObject("Prop_DownedWire").transform; cable.SetParent(root, false);
        CutsceneKit.Part(cable, PrimitiveType.Cylinder, new Vector3(poleAt.x, 3f, poleAt.z), new Vector3(0.32f, 4f, 0.32f), concrete);
        CutsceneKit.Part(cable, PrimitiveType.Cube, new Vector3(poleAt.x, 6.6f, poleAt.z), new Vector3(1.6f, 0.12f, 0.12f), concrete,
                         Quaternion.LookRotation(toCam).eulerAngles);
        var top = new Vector3(poleAt.x, 6.5f, poleAt.z);
        var sag = Vector3.Lerp(top, sparkAt, 0.55f) + Vector3.down * 0.8f;
        foreach (var (a0, a1) in new[] { (top, sag), (sag, sparkAt) })
            CutsceneKit.Part(cable, PrimitiveType.Cylinder, (a0 + a1) * 0.5f, new Vector3(0.04f, Vector3.Distance(a0, a1) * 0.5f, 0.04f), cableMat,
                             Quaternion.FromToRotation(Vector3.up, a1 - a0).eulerAngles);
        wire = sparkAt;
        var sparks = CutsceneKit.Particles("FX_WireSparks", fx, wire + Vector3.up * 0.15f, add, new Color(1f, 0.85f, 0.45f, 1f), 70,
                                           new Vector2(0.15f, 0.45f), new Vector2(2f, 6f), new Vector2(0.03f, 0.08f), new Vector3(0.3f, 0.1f, 0.3f), 1.4f, 200);
        var sparkShape = sparks.shape; sparkShape.shapeType = ParticleSystemShapeType.Hemisphere; sparkShape.radius = 0.2f;
        var sparkLight = new GameObject("SparkLight").AddComponent<Light>();
        sparkLight.transform.SetParent(fx, false); sparkLight.transform.position = wire + Vector3.up * 0.6f;
        sparkLight.type = LightType.Point; sparkLight.color = new Color(0.75f, 0.85f, 1f); sparkLight.range = 9f; sparkLight.shadows = LightShadows.None;
        sparkLight.gameObject.AddComponent<LightFlicker>().baseIntensity = 2.5f;
        // Gone before the team's shot, where the wire would hang across the logo and the menu.
        // So is the man who warns of it: he stands in the team, too.
        sparks.transform.SetParent(cable, true); sparkLight.transform.SetParent(cable, true); warn.transform.SetParent(cable, true);
        Between("Downed Wire", cable.gameObject, 0, 16);
        var wake = CutsceneKit.Particles("FX_BoatWake", boatRig, Vector3.zero, soft, new Color(0.9f, 0.88f, 0.82f, 0.7f), 0,
                                         new Vector2(0.8f, 1.6f), new Vector2(0.5f, 1.5f), new Vector2(0.3f, 0.9f), new Vector3(1.4f, 0.1f, 0.3f), 0.2f, 300);
        wake.transform.localPosition = new Vector3(0f, 0.15f, -2f);
        var em = wake.emission; em.rateOverDistance = 10f;
        var spray = CutsceneKit.Particles("FX_BowSpray", boatRig, Vector3.zero, soft, new Color(0.92f, 0.92f, 0.9f, 0.8f), 0,
                                          new Vector2(0.3f, 0.7f), new Vector2(1.5f, 3.5f), new Vector2(0.08f, 0.25f), new Vector3(1.2f, 0.1f, 0.2f), 1f, 200);
        spray.transform.localPosition = new Vector3(0f, 0.3f, 1.8f);
        var sem = spray.emission; sem.rateOverDistance = 14f;
        CutsceneKit.Particles("FX_Mist", fx, Centre + new Vector3(0f, 1.5f, 0f), soft, new Color(0.75f, 0.78f, 0.8f, 0.14f), 6,
                              new Vector2(6f, 9f), new Vector2(0.2f, 0.6f), new Vector2(8f, 14f), new Vector3(110f, 2f, 90f), 0f, 70);

        // the team in the street, waist deep, against the sky
        var roof = new Vector3(p2.x, -1f, p2.z) + heading * 12f;
        var team = new GameObject("Team").transform; team.SetParent(root, false);
        var faceCam = -heading;
        string[] ids = { "C21", "C23", "C24", "C22" };
        for (int i = 0; i < ids.Length; i++)
        {
            var stands = Street(roof + Quaternion.LookRotation(faceCam) * new Vector3((i - 1.5f) * 0.95f, 0f, (i % 2) * 0.35f));
            Spot("Team_" + ids[i], team, stands, faceCam, ids[i], CharacterPose.Idle, i == 2 ? PoseOverlay.WaveForHelp : PoseOverlay.None, world: true);
        }

        // ---------------- shots
        var shotsRoot = new GameObject("Shots").transform; shotsRoot.SetParent(root, false);
        var focus = new GameObject("Focus").transform; focus.SetParent(shotsRoot, false);
        var cams = new List<CinemachineCamera>();
        void Add(string name, double s, double e, Vector3 a, Vector3 b, Transform look, float fov = 50f, bool hand = true) =>
            cams.Add(CutsceneKit.Shot(shotsRoot, name, director, s, e, a, b, look, fov, hand));

        var roofsFrom = Centre + new Vector3(-38f, 24f, -42f);
        var roofsLook = CutsceneKit.Focus(focus, "F_Roofs", Centre + new Vector3(12f, 0f, 10f));
        Add("Shot_01_RainOverRooftops", 0, 4, roofsFrom, Centre + new Vector3(-24f, 20f, -30f), roofsLook, 50f, false);
        var boatLook = CutsceneKit.Focus(focus, "F_BoatRun", Vector3.zero);
        boatLook.SetParent(boatRig, false); boatLook.localPosition = new Vector3(0f, 0.8f, 0.5f);
        // From the open water, with the houses behind the boat: on the other side the camera ran through them.
        Add("Shot_02_BoatInFloodedStreet", 4, 8, p1 - right * 5.5f + heading * 3f + Vector3.up * 1.2f, p2 - right * 5f - heading * 1f + Vector3.up * 1.0f, boatLook, 45f);
        // From over the water and a little astern: the two hands between them, with the pilot clear of both.
        var rescueLook = CutsceneKit.Focus(focus, "F_Rescue", p2 - right * 1.05f - heading * 0.75f + Vector3.up * 0.75f);
        Add("Shot_03_FlashlightRescue", 8, 12, p2 - right * 3.6f - heading * 2.4f + Vector3.up * 1.3f, p2 - right * 3.3f - heading * 2.1f + Vector3.up * 1.15f, rescueLook, 38f);
        var wireLook = CutsceneKit.Focus(focus, "F_Warning", warnAt + Vector3.up * 0.9f);
        var wireCam = wire + toCam * 3.2f + Vector3.up * 0.9f;
        var side = Vector3.Cross(Vector3.up, toCam);
        Add("Shot_04_LiveWireStop", 12, 16, wireCam - side * 1.2f, wireCam - side * 0.4f, wireLook, 45f);
        var teamLook = CutsceneKit.Focus(focus, "F_Team", roof + Vector3.up * 2.2f);
        var teamCam = roof + faceCam * 6.5f + Vector3.up * 1.25f;
        Add("Shot_05_TeamCloudBreak", 16, 20, teamCam, teamCam + faceCam * -1.5f + Vector3.up * 0.6f, teamLook, 48f, false);
        Add("Shot_01_LoopIn", 19.2, 20, roofsFrom, roofsFrom, roofsLook, 50f, false);

        // Cameras track: the five shots, then the loop-in blending in under the last 0.8 s.
        var cmTrack = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
        director.SetGenericBinding(cmTrack, brain);
        for (int i = 0; i < cams.Count; i++)
        {
            var ms = cams[i].GetComponent<ShotMove>();
            var clip = cmTrack.CreateClip<CinemachineShot>();
            clip.start = ms.start;
            clip.duration = ms.end - ms.start;
            clip.displayName = i < Shots.Length ? Shots[i].name : "Cut_Menu_LoopIn";
            var shot = (CinemachineShot)clip.asset;
            shot.VirtualCamera.exposedName = GUID.Generate().ToString();
            director.SetReferenceValue(shot.VirtualCamera.exposedName, cams[i]);
        }

        // Storm: the rain over the roofs, the worst of it, the break in the clouds, and back for the loop.
        var storm = timeline.CreateTrack<StormTrack>(null, "Storm");
        director.SetGenericBinding(storm, weather);
        void Storm(double s, double e, float a, float b)
        {
            var c = storm.CreateClip<StormClip>(); c.start = s; c.duration = e - s;
            var st = (StormClip)c.asset; st.from = a; st.to = b;
        }
        Storm(0, 16, 0.82f, 0.86f);
        Storm(16, 18.6, 0.86f, 0.15f);
        Storm(18.6, 19.2, 0.15f, 0.15f);
        Storm(19.2, 20, 0.15f, 0.82f);

        CutsceneKit.Emit(timeline, SignalFolder, "Cue_Lightning", 1.6);
        CutsceneKit.Emit(timeline, SignalFolder, "Cue_Thunder", 2.2);
        CutsceneKit.Emit(timeline, SignalFolder, "Cue_Lightning", 13.2);
        CutsceneKit.Emit(timeline, SignalFolder, "Cue_Thunder", 13.6);
        EditorUtility.SetDirty(timeline);

        // Ambience under the menu music: rain and wind, playing on their own (a Timeline clip would restart each loop).
        var audioRoot = new GameObject("Ambience").transform; audioRoot.SetParent(root, false);
        var a = CutsceneAssets.Current;
        foreach (var (name, clip, vol) in new[] { ("Amb_RainHeavy", a.rainHeavy, 0.35f), ("Amb_Wind", a.wind, 0.25f) })
        {
            var src = CutsceneKit.Source(audioRoot, name, CutsceneAudio.Bus.Ambience);
            src.clip = clip; src.loop = true; src.playOnAwake = true; src.volume = vol;
        }

        // ---------------- save
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.CloseScene(scene, true);
        SceneManager.SetActiveScene(map);
        return "menu cinematic built: " + copied + " map pieces (" + tris + " triangles), " + cams.Count + " shots, " + Length + " s loop";
    }

    /// <summary>Copies the pieces of <paramref name="node"/> that stand in the slice, walking down until a piece is small
    /// enough to be one thing (a house, a tree, a pole), so a group that spans the map is not copied whole.</summary>
    static void CopyNear(Transform node, Transform into, ref int copied, ref int tris, bool single = false)
    {
        foreach (Transform piece in single ? new[] { node } : node.Cast<Transform>().ToArray())
        {
            if (!Bounds(piece, out var b)) continue;
            float reach = new Vector2(b.center.x - Centre.x, b.center.z - Centre.z).magnitude;
            if (reach > Radius + b.extents.magnitude) continue;                 // nothing of it is near
            if (Mathf.Max(b.extents.x, b.extents.z) > 30f && piece.childCount > 0) { CopyNear(piece, into, ref copied, ref tris); continue; }
            if (reach > Radius) continue;
            Copy(piece, into, ref copied, ref tris);
        }
    }

    /// <summary>
    /// Copies a flat layer that spans the whole map (the ground's chunks, the roads, the lot tints), cut down to the
    /// triangles within <see cref="FlatRadius"/> of the centre. The cut meshes are kept in one asset beside the scene.
    /// </summary>
    static void CopyCropped(Transform piece, Transform into, ref int copied, ref int tris)
    {
        if (!Bounds(piece, out var b)) return;
        if (new Vector2(b.center.x - Centre.x, b.center.z - Centre.z).magnitude > FlatRadius + b.extents.magnitude) return;
        Copy(piece, into, ref copied, ref tris);
        var copy = into.GetChild(into.childCount - 1);
        foreach (var mf in copy.GetComponentsInChildren<MeshFilter>())
        {
            var src = mf.sharedMesh;
            if (src == null) continue;
            tris -= src.triangles.Length / 3;
            var m = mf.transform.localToWorldMatrix;
            var verts = src.vertices;
            var cut = Object.Instantiate(src);
            cut.name = "Slice " + piece.name + " " + mf.name;
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var t = src.GetTriangles(sub);
                var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var c = m.MultiplyPoint3x4((verts[t[i]] + verts[t[i + 1]] + verts[t[i + 2]]) / 3f);
                    if (new Vector2(c.x - Centre.x, c.z - Centre.z).sqrMagnitude <= FlatRadius * FlatRadius) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                }
                cut.SetTriangles(keep, sub);
            }
            cut.RecalculateBounds();
            if (cut.triangles.Length == 0) { Object.DestroyImmediate(cut); Object.DestroyImmediate(mf.gameObject); continue; }
            AssetDatabase.AddObjectToAsset(cut, SliceBundle());
            mf.sharedMesh = cut;
            tris += cut.triangles.Length / 3;
        }
    }

    static MockMeshBundle sliceBundle;
    static MockMeshBundle SliceBundle()
    {
        if (sliceBundle != null) return sliceBundle;
        CutsceneKit.EnsureFolder(Folder + "/Models");
        sliceBundle = AssetDatabase.LoadAssetAtPath<MockMeshBundle>(SliceMeshes);
        if (sliceBundle != null)
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(SliceMeshes)) Object.DestroyImmediate(o, true);
        else
        {
            sliceBundle = ScriptableObject.CreateInstance<MockMeshBundle>();
            sliceBundle.note = "Generated by Bayanihan > Cutscenes > Build Menu Cinematic: the map's flat layers cut down to the menu's slice.";
            AssetDatabase.CreateAsset(sliceBundle, SliceMeshes);
        }
        return sliceBundle;
    }

    static void Copy(Transform piece, Transform into, ref int copied, ref int tris)
    {
        var copy = Object.Instantiate(piece.gameObject, into);
        copy.name = piece.name;
        copy.transform.SetPositionAndRotation(piece.position, piece.rotation);
        copy.transform.localScale = piece.lossyScale;
        Strip(copy);
        copied++;
        foreach (var mf in copy.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
    }

    static bool Bounds(Transform t, out Bounds b)
    {
        b = default;
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return true;
    }

    static bool Near(Transform piece)
    {
        var rs = piece.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return new Vector2(b.center.x - Centre.x, b.center.z - Centre.z).magnitude < Radius + b.extents.magnitude * 0.5f;
    }

    /// <summary>Only what is drawn: no colliders, bodies or game scripts (the menu is a backdrop).</summary>
    static void Strip(GameObject go)
    {
        // scripts first (several passes: one that another needs goes once its dependant has), then bodies and colliders
        for (int pass = 0; pass < 4; pass++)
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (m != null && !RequiredByAnother(m)) Object.DestroyImmediate(m);
        foreach (var j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
    }

    static bool RequiredByAnother(Component c)
    {
        foreach (var other in c.GetComponents<MonoBehaviour>())
        {
            if (other == null || other == c) continue;
            foreach (RequireComponent req in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((req.m_Type0 != null && req.m_Type0.IsInstanceOfType(c)) || (req.m_Type1 != null && req.m_Type1.IsInstanceOfType(c)) ||
                    (req.m_Type2 != null && req.m_Type2.IsInstanceOfType(c))) return true;
        }
        return false;
    }

    /// <summary>The street's own surface under (x, z), past anything that hangs over it: where feet go in the flood.</summary>
    static Vector3 Street(Vector3 at)
    {
        var hits = Physics.RaycastAll(new Vector3(at.x, 30f, at.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
                          .Where(h => h.point.y < -0.4f && h.collider.GetComponentInParent<WaterSurface>() == null && h.collider.attachedRigidbody == null)
                          .OrderBy(h => h.distance).ToArray();
        return hits.Length > 0 ? hits[0].point : new Vector3(at.x, -1f, at.z);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
