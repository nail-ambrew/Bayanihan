using UnityEngine;

/// <summary>
/// Something a hose can be aimed at: a fire, or a thing that must be kept cool. The hoses only know this much of it.
/// </summary>
public abstract class WetTarget : Obstacle
{
    [Tooltip("How far from it the nozzle may be (metres).")]
    public float hoseRange = 15f;

    public override VehicleKind ClearedBy => VehicleKind.FireTruck;
    /// <summary>Water would still do something here.</summary>
    public virtual bool WantsWater => !Cleared;
    /// <summary>What to aim at, for somebody standing there.</summary>
    public abstract Vector3 AimFrom(Vector3 nozzle);
    /// <summary>What the button does to it: "aim at the fire".</summary>
    public virtual string Aim => "aim at the fire";
    /// <summary>Water on it for this long.</summary>
    public abstract void Douse(float seconds);
}
