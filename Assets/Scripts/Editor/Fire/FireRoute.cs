using System.Collections.Generic;
using static QuakeRoute;

/// <summary>
/// Where everything of Fire Mission 1 stands, in metres along its two streets and to their side, never as world coordinates:
/// move the mission by changing the numbers here and rebuilding. A. Mapalad Street runs from west to east and plus is its north
/// side, the hall's; Bagumbayan leaves it at 179, starts there, and its plus side is protected land.
/// </summary>
public static class FireRoute
{
    static readonly Dictionary<Way, string[]> Streets = new Dictionary<Way, string[]>
    {
        { Way.Mapalad,    new[] { MabuhayLevelBuilder.MapaladId } },
        { Way.Bagumbayan, new[] { MabuhayLevelBuilder.BagumbayanId } },
    };

    internal static Spot M(float s, float side, float turn = 0f) => new Spot(Way.Mapalad, s, side, turn);
    internal static Spot B(float s, float side, float turn = 0f) => new Spot(Way.Bagumbayan, s, side, turn);

    /// <summary>All of it, for the steps every mission on land shares.</summary>
    public static EarthquakeSceneBuilder.Plan Plan => new EarthquakeSceneBuilder.Plan
    {
        scenePath = "Assets/Scenes/Maps/MabuhayFire.unity", folder = "Assets/Generated/MabuhayFire",
        // From a little past the corner with Bagumbayan to the street's east end, and Bagumbayan as far as the hall.
        roads = Streets, used = (way, length) => way == Way.Mapalad ? (168f, 474f) : (0f, 146f),
        residents = Residents, places = Places, set = Set, lots = Lots, indoors = new[] { "joan", "bimbo" },
        trodden = new[] { ("Row", 22f), ("Place_Hall", 11f), ("Start", 7f), ("Path_1", 4f), ("Path_2", 4f), ("Path_3", 4f) }
    };

    /// <summary>The row: the middle of its front, how wide a unit is and how deep the row (metres).</summary>
    public const float RowAt = 336f, RowFront = -4f, UnitWide = 4.4f, RowDeep = 10.5f;
    /// <summary>How far the hose reaches from the parked truck, and how far the places that need water may lie from where it parks best.</summary>
    public const float HoseReach = 25f, WaterWithin = 23f;

    /// <summary>A place in or by the row: metres along its front from its middle (east is plus), and metres behind its front.</summary>
    internal static Spot InRow(float x, float behind, float turn = 0f) => M(RowAt + x, RowFront - behind, turn);

    public static readonly Dictionary<string, Spot> Residents = new Dictionary<string, Spot>
    {
        { "ana",    M(337.6f, -2f, 180f) },       // before the door, as near as the heat lets her
        { "bimbo",  InRow(1.1f, 9.3f) },            // under the bed in the back room
        { "pacing", InRow(-4.7f, 3.3f) },           // the west unit's front room
        { "toto",   M(321.4f, -3.1f) },
        { "rico",   InRow(-0.9f, 5.6f) },           // the kitchen floor
        { "liza",   InRow(4.6f, 2.8f) },            // the east unit's front room
        { "celso",  InRow(-4.9f, 7.6f) },           // the west unit's back room
        { "joan",   M(327.8f, 5.6f) },              // inside her store
        { "jomar",  M(333.4f, 2.8f) },              // on the kerb
        { "lyka",   M(361.6f, -16f, 70f) },         // the far end of the back alley
    };

    public static readonly Dictionary<string, Spot> Places = new Dictionary<string, Spot>
    {
        { "Start",          M(455f, -0.4f, 90f) },
        { "Start_Partner",  M(456.6f, -1.4f, 90f) },
        { "Park_FireTruck", M(447f, 1.5f, 90f) },
        // Two wheels over the kerb: all of it stays outside the 5 m round Macaria, across the street.
        { "Park_Ambulance", B(125f, -2.7f, 90f) },
        { "Row",            M(RowAt, RowFront) },
        { "Hydrant",        M(350.6f, 2.8f) },
        // Where the truck stands best: beside the hydrant, with all that burns in reach.
        { "Best_Parking",   M(347.5f, 1.2f, 90f) },
        // West of the hall, between the footpath's end and the street in front of it: in reach of both.
        { "Place_Hall",     B(113.6f, -5.4f) },
        // The footpath, from the street to the hall's corner. Marked only so that the ground stays open.
        { "Path_1",         M(275.4f, 5f) }, { "Path_2", M(275.2f, 11f) }, { "Path_3", M(272.4f, 17.5f) },
        { "Station",        M(460.7f, -3.4f) },
    };

    /// <summary>What is in the way, and where those behind it come out to.</summary>
    public static readonly Dictionary<string, Spot> Set = new Dictionary<string, Spot>
    {
        { "Jammed",     InRow(-4.4f, 0f) },
        { "Jammed_Out", InRow(-4.4f, -1f) },
        { "Line",       InRow(4.4f, -0.5f) },
        { "Line_Out",   InRow(4.4f, -1.1f) },
        { "Tank",       M(333f, -14.9f) },
        { "Tank_Out",   InRow(-4.4f, 11.6f, 180f) },
        { "Store",      M(327.8f, 3.4f) },
        { "Store_Out",  M(327.8f, 2.7f) },
    };

    /// <summary>
    /// Ground the mission needs free: the row and its neighbours, the alley behind it, the footpath to the hall and the hall's
    /// west side, and the gate of the fire station.
    /// </summary>
    static readonly (Way way, float from, float to, float near, float far)[] Lots =
    {
        (Way.Mapalad, 319.5f, 349.8f, -3f, -14.2f),
        (Way.Mapalad, 326f, 364f, -13.9f, -18.3f),
        (Way.Mapalad, 331f, 336f, -17f, -20f),
        (Way.Mapalad, 271.8f, 279.4f, 2.4f, 15.5f),
        (Way.Bagumbayan, 108.5f, 118f, -3f, -15f),
        (Way.Mapalad, 458.6f, 462.8f, -2.9f, -9f),
    };

    /// <summary>
    /// Houses stood on cleared ground, and what the fire did to each: 0 whole, 1 sooted, 2 scorched, 3 half burnt, 4 burnt out. The
    /// kind is part of the library's name for the house.
    /// </summary>
    public static readonly (Spot at, string kind, int grade)[] Houses =
    {
        (M(323.6f, -6.9f), "House_46_White_Parapet_Box", 2),        // the house beyond: a passage from the row, the last the fire takes
        (M(347.4f, -6.6f), "Shanty2F_B", 2),                        // the row's east neighbour, downwind: it caught the worst of the sparks
        // The shacks behind the alley burned in the first minutes. Everybody from them is out.
        (M(326.6f, -19.6f), "TinShack_A", 4), (M(333.3f, -20.4f), "TarpShack_Q", 4), (M(338.6f, -20f), "TinShack_P", 4),
        (M(348.7f, -20.4f), "TarpShack_B", 4), (M(354.4f, -19.9f), "SariSari_Q", 3), (M(359.8f, -20.4f), "TarpShack_T", 3),
        (M(353.8f, -13.1f), "TinShack_M", 3),
    };

    /// <summary>The crowd that watches, and where they step back to once the tanod has them behind the rope.</summary>
    public static readonly (Spot stand, Spot back)[] Crowd =
    {
        (M(320.4f, 2.7f), M(312.6f, 2.9f)), (M(318.8f, 2.9f), M(311.4f, 3f)), (M(317.4f, 2.6f), M(310f, 2.8f)),
        (M(318.6f, -2.7f), M(312.2f, -2.8f)), (M(317f, -2.9f), M(310.8f, -2.9f)),
    };

    public static readonly Spot Tanod = M(315.4f, -2.7f, -90f), VolunteerFrom = M(290f, 2.8f, -90f), VolunteerAt = M(314.6f, 2.8f, -90f);
}
