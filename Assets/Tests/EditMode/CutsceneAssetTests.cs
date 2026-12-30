using System.Linq;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

/// <summary>
/// The cinematics as built (Bayanihan > Cutscenes > Build ...): the Timelines have the right tracks, lengths and beats,
/// every camera clip and signal resolves, the scenes' references are all set, they are in the build, and every
/// placeholder sound and model is in its slot. Nothing here plays; PlayMode tests do that.
/// </summary>
public class CutsceneAssetTests
{
    static TimelineAsset Load(string path)
    {
        var t = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
        Assert.IsNotNull(t, path + " (run its builder)");
        return t;
    }

    [Test]
    public void The_intro_timeline_is_fifty_to_fifty_eight_seconds_with_five_beats_in_order()
    {
        var t = Load(IntroCutsceneBuilder.TimelinePath);
        Assert.That(t.duration, Is.InRange(50.0, 58.0), "the story intro: about a minute, under CutsceneHold's 60 s safety limit");
        var tracks = t.GetOutputTracks().ToList();
        Assert.IsTrue(tracks.OfType<CinemachineTrack>().Any(), "cameras");
        Assert.IsTrue(tracks.OfType<FloodLevelTrack>().Any(), "flood level");
        Assert.IsTrue(tracks.OfType<StormTrack>().Any(), "storm");
        Assert.IsTrue(tracks.OfType<SubtitleTrack>().Any(), "subtitles");
        Assert.IsTrue(tracks.OfType<AudioTrack>().Any(), "sound");

        var emitters = t.markerTrack.GetMarkers().OfType<SignalEmitter>().ToList();
        Assert.IsTrue(emitters.All(e => e.asset != null), "every signal emitter has its signal");
        var beats = emitters.Where(e => e.asset.name.StartsWith("Beat_")).OrderBy(e => e.time).ToList();
        CollectionAssert.AreEqual(Enumerable.Range(1, IntroCutsceneBuilder.Beats.Length).Select(i => "Beat_" + i), beats.Select(b => b.asset.name));
        for (int i = 0; i < beats.Count; i++)
            Assert.AreEqual(IntroCutsceneBuilder.Beats[i].start, beats[i].time, 0.05, "beat " + (i + 1) + " starts on its table time");

        // lightning never flashes more than three times a second: the cues are kept at least a third of a second apart
        var strikes = emitters.Where(e => e.asset.name == "Cue_Lightning").OrderBy(e => e.time).Select(e => e.time).ToList();
        Assert.GreaterOrEqual(strikes.Count, 3, "the storm has lightning");
        for (int i = 1; i < strikes.Count; i++) Assert.Greater(strikes[i] - strikes[i - 1], 0.34, "lightning at " + strikes[i] + " s follows too soon");
        foreach (var name in new[] { "Cast_Show_HomeAll", "Cast_Show_Hall", "Cue_PhotoDrop", "Cue_ShantyFall", "Cue_PowerOut", "Cue_TitleHit" })
            Assert.IsTrue(emitters.Any(e => e.asset.name == name), "the film cues " + name);

        // the siren turns and sounds for as long as its shot shows it, and the hall's crew is gone when the boat, with one of them in it, is shown
        double Ends(TrackAsset track, string clip) => track.GetClips().Single(c => c.displayName == clip).end;
        double At(string cue) => emitters.Single(e => e.asset.name == cue).time;
        double cut = Ends(tracks.OfType<CinemachineTrack>().Single(), "Shot_05a_HallSiren");
        Assert.AreEqual(cut, At("Cue_Siren_Off"), 0.05, "the siren's light goes out with its shot");
        Assert.AreEqual(cut, tracks.OfType<AudioTrack>().Single(a => a.name == "Siren").GetClips().Max(c => c.end), 0.05, "and so does its sound");
        Assert.AreEqual(cut, At("Cast_Hide_Hall"), 0.05, "nobody is on the balcony and in the boat at once");

        // the flood ends at mission level, so the hand-over has no jump
        var flood = tracks.OfType<FloodLevelTrack>().First().GetClips().OrderBy(c => c.end).Last();
        Assert.AreEqual(0f, ((FloodLevelClip)flood.asset).to, 1e-4f);
        Assert.AreEqual(t.duration, flood.end, 0.01, "and holds there to the end");
    }

    [Test]
    public void The_menu_timeline_loops_about_every_twenty_seconds_through_five_shots()
    {
        var t = Load(MenuCinematicBuilder.TimelinePath);
        Assert.That(t.duration, Is.InRange(18.0, 22.0));
        var shots = t.GetOutputTracks().OfType<CinemachineTrack>().Single().GetClips().ToList();
        Assert.AreEqual(MenuCinematicBuilder.Shots.Length + 1, shots.Count, "five shots and the loop-in");
        Assert.AreEqual(t.duration, shots.Max(c => c.end), 0.01, "a camera to the very end");
    }

    [Test]
    public void The_intro_scene_has_every_reference_and_every_camera_clip_resolves()
    {
        var scene = EditorSceneManager.OpenScene(IntroCutsceneBuilder.ScenePath, OpenSceneMode.Additive);
        try
        {
            var intro = Find<IntroCutscene>(scene);
            Assert.IsNotNull(intro);
            Assert.IsNotNull(intro.manager, "manager");
            Assert.IsNotNull(intro.cues, "cues");
            Assert.IsNotNull(intro.settle, "the last shot");
            Assert.IsNotNull(intro.debris, "debris pool");
            Assert.IsNotNull(intro.siren, "siren");
            Assert.IsNotNull(intro.look, "look volume");
            Assert.IsNotNull(intro.castRoot, "the cast");
            Assert.IsNotNull(intro.photo, "the photo");
            Assert.IsNotNull(intro.shanty, "the shanty");
            Assert.IsNotNull(intro.tricycle, "the tricycle");
            foreach (var group in new[] { "HomeAll", "RoofNena", "RoofBen", "RoofJoy", "WaterJoy", "PostBen", "Hall", "Beacon" })
                Assert.IsNotNull(intro.castRoot.Find(group), "cast group " + group);
            Assert.GreaterOrEqual(intro.castRoot.GetComponentsInChildren<CharacterSpot>(true).Length, 11, "the family in each place and the crew");
            Assert.IsTrue(intro.shots.Length >= 15 && intro.shots.All(s => s != null), "shots");
            Assert.IsTrue(intro.debris.extraKinds.Length >= 6 && intro.debris.extraKinds.All(k => k != null), "six kinds of rubbish");
            AssertShotsResolve(intro.manager.GetComponent<PlayableDirector>());

            // Film props have no colliders, so only their own shapes tell whether they stand in each other or round a camera.
            var shanty = Shape(intro.shanty);
            var tricycle = Shape(intro.tricycle);
            Assert.IsFalse(shanty.Intersects(tricycle), "the tricycle stands in the shanty");
            foreach (var move in intro.shots.Select(s => s.GetComponent<ShotMove>()))
            foreach (var eye in new[] { move.fromPosition, move.toPosition })
                Assert.IsFalse(shanty.Contains(eye) || tricycle.Contains(eye), move.name + " is filmed from inside a prop");
            Assert.Greater(intro.castRoot.Find("Beacon").Cast<Transform>().Max(t => t.localScale.x), 2f, "the light Lola Nena sees has a glow that shows from 70 m");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    static Bounds Shape(Component prop)
    {
        var parts = prop.GetComponentsInChildren<Renderer>();
        var all = parts[0].bounds;
        foreach (var r in parts) all.Encapsulate(r.bounds);
        return all;
    }

    [Test]
    public void The_menu_scene_is_bound_to_its_own_camera_and_storm()
    {
        var scene = EditorSceneManager.OpenScene(MenuCinematicBuilder.ScenePath, OpenSceneMode.Additive);
        try
        {
            var menu = Find<MenuCinematic>(scene);
            Assert.IsNotNull(menu);
            Assert.IsNotNull(menu.manager);
            Assert.IsNotNull(menu.weather);
            Assert.IsTrue(menu.manager.loop);
            var director = menu.manager.GetComponent<PlayableDirector>();
            foreach (var track in ((TimelineAsset)director.playableAsset).GetOutputTracks())
                if (track is CinemachineTrack || track is StormTrack)
                    Assert.IsNotNull(director.GetGenericBinding(track), track.name + " is bound");
            AssertShotsResolve(director);
            Assert.GreaterOrEqual(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CharacterSpot>()).Count(), 7, "the crew");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void Both_cutscene_scenes_are_in_the_build()
    {
        var paths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
        CollectionAssert.Contains(paths, IntroCutsceneBuilder.ScenePath);
        CollectionAssert.Contains(paths, MenuCinematicBuilder.ScenePath);
    }

    [Test]
    public void Every_placeholder_sound_and_model_is_in_its_slot()
    {
        var a = Resources.Load<CutsceneAssets>(CutsceneAssets.ResourcePath);
        Assert.IsNotNull(a, "Resources/" + CutsceneAssets.ResourcePath + " (Bayanihan > Cutscenes > Build Audio)");
        Assert.IsNotNull(a.mixer, "mixer");
        Assert.IsNotNull(a.music); Assert.IsNotNull(a.sfx); Assert.IsNotNull(a.ambience); Assert.IsNotNull(a.vo);
        foreach (var p in new[] { CutsceneAudio.MusicParam, CutsceneAudio.SfxParam, CutsceneAudio.AmbienceParam, CutsceneAudio.VoParam })
            Assert.IsTrue(a.mixer.GetFloat(p, out _), p + " is exposed");
        foreach (var clip in new Object[] { a.rainLight, a.rainHeavy, a.tinDrips, a.waterRush, a.wind, a.siren, a.whoosh, a.splash,
                                             a.packRustle, a.packZip, a.packBuckle, a.packDenied, a.readyStamp, a.radioBulletin, a.musicCue })
            Assert.IsNotNull(clip);
        Assert.GreaterOrEqual(a.thunder.Length, 2);
        Assert.IsNotNull(a.backpack, "the dry-bag");
        foreach (RescueItemId id in System.Enum.GetValues(typeof(RescueItemId)))
            Assert.IsNotNull(a.ItemModel(id), "a model for " + id);
    }

    [Test]
    public void The_lightning_limit_and_quality_presets_keep_their_promises()
    {
        Assert.AreEqual(3, FlashLimiter.MaxPerSecond);
        Assert.LessOrEqual(CinematicQuality.High.debrisCap, 40);
        Assert.That(CinematicQuality.High.rainRate, Is.InRange(5000f, 8000f));
        Assert.Less(CinematicQuality.Low.rainRate, CinematicQuality.Medium.rainRate);
        Assert.Less(CinematicQuality.Medium.rainRate, CinematicQuality.High.rainRate);
    }

    static void AssertShotsResolve(PlayableDirector director)
    {
        var cm = ((TimelineAsset)director.playableAsset).GetOutputTracks().OfType<CinemachineTrack>().Single();
        foreach (var clip in cm.GetClips())
        {
            var shot = (CinemachineShot)clip.asset;
            var cam = director.GetReferenceValue(shot.VirtualCamera.exposedName, out bool valid);
            Assert.IsTrue(valid && cam != null, clip.displayName + " has its camera");
        }
    }

    static T Find<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();
}
