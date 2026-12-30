using System.Collections.Generic;
using UnityEngine;

/// <summary>Which row of the character model a person came from. Doubles as the "who is this" tag.</summary>
public enum CharacterCategory { Kid, Teen, Adult, Rescuer, Elder }

/// <summary>The four animation states every character in the model ships with.</summary>
public enum CharacterPose { Idle, Walk, Float, Swim }

/// <summary>One of the people in the character model, with their clips and measures.</summary>
[System.Serializable]
public class CharacterEntry
{
    [Tooltip("Short id, e.g. C07.")]
    public string id;
    [Tooltip("Exact node name in the model, e.g. C07_Teen_NavyHoodie.")]
    public string nodeName;
    public CharacterCategory category;

    [Tooltip("The path the clips use to address this character's hip bone, from the animation root. " +
             "Filled in by Bayanihan > Rebuild Character Library; it's what pins down which object to sample on.")]
    public string hipsBindingPath;

    public AnimationClip idle;
    public AnimationClip walk;
    public AnimationClip floating;
    public AnimationClip swim;
    [Tooltip("Another way of standing, and talking with the hands. Empty in the old model.")]
    public AnimationClip run, idleB, talk;

    [Tooltip("Metres over the ground in one round of the walk, and of the run (people.json). 0 = not known.")]
    public float stride, runStride;
    [Tooltip("How tall they stand (metres). 0 = not known.")]
    public float height;
    [Tooltip("Where the mouth is, from the Head bone. Zero = the old model's.")]
    public Vector3 mouth;
    [Tooltip("What a life vest goes round, at five heights from the waist to the collar bones: height from the Chest bone, half the width, the front, the back (metres, people.json). Empty = not known.")]
    public Vector4[] torso;
    [Tooltip("How high the shoulders are over the Chest bone (metres).")]
    public float shoulder;

    /// <summary>Where the mouth is, from the Head bone. A mask or a cloth goes here.</summary>
    public Vector3 Mouth => mouth != Vector3.zero ? mouth : CharacterPoses.MouthAt;
    /// <summary>What a life vest goes round. Whoever was not measured has a middling man's, in their own size.</summary>
    public Vector4[] Torso => Measured ? torso : System.Array.ConvertAll(Middling, r => r * Tall);
    /// <summary>How high the shoulders are over the Chest bone (metres).</summary>
    public float Shoulder => Measured ? shoulder : 0.163f * Tall;
    bool Measured => torso != null && torso.Length == Middling.Length;
    float Tall => height > 0f ? height : 1.6f;
    /// <summary>C16's, for one metre of height.</summary>
    static readonly Vector4[] Middling = { new Vector4(-0.088f, 0.104f, 0.070f, -0.068f), new Vector4(-0.044f, 0.106f, 0.068f, -0.065f), new Vector4(0.000f, 0.119f, 0.074f, -0.074f), new Vector4(0.066f, 0.111f, 0.077f, -0.085f), new Vector4(0.120f, 0.108f, 0.076f, -0.085f) };
    /// <summary>The size of this head against the old model's, which masks and cloths are made for: how far the mouth stands out over the bone.</summary>
    public float HeadSize => Mouth.z / CharacterPoses.MouthAt.z;
    /// <summary>How fast the walk carries them at its own speed (m/s): played at this rate over the ground, the feet do not slide.</summary>
    public float WalkPace => stride > 0f && walk != null && walk.length > 0f ? stride / walk.length : 1.5f;
    /// <summary>The same for the run; 0 if they have none.</summary>
    public float RunPace => runStride > 0f && run != null && run.length > 0f ? runStride / run.length : 0f;

    public AnimationClip Clip(CharacterPose pose)
    {
        switch (pose)
        {
            case CharacterPose.Walk:  return walk;
            case CharacterPose.Float: return floating;
            case CharacterPose.Swim:  return swim;
            default:                  return idle;
        }
    }

    /// <summary>Bone names are the id plus a fixed suffix: C07_Hips, C07_ThighL, C07_FootL...</summary>
    public string Bone(string suffix) => id + "_" + suffix;

    public bool IsComplete => !string.IsNullOrEmpty(nodeName) && idle != null;
}

/// <summary>
/// Catalogue of the people in the character model and their clips, so runtime code never has to hunt through
/// hundreds of animation sub-assets by name. Rebuild it from the menu: Bayanihan > Rebuild Character Library.
///
/// Lives in Assets/Resources so nothing in a scene has to hold a reference to it - which also means swapping
/// the character model does not invalidate every serialized field in every scene.
/// </summary>
[CreateAssetMenu(menuName = "Bayanihan/Character Library", fileName = CharacterLibrary.ResourceName)]
public class CharacterLibrary : ScriptableObject
{
    public const string ResourceName = "CharacterLibrary";

    [Tooltip("The imported character model (People/bayanihan_people.glb). Set by the rebuild menu item.")]
    public GameObject sourceModel;
    [Tooltip("Nodes with these names are scenery in the model and are stripped from every spawned character.")]
    public string[] stripNodeNames = { "StudioGround" };
    [Tooltip("Which way the characters face along their own Z axis: 1 = +Z, -1 = -Z. " +
             "Flip this once if everybody faces backwards - it applies to the whole model.")]
    public float forwardSign = 1f;

    public List<CharacterEntry> characters = new List<CharacterEntry>();

    static CharacterLibrary cached;
    static bool searched;

    public static CharacterLibrary Instance
    {
        get
        {
            if (cached == null && !searched)
            {
                searched = true;
                cached = Resources.Load<CharacterLibrary>(ResourceName);
                if (cached == null)
                    Debug.LogWarning($"CharacterLibrary: no Resources/{ResourceName}.asset found. " +
                                     "Run Bayanihan > Rebuild Character Library.");
            }
            return cached;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cached = null; searched = false; }

    /// <summary>Accepts a full node name ("C07_Teen_NavyHoodie") or a short id ("C07"). Null if unknown.</summary>
    public CharacterEntry Find(string idOrNodeName)
    {
        if (string.IsNullOrEmpty(idOrNodeName)) return null;
        foreach (var c in characters)
            if (c.nodeName == idOrNodeName || c.id == idOrNodeName) return c;
        return null;
    }

    // ------------------------------------------------------------------ the crew, dressed for the disaster
    /// <summary>The four of the crew. Scenes and code name them by these ids, whatever they wear.</summary>
    public static readonly string[] Crew = { "C21", "C22", "C23", "C24" };

    /// <summary>
    /// The id of the outfit somebody of the crew wears in this mission: C31 to C34 after an earthquake, C35 to C38 at a fire, and in
    /// the flood their own. Anybody else stays who they are.
    /// </summary>
    public static string Dressed(string id, MissionDefinition mission)
    {
        int who = System.Array.IndexOf(Crew, id);
        return who < 0 || mission == null || !mission.onLand ? id : "C" + ((mission.fireStrength > 0f ? 35 : 31) + who);
    }

    /// <summary>
    /// Like <see cref="Find"/>, with the crew dressed for the mission being played, or in the loadout the one that was picked. Not for
    /// the menu's film and the flood's intro: those always show the flood's crew.
    /// </summary>
    public CharacterEntry FindFor(string id) => Find(Dressed(id, MissionDefinition.Current)) ?? Find(id);

    /// <summary>The model that has every outfit, and the player's own body with it, is in place (not the first model of 30).</summary>
    public bool HasOutfits => Find("C38") != null;

    public CharacterEntry RandomOf(params CharacterCategory[] categories)
    {
        var pool = new List<CharacterEntry>();
        foreach (var c in characters)
        {
            if (!c.IsComplete) continue;
            if (categories == null || categories.Length == 0) { pool.Add(c); continue; }
            foreach (var cat in categories)
                if (c.category == cat) { pool.Add(c); break; }
        }
        if (pool.Count == 0) return null;
        return pool[Random.Range(0, pool.Count)];
    }

    /// <summary>The people a flood victim can be: everyone except the rescue crew.</summary>
    public CharacterEntry RandomCivilian() =>
        RandomOf(CharacterCategory.Kid, CharacterCategory.Teen, CharacterCategory.Adult, CharacterCategory.Elder);

    /// <summary>Any of the crew, dressed for the mission.</summary>
    public CharacterEntry RandomRescuer() => FindFor(Crew[Random.Range(0, Crew.Length)]);
}
