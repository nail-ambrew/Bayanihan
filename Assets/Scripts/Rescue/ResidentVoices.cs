using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One spoken take: the clip and what is said in it (shown as a subtitle).</summary>
[Serializable]
public class VoiceLine
{
    public AudioClip clip;
    [Tooltip("What is said, for the subtitle. Empty = a sound caption, \"(calls for help)\".")]
    [TextArea(1, 3)] public string text = "";
}

/// <summary>The voice of one resident: who it is, which voice actor, and their takes.</summary>
[Serializable]
public class ResidentVoice
{
    [Tooltip("The resident's full name as the mission spells it (ResidentSpec.displayName), e.g. \"Ben Dela Cruz\".")]
    public string resident = "";
    [Tooltip("The voice it was recorded with (ElevenLabs), for the record.")]
    public string voice = "";
    public List<VoiceLine> lines = new List<VoiceLine>();
}

/// <summary>
/// What the residents call out when the crew first spots them (ResidentCalls plays it). Kept at Resources/Audio/
/// ResidentVoices and filled by Bayanihan > Audio > Build Resident Voices. Only adults and teens are voiced for now: there
/// are no child or elder voices yet, so the kids and the elders stay silent (they have no entry).
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Resident Voices", fileName = "ResidentVoices")]
public class ResidentVoices : ScriptableObject
{
    public const string ResourcePath = "Audio/ResidentVoices";

    public List<ResidentVoice> voices = new List<ResidentVoice>();

    static ResidentVoices cached;
    static bool looked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cached = null; looked = false; }

    /// <summary>The asset in Resources, or null if there is none.</summary>
    public static ResidentVoices Current
    {
        get
        {
            if (!looked) { looked = true; cached = Resources.Load<ResidentVoices>(ResourcePath); }
            return cached;
        }
    }

    /// <summary>The voice of the resident with this full name, or null if they have none.</summary>
    public ResidentVoice For(string resident)
    {
        foreach (var v in voices)
            if (v != null && string.Equals(v.resident, resident, StringComparison.OrdinalIgnoreCase)) return v;
        return null;
    }
}
