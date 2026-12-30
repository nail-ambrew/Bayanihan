using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Everything about one mission that is not a place: the briefing, the clock, the weather, how rescues are scored
/// and who is out there. The loadout screen reads it for the briefing and the Gameplay scene reads it to put the
/// residents in the water, so the two always agree.
///
/// Lives in Assets/Resources/Missions. Rebuild the shipped one with Bayanihan > Rebuild Mission Asset.
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Mission Definition", fileName = "Mission")]
public class MissionDefinition : ScriptableObject
{
    public const string ResourceFolder = "Missions";

    [Header("Briefing")]
    public string title = "Pagbaha sa Barangay · The Water Rises";
    [TextArea(2, 6)] public string briefing =
        "The creek jumped its banks before dawn. Families are on their roofs and clinging to the posts, waving at anything that floats.";
    [Tooltip("Start of the one-line summary under the briefing: when and what.")]
    public string setting = "Daytime · Flood";
    [Tooltip("Extra things the crew has heard that are not about a particular resident: hazards, mostly.")]
    [TextArea(1, 3)] public string[] reports = new string[0];

    [Header("Mission")]
    [Tooltip("Seconds on the clock.")]
    public float timeLimit = 180f;
    [Range(0f, 1f)] public float stormIntensity = 0.7f;
    [Tooltip("How far the flood climbs each minute (metres). 0 = the water holds steady.")]
    public float waterRisePerMinute = 0f;
    [Tooltip("The flood stops climbing after this many metres.")]
    public float maxWaterRise = 0.6f;

    public RescueRules rules = new RescueRules();

    [Header("Loadout (all empty = the boat missions' six items, and what RescueItems says of them)")]
    [Tooltip("The items offered, five or six, in the order of the cards.")]
    public RescueItemId[] items = new RescueItemId[0];
    [Tooltip("What RECOMMENDED PACK picks.")]
    public RescueItemId[] recommended = new RescueItemId[0];
    [Tooltip("What an item does in this mission, where that is not what its catalogue entry says.")]
    public ItemNote[] itemNotes = new ItemNote[0];

    [Header("Earthquake (missions on land)")]
    [Tooltip("Played on foot and with vehicles, in a dry barangay after an earthquake.")]
    public bool onLand;
    [Range(0f, 1f)] public float quakeStrength = 0.5f;
    [Tooltip("Mission seconds at which the aftershock begins (0 = none), and how long it lasts.")]
    public float aftershockAt;
    public float aftershockSeconds = 10f;
    [Tooltip("Lines of the loadout's Objectives that belong to this mission: where each tag goes, what each vehicle is for, what to watch for.")]
    public string[] objectives = new string[0];

    [Tooltip("Where the hydrant is, as the empty tank's prompt says it.")]
    public string hydrantAt = "nearby";
    [Tooltip("Said when somebody walks along: what else could take them.")]
    public string ridesNote = "";
    [Tooltip("What gives a falling piece away.")]
    public string debrisSign = "watch for trickling dust";

    [Header("Fire (missions on land)")]
    [Tooltip("0 = no fire. 0.4 is a First Alarm fire in one house.")]
    [Range(0f, 1f)] public float fireStrength;
    [Tooltip("Left alone, the fire takes the next house after this long (seconds).")]
    public float spreadSeconds = 150f;
    [Tooltip("There is no Stretcher in this mission: whoever cannot walk is carried in the crew's arms.")]
    public bool carryInArms;
    [Tooltip("Lines for the loading screen. Empty = the boat missions' tips.")]
    [TextArea(1, 2)] public string[] tips = new string[0];
    [Tooltip("The last line of the report: something true to take home.")]
    [TextArea(1, 2)] public string advice;

    [Header("Residents")]
    public List<ResidentSpec> residents = new List<ResidentSpec>();

    // ------------------------------------------------------------------ the active mission
    static MissionDefinition current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; }

    /// <summary>
    /// The mission being played. The Gameplay scene's MissionBuilder sets it; otherwise it is the one in Resources,
    /// and failing that a plain default - so the rules always exist, even in a scene or a test that has no mission.
    /// </summary>
    public static MissionDefinition Current
    {
        get
        {
            if (current == null) current = LoadShipped();
            if (current == null) current = CreateInstance<MissionDefinition>();
            return current;
        }
        set { current = value; }
    }

    /// <summary>The mission asset that ships with the game, or null if there is none.</summary>
    public static MissionDefinition LoadShipped()
    {
        var all = Resources.LoadAll<MissionDefinition>(ResourceFolder);
        return all != null && all.Length > 0 ? all[0] : null;
    }

    // ------------------------------------------------------------------ the loadout
    /// <summary>The items offered, in the order of the cards.</summary>
    public IReadOnlyList<RescueItemId> ItemOrder => items != null && items.Length > 0 ? items : RescueItems.DisplayOrder;
    /// <summary>The recommended pack.</summary>
    public IReadOnlyList<RescueItemId> Suggested => recommended != null && recommended.Length > 0 ? recommended : RescueItems.Suggested;

    /// <summary>What an item does in this mission.</summary>
    public string Describe(RescueItemDef def)
    {
        if (itemNotes != null) foreach (var n in itemNotes) if (n.id == def.id) return n.text;
        return def.description;
    }

    // ------------------------------------------------------------------ what the briefing can say
    public int Count(Situation situation)
    {
        int n = 0;
        foreach (var r in residents) if (r.situation == situation) n++;
        return n;
    }

    public int CountNeeding(Need need)
    {
        int n = 0;
        foreach (var r in residents) if ((r.needs & need) != 0) n++;
        return n;
    }

    /// <summary>Household name to how many of them are out there.</summary>
    public Dictionary<string, int> Households()
    {
        var map = new Dictionary<string, int>();
        foreach (var r in residents)
        {
            if (string.IsNullOrEmpty(r.household)) continue;
            map[r.household] = map.TryGetValue(r.household, out int n) ? n + 1 : 1;
        }
        return map;
    }

    /// <summary>"Daytime · Flood · 10 residents on the roster · boat holds 4 at a time".</summary>
    public string Meta(int boatCapacity)
    {
        string who = residents.Count == 1 ? "1 resident" : residents.Count + " residents";
        if (onLand) return setting + " · " + who + " · ambulance holds 2";       // the longest of them has to fit on one line of Dispatch
        return setting + " · " + who + " on the roster · boat holds " + boatCapacity + " at a time";
    }

    /// <summary>
    /// What dispatch has told the crew, worked out from the roster so it can never drift from the level: how many
    /// are where, and which items they will want. Packing is a choice, and this is what it is a choice about.
    /// </summary>
    public string Intel()
    {
        var sb = new StringBuilder();

        var where = new List<string>();
        AddCount(where, Count(Situation.OpenWater), "in open water");
        AddCount(where, Count(Situation.Clinging), "clinging to posts");
        AddCount(where, Count(Situation.Rooftop), "on rooftops");
        AddCount(where, Count(Situation.Trapped), "trapped behind debris");
        AddCount(where, Count(Situation.Outdoors), "in the open");
        AddCount(where, Count(Situation.AtHome), fireStrength > 0f ? "cut off at home" : "in damaged homes");
        AddCount(where, Count(Situation.Fire), "behind a kitchen fire");
        AddCount(where, Count(Situation.BehindDebris), "behind a jammed door");
        AddCount(where, Count(Situation.Pinned), "pinned or cut off");
        AddCount(where, Count(Situation.BurningRoom), "in the burning house");
        AddCount(where, Count(Situation.InSmoke), "in smoky rooms");
        if (where.Count > 0) sb.AppendLine("• " + string.Join(", ", where));

        var gear = new List<string>();
        AddCount(gear, CountNeeding(Need.Lifebuoy), "need a Floatie");
        AddCount(gear, CountNeeding(Need.Rope), "need a Rope");
        AddCount(gear, CountNeeding(Need.FirstAid), "hurt, need a First-Aid Kit");
        AddCount(gear, CountNeeding(Need.Stretcher), "need a Stretcher");
        AddCount(gear, CountNeeding(Need.Wedge), "need a Wedge");
        AddCount(gear, CountNeeding(Need.Radio), "behind a live line, need a Radio");
        AddCount(gear, CountNeeding(Need.Mask), "in smoke, need a Mask");
        AddCount(gear, CountNeeding(Need.Crowbar), "behind a jammed door, need a Crowbar");
        if (gear.Count > 0) sb.AppendLine("• " + string.Join(" · ", gear));

        if (reports != null)
            foreach (var r in reports)
                if (!string.IsNullOrWhiteSpace(r)) sb.AppendLine("• " + r.Trim());
        return sb.ToString().TrimEnd();
    }

    static void AddCount(List<string> into, int n, string what)
    {
        if (n > 0) into.Add(n + " " + what);
    }
}

/// <summary>What one item does in one mission, for its card on the loadout screen.</summary>
[System.Serializable]
public class ItemNote
{
    public RescueItemId id;
    [TextArea(1, 3)] public string text;
}
