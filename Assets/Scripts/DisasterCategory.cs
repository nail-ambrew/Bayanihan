using UnityEngine;

/// <summary>
/// A disaster category on the Category screen (Flood, Earthquake, Fire) and its missions. One asset each, in
/// Resources/MissionSelect, made by Bayanihan &gt; Missions &gt; Build Mission Catalogue.
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Disaster Category", fileName = "Category")]
public class DisasterCategory : ScriptableObject
{
    /// <summary>Where the catalogue lives under Resources.</summary>
    public const string ResourceFolder = "MissionSelect";

    [Tooltip("Stable id, e.g. flood.")]
    public string id;
    [Tooltip("The one word on the card, e.g. FLOOD.")]
    public string displayName;
    [Tooltip("Small white icon for headers (optional).")]
    public Sprite icon;
    [Tooltip("The picture on the card.")]
    public Sprite image;
    [Tooltip("Left to right on the Category screen, lowest first.")]
    public int order;
    [Tooltip("Its missions, in the order they are shown.")]
    public MissionEntry[] missions = new MissionEntry[0];

    /// <summary>Every category in the catalogue, in screen order.</summary>
    public static DisasterCategory[] All()
    {
        var all = Resources.LoadAll<DisasterCategory>(ResourceFolder);
        System.Array.Sort(all, (a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.id, b.id));
        return all;
    }
}
