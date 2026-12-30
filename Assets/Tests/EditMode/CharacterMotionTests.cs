using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// How people move over the ground: the stride follows the speed they really have, so that a foot that is down stays where it is.
/// First on a stick figure whose clips are made here, then on the clips of everybody in the library who has a stride.
/// </summary>
public class CharacterMotionTests
{
    const float WalkStride = 1.2f, RunStride = 2.4f, Dt = 1f / 60f;

    readonly List<Object> made = new List<Object>();

    [TearDown]
    public void Clear()
    {
        foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
        made.Clear();
    }

    // ------------------------------------------------------------------ a stick figure
    /// <summary>A clip in which the foot goes back evenly by a whole stride, at a height that tells the clips apart.</summary>
    AnimationClip Clip(float length, float stride, float footHeight)
    {
        var clip = new AnimationClip { legacy = true };
        const string foot = "T01_Somebody/T01_Hips/T01_FootL";
        clip.SetCurve(foot, typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, length, 0f));
        clip.SetCurve(foot, typeof(Transform), "localPosition.y", AnimationCurve.Constant(0f, length, footHeight));
        clip.SetCurve(foot, typeof(Transform), "localPosition.z", AnimationCurve.Linear(0f, stride * 0.5f, length, -stride * 0.5f));
        made.Add(clip);
        return clip;
    }

    CharacterAnimator Somebody(bool stride = true)
    {
        var root = new GameObject("Test person");
        made.Add(root);
        var node = new GameObject("T01_Somebody").transform;
        var hips = new GameObject("T01_Hips").transform;
        var foot = new GameObject("T01_FootL").transform;
        node.SetParent(root.transform, false);
        hips.SetParent(node, false);
        foot.SetParent(hips, false);
        var entry = new CharacterEntry
        {
            id = "T01", nodeName = "T01_Somebody",
            idle = Clip(2f, 0f, 0f), idleB = Clip(2f, 0f, 0.1f), talk = Clip(2f, 0f, 0.2f), walk = Clip(1f, WalkStride, 0.3f), run = Clip(0.8f, RunStride, 0.4f),
            stride = stride ? WalkStride : 0f, runStride = stride ? RunStride : 0f
        };
        var a = root.AddComponent<CharacterAnimator>();
        a.speedRange = Vector2.one;
        a.Bind(entry, root.transform);
        a.Play(CharacterPose.Idle);
        return a;
    }

    /// <summary>Goes straight on, and returns the furthest the foot moved over the ground in one frame of the last half of the way.</summary>
    static float Slip(CharacterAnimator a, float speed, float seconds)
    {
        var foot = a.Bone("FootL");
        float worst = 0f;
        int frames = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < frames; i++)
        {
            float was = foot.position.z;
            a.transform.position += Vector3.forward * (speed * Dt);
            a.Advance(Dt);
            float moved = Mathf.Abs(foot.position.z - was);
            if (i > frames / 2 && moved < 0.5f) worst = Mathf.Max(worst, moved);        // more is the clip starting again
        }
        return worst;
    }

    static float FootHeight(CharacterAnimator a) => a.Bone("FootL").localPosition.y;

    [TestCase(0.8f)]
    [TestCase(1.2f)]
    [TestCase(1.5f)]
    [TestCase(3f)]
    [TestCase(4f)]
    public void A_foot_that_is_down_stays_where_it_is_at_any_speed(float speed)
    {
        var a = Somebody();
        a.Play(CharacterPose.Walk);
        Assert.Less(Slip(a, speed, 4f), 0.002f, "the foot slides at " + speed + " m/s");
    }

    [Test]
    public void The_walk_turns_into_the_run_with_the_speed()
    {
        var a = Somebody();
        a.Play(CharacterPose.Walk);
        Slip(a, 1.2f, 2f);
        Assert.AreEqual(0.3f, FootHeight(a), 0.001f, "they walk");
        Slip(a, 2.1f, 2f);
        Assert.That(FootHeight(a), Is.InRange(0.31f, 0.39f), "something between the two");
        Slip(a, 3.5f, 2f);
        Assert.AreEqual(0.4f, FootHeight(a), 0.001f, "they run");
    }

    [Test]
    public void Whoever_goes_nowhere_stands_and_stopping_takes_a_moment()
    {
        var a = Somebody();
        a.Play(CharacterPose.Walk);
        Slip(a, 0f, 1f);
        Assert.Less(FootHeight(a), 0.15f, "they march on the spot");
        Slip(a, 1.2f, 2f);
        a.Play(CharacterPose.Idle);
        a.Advance(Dt);
        Assert.Greater(FootHeight(a), 0.2f, "the walk is cut off");
        Slip(a, 0f, 0.4f);
        Assert.Less(FootHeight(a), 0.15f, "they do not come to a stop");
    }

    [Test]
    public void Being_put_somewhere_else_is_not_walking_there()
    {
        var a = Somebody();
        a.Play(CharacterPose.Walk);
        a.transform.position += Vector3.forward * 30f;
        a.Advance(Dt);
        Assert.Less(FootHeight(a), 0.15f);
    }

    [Test]
    public void They_talk_with_their_hands_only_while_they_stand_free()
    {
        var a = Somebody();
        a.Talking = true;
        Slip(a, 0f, 2f);
        Assert.AreEqual(0.2f, FootHeight(a), 0.001f, "no talk");
        a.Overlays = PoseOverlay.Seated;
        Slip(a, 0f, 2f);
        Assert.AreEqual(0f, FootHeight(a), 0.001f, "a seat needs the plain idle");
        a.Overlays = PoseOverlay.None;
        a.Talking = false;
        float highest = 0f;
        for (int i = 0; i < 40; i++) { Slip(a, 0f, 1f); highest = Mathf.Max(highest, FootHeight(a)); }
        Assert.AreEqual(0.1f, highest, 0.001f, "they never stand another way");
    }

    [Test]
    public void Without_a_stride_the_clip_that_was_asked_for_plays_as_it_is()
    {
        var a = Somebody(false);
        a.Play(CharacterPose.Walk);
        a.SpeedScale = 1f;
        for (int i = 0; i < 30; i++) a.Advance(Dt);
        Assert.AreEqual(0.3f, FootHeight(a), 0.001f, "the old model walks on the spot when it is told to");
        Assert.IsFalse(a.HasRun);
    }

    [Test]
    public void A_frozen_pose_is_that_moment_of_that_clip()
    {
        var a = Somebody();
        a.Freeze(CharacterPose.Walk, 0.25f);
        a.Refresh();
        Assert.AreEqual(WalkStride * 0.25f, a.Bone("FootL").localPosition.z, 0.001f);
    }

    // ------------------------------------------------------------------ far from the camera
    [Test]
    public void Whoever_walks_far_off_still_takes_steps_a_few_times_a_second_and_comes_to_a_stop()
    {
        var a = Somebody();
        a.animateWithinDistance = 40f;
        var foot = a.Bone("FootL");
        int Poses(float speed, float seconds)
        {
            int poses = 0;
            for (float t = 0f; t < seconds; t += Dt)
            {
                Vector3 was = foot.localPosition;
                a.transform.position += Vector3.forward * (speed * Dt);
                a.Pass(Dt, 60f);
                if (foot.localPosition != was) poses++;
            }
            return poses;
        }
        a.Play(CharacterPose.Walk);
        Assert.That(Poses(1.2f, 3f), Is.InRange(15, 26), "poses in three seconds: they glide, or cost as much as somebody near");
        Assert.AreEqual(0.3f, FootHeight(a), 0.001f, "they do not walk");
        a.Play(CharacterPose.Idle);
        Poses(0f, 2f);
        Assert.Less(FootHeight(a), 0.15f, "left in the middle of a step");
        Assert.AreEqual(0, Poses(0f, 2f), "standing there they cost nothing");
    }

    [Test]
    public void A_new_overlay_shows_at_once_however_far_off_they_are()
    {
        var a = Somebody();
        a.animateWithinDistance = 40f;
        var foot = a.Bone("FootL");
        Vector3 mark = Vector3.up * 9f;
        a.Pass(Dt, 60f);
        foot.localPosition = mark;
        a.Pass(Dt, 60f);
        Assert.AreEqual(mark, foot.localPosition, "nothing has changed: they are left as they are");
        a.Overlays = PoseOverlay.Cover;
        a.Pass(Dt, 60f);
        Assert.AreNotEqual(mark, foot.localPosition, "their body was lowered and they stand in the ground");
    }

    [Test]
    public void With_no_distance_set_they_are_posed_every_frame()
    {
        var a = Somebody();
        a.animateWithinDistance = 0f;
        for (int i = 0; i < 10; i++)
        {
            a.Bone("FootL").localPosition = Vector3.up * 9f;
            a.Pass(Dt, 500f);
            Assert.Less(FootHeight(a), 1f, "frame " + i);
        }
    }

    // ------------------------------------------------------------------ the people of the library
    static List<CharacterEntry> WithAStride()
    {
        var library = CharacterLibrary.Instance;
        var found = library != null ? library.characters.Where(c => c.stride > 0f && c.run != null).ToList() : new List<CharacterEntry>();
        Assume.That(found, Is.Not.Empty, "the library still holds the old model, which has no strides");
        return found;
    }

    [Test]
    public void Nobodys_feet_slide_in_the_walk_or_the_run_and_every_clip_closes()
    {
        var people = WithAStride();
        var model = Object.Instantiate(CharacterLibrary.Instance.sourceModel);
        made.Add(model);
        float facing = CharacterLibrary.Instance.forwardSign < 0f ? -1f : 1f;
        foreach (var entry in people)
        {
            Transform hips = CharacterRig.FindDeep(model.transform, entry.Bone("Hips")), body = hips.parent, root = hips;
            for (int i = entry.hipsBindingPath.Split('/').Length; i > 0; i--) root = root.parent;
            var bones = hips.GetComponentsInChildren<Transform>();
            var foot = CharacterRig.FindDeep(hips, entry.Bone("FootL"));

            // The left heel comes down at 0. While that foot is flat it goes back as fast as the body goes on.
            foreach (var (clip, stride, from, to) in new[] { (entry.walk, entry.stride, 0.11f, 0.28f), (entry.run, entry.runStride, 0.06f, 0.11f) })
            {
                float Over(float phase)
                {
                    clip.SampleAnimation(root.gameObject, phase * clip.length);
                    return body.InverseTransformPoint(foot.position).z * facing + stride * phase;
                }
                float start = Over(from);
                for (float p = from; p <= to; p += 0.01f) Assert.AreEqual(start, Over(p), 0.01f, entry.nodeName + ": the foot slides in " + clip.name);
            }
            foreach (var clip in new[] { entry.idle, entry.idleB, entry.talk, entry.walk, entry.run, entry.floating, entry.swim })
            {
                clip.SampleAnimation(root.gameObject, 0f);
                var first = bones.Select(b => b.localRotation).ToArray();
                Vector3 at = hips.localPosition;
                clip.SampleAnimation(root.gameObject, clip.length);
                for (int i = 0; i < bones.Length; i++) Assert.Less(Quaternion.Angle(first[i], bones[i].localRotation), 0.5f, clip.name + " jumps at " + bones[i].name);
                Assert.Less(Vector3.Distance(at, hips.localPosition), 0.002f, clip.name + " jumps at the hips");
            }
        }
    }

    // ------------------------------------------------------------------ sitting, lying, kneeling: by each person's own size
    /// <summary>The lean rescuer, the heavy one, a tall man, an old woman and the smallest child.</summary>
    static readonly string[] Sizes = { "C24", "C23", "C16", "C30", "C03" };

    /// <summary>One of the library's people on a model of their own, standing at the origin of <c>transform</c>.</summary>
    CharacterAnimator Real(string id)
    {
        var library = CharacterLibrary.Instance;
        var entry = library != null ? library.Find(id) : null;
        Assume.That(entry != null && entry.height > 0f, "the library still holds the old model, whose people nobody measured");
        var model = Object.Instantiate(library.sourceModel);
        made.Add(model);
        Transform root = CharacterRig.FindDeep(model.transform, entry.Bone("Hips"));
        for (int i = entry.hipsBindingPath.Split('/').Length; i > 0; i--) root = root.parent;
        var a = model.AddComponent<CharacterAnimator>();
        a.Bind(entry, root);
        a.Character.localPosition = Vector3.zero;           // off the model's grid, as a spawned person is
        a.Freeze(CharacterPose.Idle, 0.3f);
        return a;
    }

    static float Up(CharacterAnimator a, string bone, float ground = 0f) => a.Bone(bone).position.y - ground;

    [TestCaseSource(nameof(Sizes))]
    public void On_a_mat_they_sit_on_the_ground_with_their_heels_on_it(string id)
    {
        var a = Real(id);
        a.SitOnGround();
        for (int i = 0; i < 3; i++) a.Refresh();            // again and again they do not sink
        float size = CharacterPoses.Size(a);
        Assert.AreEqual(0.1f * size, Up(a, "Hips"), 0.01f, "the hips");
        foreach (var s in new[] { "L", "R" }) Assert.AreEqual(0.08f * size, Up(a, "Foot" + s), 0.02f, "the heel " + s);
        Assert.Greater(Up(a, "Head"), 0.4f * size, "they fall over");
    }

    [TestCaseSource(nameof(Sizes))]
    public void Lying_down_nothing_of_them_floats(string id)
    {
        var a = Real(id);
        a.Overlays = PoseOverlay.Limp;
        var body = new GameObject("Body").transform;        // in the game the one who lies is the object that carries the character
        made.Add(body.gameObject);
        a.transform.SetParent(body, false);
        StretcherProp.LayDown(body, a, Vector3.zero, Vector3.forward);
        a.Refresh();
        float size = CharacterPoses.Size(a);
        foreach (var bone in new[] { "Hips", "Chest", "Head", "FootL", "FootR", "HandL", "HandR" })
            Assert.That(Up(a, bone), Is.InRange(0.02f * size, 0.18f * size), bone);
    }

    [TestCaseSource(nameof(Sizes))]
    public void Kneeling_the_hands_come_down_to_somebody_who_lies_there(string id)
    {
        var a = Real(id);
        a.Overlays = PoseOverlay.Kneel;
        a.Refresh();
        float ground = CharacterPoses.KneelDrop(a), size = CharacterPoses.Size(a);
        foreach (var s in new[] { "L", "R" }) Assert.Less(Up(a, "Hand" + s, ground), 0.5f * size, "the hand " + s);
        Assert.AreEqual(0f, Up(a, "ShinR", ground), 0.12f * size, "the knee");
    }

    [Test]
    public void The_back_goes_with_an_arm_that_does_not_reach_the_tiller()
    {
        var a = Real("C21");
        Transform upper = a.Bone("UpperArmR"), fore = a.Bone("ForearmR"), hand = a.Bone("HandR");
        var grip = new GameObject("Grip").transform;
        made.Add(grip.gameObject);
        // To the side and down, 15 cm further than the arm is long: the tiller of the rescue boat from its helm.
        grip.position = upper.position + new Vector3(0.38f, -0.56f, -0.05f).normalized * (CharacterPoses.ArmLength(upper, fore, hand) + 0.15f);
        a.HandTarget = grip;
        a.Overlays = PoseOverlay.Seated | PoseOverlay.HoldTiller;
        a.Refresh();
        Assert.Less(Vector3.Distance(hand.position, grip.position), 0.05f);
    }

    [Test]
    public void A_seat_is_as_high_for_a_child_as_a_child_needs()
    {
        CharacterAnimator child = Real("C03"), man = Real("C16");
        float hipsOfChild = Up(child, "Hips") - CharacterPoses.SeatDrop(child), hipsOfMan = Up(man, "Hips") - CharacterPoses.SeatDrop(man);
        Assert.AreEqual(0.09f, hipsOfMan, 0.005f);
        Assert.AreEqual(hipsOfMan * child.Entry.height / man.Entry.height, hipsOfChild, 0.005f);
    }
}
