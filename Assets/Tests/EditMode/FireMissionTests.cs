using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Fire Mission 1's data, held to the team's design (Docs/Systems/Fire Mission.md).</summary>
public class FireMissionTests
{
    static MissionDefinition Fire()
    {
        var def = MapChoice.Find(MapChoice.FireId).LoadMission();
        Assert.IsNotNull(def, "run Bayanihan > Fire > Build Mission 1 Asset");
        return def;
    }

    [SetUp]
    public void Take_the_mission() => MapChoice.Select(MapChoice.FireId);

    [TearDown]
    public void Put_back()
    {
        MapChoice.Reset();
        LoadoutState.Set(new RescueItemId[0]);
    }

    [Test]
    public void The_settings_are_the_designs()
    {
        var def = Fire();
        Assert.IsTrue(def.onLand);
        Assert.IsTrue(def.carryInArms);
        Assert.AreEqual(0.4f, def.fireStrength);
        Assert.AreEqual(150f, def.spreadSeconds);
        Assert.AreEqual(480f, def.timeLimit);
        Assert.AreEqual(0f, def.aftershockAt, "no aftershock in a fire");
        Assert.LessOrEqual(def.briefing.Length, 210, "the briefing box holds about 200 characters");
        StringAssert.EndsWith("Get out, stay out, call for help. Low and slow: crawl under smoke.", def.advice);
    }

    [TestCase("ana",    "Lopez",    Need.None,                 VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("bimbo",  "Lopez",    Need.Mask,                 VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("pacing", "Gonzalez", Need.Crowbar | Need.Mask,  VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("toto",   "Gonzalez", Need.FirstAid,             VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("rico",   "Aquino",   Need.Mask | Need.FirstAid, VehicleKind.Ambulance, 0.45f, Triage.Red)]
    [TestCase("liza",   "Aquino",   Need.Radio,                VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("celso",  "Rivera",   Need.Mask,                 VehicleKind.FireTruck, 1.00f, Triage.Green)]
    [TestCase("joan",   "Rivera",   Need.None,                 VehicleKind.FireTruck, 1.00f, Triage.Green)]
    [TestCase("jomar",  "Salazar",  Need.FirstAid,             VehicleKind.Ambulance, 0.80f, Triage.Yellow)]
    [TestCase("lyka",   "Salazar",  Need.None,                 VehicleKind.None,      1.00f, Triage.Green)]
    public void Each_resident_is_as_designed(string id, string household, Need needs, VehicleKind vehicles, float condition, Triage tag)
    {
        var def = Fire();
        var r = def.residents.Single(x => x.id == id);
        Assert.AreEqual(household, r.household);
        Assert.AreEqual(needs, r.needs);
        Assert.AreEqual(vehicles, r.vehicles);
        Assert.AreEqual(condition, r.startCondition, 1e-4f);
        Assert.AreEqual(tag, def.rules.TriageOf(def.rules.Urgency(r.startCondition, r.situation, r.category, r.Injured), false), "the tag at the start");
        Assert.IsTrue(r.situation.OnLand());
        Assert.AreEqual(id == "rico", r.overcome, "only Rico has to be carried");
        var entry = CharacterLibrary.Instance.Find(r.characterId);
        Assert.IsNotNull(entry, r.displayName);
        Assert.AreEqual(r.category, entry.category, r.displayName);
        foreach (var words in r.signs) Assert.LessOrEqual(words.Length, 22, words);
    }

    [Test]
    public void There_are_ten_in_five_households_and_one_ambulance_trip()
    {
        var def = Fire();
        Assert.AreEqual(10, def.residents.Select(r => r.id).Distinct().Count());
        Assert.AreEqual(10, def.residents.Select(r => r.characterId).Distinct().Count(), "nobody twice");
        Assert.AreEqual(5, def.Households().Count);
        Assert.AreEqual(2, def.residents.Count(r => (r.vehicles & VehicleKind.Ambulance) != 0));
        Assert.IsFalse(def.residents.Any(r => (r.vehicles & VehicleKind.Tractor) != 0), "there is no tractor here");
    }

    static string[] LockedOut(MissionDefinition def, IEnumerable<RescueItemId> pack)
    {
        LoadoutState.Set(pack.ToArray());
        var go = new GameObject("CanRescue", typeof(SphereCollider));
        try
        {
            var survivor = go.AddComponent<Survivor>();
            var missed = new List<string>();
            foreach (var r in def.residents)
            {
                survivor.needs = r.needs;
                survivor.situation = r.situation;
                if (!survivor.HasRequiredItems) missed.Add(r.id);
            }
            return missed.ToArray();
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void Five_items_are_offered_and_the_recommended_four_reach_everybody()
    {
        var def = Fire();
        Assert.AreEqual(5, def.ItemOrder.Distinct().Count());
        Assert.AreEqual(RescueItems.Slots, def.Suggested.Count);
        CollectionAssert.IsSubsetOf(def.Suggested, def.ItemOrder);
        CollectionAssert.DoesNotContain(def.ItemOrder, RescueItemId.Stretcher);
        CollectionAssert.IsEmpty(LockedOut(def, def.Suggested));
        foreach (var id in def.ItemOrder)
        {
            Assert.IsNotNull(UiAssets.Current.ItemIcon(id) ?? UiAssets.Current.FlatItemIcon(id), id + " has a picture on its card");
            Assert.IsNotNull(CutsceneAssets.Current.ItemModel(id), id + " has a model for the packing stage");
        }
    }

    [TestCase(RescueItemId.FirstAid, "toto", "rico", "jomar")]
    [TestCase(RescueItemId.Radio, "liza")]
    [TestCase(RescueItemId.Mask, "bimbo", "pacing", "rico", "celso")]
    [TestCase(RescueItemId.Crowbar, "pacing")]
    [TestCase(RescueItemId.Flashlight)]
    public void Leaving_an_item_behind_locks_out_those_who_need_it(RescueItemId left, params string[] who)
    {
        var def = Fire();
        CollectionAssert.AreEquivalent(who, LockedOut(def, def.Suggested.Where(i => i != left)));
    }

    [Test]
    public void The_report_says_which_item_was_missing_and_never_asks_for_a_stretcher()
    {
        var pacing = new ResidentRecord { needs = Need.Crowbar | Need.Mask, endCritical = true };
        Assert.AreEqual("needed a Maskara and a Bareta - not packed", AfterActionReport.WhyNot(pacing, id => false, true, true));
        Assert.AreEqual("critical by the time anybody came", AfterActionReport.WhyNot(pacing, id => true, true, true));
    }

    [Test]
    public void Untouched_Rico_turns_critical_after_five_minutes()
    {
        var def = Fire();
        var r = def.residents.Single(x => x.id == "rico");
        Assert.AreEqual(300f, 60f * r.startCondition / def.rules.DrainPerMinute(r.situation, r.category, r.Injured, false, false, 0f, 0f), 5f);
    }

    [Test]
    public void New_numbers_come_after_the_old_ones()
    {
        // Saved in assets and scenes as numbers: the whole old order, not only its end.
        CollectionAssert.AreEqual(new[] { "Lifebuoy", "FirstAid", "Flashlight", "Rope", "Radio", "Raincoat", "Stretcher", "Wedge", "Wrench" }, System.Enum.GetNames(typeof(RescueItemId)).Take(9));
        CollectionAssert.AreEqual(new[] { "None", "Lifebuoy", "Rope", "FirstAid", "Stretcher", "Wedge", "Radio" }, new[] { 0, 1, 2, 4, 8, 16, 32 }.Select(n => ((Need)n).ToString()));
        CollectionAssert.AreEqual(new[] { "OpenWater", "Clinging", "Rooftop", "Trapped", "Outdoors", "AtHome", "Fire", "BehindDebris", "Pinned" }, System.Enum.GetNames(typeof(Situation)).Take(9));
        Assert.AreEqual(9, (int)RescueItemId.Mask);
        Assert.AreEqual(10, (int)RescueItemId.Crowbar);
        Assert.AreEqual(8, (int)RescueItemId.Wrench);
        Assert.AreEqual(64, (int)Need.Mask);
        Assert.AreEqual(128, (int)Need.Crowbar);
        Assert.AreEqual(8, (int)Situation.Pinned);
        Assert.AreEqual(9, (int)Situation.InSmoke);
        Assert.AreEqual(10, (int)Situation.BurningRoom);
        Assert.AreEqual(25, (int)QuakeSound.KnockConcrete);
        Assert.AreEqual(26, (int)QuakeSound.FireFar);
    }

    [Test]
    public void The_other_missions_kept_their_items_maps_and_words()
    {
        var quake = MapChoice.Find(MapChoice.QuakeId).LoadMission();
        Assert.IsFalse(quake.carryInArms);
        Assert.AreEqual(0f, quake.fireStrength);
        CollectionAssert.DoesNotContain(quake.ItemOrder, RescueItemId.Mask);
        string objectives = LoadoutScreen.Objectives(quake);
        StringAssert.Contains("Green tags go to the evacuation area, Yellow to the medical station, Red to the hospital.", objectives);
        StringAssert.Contains("Watch for loose debris and an aftershock.", objectives);
        string fire = LoadoutScreen.Objectives(Fire()) + Fire().Intel();
        foreach (var word in new[] { "tractor", "aftershock", "hospital", "Stretcher" }) StringAssert.DoesNotContain(word, fire);

        Assert.IsFalse(MapChoice.All.Any(m => m.id == MapChoice.FireId), "not offered in the flood's map selector");
        Assert.AreEqual(MapChoice.FireId, MapChoice.ForScene(MapChoice.FireScene).id);
        Assert.IsFalse(MissionDefinition.LoadShipped().onLand);

        var cards = Resources.LoadAll<MissionEntry>(DisasterCategory.ResourceFolder);
        Assert.AreEqual(MapChoice.FireId, cards.Single(c => c.id == "fire_1").mapId);
        Assert.IsTrue(string.IsNullOrEmpty(cards.Single(c => c.id == "fire_2").scene), "Fire Mission 2 is not made yet");
    }

    [Test]
    public void Places_are_on_the_sidewalk_and_the_ambulance_is_clear_of_Macaria()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var crowd = all.SelectMany(t => t.GetComponents<CrowdLine>()).Single();
            var places = crowd.rope.transform.Cast<Transform>().Concat(crowd.back)
                .Append(all.Single(t => t.name == "Hydrant" && t.parent != null && t.parent.name == "Quake Places"))
                .Append(all.SelectMany(t => t.GetComponents<Restless>()).Single().door)
                .Append(all.SelectMany(t => t.GetComponents<HeatingWall>()).Single().comeOutTo);
            foreach (var t in places) Assert.AreEqual(0f, EarthquakeMissionTests.Underfoot(t, t.position), 0.05f, t.parent.name + "/" + t.name);

            var layout = Resources.Load<BarangayLayout>("Layouts/MabuhayCarmona");
            var hull = all.SelectMany(t => t.GetComponents<RescueVehicle>()).Single(v => v.kind == VehicleKind.Ambulance).hull;
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float z in new[] { -0.5f, 0.5f })
                {
                    Vector3 corner = hull.transform.TransformPoint(hull.center + new Vector3(hull.size.x * x, 0f, hull.size.z * z));
                    Assert.IsNull(OutputAssetImporter.ProtectedZone(layout, new Vector2(corner.x, corner.z)), "the parked ambulance reaches into protected ground");
                }
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void Every_place_that_needs_water_is_in_reach_of_the_best_parking()
    {
        var scene = EditorSceneManager.OpenScene(FireRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Vector3 park = all.Single(t => t.name == "Best_Parking").position;
            float Away(Vector3 at) => Vector3.ProjectOnPlane(at - park, Vector3.up).magnitude;
            var wet = all.SelectMany(t => t.GetComponents<WetTarget>()).ToArray();
            Assert.GreaterOrEqual(wet.OfType<FireUnit>().Count(), 3, "the row's three homes");
            Assert.AreEqual(1, wet.OfType<HotTank>().Count());
            Assert.AreEqual(1, wet.OfType<HeatingWall>().Count());
            foreach (var t in wet)
            {
                Assert.LessOrEqual(Away(t.AimFrom(park)), FireRoute.WaterWithin, t.name);
                Assert.GreaterOrEqual(t.hoseRange, Away(t.AimFrom(park)), t.name + ": the cannon's own limit");
            }
            Assert.LessOrEqual(Away(all.Single(t => t.name == "Hydrant" && t.parent != null && t.parent.name == "Quake Places").position), 7.5f, "the hydrant can be connected from there");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
}
