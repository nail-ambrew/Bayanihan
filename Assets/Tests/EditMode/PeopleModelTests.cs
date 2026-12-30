using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>The character model as the library knows it: who wears what in which mission, that everybody is whole, their levels of detail, and where a mask goes.</summary>
public class PeopleModelTests
{
    static MissionDefinition Mission(string mapId) => MapChoice.Find(mapId).LoadMission();

    static CharacterLibrary Library
    {
        get
        {
            var library = CharacterLibrary.Instance;
            Assert.IsNotNull(library, "run Bayanihan > Rebuild Character Library");
            return library;
        }
    }

    /// <summary>The library of the team's own people. While the old model of 30 is still in place there is nothing to check.</summary>
    static CharacterLibrary NewLibrary
    {
        get
        {
            var library = Library;
            if (!library.HasOutfits) Assert.Ignore("the library still holds the old model: import People/bayanihan_people.glb and run Bayanihan > Rebuild Character Library");
            return library;
        }
    }

    [TestCase("C21", "C31", "C35")]
    [TestCase("C22", "C32", "C36")]
    [TestCase("C23", "C33", "C37")]
    [TestCase("C24", "C34", "C38")]
    [TestCase("C16", "C16", "C16")]
    [TestCase("", "", "")]
    [TestCase(null, null, null)]
    public void The_crew_is_dressed_for_the_disaster_and_nobody_else_changes(string who, string quake, string fire)
    {
        Assert.AreEqual(quake, CharacterLibrary.Dressed(who, Mission(MapChoice.QuakeId)));
        Assert.AreEqual(fire, CharacterLibrary.Dressed(who, Mission(MapChoice.FireId)));
        Assert.AreEqual(who, CharacterLibrary.Dressed(who, Mission(MapChoice.MabuhayId)));
        Assert.AreEqual(who, CharacterLibrary.Dressed(who, Mission(MapChoice.ManilaId)));
        Assert.AreEqual(who, CharacterLibrary.Dressed(who, null));
    }

    [Test]
    public void The_library_finds_the_outfit_of_the_mission_that_was_picked_and_the_plain_id_stays_the_floods()
    {
        var library = Library;
        try
        {
            MapChoice.Select(MapChoice.FireId);
            Assert.AreEqual(library.HasOutfits ? "C38" : "C24", library.FindFor("C24").id);
            Assert.AreEqual("C24", library.Find("C24").id, "the menu's film and the flood's intro");
            Assert.AreEqual(CharacterCategory.Rescuer, library.RandomRescuer().category);
            MapChoice.Select(MapChoice.MabuhayId);
            Assert.AreEqual("C24", library.FindFor("C24").id);
            for (int i = 0; i < 20; i++) CollectionAssert.Contains(CharacterLibrary.Crew, library.RandomRescuer().id, "a hard hat in the boat");
        }
        finally { MapChoice.Reset(); }
    }

    [Test]
    public void All_fifty_are_there_with_all_their_clips_and_measures()
    {
        var library = NewLibrary;
        CollectionAssert.AreEquivalent(Enumerable.Range(1, 50).Select(i => "C" + i.ToString("00")), library.characters.Select(c => c.id));
        foreach (var c in library.characters)
        {
            foreach (var (name, clip) in new[] { ("Idle", c.idle), ("Walk", c.walk), ("Float", c.floating), ("Swim", c.swim), ("Run", c.run), ("IdleB", c.idleB), ("Talk", c.talk) })
            {
                Assert.IsNotNull(clip, c.nodeName + " has no " + name);
                Assert.IsTrue(clip.legacy, clip.name + " cannot be sampled: the model was imported with Mecanim clips");
                Assert.Greater(clip.length, 0.3f, clip.name);
            }
            Assert.IsNotEmpty(c.hipsBindingPath, c.nodeName);
            Assert.That(c.height, Is.InRange(0.8f, 1.95f), c.nodeName + "'s height");
            Assert.That(c.WalkPace, Is.InRange(0.35f, 2f), c.nodeName + " walks at that many m/s");
            Assert.Greater(c.RunPace, c.WalkPace, c.nodeName + " runs slower than they walk");
        }
        for (int i = 21; i <= 38; i++)
            if (i <= 24 || i >= 31) Assert.AreEqual(CharacterCategory.Rescuer, library.Find("C" + i).category, "C" + i);
    }

    [Test]
    public void Everybody_has_three_levels_of_detail_inside_the_budget_and_none_is_skinned_unseen()
    {
        var library = NewLibrary;
        var model = Object.Instantiate(library.sourceModel);
        try
        {
            foreach (var c in library.characters)
            {
                var person = CharacterRig.FindDeep(model.transform, c.nodeName);
                CharacterRig.AddLevels(person.gameObject, person, c);
                var group = person.GetComponent<LODGroup>();
                Assert.IsNotNull(group, c.nodeName + " has one mesh only");
                var levels = group.GetLODs();
                Assert.AreEqual(3, levels.Length, c.nodeName);
                Assert.AreEqual(0f, levels[2].screenRelativeTransitionHeight, "a resident may never vanish");
                int[] most = { 8000, 3000, 1100 };         // the art bible's 8,000, and a little over what the two others aim at
                for (int i = 0; i < 3; i++)
                {
                    var r = (SkinnedMeshRenderer)levels[i].renderers.Single();
                    long triangles = Enumerable.Range(0, r.sharedMesh.subMeshCount).Sum(s => (long)r.sharedMesh.GetIndexCount(s)) / 3;
                    Assert.LessOrEqual(triangles, most[i], r.name);
                    Assert.IsFalse(r.updateWhenOffscreen, r.name);
                    // The box it is culled by holds it: the importer's own lies a hip's height too high once it hangs on the hips.
                    var box = r.bounds;
                    box.Expand(0.02f);
                    var mesh = r.sharedMesh.bounds;
                    Assert.IsTrue(box.Contains(r.transform.TransformPoint(mesh.min)) && box.Contains(r.transform.TransformPoint(mesh.max)), r.name + " sticks out of its box " + r.bounds);
                }
            }
        }
        finally { Object.DestroyImmediate(model); }
    }

    [Test]
    public void Their_one_texture_is_a_file_of_the_project_compressed_for_phones_and_computers()
    {
        var material = NewLibrary.sourceModel.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial;
        var atlas = material.GetTexture("baseColorTexture");
        Assert.IsNotNull(atlas, "the model has lost its texture: reimport People/bayanihan_people.glb");
        string path = AssetDatabase.GetAssetPath(atlas);
        Assert.AreEqual("Assets/3D Models/People/people_atlas.png", path, "the texture inside a model is not compressed");
        Assert.IsEmpty(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(NewLibrary.sourceModel)).OfType<Texture>(), "the model still carries one of its own");
        var import = (TextureImporter)AssetImporter.GetAtPath(path);
        Assert.IsTrue(import.mipmapEnabled);
        foreach (var phone in new[] { "Android", "iPhone" }) Assert.AreEqual(TextureImporterFormat.ASTC_4x4, import.GetPlatformTextureSettings(phone).format, phone);
        Assert.AreEqual(TextureImporterFormat.BC7, import.GetPlatformTextureSettings("Standalone").format);
    }

    [Test]
    public void A_life_vest_goes_round_everybody_from_the_smallest_child_to_the_largest_grown_up()
    {
        foreach (var c in NewLibrary.characters)
        {
            Assert.AreEqual(5, c.torso?.Length, c.nodeName + " was not measured: run Bayanihan > Rebuild Character Library");
            var vest = LifeVest.For(c, 1f);
            Assert.LessOrEqual(vest.triangles.Length / 3, 200, c.nodeName);
            Vector3[] corners = vest.vertices, normals = vest.normals;
            for (int row = 0; row < 5; row++)
            {
                // Corners of this height only, so a big belly does not answer for the chest.
                var round = corners.Take(60).Skip(row * 12).Take(12).ToArray();
                Assert.Greater(round.Max(p => p.z), c.torso[row].z, c.nodeName + "'s front comes out at row " + row);
                Assert.Less(round.Min(p => p.z), c.torso[row].w, c.nodeName + "'s back comes out at row " + row);
                Assert.Greater(round.Max(p => p.x), c.torso[row].y * 0.95f, c.nodeName + "'s sides come out at row " + row);
            }
            Assert.Greater(vest.bounds.max.y, c.shoulder, c.nodeName + "'s straps are in the shoulders");
            for (int i = 0; i < 36; i++) Assert.Greater(Vector3.Dot(normals[i], new Vector3(corners[i].x, 0f, corners[i].z)), 0f, c.nodeName + "'s vest is inside out");
        }
        var nobody = new CharacterEntry { id = "Nobody" };
        Assert.Greater(LifeVest.For(nobody, -1f).bounds.size.x, 0.3f, "whoever was not measured gets a middling one");
    }

    [Test]
    public void Whoever_knows_no_mouth_has_the_old_models_and_a_mask_is_made_to_measure()
    {
        var plain = new CharacterEntry();
        Assert.AreEqual(CharacterPoses.MouthAt, plain.Mouth);
        Assert.AreEqual(1f, plain.HeadSize, 0.001f);
        Assert.AreEqual(1.5f, plain.WalkPace);
        foreach (var c in Library.characters)
        {
            Assert.That(c.HeadSize, Is.InRange(0.4f, 1.2f), c.nodeName + "'s mask");
            Assert.AreEqual(0f, c.Mouth.x, 0.01f, c.nodeName + "'s mouth is not in the middle");
        }
    }
}
