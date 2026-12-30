using UnityEngine;

/// <summary>
/// Tells the shaders where the boat's inside is (BayanihanHull.hlsl), so the flood, the foam and the live water are not drawn
/// in it and plants lie down under it. Added by SimpleBoat, and by FloatOnWater for the boat of the menu film. Looks only:
/// how the boat floats does not depend on it. One boat at a time.
/// </summary>
[DefaultExecutionOrder(200)]        // after whatever moves the boat this frame
public class BoatHull : MonoBehaviour
{
    public const string DeckName = "deck_floor";
    static readonly int HullId = Shader.PropertyToID("_BayanihanHull"), OnId = Shader.PropertyToID("_BayanihanHullOn");

    Transform deck;

    void OnEnable() => deck = CharacterRig.FindDeep(transform, DeckName);

    void LateUpdate()
    {
        if (deck == null) return;
        Shader.SetGlobalMatrix(HullId, deck.worldToLocalMatrix);
        Shader.SetGlobalFloat(OnId, 1f);
    }

    void OnDisable() => Shader.SetGlobalFloat(OnId, 0f);
}
