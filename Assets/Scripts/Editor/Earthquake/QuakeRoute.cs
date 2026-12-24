using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where everything of Earthquake Mission 1 stands, in metres along the two streets and to their side, never as world
/// coordinates: move the mission by changing the numbers here and rebuilding. Side is to the left going up the street's
/// line, so on Bagumbayan plus is north (the protected side) and minus is south. The hall's front is at about s = 127, the
/// corner at 24, and Bagumbayan's south end meets A. Mapalad at about 180 of that street.
/// </summary>
public static class QuakeRoute
{
    /// <summary>One place: a street, how far along it, how far to its side, and which way it faces.</summary>
    public readonly struct Spot
    {
        public readonly bool mapalad;
        public readonly float s, side;
        /// <summary>Degrees from "towards the street's middle": 0 faces the street, 90 faces down the line (towards its start), -90 up it.</summary>
        public readonly float turn;
        public Spot(bool mapalad, float s, float side, float turn = 0f) { this.mapalad = mapalad; this.s = s; this.side = side; this.turn = turn; }
    }

    static Spot B(float s, float side, float turn = 0f) => new Spot(false, s, side, turn);
    static Spot M(float s, float side, float turn = 0f) => new Spot(true, s, side, turn);

    /// <summary>The residents' places. The six houses of the set pieces stand round these.</summary>
    public static readonly Dictionary<string, Spot> Residents = new Dictionary<string, Spot>
    {
        { "nico",   B(166f, -3.3f) },
        { "rosing", B(103f, -6.2f) },
        { "nida",   B(79f, -5.6f) },
        { "lorna",  B(86.4f, -6.5f) },
        { "ella",   B(86.4f, -6.5f) },
        { "ben",    B(31.9f, -6.2f) },
        { "kiko",   B(32.3f, -7.1f) },
        { "mila",   B(9f, -5.2f) },
        { "dodong", M(190f, 5.2f) },
        { "tonyo",  M(230.5f, 2.9f) },
    };

    /// <summary>The other places of the mission, by the name of the object that marks them.</summary>
    public static readonly Dictionary<string, Spot> Places = new Dictionary<string, Spot>
    {
        { "Start",          B(125.5f, -2.2f, 90f) },
        { "Start_Partner",  B(127f, -3.2f, 90f) },
        // Parked nose to the west along the south kerb, so the street stays open past them, and behind the crew, so the
        // first thing they see is the street. The two behind stand nose out, with room to pull past. The hall's front stays clear.
        { "Park_Tractor",   B(145.5f, -2.2f, 68f) },
        { "Park_Ambulance", B(134f, -2.1f, 90f) },
        { "Park_FireTruck", B(156f, -1.9f, 80f) },
        { "Hydrant",        B(131f, -3.9f) },
        { "Place_Medical",  B(127f, -5f) },
        { "Place_Field",    B(203f, -9f) },
        { "Place_Exit",     B(213f, 0f, 90f) },
        // The tree and the line that cut Tonyo off.
        // It leaves the north sidewalk open: people can pass it, vehicles cannot.
        { "Tree",           M(214f, -2.6f) },
        { "Line",           M(222f, 1.5f) },
    };

    /// <summary>The set pieces: what is in the way, where it is put down, and where those behind it come out to.</summary>
    public static readonly Dictionary<string, Spot> Set = new Dictionary<string, Spot>
    {
        { "Fire",       B(86.4f, -5.1f) },
        { "Fire_Out",   B(86.4f, -3.7f) },
        { "Slab",       B(31.6f, -4.9f) },
        { "Slab_Aside", B(27.8f, -6f, 20f) },
        { "Slab_Out",   B(31.6f, -3.7f) },
        { "Wall",       M(190f, 5.6f) },
        { "Wall_Aside", M(193.6f, 6f, 8f) },
        // Laid along the south sidewalk, clear of the carriageway.
        { "Tree_Aside", M(220.3f, -3.9f, 86f) },
    };

    /// <summary>Broken stretches of road (the middle of each).</summary>
    public static readonly Spot[] Rough = { B(96f, 0f), B(66f, 0f), B(45f, 0f), M(186f, 0f), M(206f, 0f) };

    /// <summary>The two small rooms that hold people, built on free ground: Lorna's outdoor kitchen and Ben's. The middle of the front, and the width.</summary>
    public static readonly (Spot front, float width, bool kitchen)[] Rooms = { (B(86.4f, -5.2f), 3.2f, true), (B(31.6f, -5.2f), 3.2f, false) };

    /// <summary>Houses stood on free ground, so that everybody's place has one behind it: where, what kind (part of its name), and how badly it was hit.</summary>
    public static readonly (Spot at, string kind, int grade)[] Houses =
    {
        (B(103.5f, -10.5f), "Out_Street", 1),      // Rosing's
        (B(80.5f, -8.8f), "SariSari", 1),           // Nida's store
        (M(191f, 10.5f), "Shanty2F", 2),            // beside Dodong
    };
}
