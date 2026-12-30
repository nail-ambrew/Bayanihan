using UnityEngine;

/// <summary>
/// Draws a map made of thousands of loose parts as a few big pieces. The parts keep their colliders and their places; only
/// their renderers are switched off when the scene starts. Built by <c>MapMerger</c> (Bayanihan > Look > Merge Manila Map).
/// </summary>
public class MergedMap : MonoBehaviour
{
    [Tooltip("The groups whose own renderers the merged pieces replace.")]
    public Transform[] originals;
    [Tooltip("Holds the merged pieces. Off in the Editor, so the loose parts can still be seen and moved there.")]
    public GameObject merged;

    void Awake()
    {
        if (merged == null) return;
        foreach (var root in originals)
            if (root != null)
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>(true)) part.enabled = false;
        merged.SetActive(true);
        foreach (var piece in merged.GetComponentsInChildren<MeshRenderer>())
            if (piece.sharedMaterial != null && System.Array.Exists(Small, s => piece.sharedMaterial.name.Contains(s))) DropFarOff(piece);
    }

    /// <summary>Materials used only on things too thin or small to make out far off: cables, rails, frames, posters, pots, jeepney lettering.</summary>
    static readonly string[] Small =
        { "cable", "metal_rusted", "sign_white", "sign_red", "sign_ink", "plant_green", "poster", "plastic_blue", "fabric", "wood_weathered" };

    /// <summary>
    /// They were nearly half of Low's triangles, most of them behind fog. They go at about 67 m on Low, 125 m on Medium
    /// and 160 m on High (the LOD bias of <see cref="GameplayQuality"/>).
    /// </summary>
    static void DropFarOff(Renderer piece)
    {
        var group = piece.gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(0.139f, new[] { piece }) });
        group.localReferencePoint = piece.transform.InverseTransformPoint(piece.bounds.center);
        group.size = 40f;                   // the same for every piece, whatever its own size, so they all go at one distance
    }
}
