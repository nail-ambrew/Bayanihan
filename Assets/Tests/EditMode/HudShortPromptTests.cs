using NUnit.Framework;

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
    [TestCase("Hold RESCUE to help Ben Dela Cruz off the boat", PromptGlyph.Rescue, "Hold: help off")]
    [TestCase("Getting the line ready...", PromptGlyph.Rope, "Wait")]
    [TestCase("Ben Dela Cruz has the line - hold the boat steady and bring them in.", PromptGlyph.Rope, "Steady")]
    [TestCase("Ben Dela Cruz is alongside - tap RESCUE to bring them aboard.", PromptGlyph.Rescue, "Rescue")]
    [TestCase("Joy Dela Cruz: the Floatie is already out", PromptGlyph.Rope, "Out")]
    [TestCase("Joy Dela Cruz: needs a Floatie - not packed", PromptGlyph.Lifebuoy, "Missing")]
    [TestCase("Joy Dela Cruz: needs a Rope - not packed", PromptGlyph.Rope, "Missing")]
    [TestCase("Joy Dela Cruz: needs a First-Aid Kit - not packed", PromptGlyph.FirstAid, "Missing")]
    [TestCase("Joy Dela Cruz: too fast to throw - ease off", PromptGlyph.Warning, "Slow")]
    [TestCase("Joy Dela Cruz: the boat is full", PromptGlyph.Boat, "Full")]
    [TestCase("Boat full! Go to the evacuation center", PromptGlyph.Boat, "Full")]
    [TestCase("Boat is full - drop residents at the evacuation centre.", PromptGlyph.Boat, "Full")]
    [TestCase("Slow down and come alongside", PromptGlyph.Warning, "Slow")]
    [TestCase("Slow right down to let them off.", PromptGlyph.Warning, "Slow")]
    [TestCase("Too close, too fast - you nearly ran them down.", PromptGlyph.Warning, "Slow")]
    [TestCase("Hold E to treat and rescue", PromptGlyph.FirstAid, "Treat")]
    [TestCase("Press E to rescue", PromptGlyph.Rescue, "Rescue")]
    [TestCase("Tap RESCUE to leave the boat", PromptGlyph.Boat, "Swim")]
    [TestCase("Press E to board the boat", PromptGlyph.Boat, "Board")]
    [TestCase("No room to step off here - move the boat clear first.", PromptGlyph.Boat, "Blocked")]
    [TestCase("E · take hold of Joy Dela Cruz", PromptGlyph.Rescue, "Grab")]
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

    [Test]
    public void A_line_it_does_not_know_is_shown_in_full()
    {
        Assert.IsFalse(HudShortPrompt.TryShorten("Something brand new happened", out _, out _));
        Assert.IsFalse(HudShortPrompt.TryShorten(null, out _, out _));
    }
}
