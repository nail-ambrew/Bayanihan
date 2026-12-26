using System.Collections.Generic;

/// <summary>Puts the sounds of the fire missions into the scene, on top of the ones every mission on land shares.</summary>
public static class FireSounds
{
    static readonly Dictionary<QuakeSound, string[]> Clips = new Dictionary<QuakeSound, string[]>
    {
        { QuakeSound.FireFar, new[] { "Fire_Far" } },
        { QuakeSound.Crackle, new[] { "Flare_Crackle" } },
        { QuakeSound.RoofSheet, new[] { "Roof_Sheet_1", "Roof_Sheet_2" } },
        { QuakeSound.Bucket, new[] { "Bucket" } },
        { QuakeSound.Whistle, new[] { "Whistle" } },
        { QuakeSound.Crowd, new[] { "Crowd_Murmur" } },
        { QuakeSound.Cough, new[] { "Cough_1", "Cough_2" } },
        { QuakeSound.MaskBreath, new[] { "Mask_Breath" } },
        { QuakeSound.Crowbar, new[] { "Crowbar" } },
        { QuakeSound.DoorGives, new[] { "Door_Gives" } },
        { QuakeSound.TankHiss, new[] { "Tank_Hiss" } },
        { QuakeSound.Crying, new[] { "Child_Crying" } },
    };

    /// <summary>Instead of the earthquake's own call to QuakeStreet.Sounds, never as well: that makes the one sound player of the scene.</summary>
    internal static void Make() => QuakeStreet.Sounds("Assets/Audio/Fire/", Clips);
}
