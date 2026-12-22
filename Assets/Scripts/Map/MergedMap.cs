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
    }
}
