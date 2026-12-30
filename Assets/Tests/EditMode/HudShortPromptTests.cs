using NUnit.Framework;
using UnityEngine;

/// <summary>Every line the game shows at the bottom of the HUD has a short form: an icon and one word.</summary>
public class HudShortPromptTests
{
    // The game's own wording (BoatRescue, SwimRescue, BoatTools, SimpleBoat, Survivor, RescueManager, PlayerRescuer,
    // LiveWireZone, EvacuationCenter, BoatPassengers), with the short form the HUD shows for it.
    [TestCase("T · throw the Floatie to Joy Dela Cruz (10 m)", PromptGlyph.Rope, "Throw 10m")]
    [TestCase("THROW · throw the Floatie and Rope to Ben Dela Cruz (7 m)", PromptGlyph.Rope, "Throw 7m")]
    [TestCase("Throwing the Rope to Ben Dela Cruz...", PromptGlyph.Rope, "Throwing")]
    [TestCase("Hold THROW and aim · throw the Rope to Ben Dela Cruz (10 m)", PromptGlyph.Rope, "Throw 10m")]
    [TestCase("On target - let go to throw to Ben Dela Cruz", PromptGlyph.Rope, "Let go!")]
    [TestCase("Drag to aim - let go in the middle to call it off", PromptGlyph.Rope, "Drag to aim")]
    [TestCase("Nobody there - aim the ring at them", PromptGlyph.Rope, "Aim")]
    [TestCase("Hold THROW and drag to aim, then let go.", PromptGlyph.Rope, "Drag to aim")]
    [TestCase("Hold T and move the mouse to aim, then let go.", PromptGlyph.Rope, "Hold to aim")]
    [TestCase("Missed - hauling the line back in.", PromptGlyph.Rope, "Missed")]
    [TestCase("Nothing to throw - no Rope or Floatie packed.", PromptGlyph.Rope, "Missing")]
    [TestCase("The line is already out.", PromptGlyph.Rope, "Out")]
    [TestCase("Hold HELP OFF to help Ben Dela Cruz off the boat", PromptGlyph.Rescue, "Hold: help off")]
    [TestCase("Getting the line ready...", PromptGlyph.Rope, "Wait")]
    [TestCase("Ben Dela Cruz has the line - hold the boat steady and bring them in.", PromptGlyph.Rope, "Steady")]
    [TestCase("Ben Dela Cruz is alongside. Tap RESCUE to bring them aboard.", PromptGlyph.Rescue, "Rescue")]
    [TestCase("Joy Dela Cruz: the Floatie is already out", PromptGlyph.Rope, "Out")]
    [TestCase("Joy Dela Cruz: needs a Floatie - not packed", PromptGlyph.Lifebuoy, "Missing")]
    [TestCase("Joy Dela Cruz: needs a Rope - not packed", PromptGlyph.Rope, "Missing")]
    [TestCase("Joy Dela Cruz: needs a First-Aid Kit - not packed", PromptGlyph.FirstAid, "Missing")]
    [TestCase("Joy Dela Cruz: too fast to throw - ease off", PromptGlyph.Warning, "Slow")]
    [TestCase("Joy Dela Cruz: the boat is full", PromptGlyph.Boat, "Full")]
    [TestCase("Boat full! Go to the evacuation center", PromptGlyph.Boat, "Full")]
    [TestCase("Boat is full - drop residents at the evacuation center.", PromptGlyph.Boat, "Full")]
    [TestCase("Slow down and come alongside", PromptGlyph.Warning, "Slow")]
    [TestCase("Slow right down to let them off.", PromptGlyph.Warning, "Slow")]
    [TestCase("Too close, too fast - you nearly ran them down.", PromptGlyph.Warning, "Slow")]
    [TestCase("Hold E to treat and rescue", PromptGlyph.FirstAid, "Treat")]
    [TestCase("Press E to rescue", PromptGlyph.Rescue, "Rescue")]
    [TestCase("Tap SWIM to leave the boat", PromptGlyph.Boat, "Swim")]
    [TestCase("Press E to board the boat", PromptGlyph.Boat, "Board")]
    [TestCase("No room to step off here - move the boat clear first.", PromptGlyph.Boat, "Blocked")]
    [TestCase("E · take hold of Joy Dela Cruz", PromptGlyph.Rescue, "Hold them")]
    [TestCase("Tow Joy Dela Cruz to the boat · E to let go", PromptGlyph.Boat, "Tow")]
    [TestCase("You have Joy Dela Cruz - tow them to the boat.", PromptGlyph.Boat, "Tow")]
    [TestCase("The crew are taking Joy Dela Cruz aboard...", PromptGlyph.Boat, "Aboard")]
    [TestCase("You let go.", PromptGlyph.Rescue, "Let go")]
    [TestCase("No Rope packed - you are swimming untethered", PromptGlyph.Rope, "Untied")]
    [TestCase("On a roof - out of reach from the water. Throw them a line (T).", PromptGlyph.Rope, "Throw")]
    [TestCase("They are still coming in on the line - wait until they are alongside.", PromptGlyph.Rope, "Wait")]
    [TestCase("In open water - you can't pull them out without a Floatie.", PromptGlyph.Lifebuoy, "Needed")]
    [TestCase("Stuck behind debris - you can't reach them without a Rope.", PromptGlyph.Rope, "Needed")]
    [TestCase("Live wire - press C to have the power cut (Radio)", PromptGlyph.Power, "Cut")]
    [TestCase("Live wire - tap POWER CUT to have the power cut (Radio)", PromptGlyph.Power, "Cut")]
    [TestCase("Live wire 30 m off - close in to radio it", PromptGlyph.Power, "Closer")]
    [TestCase("Live wire ahead - no Radio packed to have the power cut. Keep clear of it", PromptGlyph.Radio, "Missing")]
    [TestCase("Power company: the line will be cut in 12 s - keep clear", PromptGlyph.Power, "Off 12s")]
    [TestCase("Radio: power company notified - the line will be cut in 20 s.", PromptGlyph.Power, "Off 20s")]
    [TestCase("The power is off - the wire is dead.", PromptGlyph.Power, "Off")]
    [TestCase("Live wire! You are thrown clear - get out of the water until the power is off.", PromptGlyph.Power, "Shock!")]
    [TestCase("live wire in the water - keep clear!", PromptGlyph.Power, "Danger")]
    [TestCase("There is a live wire in the water here - get the power cut first (C with the Radio).", PromptGlyph.Power, "Cut")]
    [TestCase("Radio recharging - 8s", PromptGlyph.Radio, "8s")]
    [TestCase("Radio: resident located - follow the marker.", PromptGlyph.Radio, "Found")]
    [TestCase("Radio: every resident is already accounted for.", PromptGlyph.Radio, "Done")]
    [TestCase("No live wire in range of the Radio.", PromptGlyph.Power, "None")]
    [TestCase("The Radio is on the boat - climb aboard to use it.", PromptGlyph.Boat, "Board")]
    [TestCase("The flashlight is fixed to the boat - climb aboard to use it.", PromptGlyph.Boat, "Board")]
    public void A_game_line_becomes_an_icon_and_a_word(string line, PromptGlyph glyph, string word)
    {
        Assert.IsTrue(HudShortPrompt.TryShorten(line, out var g, out var w), line);
        Assert.AreEqual(word, w, line);
        Assert.AreEqual(glyph, g, line);
    }

    // What a vehicle is for has to be read whole: no rule may cut it down to one word.
    [TestCase("Tractor: 3 jobs. Next: lift the slab, 120 m")]
    [TestCase("Tractor: 1 job. Waiting: lift the tree (power cut first), 80 m")]
    [TestCase("Fire truck: 1 job. Next: put out the fire, 300 m")]
    [TestCase("Ambulance: 4 jobs. Next: look for a patient, 40 m")]
    [TestCase("Nothing more that we know of for the tractor. Still needed: ambulance (4)")]
    [TestCase("Stop here to look for a patient")]
    [TestCase("Listening. Stand still  4")]
    [TestCase("(knocking, behind you, faint)")]
    [TestCase("No answer here. Try somewhere else.")]
    [TestCase("Stand still to hear an answer.")]
    [TestCase("Give them time to answer - 5 s")]
    [TestCase("Somebody is near here. Tap CALL, then stand still and listen.")]
    [TestCase("You found Ben and Kiko! A slab blocks the door - lift it with the tractor")]
    [TestCase("Radio: somebody is inside the small circle. Go there and call.")]
    [TestCase("Radio: Aftershock! Get to open ground!")]
    [TestCase("Open ground is 9 m away")]
    [TestCase("\"Delikado diyan. After you, Ate.\" There is a live line.")]
    [TestCase("The neighbours cannot get through. Dodong waits there for you.")]
    [TestCase("The gate is clear. Salamat!")]
    [TestCase("The neighbours can help. Go up to them and ask.")]
    [TestCase("Rubble blocks the gate - clear it by hand first")]
    [TestCase("Stay down until it stops")]
    [TestCase("Stop in the open and stay inside")]
    [TestCase("Nothing left for the fire truck, but it can take passengers. Still needed: tractor (3), ambulance (4)")]
    [TestCase("Get out and fetch Rosing")]
    [TestCase("Nico is with you. Bring them to the school field. The ambulance and the fire truck can take them.")]
    [TestCase("Rosing cannot walk far - bring the ambulance or the fire truck closer")]
    public void A_vehicles_task_is_shown_in_full(string line)
    {
        var was = new GameObject("land").AddComponent<LandMission>();
        try { Assert.IsFalse(HudShortPrompt.TryShorten(line, out _, out var word), line + " became " + word); }
        finally { Object.DestroyImmediate(was.gameObject); }
    }

    // What E offers on land (LandCase, LandMission, LiftTarget) and on the water, with the name of the big button for it.
    [TestCase("to take cover", PromptGlyph.Cover, "COVER")]
    [TestCase("to ask the neighbours to carry Dodong", PromptGlyph.Ask, "ASK")]
    [TestCase("to clear the rubble by hand (3 left)", PromptGlyph.Hand, "CLEAR")]
    [TestCase("to check on Rosing", PromptGlyph.Check, "CHECK")]
    [TestCase("to treat Rosing", PromptGlyph.FirstAid, "TREAT")]
    [TestCase("to lead Rosing out", PromptGlyph.Lead, "LEAD")]
    [TestCase("to help Rosing up", PromptGlyph.Rescue, "HOLD")]
    [TestCase("to put Rosing on the Stretcher", PromptGlyph.Stretcher, "CARRY")]
    [TestCase("to load Rosing", PromptGlyph.Ambulance, "LOAD")]
    [TestCase("to set Rosing down", PromptGlyph.Release, "RELEASE")]
    [TestCase("to set the Kalso", PromptGlyph.Wedge, "KALSO")]
    [TestCase("to hand over Rosing", PromptGlyph.Rescue, "HAND OVER")]
    [TestCase("to drive the ambulance", PromptGlyph.Ambulance, "RIDE")]
    [TestCase("to drive the fire truck", PromptGlyph.Truck, "RIDE")]
    [TestCase("to drive the tractor", PromptGlyph.Tractor, "RIDE")]
    [TestCase("to reset the ambulance", PromptGlyph.Reset, "RESET")]
    [TestCase("to get out", PromptGlyph.GetOut, "GET OUT")]
    [TestCase("Press E to rescue", PromptGlyph.Rescue, "RESCUE")]
    [TestCase("Hold E to treat and rescue", PromptGlyph.FirstAid, "TREAT")]
    [TestCase("Hold E to help Ben Dela Cruz off the boat", PromptGlyph.Rescue, "HELP OFF")]
    [TestCase("Press E to leave the boat", PromptGlyph.Boat, "SWIM")]
    [TestCase("Press E to board the boat", PromptGlyph.Boat, "BOARD")]
    [TestCase("E · take hold of Joy Dela Cruz", PromptGlyph.Rescue, "HOLD")]
    [TestCase("Tow Joy Dela Cruz to the boat · E to let go", PromptGlyph.Release, "RELEASE")]
    [TestCase(null, PromptGlyph.Hand, HudShortPrompt.NoAction)]
    public void The_big_button_is_named_after_what_it_does(string action, PromptGlyph glyph, string word)
    {
        Assert.AreEqual(word, HudShortPrompt.Button(action, out var g), action);
        Assert.AreEqual(glyph, g, action);
    }

    // On a touch screen the first of these stay away, because the lit button says it already.
    [TestCase("Tap RESCUE to rescue", false, true)]
    [TestCase("Hold TREAT to treat and rescue", false, true)]
    [TestCase("Tap SWIM to leave the boat", false, true)]
    [TestCase("Hold HELP OFF to help Ben Dela Cruz off the boat", false, false)]      // says to hold
    [TestCase("Boat full! Go to the evacuation center", false, false)]
    [TestCase("Hold TREAT to treat Tonyo", true, true)]
    [TestCase("Tap LEAD to lead Tonyo out", true, true)]
    [TestCase("Hold CONNECT to connect the hydrant - tap to get out", true, false)]   // says what a tap does
    [TestCase("Open ground is 9 m away", true, false)]
    public void A_prompt_that_only_repeats_the_button_is_told_from_one_that_does_not(string line, bool onLand, bool repeats)
    {
        var go = new GameObject("land");
        var instance = typeof(LandMission).GetProperty("Instance");
        try
        {
            if (onLand) instance.SetValue(null, go.AddComponent<LandMission>());      // OnEnable does not run outside Play mode
            Assert.AreEqual(repeats, HudShortPrompt.RepeatsTheButton(line), line);
        }
        finally
        {
            instance.SetValue(null, null);
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void A_line_it_does_not_know_is_shown_in_full()
    {
        Assert.IsFalse(HudShortPrompt.TryShorten("Something brand new happened", out _, out _));
        Assert.IsFalse(HudShortPrompt.TryShorten(null, out _, out _));
    }
}
