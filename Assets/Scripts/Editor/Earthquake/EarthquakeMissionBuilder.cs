using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes Assets/Resources/Maps/MabuhayEarthquakeMission.asset: Earthquake Mission 1, <i>Unang Yanig</i>. The same job as
/// <see cref="MabuhayMissionBuilder"/>: everything about the mission that is not a place is here. The places are the Anchor_*
/// objects in the scene, put there by EarthquakeSceneBuilder.
///
/// It is not in Resources/Missions, whose first asset is the Manila mission (MissionDefinition.LoadShipped).
/// </summary>
public static class EarthquakeMissionBuilder
{
    public const string AssetPath = MabuhayMissionBuilder.Folder + "/MabuhayEarthquakeMission.asset";

    [MenuItem("Bayanihan/Earthquake/Build Mission 1 Asset")]
    public static void Rebuild()
    {
        var def = Build();
        Debug.Log("Earthquake mission asset rebuilt: " + AssetPath + " (" + def.residents.Count + " residents)", def);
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
        d.title = "Unang Yanig · The First Tremor";
        // The loadout screen has room for about 200 characters.
        d.briefing =
            "A magnitude 6.2 earthquake has shaken Barangay Mabuhay, Carmona. Families are hurt and trapped from Hebron Street to Espiritu. " +
            "Bring everyone to safety before the clock runs out.";
        d.setting = "Daytime · Earthquake";
        d.reports = new[]
        {
            "Smoke from a kitchen on A. Laurora Street, over the creek. Take the fire truck.",
            "A tree and a live line block R. Capanayan Street. Only the Radyo can have the power cut.",
            "A man is pinned under a wall past the San Jose bridge. Set the Kalso before the tractor lifts it.",
            "No gas mains reported.",
            "Expect an aftershock. Go to open ground, get down and cover your head. In a vehicle, stop and stay inside."
        };

        d.objectives = new[]
        {
            "Green tags go to the evacuation area, Yellow to the medical station, Red to the hospital.",
            "Fire truck for fires, tractor for debris, ambulance for the hurt.",
            "Watch for loose debris and an aftershock."
        };

        d.hydrantAt = "on Hebron Street";
        d.ridesNote = "The ambulance and the fire truck can take them.";
        d.debrisSign = "watch for trickling dust";

        d.onLand = true;
        d.quakeStrength = 0.5f;
        d.timeLimit = 1080f;
        d.aftershockAt = 420f;
        d.aftershockSeconds = 10f;
        d.stormIntensity = 0f;
        d.waterRisePerMinute = 0f;
        d.maxWaterRise = 0f;
        // The rules' own numbers are for ten minutes; the clock here is 1.8 times that, so people hold out as much longer.
        d.rules = new RescueRules { drainOutdoors = 0.011f, drainAtHome = 0.0167f, drainFire = 0.0555f, drainBehindDebris = 0.0222f, drainPinned = 0.0278f };

        d.items = new[]
        {
            RescueItemId.FirstAid, RescueItemId.Flashlight, RescueItemId.Radio,
            RescueItemId.Stretcher, RescueItemId.Wedge, RescueItemId.Wrench
        };
        d.recommended = new[] { RescueItemId.FirstAid, RescueItemId.Stretcher, RescueItemId.Wedge, RescueItemId.Radio };
        d.itemNotes = new List<ItemNote>
        {
            Note(RescueItemId.FirstAid, "Treat the hurt before you move them. It also buys them time."),
            Note(RescueItemId.Radio, "Call for the power to be cut on a downed line, and confirm a hospital slot."),
            Note(RescueItemId.Flashlight, "Spot residents from further away in the dust."),
            Note(RescueItemId.Wrench, "Shuts gas valves. Dispatch: no gas mains reported."),
        }.ToArray();

        d.tips = new[]
        {
            "Bayanihan: when a community lifts together, no one is left behind.",
            "During shaking: duck, cover and hold.",
            "Red tags go to the hospital, Yellow to the medical station, Green to the evacuation area.",
            "Treat the hurt before you move them.",
            "The ambulance takes two. Plan your trips.",
            "People who can walk may ride in the fire truck too.",
            "The fire truck is too long to turn round in a street. Go on round the block.",
            "An amber circle on the map: somebody is in there. Call, stand still and listen.",
            "Set the Kalso first. A wall that shifts hurts whoever is under it.",
            "Never step near a downed line. Pack the Radyo and have the power cut.",
            "Aftershocks bring down what is already cracked. Keep clear of damaged walls.",
            "Trapped? Knock instead of shouting. It carries further and saves your strength.",
            "Real aftershocks can come without warning.",
            "The fire truck's tank is small. Fill it at the hydrant on Hebron Street."
        };
        d.advice = "During shaking: duck, cover and hold. Aftershocks can bring down what is already cracked. "
                 + "The tags here are a simplified START: the real one also checks the pulse, counts, and has its own version for children.";

        const VehicleKind none = VehicleKind.None, ambulance = VehicleKind.Ambulance, truck = VehicleKind.FireTruck, tractor = VehicleKind.Tractor;
        d.residents = new List<ResidentSpec>
        {
            Spec("nico",   "Nico Garcia",    "Garcia",   CharacterCategory.Kid,   "C04", Situation.Outdoors,     Need.None,     none,      1.00f, "Unhurt, frightened"),
            Spec("rosing", "Rosing Garcia",  "Garcia",   CharacterCategory.Elder, "C28", Situation.AtHome,       Need.FirstAid, ambulance, 1.00f, "Sprained ankle"),
            Spec("nida",   "Nida Flores",    "Flores",   CharacterCategory.Adult, "C14", Situation.Outdoors,     Need.FirstAid, none,      1.00f, "Minor cuts"),
            Spec("lorna",  "Lorna Mendoza",  "Mendoza",  CharacterCategory.Adult, "C20", Situation.Fire,         Need.None,     truck,     1.00f, "Fire blocks the way out"),
            Spec("ella",   "Ella Mendoza",   "Mendoza",  CharacterCategory.Kid,   "",    Situation.Fire,         Need.None,     truck,     0.90f, "A baby, with Lorna"),
            Spec("ben",    "Ben Ramos",      "Ramos",    CharacterCategory.Elder, "C29", Situation.BehindDebris, Need.None,     tractor,   1.00f, "Door jammed by debris"),
            Spec("kiko",   "Kiko Ramos",     "Ramos",    CharacterCategory.Teen,  "C11", Situation.BehindDebris, Need.FirstAid, tractor | ambulance, 0.85f, "Broken arm"),
            Spec("mila",   "Mila Castillo",  "Castillo", CharacterCategory.Adult, "C39", Situation.AtHome,       Need.FirstAid, ambulance, 0.85f, "Pregnant, slightly hurt"),
            Spec("dodong", "Dodong Castillo","Castillo", CharacterCategory.Adult, "C15", Situation.Pinned,       Need.Wedge | Need.Stretcher, tractor | ambulance, 0.35f, "Leg pinned under a wall"),
            Spec("tonyo",  "Tonyo Flores",   "Flores",   CharacterCategory.Adult, "C17", Situation.Pinned,       Need.Radio | Need.Stretcher | Need.FirstAid, tractor | ambulance, 0.50f, "Head wound, road blocked"),
        };
        d.residents.Find(r => r.id == "ella").carriedBy = "lorna";
        d.residents.Find(r => r.id == "nico").answersWithin = 30f;       // six years old and frightened: only when they are near

        // On screen only: nobody has recorded them yet (Docs/Systems/Earthquake Mission.md, placeholders).
        var calls = new Dictionary<string, string>
        {
            ["nico"] = "Ate! Kuya! Natatakot ako!", ["rosing"] = "Dito, anak! My ankle, I can't walk on it.", ["nida"] = "Over here! It's only a few cuts.",
            ["lorna"] = "Tulong! The kitchen is on fire! I have my baby with me!", ["ben"] = "We're in here! The door won't open!",
            ["mila"] = "Please, dahan-dahan. I'm pregnant.", ["dodong"] = "Ang binti ko! The wall is on my leg!", ["tonyo"] = "Dito! Watch out for the wire!"
        };
        foreach (var r in d.residents) if (calls.TryGetValue(r.id, out string words)) r.call = words;

        // Those who are hurt or pinned are checked by the player: three signs, then the tag. Each has their own words for them, all
        // within the simplified START of the mechanics plan; no medical detail goes in here that an expert has not seen.
        void Signs(string id, string greenWalks, string yellowWalks, string redWalks, string wellAnswers, string redAnswers) =>
            d.residents.Find(r => r.id == id).signs = new[]
            {
                greenWalks, "Breathes normally", wellAnswers,
                yellowWalks, "Breathes normally", wellAnswers,
                redWalks, "Breathes too fast", redAnswers
            };
        Signs("rosing", "Walks alone", "Needs an arm to walk", "Cannot get up", "Answers clearly", "Slow, confused");
        Signs("nida", "Walks alone", "Needs help to walk", "Cannot get up", "Talks clearly", "Slow, confused");
        Signs("kiko", "Walks alone", "Dizzy, needs help", "Cannot get up", "Answers clearly", "Slow, confused");
        Signs("mila", "Walks alone", "Needs help to walk", "Cannot get up", "Answers clearly", "Slow, confused");
        Signs("dodong", "Could walk alone", "Would need help", "Cannot get up", "Answers clearly", "Mumbles, confused");
        Signs("tonyo", "Walks alone", "Needs help to walk", "Cannot get up", "Answers clearly", "Slow, confused");
    }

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
