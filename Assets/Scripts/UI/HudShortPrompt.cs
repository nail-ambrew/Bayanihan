using System.Text.RegularExpressions;

/// <summary>What the icon in front of a short prompt shows.</summary>
public enum PromptGlyph { Rescue, Rope, Lifebuoy, FirstAid, Radio, Flashlight, Boat, Power, Warning }

/// <summary>
/// The new HUD's prompts are an icon and one word ("Throw 10m", "Slow", "Cut"), not the sentences the game writes
/// (which stay as they are: the classic HUD, the tests and the report use them). This turns a sentence into its short
/// form by what it says. Anything it does not recognise is shown in full, so a new message is never lost.
/// </summary>
public static class HudShortPrompt
{
    // Checked in order: the first rule whose words are all in the line wins. Lower case. "#" in the word is replaced by
    // the first number in the line (a distance or a countdown).
    static readonly (string[] all, PromptGlyph glyph, string word)[] Rules =
    {
        (new[] { "off the boat" }, PromptGlyph.Rescue, "Hold: help off"),
        (new[] { "thrown clear" }, PromptGlyph.Power, "Shock!"),
        (new[] { "power is off" }, PromptGlyph.Power, "Off"),
        (new[] { "will be cut in" }, PromptGlyph.Power, "Off #s"),
        (new[] { "no radio packed" }, PromptGlyph.Radio, "Missing"),
        (new[] { "radio recharging" }, PromptGlyph.Radio, "#s"),
        (new[] { "resident located" }, PromptGlyph.Radio, "Found"),
        (new[] { "every resident is already" }, PromptGlyph.Radio, "Done"),
        (new[] { "no live wire in range" }, PromptGlyph.Power, "None"),
        (new[] { "radio is on the boat" }, PromptGlyph.Boat, "Board"),
        (new[] { "flashlight is fixed" }, PromptGlyph.Boat, "Board"),
        (new[] { "live wire", "power cut" }, PromptGlyph.Power, "Cut"),
        (new[] { "live wire", "press c" }, PromptGlyph.Power, "Cut"),
        (new[] { "live wire", "m off" }, PromptGlyph.Power, "Closer"),
        (new[] { "live wire" }, PromptGlyph.Power, "Danger"),
        (new[] { "floatie - not packed" }, PromptGlyph.Lifebuoy, "Missing"),
        (new[] { "rope - not packed" }, PromptGlyph.Rope, "Missing"),
        (new[] { "first-aid kit - not packed" }, PromptGlyph.FirstAid, "Missing"),
        (new[] { "without a floatie" }, PromptGlyph.Lifebuoy, "Needed"),
        (new[] { "without a rope" }, PromptGlyph.Rope, "Needed"),
        (new[] { "untethered" }, PromptGlyph.Rope, "Untied"),
        (new[] { "already out" }, PromptGlyph.Rope, "Out"),
        (new[] { "full" }, PromptGlyph.Boat, "Full"),
        (new[] { "nearly ran them down" }, PromptGlyph.Warning, "Slow"),
        (new[] { "too fast" }, PromptGlyph.Warning, "Slow"),
        (new[] { "slow" }, PromptGlyph.Warning, "Slow"),
        (new[] { "on target" }, PromptGlyph.Rope, "Let go!"),
        (new[] { "drag to aim" }, PromptGlyph.Rope, "Drag to aim"),
        (new[] { "mouse to aim" }, PromptGlyph.Rope, "Hold to aim"),
        (new[] { "nobody there" }, PromptGlyph.Rope, "Aim"),
        (new[] { "missed" }, PromptGlyph.Rope, "Missed"),
        (new[] { "nothing to throw" }, PromptGlyph.Rope, "Missing"),
        (new[] { "throw the" }, PromptGlyph.Rope, "Throw #m"),
        (new[] { "throwing the" }, PromptGlyph.Rope, "Throwing"),
        (new[] { "line ready" }, PromptGlyph.Rope, "Wait"),
        (new[] { "coming in on the line" }, PromptGlyph.Rope, "Wait"),
        (new[] { "has the line" }, PromptGlyph.Rope, "Steady"),
        (new[] { "throw them a line" }, PromptGlyph.Rope, "Throw"),
        (new[] { "is alongside" }, PromptGlyph.Rescue, "Rescue"),
        (new[] { "to treat" }, PromptGlyph.FirstAid, "Treat"),
        (new[] { "to rescue" }, PromptGlyph.Rescue, "Rescue"),
        (new[] { "leave the boat" }, PromptGlyph.Boat, "Swim"),
        (new[] { "board the boat" }, PromptGlyph.Boat, "Board"),
        (new[] { "no room to step off" }, PromptGlyph.Boat, "Blocked"),
        (new[] { "take hold of" }, PromptGlyph.Rescue, "Grab"),
        (new[] { "taking", "aboard" }, PromptGlyph.Boat, "Aboard"),
        (new[] { "tow" }, PromptGlyph.Boat, "Tow"),
        (new[] { "you let go" }, PromptGlyph.Rescue, "Let go"),
    };

    static readonly Regex Number = new Regex(@"\d+");

    /// <summary>The short form of <paramref name="text"/>, or false (show it in full) when no rule knows it.</summary>
    public static bool TryShorten(string text, out PromptGlyph glyph, out string word)
    {
        glyph = PromptGlyph.Warning;
        word = null;
        if (string.IsNullOrEmpty(text)) return false;
        string lower = text.ToLowerInvariant();
        foreach (var rule in Rules)
        {
            bool all = true;
            foreach (var w in rule.all) if (!lower.Contains(w)) { all = false; break; }
            if (!all) continue;
            glyph = rule.glyph;
            word = rule.word;
            if (word.Contains("#"))
            {
                var n = Number.Match(text);
                word = n.Success ? word.Replace("#", n.Value) : word.Replace("#", "").Replace(" s", "").Replace(" m", "").Trim();
            }
            return true;
        }
        return false;
    }
}
