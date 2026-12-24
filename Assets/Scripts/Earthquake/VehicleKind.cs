/// <summary>The rescue vehicles of the missions on land, as flags: what a rescue takes, and what freed somebody.</summary>
[System.Flags]
public enum VehicleKind
{
    None = 0,
    /// <summary>Carries two patients a trip. Cannot pass debris.</summary>
    Ambulance = 1,
    /// <summary>Puts out fires, on a limited tank.</summary>
    FireTruck = 2,
    /// <summary>Clears roads and lifts slabs. The slowest.</summary>
    Tractor = 4
}
