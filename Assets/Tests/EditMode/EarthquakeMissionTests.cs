using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Earthquake Mission 1's data, held to the team's design (Docs/Systems/Earthquake Mission.md), and the
/// flood mission's, held to not having moved.</summary>
public class EarthquakeMissionTests
{
    static MissionDefinition Quake()
    {
        var def = MapChoice.Find(MapChoice.QuakeId).LoadMission();
        Assert.IsNotNull(def, "run Bayanihan > Earthquake > Build Mission 1 Asset");
        return def;
    }

    [Test]
    public void The_six_who_are_hurt_or_pinned_have_signs_for_every_tag_and_nobody_else()
    {
        foreach (var r in Quake().residents)
        {
            bool hurt = (r.needs & Need.FirstAid) != 0 || (r.situation == Situation.Pinned);
            Assert.AreEqual(hurt ? 9 : 0, r.signs.Length, r.id);
            if (!hurt) continue;
            foreach (var words in r.signs)
            {
                Assert.IsNotEmpty(words, r.id);
                Assert.LessOrEqual(words.Length, 22, r.id + ": \"" + words + "\" has to fit beside the person");
            }
            // Red is told by breathing and answers, green from yellow by walking.
            Assert.AreNotEqual(r.signs[0], r.signs[3], r.id);
            Assert.AreEqual(r.signs[1], r.signs[4], r.id);
            Assert.AreEqual(r.signs[2], r.signs[5], r.id);
            Assert.AreNotEqual(r.signs[4], r.signs[7], r.id);
            Assert.AreNotEqual(r.signs[5], r.signs[8], r.id);
        }
    }

    /// <summary>Looks at the built scene, beside whatever is open.</summary>
    static void InTheScene(System.Action<Transform[]> look)
    {
        var scene = EditorSceneManager.OpenScene(QuakeRoute.Plan.scenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            look(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray());
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>How far the nearest ground lies over (plus) or under a place, not counting what stands there itself.</summary>
    internal static float Underfoot(Transform t, Vector3 at) =>
        Physics.RaycastAll(at + Vector3.up * 0.6f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.gameObject.scene == t.gameObject.scene && !h.transform.IsChildOf(t)).Select(h => h.point.y - at.y).DefaultIfEmpty(float.NegativeInfinity).Max();

    [Test]
    public void Nobody_stands_in_the_scene_twice() => InTheScene(all =>
    {
        var people = all.SelectMany(t => t.GetComponents<Neighbour>()).Select(n => n.characterId).Concat(all.SelectMany(t => t.GetComponents<Partner>()).Select(p => p.characterId))
            .Concat(Quake().residents.Select(r => r.characterId)).Where(id => !string.IsNullOrEmpty(id));
        CollectionAssert.IsEmpty(people.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key));
    });

    [Test]
    public void Nothing_at_the_ruins_and_the_camps_floats_or_is_buried() => InTheScene(all =>
    {
        var ruins = all.Single(t => t.name == "Ruins" && t.parent == null).Cast<Transform>().Select(r => r.position).ToArray();
        // Within the walls of a ruin, whose roof and walls are not those the prop was put on.
        var props = all.Where(t => t.parent != null && t.parent.name is "Buckets" or "Roof sheets").Where(t => ruins.Any(r => Vector3.ProjectOnPlane(r - t.position, Vector3.up).magnitude < 2.5f)).ToArray();
        CollectionAssert.IsEmpty(props.Where(p => QuakeRuins.On(p) == null).Select(p => p.name + " " + p.position), "nothing holds them");

        var camps = all.Where(t => t.parent != null && t.parent.name is "Field Medical Station" or "Evacuation Area")
            .Concat(all.SelectMany(t => t.GetComponents<HandoverPoint>()).Where(h => h.staysInSight).Select(h => h.inside)).ToArray();
        Assert.Greater(camps.Length, 15);
        foreach (var t in camps) Assert.AreEqual(0f, Underfoot(t, t.position), 0.05f, t.parent.name + "/" + t.name + " at " + t.position);

        var parked = all.Where(t => t.parent != null && t.parent.name == "Jeepneys").ToArray();
        Assert.IsNotEmpty(parked);
        foreach (var car in parked)
            foreach (var wheel in new[] { new Vector3(-0.7f, 0f, -1.3f), new Vector3(0.7f, 0f, -1.3f), new Vector3(-0.7f, 0f, 1.3f), new Vector3(0.7f, 0f, 1.3f) })
                Assert.AreEqual(0f, Underfoot(car, car.TransformPoint(wheel)), 0.2f, car.name + " at " + car.position);
    });

    [Test]
    public void The_advice_for_the_aftershock_is_what_the_game_wants()
    {
        string advice = Quake().reports.Single(r => r.Contains("aftershock"));
        StringAssert.Contains("open ground", advice);
        StringAssert.Contains("cover your head", advice);
    }

    [Test]
    public void A_wrong_tag_scores_as_green_and_the_report_says_what_the_signs_were()
    {
        var rules = new RescueRules();
        ResidentRecord Safe(string name, Triage given, Triage signs, bool critical = false) => new ResidentRecord
        {
            name = name, status = ResidentStatus.Registered, pickedUpAt = 10f, tagWhenPickedUp = signs, criticalWhenPickedUp = critical,
            tagged = true, givenTag = given, signTag = signs, signsSeen = "Cannot get up, Breathes too fast, Slow, confused"
        };
        var right = Safe("Ana A", Triage.Red, Triage.Red);
        var wrong = Safe("Ben B", Triage.Yellow, Triage.Red);
        var late = Safe("Cora C", Triage.Yellow, Triage.Red, true);
        Assert.AreEqual(150, ScoreSheet.Build(new[] { right }, rules, null, false).ResidentPoints);
        Assert.AreEqual(100, ScoreSheet.Build(new[] { wrong }, rules, null, false).ResidentPoints);
        Assert.AreEqual(50, ScoreSheet.Build(new[] { late }, rules, null, false).ResidentPoints, "still half if critical");

        var records = new[] { right, wrong, late };
        var input = new ReportInput { records = records, sheet = ScoreSheet.Build(records, rules, null, true), onLand = true };
        string text = AfterActionReport.ToText("", AfterActionReport.Build(input));
        StringAssert.Contains("DECISIONS", text);
        StringAssert.Contains("1 of 3 tags were right.", text);
        StringAssert.Contains("Ben got YELLOW, but the signs said RED: Cannot get up", text);
        StringAssert.Contains("Next time: breathing or answers wrong means red.", text);
        foreach (var r in records) r.tagged = false;
        StringAssert.DoesNotContain("DECISIONS", AfterActionReport.ToText("", AfterActionReport.Build(input)), "the flood has no such section");
    }

    [TearDown]
    public void Put_back()
    {
        MapChoice.Reset();
        LoadoutState.Set(new RescueItemId[0]);
    }

    static Triage TagAtStart(MissionDefinition def, ResidentSpec r) =>
        def.rules.TriageOf(def.rules.Urgency(r.startCondition, r.situation, r.category, (r.needs & Need.FirstAid) != 0), false);

    [Test]
    public void The_settings_are_the_designs()
    {
        var def = Quake();
        Assert.IsTrue(def.onLand);
        Assert.AreEqual(1080f, def.timeLimit);
        Assert.AreEqual(420f, def.aftershockAt);
        Assert.AreEqual(10f, def.aftershockSeconds);
        Assert.AreEqual(0.5f, def.quakeStrength);
        Assert.AreEqual(0f, def.waterRisePerMinute);
        Assert.LessOrEqual(def.briefing.Length, 210, "the briefing box holds about 200 characters");
        StringAssert.Contains("No gas mains reported", string.Join("\n", def.reports));
    }

    [TestCase("nico",   "Garcia",   Need.None,                                    VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("rosing", "Garcia",   Need.FirstAid,                                VehicleKind.Ambulance, 1.00f, Triage.Yellow)]
    [TestCase("nida",   "Flores",   Need.FirstAid,                                VehicleKind.None,      1.00f, Triage.Green)]
    [TestCase("lorna",  "Mendoza",  Need.None,                                    VehicleKind.FireTruck, 1.00f, Triage.Green)]
    [TestCase("ella",   "Mendoza",  Need.None,                                    VehicleKind.FireTruck, 0.90f, Triage.Yellow)]
    [TestCase("ben",    "Ramos",    Need.None,                                    VehicleKind.Tractor,   1.00f, Triage.Green)]
    [TestCase("kiko",   "Ramos",    Need.FirstAid,                                VehicleKind.Tractor | VehicleKind.Ambulance, 0.85f, Triage.Yellow)]
    [TestCase("mila",   "Castillo", Need.FirstAid,                                VehicleKind.Ambulance, 0.85f, Triage.Yellow)]
    [TestCase("dodong", "Castillo", Need.Wedge | Need.Stretcher,                  VehicleKind.Tractor | VehicleKind.Ambulance, 0.35f, Triage.Red)]
    [TestCase("tonyo",  "Flores",   Need.Radio | Need.Stretcher | Need.FirstAid,  VehicleKind.Tractor | VehicleKind.Ambulance, 0.50f, Triage.Red)]
    public void Each_resident_is_as_designed(string id, string household, Need needs, VehicleKind vehicles, float condition, Triage tag)
    {
        var def = Quake();
        var r = def.residents.Single(x => x.id == id);
        Assert.AreEqual(household, r.household);
        Assert.AreEqual(needs, r.needs);
        Assert.AreEqual(vehicles, r.vehicles);
        Assert.AreEqual(condition, r.startCondition, 1e-4f);
        Assert.AreEqual(tag, TagAtStart(def, r), "the tag at the start");
        Assert.IsTrue(r.situation.OnLand());
    }

    [Test]
    public void There_are_ten_in_five_households_and_the_ambulance_needs_three_trips()
    {
        var def = Quake();
        Assert.AreEqual(10, def.residents.Count);
        Assert.AreEqual(10, def.residents.Select(r => r.id).Distinct().Count());
        Assert.AreEqual(5, def.Households().Count);
        int riders = def.residents.Count(r => (r.vehicles & VehicleKind.Ambulance) != 0);
        Assert.AreEqual(5, riders);
        Assert.AreEqual(3, Mathf.CeilToInt(riders / 2f));
        Assert.AreEqual("lorna", def.residents.Single(r => r.id == "ella").carriedBy);
    }

    [Test]
    public void Everybody_drawn_is_in_the_character_library()
    {
        foreach (var r in Quake().residents.Where(r => string.IsNullOrEmpty(r.carriedBy)))
        {
            var entry = CharacterLibrary.Instance.Find(r.characterId);
            Assert.IsNotNull(entry, r.displayName);
            Assert.AreEqual(r.category, entry.category, r.displayName);
        }
    }

    static string[] LockedOut(MissionDefinition def, IEnumerable<RescueItemId> pack)
    {
        LoadoutState.Set(pack.ToArray());
        var go = new GameObject("CanRescue", typeof(SphereCollider));       // a Survivor needs some collider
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
    public void The_recommended_pack_reaches_everybody()
    {
        var def = Quake();
        Assert.AreEqual(RescueItems.Slots, def.Suggested.Count);
        CollectionAssert.IsSubsetOf(def.Suggested, def.ItemOrder);
        Assert.AreEqual(6, def.ItemOrder.Distinct().Count());
        CollectionAssert.IsEmpty(LockedOut(def, def.Suggested));
    }

    [TestCase(RescueItemId.FirstAid, "rosing", "nida", "kiko", "mila", "tonyo")]
    [TestCase(RescueItemId.Stretcher, "dodong", "tonyo")]
    [TestCase(RescueItemId.Wedge, "dodong")]
    [TestCase(RescueItemId.Radio, "tonyo")]
    public void Leaving_an_item_behind_locks_out_those_who_need_it(RescueItemId left, params string[] who)
    {
        var def = Quake();
        CollectionAssert.AreEquivalent(who, LockedOut(def, def.Suggested.Where(i => i != left)));
    }

    [Test]
    public void Untouched_the_two_red_tags_turn_critical_when_the_design_says()
    {
        var def = Quake();
        float Seconds(string id)
        {
            var r = def.residents.Single(x => x.id == id);
            return 60f * r.startCondition / def.rules.DrainPerMinute(r.situation, r.category, (r.needs & Need.FirstAid) != 0, false, false, 0f, 0f);
        }
        Assert.AreEqual(755f, Seconds("dodong"), 10f);
        Assert.AreEqual(720f, Seconds("tonyo"), 10f);
    }

    [Test]
    public void Numbers_that_are_saved_in_assets_have_not_moved()
    {
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, new[] { Situation.OpenWater, Situation.Clinging, Situation.Rooftop, Situation.Trapped }.Select(s => (int)s));
        CollectionAssert.AreEqual(new[] { 1, 2, 4 }, new[] { Need.Lifebuoy, Need.Rope, Need.FirstAid }.Select(n => (int)n));
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, new[] { RescueItemId.Lifebuoy, RescueItemId.FirstAid, RescueItemId.Flashlight,
                                                                    RescueItemId.Rope, RescueItemId.Radio, RescueItemId.Raincoat }.Select(i => (int)i));
    }

    [Test]
    public void The_floods_items_pack_and_mission_are_its_own()
    {
        var flood = MapChoice.Find(MapChoice.MabuhayId).LoadMission();
        Assert.IsFalse(flood.onLand);
        Assert.AreEqual(480f, flood.timeLimit);
        Assert.AreEqual(0f, flood.aftershockAt);
        CollectionAssert.AreEqual(RescueItems.DisplayOrder, flood.ItemOrder);
        CollectionAssert.AreEqual(RescueItems.Suggested, flood.Suggested);
        foreach (var item in RescueItems.All) Assert.AreEqual(item.description, flood.Describe(item));
        Assert.IsTrue(flood.residents.All(r => !r.situation.OnLand() && r.vehicles == VehicleKind.None && string.IsNullOrEmpty(r.carriedBy)));
    }

    [Test]
    public void Its_map_can_be_found_but_is_not_offered_and_flood_goes_back_to_the_floods()
    {
        Assert.IsFalse(MapChoice.All.Any(m => m.id == MapChoice.QuakeId));
        Assert.AreEqual(MapChoice.QuakeId, MapChoice.ForScene(MapChoice.QuakeScene).id);

        MapChoice.SelectForMission(MapChoice.QuakeId);
        Assert.IsTrue(MapChoice.HasOwnMap);
        Assert.AreSame(Quake(), MissionDefinition.Current);
        CollectionAssert.Contains(Quake().tips, LoadingTips.Next(), "a loading tip that fits the mission");

        MapChoice.SelectForMission("");
        Assert.IsFalse(MapChoice.HasOwnMap);
        Assert.AreEqual(MapChoice.MabuhayId, MapChoice.Selected.id);
        CollectionAssert.Contains(LoadingTips.All, LoadingTips.Next());

        MapChoice.Select(MapChoice.ManilaId);
        MapChoice.SelectForMission("");
        Assert.AreEqual(MapChoice.ManilaId, MapChoice.Selected.id, "the flood keeps the map last picked for it");
    }
}
