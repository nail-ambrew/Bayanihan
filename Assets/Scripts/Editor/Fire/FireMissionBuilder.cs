using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes Assets/Resources/Maps/MabuhayFireMission.asset: Fire Mission 1, <i>Unang Alarma</i>. The same job as
/// <see cref="EarthquakeMissionBuilder"/>: everything about the mission that is not a place is here; the places are the Anchor_*
/// objects in the scene, put there by FireSceneBuilder. It is not in Resources/Missions (MissionDefinition.LoadShipped).
/// </summary>
public static class FireMissionBuilder
{
    public const string AssetPath = MabuhayMissionBuilder.Folder + "/MabuhayFireMission.asset";

    [MenuItem("Bayanihan/Fire/Build Mission 1 Asset")]
    public static void Rebuild()
    {
        var def = Build();
        Debug.Log("Fire mission asset rebuilt: " + AssetPath + " (" + def.residents.Count + " residents)", def);
    }

    public static MissionDefinition Build()
    {
        var def = AssetDatabase.LoadAssetAtPath<MissionDefinition>(AssetPath);
        if (def == null)
        {
            def = ScriptableObject.CreateInstance<MissionDefinition>();
            AssetDatabase.CreateAsset(def, AssetPath);
        }
        Fill(def);
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssetIfDirty(def);
        return def;
    }

    static void Fill(MissionDefinition d)
    {
        d.title = "Unang Alarma · First Alarm";
        d.briefing =
            "Fire on A. Mapalad Street, Barangay Mabuhay. A three-door paupahan is burning and people are still inside. " +
            "Set up your water, knock the fire down and bring everyone to the Barangay Hall.";
        d.setting = "Daytime · Fire";
        d.reports = new[]
        {
            "The middle unit is alight. A man is down in its kitchen, and a boy is hiding in the back room.",
            "The shacks behind the row burned first. Everybody from them is out.",
            "A service line is sparking over the east door. Only the Radyo can have the power cut.",
            "An LPG tank stands behind the west unit. Cool it with the hose before you go near.",
            "There is a working hydrant across the street, close enough for the truck."
        };
        d.objectives = new[]
        {
            "Everybody goes to the Barangay Hall: the medical station and registration.",
            "Fire truck for water, ambulance for the hurt. The hose reaches 25 m from the parked truck.",
            "Left alone, the fire takes the next unit after 2:30."
        };

        d.hydrantAt = "across the road from the row";
        d.ridesNote = "The short cut to the hall is the footpath west of the row.";
        d.debrisSign = "watch for sparks and listen for a crackle";
        d.onLand = true;
        d.quakeStrength = 0f;
        d.aftershockAt = 0f;
        d.fireStrength = 0.4f;
        d.spreadSeconds = 150f;
        d.carryInArms = true;
        d.timeLimit = 480f;
        d.stormIntensity = 0f;
        d.waterRisePerMinute = 0f;
        d.maxWaterRise = 0f;
        d.rules = new RescueRules { drainAtHome = 0.02f };         // the two cut off at home are in clean air, like those outside

        d.items = new[] { RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar, RescueItemId.Flashlight };
        d.recommended = new[] { RescueItemId.FirstAid, RescueItemId.Radio, RescueItemId.Mask, RescueItemId.Crowbar };
        d.itemNotes = new[]
        {
            Note(RescueItemId.FirstAid, "Treats burns and smoke, and steadies the critical."),
            Note(RescueItemId.Radio, "Has the power cut on a live line, and finds the nearest missing resident."),
            Note(RescueItemId.Flashlight, "Spots people from further away. More use at night."),
        };

        d.tips = new[]
        {
            "Bayanihan: when a community lifts together, no one is left behind.",
            "Low and slow: crawl under smoke. The cleaner air is near the floor.",
            "Water, power, fire, then search.",
            "Never put water on a live line. Pack the Radyo and have the power cut.",
            "Park the fire truck by the hydrant and connect it: then the water does not run out.",
            "Give the nozzle to your partner. They keep the fire down while you go in.",
            "Knocked down is not out: a fire you leave flares up again.",
            "Children hide from fire: under beds, behind curtains, in wardrobes.",
            "Feel a door before you open it. A hot door has fire behind it.",
            "Once you are out, stay out. Nothing in the house is worth going back for.",
            "Treat people in clear air, not in the smoke.",
            "Know two ways out of every room."
        };
        d.advice = "Get out, stay out, call for help. Low and slow: crawl under smoke.";

        const VehicleKind none = VehicleKind.None, ambulance = VehicleKind.Ambulance, truck = VehicleKind.FireTruck;
        d.residents = new List<ResidentSpec>
        {
            Spec("ana",    "Ana Lopez",      "Lopez",    CharacterCategory.Adult, "C20", Situation.Outdoors,    Need.None,                 none,      1.00f, "Unhurt. Her boy is still inside"),
            Spec("bimbo",  "Bimbo Lopez",    "Lopez",    CharacterCategory.Kid,   "C06", Situation.BurningRoom, Need.Mask,                 none,      1.00f, "Frightened"),
            Spec("pacing", "Pacing Gonzalez","Gonzalez", CharacterCategory.Elder, "C26", Situation.InSmoke,     Need.Crowbar | Need.Mask,  none,      1.00f, "Door jammed by the heat"),
            Spec("toto",   "Toto Gonzalez",  "Gonzalez", CharacterCategory.Teen,  "C09", Situation.Outdoors,    Need.FirstAid,             none,      1.00f, "Minor burn on his hand"),
            Spec("rico",   "Rico Aquino",    "Aquino",   CharacterCategory.Adult, "C13", Situation.BurningRoom, Need.Mask | Need.FirstAid, ambulance, 0.45f, "Overcome by smoke"),
            Spec("liza",   "Liza Aquino",    "Aquino",   CharacterCategory.Adult, "C14", Situation.AtHome,      Need.Radio,                none,      1.00f, "Live line over her door"),
            Spec("celso",  "Celso Rivera",   "Rivera",   CharacterCategory.Elder, "C27", Situation.InSmoke,     Need.Mask,                 truck,     1.00f, "Walks with a cane"),
            Spec("joan",   "Joan Rivera",    "Rivera",   CharacterCategory.Adult, "C18", Situation.AtHome,      Need.None,                 truck,     1.00f, "Her store's wall is heating up"),
            Spec("jomar",  "Jomar Salazar",  "Salazar",  CharacterCategory.Teen,  "C07", Situation.Outdoors,    Need.FirstAid,             ambulance, 0.80f, "Breathed smoke"),
            Spec("lyka",   "Lyka Salazar",   "Salazar",  CharacterCategory.Kid,   "C01", Situation.Outdoors,    Need.None,                 none,      1.00f, "Lost her family in the smoke"),
        };
        ResidentSpec Of(string id) => d.residents.Find(r => r.id == id);
        Of("rico").overcome = true;
        Of("rico").answersWithin = 0f;
        Of("bimbo").answersWithin = 0f;                         // he hides: only a search finds him

        // On screen only: nobody has recorded them yet (Docs/Systems/Fire Mission.md, placeholders).
        Of("ana").call = "Ang anak ko! Bimbo is still inside!";
        Of("pacing").call = "Tulong! The door won't open!";
        Of("toto").call = "Kuya, dito! I burned my hand.";
        Of("liza").call = "There's a wire over my door! Natatakot ako!";
        Of("celso").call = "Dito sa likod! The tank is hissing!";
        Of("joan").call = "Ang init ng pader! My wall is burning hot!";
        Of("jomar").call = "I'm fine... I just can't... stop coughing.";
        Of("lyka").call = "Kuya Jomar! Nasaan kayo?";

        // The two hurt who can be looked at in clear air are tagged by the player, in the words of the simplified START.
        Of("toto").signs = Signs("Walks alone", "Needs help to walk", "Talks clearly");
        Of("jomar").signs = Signs("Walks alone", "Dizzy, needs help", "Answers clearly");
    }

    static string[] Signs(string greenWalks, string yellowWalks, string wellAnswers) => new[]
    {
        greenWalks, "Breathes normally", wellAnswers,
        yellowWalks, "Breathes normally", wellAnswers,
        "Cannot get up", "Breathes too fast", "Slow, confused"
    };

    static ItemNote Note(RescueItemId id, string text) => new ItemNote { id = id, text = text };

    static ResidentSpec Spec(string id, string name, string household, CharacterCategory category, string character,
                             Situation situation, Need needs, VehicleKind vehicles, float condition, string note)
    {
        return new ResidentSpec
        {
            id = id, displayName = name, household = household, category = category, characterId = character,
            situation = situation, needs = needs, vehicles = vehicles, startCondition = condition,
            anchor = "Anchor_" + id, note = note
        };
    }
}
