using System.Text.RegularExpressions;

/// <summary>What the icon in front of a short prompt shows.</summary>
public enum PromptGlyph { Rescue, Rope, Lifebuoy, FirstAid, Radio, Flashlight, Boat, Power, Warning, Ambulance, Truck, Tractor, Water, Lift, Stretcher, Wedge, Check, Lead, Release, GetOut, Reset, Hand, Cover, Ask, Mask, Crowbar, Stop, Carry }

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
        (new[] { "take hold of" }, PromptGlyph.Rescue, "Hold them"),
        (new[] { "taking", "aboard" }, PromptGlyph.Boat, "Aboard"),
        (new[] { "tow" }, PromptGlyph.Boat, "Tow"),
        (new[] { "you let go" }, PromptGlyph.Rescue, "Let go"),
    };

    // On land. Only what is done over and over is shortened; why something cannot be done is shown in full.
    static readonly (string[] all, PromptGlyph glyph, string word)[] LandRules =
    {
        (new[] { "to take cover" }, PromptGlyph.Cover, "Hold: cover"),
        (new[] { "to ask the neighbours", "to carry" }, PromptGlyph.Ask, "Ask: carry"),
        (new[] { "to ask the neighbours", "to guide" }, PromptGlyph.Ask, "Ask: guide"),
        (new[] { "to ask the neighbours" }, PromptGlyph.Ask, "Ask: clear"),
        (new[] { "to clear the rubble" }, PromptGlyph.Hand, "Hold: clear"),
        (new[] { "to check on" }, PromptGlyph.Check, "Check"),
        (new[] { "to treat" }, PromptGlyph.FirstAid, "Treat"),
        (new[] { "to lead" }, PromptGlyph.Lead, "Lead out"),
        (new[] { "on the stretcher" }, PromptGlyph.Stretcher, "Carry"),
        (new[] { "to help", " up" }, PromptGlyph.Rescue, "Hold them"),
        (new[] { "to load" }, PromptGlyph.Ambulance, "Load"),
        (new[] { "to hand over" }, PromptGlyph.Rescue, "Hand over"),
        (new[] { "to set the kalso" }, PromptGlyph.Wedge, "Kalso"),
        (new[] { "to set ", " down" }, PromptGlyph.Release, "Release"),
        (new[] { "to drive the ambulance" }, PromptGlyph.Ambulance, "Ride"),
        (new[] { "to drive the fire truck" }, PromptGlyph.Truck, "Ride"),
        (new[] { "to drive the tractor" }, PromptGlyph.Tractor, "Ride"),
        (new[] { "to connect the hydrant - tap" }, PromptGlyph.Water, "Connect · tap: exit"),
        (new[] { "to get out" }, PromptGlyph.GetOut, "Get out"),
        (new[] { "to reset the" }, PromptGlyph.Reset, "Hold: reset"),
        (new[] { "to give your partner" }, PromptGlyph.Ask, "Assign"),
        (new[] { "to release the nozzle" }, PromptGlyph.Release, "Release"),
        (new[] { "to take the nozzle" }, PromptGlyph.Water, "Nozzle"),
        (new[] { "to connect the hydrant" }, PromptGlyph.Water, "Hold: connect"),
        (new[] { "to force the door" }, PromptGlyph.Crowbar, "Hold: force"),
        (new[] { "to search the" }, PromptGlyph.Check, "Search"),
        (new[] { "to calm" }, PromptGlyph.Rescue, "Hold: calm"),
        (new[] { "to stop" }, PromptGlyph.Stop, "Stop them"),
        (new[] { "to carry" }, PromptGlyph.Carry, "Hold: carry"),
        (new[] { "to assign" }, PromptGlyph.Ask, "Assign"),
        (new[] { "and cool the tank" }, PromptGlyph.Water, "Hold: hose"),
        (new[] { "and wet the wall" }, PromptGlyph.Water, "Hold: hose"),
        (new[] { "and aim at the wall" }, PromptGlyph.Water, "Hold: hose"),
        (new[] { "and soak the embers" }, PromptGlyph.Water, "Hold: hose"),
        (new[] { "filling the tank" }, PromptGlyph.Water, "Filling"),
        (new[] { "aim at the fire" }, PromptGlyph.Water, "Hold: hose"),
        (new[] { "stop here to lift" }, PromptGlyph.Lift, "Stop here"),
        (new[] { "to lift the" }, PromptGlyph.Lift, "Hold: lift"),
        (new[] { "no lifting while" }, PromptGlyph.Lift, "Wait"),
    };

    // In the fire, before the rules above. Its reasons why not are short as well: there is smoke, heat and a crowd to look at.
    static readonly (string[] all, PromptGlyph glyph, string word)[] FireRules =
    {
        (new[] { "to set ", " down" }, PromptGlyph.Release, "Hold: set down"),
        (new[] { "needs the maskara" }, PromptGlyph.Mask, "No Maskara packed"),
        (new[] { "smoke - no maskara" }, PromptGlyph.Mask, "No Maskara packed"),
        (new[] { "bareta", "packed" }, PromptGlyph.Crowbar, "No Bareta packed"),
        (new[] { "botika", "packed" }, PromptGlyph.FirstAid, "No Botika packed"),
        (new[] { "radyo", "packed" }, PromptGlyph.Radio, "No Radyo packed"),
        (new[] { "force it with the bareta" }, PromptGlyph.Crowbar, "Force the door"),
        (new[] { "live line - have the power cut" }, PromptGlyph.Power, "Power first"),
        (new[] { "over this door - have the power cut" }, PromptGlyph.Power, "Power first"),
        (new[] { "ambulance is full" }, PromptGlyph.Ambulance, "Full"),
        (new[] { "fire truck is full" }, PromptGlyph.Truck, "Full"),
        (new[] { "cannot walk far" }, PromptGlyph.Ambulance, "Bring it closer"),
        (new[] { "knock it down with water first" }, PromptGlyph.Water, "Water first"),
        (new[] { "too hot to go in" }, PromptGlyph.Water, "Too hot: water first"),
        (new[] { "too hot to pass" }, PromptGlyph.Water, "Cool the tank"),
        (new[] { "wet the store's wall first" }, PromptGlyph.Water, "Wet the wall"),
        (new[] { "put it out with water first" }, PromptGlyph.Water, "Put it out"),
        (new[] { "calm them first" }, PromptGlyph.Rescue, "Calm first"),
        (new[] { "ask the tanod" }, PromptGlyph.Ask, "Ask the tanod"),
        (new[] { "the fire is back" }, PromptGlyph.GetOut, "Get out!"),
        (new[] { "is in the way" }, PromptGlyph.Warning, "People ahead"),
        (new[] { "the hose is out" }, PromptGlyph.Water, "Take in the hose"),
        (new[] { "hose is at its end" }, PromptGlyph.Water, "No more hose"),
        (new[] { "tank is empty", "connect the hydrant" }, PromptGlyph.Water, "Empty: connect"),
        (new[] { "tank is empty" }, PromptGlyph.Water, "Empty: hydrant"),
        (new[] { "stop the truck to spray" }, PromptGlyph.Warning, "Stop to spray"),
    };

    // What the big button is called while it would do this, on land and on the water. The first that fits wins.
    static readonly (string[] all, PromptGlyph glyph, string word)[] Buttons =
    {
        (new[] { "off the boat" }, PromptGlyph.Rescue, "HELP OFF"),
        (new[] { "to take cover" }, PromptGlyph.Cover, "COVER"),
        (new[] { "to ask the neighbours" }, PromptGlyph.Ask, "ASK"),
        (new[] { "to clear the rubble" }, PromptGlyph.Hand, "CLEAR"),
        (new[] { "to give your partner" }, PromptGlyph.Ask, "ASSIGN"),
        (new[] { "to assign" }, PromptGlyph.Ask, "ASSIGN"),
        (new[] { "to release the nozzle" }, PromptGlyph.Release, "RELEASE"),
        (new[] { "to take the nozzle" }, PromptGlyph.Water, "NOZZLE"),
        (new[] { "to force the door" }, PromptGlyph.Crowbar, "FORCE"),
        (new[] { "to search the" }, PromptGlyph.Check, "SEARCH"),
        (new[] { "to calm" }, PromptGlyph.Rescue, "CALM"),
        (new[] { "to stop" }, PromptGlyph.Stop, "STOP"),
        (new[] { "to carry" }, PromptGlyph.Carry, "CARRY"),
        (new[] { "to check on" }, PromptGlyph.Check, "CHECK"),
        (new[] { "to treat" }, PromptGlyph.FirstAid, "TREAT"),
        (new[] { "to rescue" }, PromptGlyph.Rescue, "RESCUE"),
        (new[] { "to lead" }, PromptGlyph.Lead, "LEAD"),
        (new[] { "on the stretcher" }, PromptGlyph.Stretcher, "CARRY"),
        (new[] { "to help", " up" }, PromptGlyph.Rescue, "HOLD"),
        (new[] { "take hold of" }, PromptGlyph.Rescue, "HOLD"),
        (new[] { "to load" }, PromptGlyph.Ambulance, "LOAD"),
        (new[] { "to hand over" }, PromptGlyph.Rescue, "HAND OVER"),
        (new[] { "to set the kalso" }, PromptGlyph.Wedge, "KALSO"),
        (new[] { "to set ", " down" }, PromptGlyph.Release, "RELEASE"),
        (new[] { "to let go" }, PromptGlyph.Release, "RELEASE"),
        (new[] { "to drive the ambulance" }, PromptGlyph.Ambulance, "RIDE"),
        (new[] { "to drive the fire truck" }, PromptGlyph.Truck, "RIDE"),
        (new[] { "to drive the tractor" }, PromptGlyph.Tractor, "RIDE"),
        (new[] { "to connect the hydrant" }, PromptGlyph.Water, "CONNECT"),
        (new[] { "to get out" }, PromptGlyph.GetOut, "GET OUT"),
        (new[] { "to reset the" }, PromptGlyph.Reset, "RESET"),
        (new[] { "leave the boat" }, PromptGlyph.Boat, "SWIM"),
        (new[] { "board the boat" }, PromptGlyph.Boat, "BOARD"),
    };

    /// <summary>What the big button shows when a press would do nothing.</summary>
    public const string NoAction = "ACTION";

    /// <summary>The word and the icon of the big button for what a press would do: <paramref name="action"/> as the prompts say it, or null for nothing.</summary>
    public static string Button(string action, out PromptGlyph glyph)
    {
        glyph = PromptGlyph.Hand;
        string word = NoAction;
        if (string.IsNullOrEmpty(action)) return word;
        Match(Buttons, action.ToLowerInvariant(), action, false, ref glyph, ref word);
        // RELEASE is for the nozzle there; somebody carried out in the arms is set down.
        if (InFire && action.EndsWith(" down")) word = "SET DOWN";
        return word;
    }

    /// <summary>
    /// Whether a prompt says no more than the lit button under the thumb does, so that on a touch screen it can stay away. On land that
    /// is any line the button is named after (the view is worth more there); on the water only one whose short form is that very word.
    /// </summary>
    public static bool RepeatsTheButton(string line)
    {
        string word = Button(line, out _);
        if (word == NoAction || line.Contains(" - tap ")) return false;
        return LandMission.Instance != null || (TryShorten(line, out _, out var said) && string.Equals(said, word, System.StringComparison.OrdinalIgnoreCase));
    }

    static bool InFire => FireGround.Instance != null;

    static readonly Regex Number = new Regex(@"\d+");

    /// <summary>The short form of <paramref name="text"/>, or false (show it in full) when no rule knows it.</summary>
    public static bool TryShorten(string text, out PromptGlyph glyph, out string word)
    {
        glyph = PromptGlyph.Warning;
        word = null;
        if (string.IsNullOrEmpty(text)) return false;
        string lower = text.ToLowerInvariant();
        bool land = LandMission.Instance != null;
        if (InFire)
        {
            if (text.Contains("\"")) return false;            // what somebody says is read whole
            if (Match(FireRules, lower, text, false, ref glyph, ref word)) return true;
        }
        return (land && Match(LandRules, lower, text, false, ref glyph, ref word)) || Match(Rules, lower, text, land, ref glyph, ref word);
    }

    /// <param name="toolsOnly">Only the lines about the Radyo and the power, which every mission shares.</param>
    static bool Match((string[] all, PromptGlyph glyph, string word)[] rules, string lower, string text, bool toolsOnly, ref PromptGlyph glyph, ref string word)
    {
        foreach (var rule in rules)
        {
            if (toolsOnly && rule.glyph != PromptGlyph.Power && rule.glyph != PromptGlyph.Radio) continue;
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
