using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where everything of Earthquake Mission 1 stands, in metres along its streets and to their side, never as world
/// coordinates: move the mission by changing the numbers here and rebuilding. Side is to the left going up the street's line.
/// The way round is 833 m and starts where Hebron Street meets J. M. Loyola: Loyola to 266, Espiritu to 335, San Jose and its
/// bridge to 423, A. Laurora to 628, then Hebron over the creek and back north. Minus is the inside of the loop.
/// </summary>
public static class QuakeRoute
{
    /// <summary>The streets of the mission, each one line made of the map's own roads (<see cref="Roads"/>).</summary>
    public enum Way
    {
        /// <summary>The way round: J. M. Loyola, Espiritu, San Jose over the bridge, A. Laurora, Hebron and back.</summary>
        Loop,
        /// <summary>R. Capanayan Street, a dead end off J. M. Loyola.</summary>
        Capanayan,
        /// <summary>The short cut past the school: P. Barabat Street, then the concrete lane up to J. M. Loyola.</summary>
        School,
        /// <summary>J. M. Loyola on to the east, the way to the hospital.</summary>
        East,
        /// <summary>A. Mapalad Street, where Fire Mission 1 burns (<see cref="FireRoute"/>).</summary>
        Mapalad,
        /// <summary>Bagumbayan Street, past the Barangay Hall.</summary>
        Bagumbayan
    }

    /// <summary>The OpenStreetMap roads each line is made of, one after the other. Every one is turned to start where the last ended; a minus in front turns the first.</summary>
    public static readonly Dictionary<Way, string[]> Roads = new Dictionary<Way, string[]>
    {
        { Way.Loop,      new[] { "w774668028", "w860980577", "w145889366", "w145886060", "w145886091", "w1064426216", "w1064426215", "w145886108" } },
        { Way.Capanayan, new[] { "w902593729" } },
        { Way.School,    new[] { "-w902588269", "w1149367890" } },
        { Way.East,      new[] { "-w754820329" } },
    };

    /// <summary>How much of a street belongs to the mission (metres from its start): a little of the way to the hospital, all of the others.</summary>
    public static float Used(Way way, float length) => way == Way.East ? 32f : length;

    /// <summary>One place: a street, how far along it, how far to its side, and which way it faces.</summary>
    public readonly struct Spot
    {
        public readonly Way way;
        public readonly float s, side;
        /// <summary>Degrees from "towards the street's middle": 0 faces the street, 90 faces down the line (towards its start), -90 up it.</summary>
        public readonly float turn;
        public Spot(Way way, float s, float side, float turn = 0f) { this.way = way; this.s = s; this.side = side; this.turn = turn; }
    }

    /// <summary>All of it, for the steps the earthquake's scene shares with other missions on land.</summary>
    public static EarthquakeSceneBuilder.Plan Plan => new EarthquakeSceneBuilder.Plan
    {
        scenePath = "Assets/Scenes/Maps/MabuhayEarthquake.unity", folder = "Assets/Generated/MabuhayEarthquake",
        roads = Roads, used = (way, length) => (0f, Used(way, length)), residents = Residents, places = Places, set = Set, lots = Lots,
        trodden = new[] { ("Place_Medical", 9f), ("Start", 5f), ("Place_Field", 12f) }
    };

    internal static Spot L(float s, float side, float turn = 0f) => new Spot(Way.Loop, s, side, turn);
    internal static Spot C(float s, float side, float turn = 0f) => new Spot(Way.Capanayan, s, side, turn);
    internal static Spot P(float s, float side, float turn = 0f) => new Spot(Way.School, s, side, turn);
    internal static Spot E(float s, float side, float turn = 0f) => new Spot(Way.East, s, side, turn);

    /// <summary>The residents' places, about a hundred metres from one to the next all the way round.</summary>
    public static readonly Dictionary<string, Spot> Residents = new Dictionary<string, Spot>
    {
        { "nico",   L(683.65f, 11.3f) },        // Hebron, hiding in the gap behind the corner house: heard before he is seen
        { "rosing", L(65f, -4.1f) },            // J. M. Loyola
        { "nida",   P(174f, 3.9f) },            // the lane beside the school
        { "lorna",  L(557f, -7.5f) },           // A. Laurora
        { "ella",   L(557f, -7.5f) },
        { "ben",    L(206.3f, -7.7f) },         // J. M. Loyola, near Espiritu
        { "kiko",   L(206.7f, -8.6f) },
        { "mila",   L(300.4f, 5.5f) },          // Espiritu, in her yard beside the gate post
        { "dodong", L(446f, -6.2f) },           // the corner past the San Jose bridge
        { "tonyo",  C(33f, 2.7f) },           // R. Capanayan
    };

    /// <summary>The other places of the mission, by the name of the object that marks them.</summary>
    public static readonly Dictionary<string, Spot> Places = new Dictionary<string, Spot>
    {
        // On Hebron Street between the chapel and the school, half way between the two ends of the job.
        { "Start",          L(781f, -1.2f, -90f) },
        { "Start_Partner",  L(779.5f, -2.2f, -90f) },
        // Parked on the right of the way they face: two to the north, the ambulance first, and the fire truck to the south, where the smoke is.
        { "Park_Ambulance", L(816f, -2.2f, -90f) },
        { "Park_Tractor",   L(803f, -1.4f, -90f) },
        { "Park_FireTruck", L(769f, 2.1f, 90f) },
        { "Hydrant",        L(763f, 4.1f) },
        { "Place_Medical",  L(790.5f, -6.4f) },
        { "Place_Field",    P(57f, 6.6f) },     // before the school's gate
        { "Place_Exit",     E(36f, 0f, 90f) },
        // The tree and the line that cut Tonyo off. The tree leaves the far sidewalk open: people can pass it, vehicles cannot.
        { "Tree",           C(14f, -2.6f) },
        { "Line",           C(22f, 1.5f) },
    };

    /// <summary>The set pieces: what is in the way, where it is put down, and where those behind it come out to.</summary>
    public static readonly Dictionary<string, Spot> Set = new Dictionary<string, Spot>
    {
        { "Fire",       L(557f, -6.1f) },
        { "Fire_Out",   L(557f, -4.7f) },
        { "Slab",       L(206f, -6.4f) },
        { "Slab_Aside", L(202.2f, -7.5f, 20f) },
        { "Slab_Out",   L(206f, -5f) },
        { "Wall",       L(446f, -6.6f) },
        { "Wall_Aside", L(449.6f, -7f, 8f) },
        // Between Mila's gate and the street.
        { "Rubble",       L(300.4f, 4.1f) },
        { "Rubble_Aside", L(296.4f, 3.9f) },
        // Laid along the sidewalk, off the house behind it, with room for the tractor on the other side.
        { "Tree_Aside", C(20.3f, -2.9f, 86f) },
    };

    /// <summary>Where the aftershock closes a street to vehicles: the foot of the wall that falls across it.</summary>
    public static readonly Spot Closed = P(122f, 3.2f);

    /// <summary>Open ground off the mission's own streets, for those who are found behind the houses: the side street by Nico.</summary>
    public static readonly Spot[] AlsoOpen = { L(691.5f, 10f), L(691.5f, 15f) };

    /// <summary>The pairs of neighbours who can be asked for help, and what the report calls their street.</summary>
    public static readonly (string street, Spot one, Spot other)[] Helpers =
    {
        ("Espiritu Street", L(303f, 4f, 60f), L(304.4f, 4.1f, 60f)),                // near Mila
        ("A. Laurora Street", L(453f, -3.6f, 180f), L(454.4f, -3.7f, 180f)),        // past the San Jose bridge, near Dodong
        ("the school lane", P(163f, 2.7f, 60f), P(161.6f, 2.8f, 60f)),              // on the way from Nida to the field
    };

    /// <summary>Broken stretches of road (the middle of each).</summary>
    public static readonly Spot[] Rough = { L(120f, 0f), L(190f, 0f), L(318f, 0f), L(430f, 0f), L(490f, 0f), L(575f, 0f), C(9f, 0f), P(90f, 0f) };

    /// <summary>The two small rooms that hold people, built on cleared lots: Lorna's outdoor kitchen and Ben's. The middle of the front, and the width.</summary>
    public static readonly (Spot front, float width, bool kitchen)[] Rooms = { (L(557f, -6.2f), 3.2f, true), (L(206f, -6.7f), 3.2f, false) };

    /// <summary>Houses stood on cleared lots: where, what kind (part of its name), and how badly it was hit.</summary>
    public static readonly (Spot at, string kind, int grade)[] Houses = { (L(446f, -13f), "Shanty2F", 2) };

    /// <summary>
    /// Ground the mission needs free: the houses, walls and plants of the flood's map are left out of it. From where to where along
    /// the street, and from how far to how far to its side.
    /// </summary>
    public static readonly (Way way, float from, float to, float near, float far)[] Lots =
    {
        (Way.Loop, 783.4f, 797.6f, -3.6f, -16f),        // the medical station
        (Way.School, 49f, 64.5f, 3f, 21f),              // from P. Barabat up to the school's gate
        (Way.Loop, 552.6f, 561.4f, -4.2f, -13f),        // Lorna's
        (Way.Loop, 200.4f, 211.4f, -4.4f, -13f),        // Ben's
        (Way.Loop, 441.8f, 451f, -4f, -17f),            // Dodong's
        (Way.Loop, 538f, 543f, 4f, 5.6f),               // the wall the aftershock brings down
    };

    /// <summary>The loop's two bridges, from and to.</summary>
    public static readonly (float from, float to)[] Bridges = { (376f, 426f), (650f, 668f) };

    /// <summary>From the middle of the street to the far edge of its sidewalk.</summary>
    public static float Edge(Way way, float s) => way == Way.Loop ? (s < 335f ? 4.5f : 4f) : way == Way.East ? 4.5f : 3f;

    /// <summary>Whether something of the mission stands within this many metres along or beside the spot.</summary>
    public static bool IsTaken(Spot at, float room)
    {
        foreach (var some in new[] { Residents.Values, Places.Values, Set.Values })
            foreach (var q in some) if (q.way == at.way && Mathf.Abs(q.s - at.s) < room) return true;
        return false;
    }
}
