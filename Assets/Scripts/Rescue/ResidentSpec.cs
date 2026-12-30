using System;
using UnityEngine;

/// <summary>
/// One resident on the mission's roster: who they are, what state they are in, and where they wait. The scene only
/// supplies a place (an anchor object with this name); everything else comes from here, so the briefing and the
/// level cannot disagree about who is out there.
/// </summary>
[Serializable]
public class ResidentSpec
{
    [Tooltip("Short key, unique in the mission: joy, cesar...")]
    public string id;
    [Tooltip("As the barangay would write it on the list.")]
    public string displayName;
    [Tooltip("Family name. Residents who share one are a household, and getting them all to the hall earns a bonus.")]
    public string household;
    public CharacterCategory category = CharacterCategory.Adult;
    [Tooltip("Optional: a particular person from the character library (C26...). Empty = a random one of the category.")]
    public string characterId;
    public Situation situation = Situation.OpenWater;
    [Tooltip("What has to be packed to bring them aboard. On the boat Salbabida, Lubid, Botika; on land Botika, Stretcher, Kalso, Radyo, Maskara, Bareta.")]
    public Need needs = Need.None;
    [Tooltip("On land: the vehicles this rescue takes.")]
    public VehicleKind vehicles = VehicleKind.None;
    [Tooltip("On land: the id of the resident who carries this one (a baby in arms). They move together.")]
    public string carriedBy;
    [Tooltip("On land: out cold, or as good as. The crew carries them, where the mission has nobody on a stretcher (MissionDefinition.carryInArms).")]
    public bool overcome;
    [Range(0f, 1f)] public float startCondition = 1f;
    [Tooltip("Name of the object in the Gameplay scene that marks where they wait (and which way they face).")]
    public string anchor;
    [Tooltip("On land: what they call out when the crew first sees them. On screen only, until somebody records it.")]
    public string call;
    [Tooltip("On land: what the crew sees when they check this one, if the player gives the tag: walking, breathing and answering for green, then the same three for yellow, then for red. Empty = the quick check, which gives the tag.")]
    public string[] signs = new string[0];
    [Tooltip("On land: from how far they hear the crew call and knock back (metres). The very young do not always answer.")]
    public float answersWithin = 60f;
    [Tooltip("A line for the briefing, if there is something worth telling the crew about this resident.")]
    [TextArea(1, 3)] public string note;

    public bool Injured => (needs & Need.FirstAid) != 0;

    /// <summary>The first word of the name: how the crew would call out to them.</summary>
    public string CallName
    {
        get
        {
            if (string.IsNullOrEmpty(displayName)) return id;
            int space = displayName.IndexOf(' ');
            return space > 0 ? displayName.Substring(0, space) : displayName;
        }
    }
}
