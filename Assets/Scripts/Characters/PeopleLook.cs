using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// People are the brightest thing in the picture (Docs/ART_BIBLE.md). Swaps a character's flat colours for the same colours
/// on Bayanihan/Surface with its person keyword: more fill in the shade and a bright edge against the light. The settings are
/// in Resources/Looks/Person.mat, which also keeps that shader variant in builds.
/// </summary>
public static class PeopleLook
{
    static readonly Dictionary<Material, Material> made = new Dictionary<Material, Material>();
    static Material template;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { made.Clear(); template = null; }

    public static void Dress(Renderer r)
    {
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = Of(mats[i]);
        r.sharedMaterials = mats;
    }

    static Material Of(Material from)
    {
        if (template == null) template = Resources.Load<Material>("Looks/Person");
        if (from == null || template == null || from.IsKeywordEnabled("_EMISSION")) return from;
        if (made.TryGetValue(from, out var m) && m != null) return m;

        bool gltf = from.HasProperty("baseColorFactor");
        if (!gltf && !from.HasProperty("_BaseColor")) return from;
        m = new Material(template) { name = from.name };
        m.SetColor("_BaseColor", from.GetColor(gltf ? "baseColorFactor" : "_BaseColor"));
        m.SetTexture("_BaseMap", from.GetTexture(gltf ? "baseColorTexture" : "_BaseMap"));
        m.SetFloat("_Smoothness", gltf ? 1f - from.GetFloat("roughnessFactor") : from.GetFloat("_Smoothness"));
        return made[from] = m;
    }
}
