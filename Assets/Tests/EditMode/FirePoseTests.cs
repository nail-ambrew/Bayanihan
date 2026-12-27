using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The poses and the things people wear in the fire missions, on the real skeletons: a hand over the mouth, a cough, going low
/// under smoke, a hand that is held, and the Maskara on both sizes of head.
/// </summary>
public class FirePoseTests
{
    /// <summary>A man, an old woman, a teenager, a small child, Ana, Jomar, Rico and the partner.</summary>
    static readonly string[] Some = { "C16", "C30", "C08", "C03", "C20", "C07", "C13", "C22" };

    CharacterLibrary library;
    GameObject model;
    readonly Dictionary<string, CharacterAnimator> people = new Dictionary<string, CharacterAnimator>();

    [OneTimeSetUp]
    public void Bring()
    {
        library = CharacterLibrary.Instance;
        Assert.IsNotNull(library, "run Bayanihan > Rebuild Character Library");
        model = Object.Instantiate(library.sourceModel);
        people.Clear();
    }

    [OneTimeTearDown]
    public void Clear() { if (model != null) Object.DestroyImmediate(model); }

    /// <summary>
    /// CharacterRig.Spawn only works while playing. Here the whole model stands on its grid, with an animator for each person who is asked for.
    /// </summary>
    CharacterAnimator Person(string id)
    {
        if (!people.TryGetValue(id, out var a))
        {
            var entry = library.Find(id);
            Transform root = CharacterRig.FindDeep(model.transform, entry.Bone("Hips"));
            for (int i = entry.hipsBindingPath.Split('/').Length; i > 0; i--) root = root.parent;
            people[id] = a = model.AddComponent<CharacterAnimator>();
            a.Bind(entry, root);
        }
        a.Overlays = PoseOverlay.None;
        a.Cough = 0f;
        a.HandToFaceWeight = 1f;
        a.HeldHand = null;
        a.Freeze(CharacterPose.Idle, 0.3f);
        return a;
    }

    static Vector3 At(CharacterAnimator a, string bone) => a.Bone(bone).position;
    static Vector3 Mouth(CharacterAnimator a) => a.Bone("Head").TransformPoint(CharacterPoses.MouthAt);

    static float LowestPoint(CharacterAnimator a)
    {
        float low = float.MaxValue;
        foreach (var v in Skin(a)) low = Mathf.Min(low, v.y);
        return low;
    }

    /// <summary>Every point of their skin as they stand now, in the world.</summary>
    static Vector3[] Skin(CharacterAnimator a)
    {
        var r = a.Character.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var baked = new Mesh();
        r.BakeMesh(baked);
        var points = baked.vertices;
        for (int i = 0; i < points.Length; i++) points[i] = r.transform.TransformPoint(points[i]);
        Object.DestroyImmediate(baked);
        return points;
    }

    [TestCaseSource(nameof(Some))]
    public void The_left_hand_lies_over_the_mouth_and_everything_else_stays(string id)
    {
        var a = Person(id);
        Vector3 footL = At(a, "FootL"), footR = At(a, "FootR"), handR = At(a, "HandR"), head = At(a, "Head");
        a.Overlays = PoseOverlay.HandToFace;
        a.Refresh();

        // The palm is a hand's half length beyond the wrist.
        float arm = CharacterPoses.ArmLength(a.Bone("UpperArmL"), a.Bone("ForearmL"), a.Bone("HandL"));
        Vector3 wrist = At(a, "HandL"), palm = wrist + (wrist - At(a, "ForearmL")).normalized * (arm * 0.13f);
        Assert.Less(Vector3.Distance(palm, Mouth(a)), 0.09f, "the palm is not at the mouth");
        Assert.Greater(a.Bone("Head").InverseTransformPoint(wrist).z * a.ForwardSign(), CharacterPoses.MouthAt.z, "the hand is inside the face");

        Assert.Less(Vector3.Distance(footL, At(a, "FootL")), 0.001f);
        Assert.Less(Vector3.Distance(footR, At(a, "FootR")), 0.001f);
        Assert.Less(Vector3.Distance(handR, At(a, "HandR")), 0.001f, "the right hand has to stay free");
        Assert.Less(Vector3.Distance(head, At(a, "Head")), 0.001f, "only a cough bends them");
    }

    [Test]
    public void A_hand_that_has_not_come_up_yet_is_where_it_was()
    {
        var a = Person("C20");
        Vector3 was = At(a, "HandL");
        a.Overlays = PoseOverlay.HandToFace;
        a.HandToFaceWeight = 0f;
        a.Refresh();
        Assert.Less(Vector3.Distance(was, At(a, "HandL")), 0.01f);
    }

    [TestCase("C20")]
    [TestCase("C07")]
    [TestCase("C13")]
    public void A_cough_bends_the_back_and_takes_the_hand_along(string id)
    {
        var a = Person(id);
        Vector3 head = At(a, "Head"), foot = At(a, "FootL"), forward = a.transform.forward * a.ForwardSign();
        a.Overlays = PoseOverlay.HandToFace;
        a.Refresh();
        float before = Vector3.Distance(At(a, "HandL"), Mouth(a));
        a.Cough = 1f;
        a.Refresh();
        Assert.Greater(Vector3.Dot(At(a, "Head") - head, forward), 0.05f, "they do not bend");
        Assert.AreEqual(before, Vector3.Distance(At(a, "HandL"), Mouth(a)), 0.03f, "the hand comes off the mouth");
        Assert.Less(Vector3.Distance(foot, At(a, "FootL")), 0.001f);
    }

    [TestCase("C22")]
    [TestCase("C06")]
    [TestCase("C07")]
    [TestCase("C16")]
    public void Going_low_keeps_the_feet_on_the_ground_the_head_under_the_smoke_and_the_hands_in_front(string id)
    {
        var a = Person(id);
        float ground = LowestPoint(a), head = At(a, "Head").y;
        a.Overlays = PoseOverlay.Crouch;
        a.Refresh();
        float drop = CharacterPoses.CrouchDrop(a);
        Assert.AreEqual(ground, LowestPoint(a) - drop, 0.03f, "the feet float or sink");
        Assert.Less(At(a, "Head").y - drop, head * 0.8f + ground * 0.2f, "they do not go low");
        foreach (var side in new[] { "L", "R" })
            Assert.Greater(Vector3.Dot(At(a, "Hand" + side) - At(a, "UpperArm" + side), a.transform.forward * a.ForwardSign()), 0f, "the arms trail behind the back");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_held_hand_goes_where_it_is_held_and_the_other_arm_does_not_move(bool right)
    {
        var a = Person("C06");
        string held = right ? "R" : "L", free = right ? "L" : "R";
        Vector3 other = At(a, "Hand" + free), to = At(a, "UpperArm" + held) + a.transform.right * (right ? 0.2f : -0.2f) + Vector3.up * 0.1f;
        a.HeldHand = new HandHeld { right = right, at = to, weight = 1f };
        a.Refresh();
        Assert.Less(Vector3.Distance(At(a, "Hand" + held), to), 0.01f);
        Assert.Less(Vector3.Distance(other, At(a, "Hand" + free)), 0.001f);
    }

    [Test]
    public void The_Maskara_covers_nose_and_mouth_on_every_head_of_the_library()
    {
        foreach (var entry in library.characters)
        {
            var a = Person(entry.id);
            var head = a.Bone("Head");
            Covers(System.Array.ConvertAll(Skin(a), v => head.InverseTransformPoint(v) - CharacterPoses.MouthAt), entry.nodeName);
        }
    }

    [Test]
    public void The_Maskara_covers_nose_and_mouth_of_the_players_own_rescuer()
    {
        var skin = CharacterSkin.Load();
        int head = System.Array.IndexOf(skin.boneNames, "Head");
        var toHead = skin.mesh.bindposes[head];
        Covers(System.Array.ConvertAll(skin.mesh.vertices, v => (toHead.MultiplyPoint3x4(v) - FireWear.RescuerMouth) / FireWear.RescuerSize), "the rescuer");
    }

    /// <summary>Points in the mask's own frame. Its middle stands 6 to 8 cm out: the face has to end just behind that, and must not be far from it.</summary>
    static void Covers(Vector3[] face, string who)
    {
        float front = float.MinValue;
        foreach (var p in face) if (Mathf.Abs(p.x) < 0.03f && p.y > -0.03f && p.y < 0.045f) front = Mathf.Max(front, p.z);
        Assert.Less(front, 0.06f, who + "'s nose sticks out of the mask");
        Assert.Greater(front, -0.02f, who + "'s mask hangs in the air");
    }

    [Test]
    public void What_they_wear_is_cheap()
    {
        var mask = FireWear.MaskMesh();
        var cloth = FireWear.ClothMesh();
        Assert.AreEqual(2, mask.subMeshCount, "rubber and filters");
        Assert.LessOrEqual((mask.GetIndexCount(0) + mask.GetIndexCount(1)) / 3, 320);
        Assert.LessOrEqual(cloth.GetIndexCount(0) / 3, 160);
        // It faces forward: what the wearer has in front of the mouth is the outside of the shell.
        Assert.Greater(mask.normals[2 * 9 + 4].z, 0.5f);
        Object.DestroyImmediate(mask);
        Object.DestroyImmediate(cloth);
    }
}
