using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>The fire's part of the HUD: its words and icons, the picture of the homes, the water, and the markers over what is in the way.</summary>
public class FireHudTests
{
    readonly List<GameObject> made = new List<GameObject>();

    T Make<T>() where T : Component
    {
        var go = new GameObject(typeof(T).Name);
        made.Add(go);
        return go.AddComponent<T>();
    }

    /// <summary>OnEnable does not run outside Play mode, and the short forms ask which mission is on.</summary>
    static void Current<T>(T instance) => typeof(T).GetProperty("Instance").SetValue(null, instance);

    static void Set(FireUnit unit, string property, object value) => typeof(FireUnit).GetProperty(property).SetValue(unit, value);

    [SetUp]
    public void A_fire_mission()
    {
        MapChoice.Select(MapChoice.FireId);
        Current(Make<LandMission>());
        Current(Make<FireGround>());
    }

    [TearDown]
    public void Put_back()
    {
        Current<LandMission>(null);
        Current<FireGround>(null);
        foreach (var go in made) UnityEngine.Object.DestroyImmediate(go);
        made.Clear();
        LoadoutState.Set(new RescueItemId[0]);
        MapChoice.Reset();
    }

    // Everything the big button can offer here: LandMission, LandCase, Helpers, HidingPlaces, CrowdLine, JammedDoor, HandLine.
    [TestCase("to stop Ana", "STOP")]
    [TestCase("to force the door", "FORCE")]
    [TestCase("to search the wardrobe", "SEARCH")]
    [TestCase("to calm Bimbo", "CALM")]
    [TestCase("to carry Rico", "CARRY")]
    [TestCase("to set Rico down", "SET DOWN")]
    [TestCase("to connect the hydrant", "CONNECT")]
    [TestCase("to connect the hydrant - tap to get out", "CONNECT")]
    [TestCase("to take the nozzle", "NOZZLE")]
    [TestCase("to take the nozzle back", "NOZZLE")]
    [TestCase("to give your partner the nozzle", "ASSIGN")]
    [TestCase("to assign the tanod to the crowd", "ASSIGN")]
    [TestCase("to assign the volunteer to guide Toto", "ASSIGN")]
    [TestCase("to release the nozzle", "RELEASE")]
    [TestCase("to check on Toto", "CHECK")]
    [TestCase("to treat Toto", "TREAT")]
    [TestCase("to lead Toto out", "LEAD")]
    [TestCase("to help Jomar up", "HOLD")]
    [TestCase("to load Jomar", "LOAD")]
    [TestCase("to hand over Jomar", "HAND OVER")]
    [TestCase("to drive the fire truck", "RIDE")]
    [TestCase("to drive the ambulance", "RIDE")]
    [TestCase("to reset the fire truck", "RESET")]
    [TestCase("to get out", "GET OUT")]
    public void Every_action_names_the_button_and_has_a_short_prompt(string action, string word)
    {
        Assert.AreEqual(word, HudShortPrompt.Button(action, out var glyph));
        Assert.AreNotEqual(PromptGlyph.Hand, glyph, "a hand is the pale button that does nothing");
        Assert.IsNotNull(GameHud.GlyphSprite(glyph), glyph + " has an icon");
        Short("Hold " + word + " " + action);
    }

    static void Short(string line)
    {
        Assert.IsTrue(HudShortPrompt.TryShorten(line, out var glyph, out var word), "no short form: " + line);
        Assert.LessOrEqual(word.Length, 20, word);
        Assert.IsNotNull(GameHud.GlyphSprite(glyph), glyph + " has an icon");
    }

    [Test]
    public void Every_reason_why_not_is_short_too()
    {
        foreach (var line in new[]
        {
            "Bimbo needs the Maskara - none packed", "Pacing needs the Bareta - none packed", "Liza needs the Radyo - none packed", "Toto needs the Botika - none packed",
            "Jomar is hurt - no Botika packed to treat them", "Live line - have the power cut first", "The ambulance is full - hand over first, then come back for Rico",
            "Jomar cannot walk far - bring the ambulance or the fire truck closer", "Bimbo is frightened - calm them first",
            "Somebody is in the way - wait or steer round them", "The hose is out - get out and take it in before you drive off",
            "Too hot to go in - knock the fire down first", "The fire is back - get out!", "Smoke - no Maskara packed",
            "The tank is empty - connect the hydrant", "The tank is empty - park by the hydrant across the road from the row", "The hose is at its end - park the truck closer",
            "Stop the truck to spray", "Filling the tank at the hydrant"
        }) Short(line);

        // What the things in the way say themselves, with the tools packed and without.
        var things = new Obstacle[] { Make<JammedDoor>(), Make<DownedLine>(), Make<FireUnit>(), Make<HotTank>(), Make<HeatingWall>(), Make<CrowdLine>() };
        foreach (var pack in new[] { new RescueItemId[0], new[] { RescueItemId.Crowbar, RescueItemId.Radio } })
        {
            LoadoutState.Set(pack);
            foreach (var o in things) Short(o.Hint);
        }
        foreach (var o in things) if (o is WetTarget wet) Short("Hold HOSE and " + wet.Aim);
    }

    [TestCase("Partner: \"Wala nang tubig!\" No water! The tank is empty - connect the hydrant")]
    [TestCase("Partner: Smoke under the roof of the east unit - it is about to catch! Get water on this.")]
    [TestCase("Jomar: \"Nasaan si Lyka?\"")]
    [TestCase("Shocked! Never put water on a live line. Have the power cut first.")]
    [TestCase("Carry Rico into clear air, set them down and treat them")]
    [TestCase("You cannot breathe in there. No Maskara packed.")]
    [TestCase("Fire truck: 2 jobs. Next: connect the hydrant, 12 m")]
    public void What_has_to_be_read_whole_stays_whole(string line) =>
        Assert.IsFalse(HudShortPrompt.TryShorten(line, out _, out var word), line + " became " + word);

    [Test]
    public void A_home_shows_how_it_stands()
    {
        var home = Make<FireUnit>();
        Assert.AreEqual(HomeState.Safe, FireHud.StateOf(home), "untouched");
        home.Threatened = true;
        Assert.AreEqual(HomeState.Threatened, FireHud.StateOf(home));
        home.Ignite(1f);
        Assert.AreEqual(HomeState.Burning, FireHud.StateOf(home));
        Set(home, "Heat", 0.2f);
        Assert.AreEqual(HomeState.Smouldering, FireHud.StateOf(home));
        Set(home, "Heat", 0f);
        Assert.AreEqual(HomeState.Safe, FireHud.StateOf(home), "put out in time");
        Set(home, "Lost", true);
        Assert.AreEqual(HomeState.BurntOut, FireHud.StateOf(home));
        Set(home, "Heat", 0.6f);
        Assert.AreEqual(HomeState.Burning, FireHud.StateOf(home), "a ruin that still burns can spread");
    }

    [Test]
    public void The_line_under_the_homes_counts_down_and_warns()
    {
        var ground = FireGround.Instance;
        FireUnit first = Make<FireUnit>(), second = Make<FireUnit>();
        ground.units = new[] { first, second };
        first.Ignite(1f);
        ground.SpreadClock = 30f;
        Assert.AreEqual("SPREADS 120s", FireHud.Spread(ground, out bool warns));
        Assert.IsFalse(warns);
        second.Threatened = true;
        FireHud.Spread(ground, out warns);
        Assert.IsTrue(warns, "about to catch");
        Set(first, "Heat", 0.2f);
        Assert.AreEqual("HELD", FireHud.Spread(ground, out warns), "knocked down, it does not spread");
        Assert.IsFalse(warns);
        Set(first, "Heat", 0f);
        Assert.AreEqual("OUT", FireHud.Spread(ground, out _));
        second.Ignite(1f);
        Assert.AreEqual("BURNING", FireHud.Spread(ground, out _), "nothing left for it to take");
    }

    [Test]
    public void The_markers_say_what_it_takes_and_never_where_the_child_hides()
    {
        LoadoutState.Set(new[] { RescueItemId.Crowbar });
        Assert.AreEqual("Bareta", FireHud.Job(Make<JammedDoor>()));
        Assert.AreEqual("no Radyo", FireHud.Job(Make<DownedLine>()));
        Assert.AreEqual("tank", FireHud.Job(Make<HotTank>()));
        Assert.AreEqual("wall", FireHud.Job(Make<HeatingWall>()));
        Assert.IsNull(FireHud.Job(Make<CrowdLine>()), "nobody is in the road yet");
        Assert.IsNull(FireHud.Job(Make<HidingPlaces>()), "that would give it away");
        var home = Make<FireUnit>();
        home.title = "east unit";
        Assert.IsNull(FireHud.Job(home), "it does not burn");
        home.Ignite(1f);
        Assert.AreEqual("water", FireHud.Job(home));
        Assert.AreEqual("hydrant", FireHud.Word("connect the hydrant"));
        Assert.AreEqual("hydrant", FireHud.Word("fill the tank"));
        Assert.AreEqual("fetch Rico", FireHud.Word("fetch Rico"));
        foreach (var o in new Obstacle[] { Make<JammedDoor>(), Make<DownedLine>(), Make<HotTank>(), Make<CrowdLine>(), home })
            Assert.IsNotNull(FireHud.Icon(o.Task), o.Task + " has an icon for when it has no words");
        Assert.AreNotEqual(FireHud.Icon(home.Task), FireHud.Icon("cool the tank"), "the gas tank is not one more fire");
    }

    [Test]
    public void Only_the_next_job_and_the_nearest_other_one_get_words()
    {
        var jobs = new List<FireHud.Tag> { new FireHud.Tag { away = 9f }, new FireHud.Tag { away = 2f, next = true }, new FireHud.Tag { away = 4f }, new FireHud.Tag { away = 15f } };
        Assert.AreEqual(2, FireHud.Nearest(jobs, 1), "not the next job itself, though it is nearer");
        Assert.AreEqual(1, FireHud.Nearest(jobs, -1), "no next job: the nearest of all");
        Assert.AreEqual(-1, FireHud.Nearest(jobs.GetRange(1, 1), 0), "nothing else to do");
        Assert.AreEqual(-1, FireHud.Nearest(new List<FireHud.Tag>(), -1));
    }

    [Test]
    public void Two_markers_in_words_never_crowd_each_other_or_the_same_people()
    {
        Rect first = new Rect(0f, 0f, 60f, 15f), near = new Rect(60f + FireHud.Crowd - 1f, 0f, 60f, 15f), away = new Rect(60f + FireHud.Crowd + 1f, 0f, 60f, 15f);
        var nobody = new List<Rect>();
        Assert.AreEqual(140f, FireHud.Crowd * UiTheme.HudZoom, 0.01f, "in pixels of the reference");
        Assert.IsTrue(FireHud.Crowds(near, first, nobody));
        Assert.IsFalse(FireHud.Crowds(away, first, nobody));
        var between = new Rect(80f, 20f, 80f, 28f);
        Assert.IsTrue(FireHud.Crowds(away, first, new List<Rect> { between }), "both beside one card");
        Assert.IsFalse(FireHud.Crowds(away, first, new List<Rect> { new Rect(-90f, 0f, 80f, 28f) }), "only the first is beside a card");
    }

    [Test]
    public void A_disc_keeps_its_distance_and_does_not_cover_what_it_is_about()
    {
        var room = new Rect(-200f, -150f, 400f, 300f);
        var size = new Vector2(26f, 28f);
        var card = new Rect(-40f, 0f, 80f, 28f);
        Assert.AreEqual(12f, FireHud.Gap * UiTheme.HudZoom, 0.01f, "in pixels of the reference");

        Assert.IsTrue(FireHud.Place(new Vector2(100f, 50f), size, room, new List<Rect> { card }, FireHud.Far, out var r));
        Assert.AreEqual(new Vector2(100f, 50f), r.center, "nothing there: it stays");

        Assert.IsTrue(FireHud.Place(new Vector2(0f, 10f), size, room, new List<Rect> { card }, FireHud.Far, out r));
        Assert.GreaterOrEqual(r.yMin, card.yMax + FireHud.Gap, "over the card, though under it is as near");

        Assert.IsTrue(FireHud.Place(new Vector2(30f, 10f), size, room, new List<Rect> { card, new Rect(-200f, 60f, 400f, 90f) }, FireHud.Far, out r));
        Assert.GreaterOrEqual(r.xMin, card.xMax + FireHud.Gap, "no room above: beside it");

        Assert.IsTrue(FireHud.Place(new Vector2(0f, -5f), size, room, new List<Rect> { new Rect(-200f, 0f, 400f, 150f) }, FireHud.Far, out r));
        Assert.LessOrEqual(r.yMax, -FireHud.Gap, "neither: under it");

        Assert.IsFalse(FireHud.Place(new Vector2(0f, 100f), size, room, new List<Rect> { new Rect(-200f, -50f, 400f, 200f) }, FireHud.Far, out _), "too far from its place");
        Assert.IsTrue(FireHud.Place(new Vector2(0f, 100f), size, room, new List<Rect> { new Rect(-200f, -50f, 400f, 200f) }, float.MaxValue, out _), "the next job is always pointed at");
        Assert.IsTrue(FireHud.Place(new Vector2(-300f, 0f), size, room, new List<Rect>(), float.MaxValue, out r));
        Assert.AreEqual(room.xMin, r.xMin, 0.01f, "never in the minimap's column");
    }

    [Test]
    public void The_water_and_the_thanks_read_right()
    {
        Assert.AreEqual("18s", FireHud.Water(false, 17.2f));
        Assert.AreEqual("EMPTY", FireHud.Water(false, 0f));
        Assert.AreEqual("HYDRANT", FireHud.Water(true, 0f));
        Assert.AreEqual("With help from a volunteer", GameHud.Thanks(""));
        Assert.AreEqual("With help from the neighbours of Espiritu Street", GameHud.Thanks("Espiritu Street"));
        Assert.IsNull(GameHud.Thanks(null));
    }
}
