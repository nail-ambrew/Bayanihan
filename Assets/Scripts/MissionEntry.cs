using UnityEngine;

/// <summary>
/// One mission on the Mission screen. A mission with no scene opens the blank placeholder page: the structure is in
/// place before the mission itself is built.
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Mission Entry", fileName = "Mission")]
public class MissionEntry : ScriptableObject
{
    [Tooltip("Stable id, e.g. flood_1.")]
    public string id;
    [Tooltip("The label on the card, e.g. MISSION 1.")]
    public string displayName;
    [Tooltip("The picture on the card. Empty = the category's picture.")]
    public Sprite image;
    [Tooltip("The scene NEXT opens (it must be in Build Settings). Empty = the blank placeholder page.")]
    public string scene;
    [Tooltip("The map this mission is played on (MapChoice), if it has one of its own. Empty = the flood's maps.")]
    public string mapId;

    /// <summary>True while the mission is only a placeholder.</summary>
    public bool IsPlaceholder => string.IsNullOrEmpty(scene);
}
