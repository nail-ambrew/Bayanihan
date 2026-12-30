using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The GRAPHICS presets for the missions (<see cref="GameplayQuality"/>): High leaves the picture as built, Low and
/// Medium only ever draw less, and thinning the grass and plants keeps the same ones each time.
/// </summary>
public class GameplayQualityTests
{
    [TearDown]
    public void TearDown() { InstancedFoliage.DensityScale = 1f; InstancedFoliage.QualityScale = 1f; }

    [Test]
    public void High_keeps_the_picture_the_map_was_built_with_apart_from_a_gentler_LOD_bias()
    {
        var h = GameplayQuality.High;
        Assert.AreEqual(0f, h.farClip, "the camera's own far clip");
        Assert.AreEqual(0f, h.fogFloor, "the weather's own fog");
        Assert.AreEqual(0.65f, h.lodBias, 1e-4f, "distant houses drop out a little sooner in the rain (1 drew about 20 % more calls for nothing visible)");
        Assert.IsTrue(h.shadows && h.msaa);
        Assert.AreEqual(1f, h.foliageDistance);
        Assert.AreEqual(1f, h.foliageDensity);
    }

    [Test]
    public void Render_distance_cuts_the_view_with_fog_to_match_and_AUTO_leaves_the_preset_alone()
    {
        var auto = GameplayQuality.Medium.At(0);
        Assert.AreEqual(GameplayQuality.Medium.farClip, auto.farClip);
        Assert.AreEqual(GameplayQuality.Medium.fogFloor, auto.fogFloor);

        foreach (var preset in new[] { GameplayQuality.Low, GameplayQuality.Medium, GameplayQuality.High })
            foreach (int metres in new[] { 100, 200, 400 })
            {
                var q = preset.At(metres);
                Assert.AreEqual(metres, q.farClip);
                Assert.Greater(1f - Mathf.Exp(-Mathf.Pow(q.fogFloor * metres, 2f)), 0.9f, "the map has to fade out before it is cut off");
                Assert.LessOrEqual(q.lodBias, GameplayQuality.High.lodBias, "never more detail than High");
                Assert.AreEqual(preset.shadows, q.shadows);
            }
        Assert.Greater(GameplayQuality.Low.At(400).lodBias, GameplayQuality.Low.lodBias, "seeing further on Low also keeps the houses further out");
        Assert.AreEqual(GameplayQuality.Medium.lodBias, GameplayQuality.Medium.At(100).lodBias, 1e-4f);
    }

    [Test]
    public void Each_step_down_draws_less()
    {
        var low = GameplayQuality.Low;
        var mid = GameplayQuality.Medium;
        Assert.Less(low.farClip, mid.farClip);
        Assert.Less(low.lodBias, mid.lodBias);
        Assert.Less(low.foliageDistance, mid.foliageDistance);
        Assert.Less(low.foliageDensity, mid.foliageDensity);
        Assert.Less(mid.foliageDensity, 1f);
        Assert.IsFalse(low.shadows, "no shadows on Low");
        Assert.AreEqual(GameplayQuality.Low.farClip, GameplayQuality.For(0).farClip);
        Assert.AreEqual(GameplayQuality.High.farClip, GameplayQuality.For(2).farClip);
    }

    [Test]
    public void The_fog_hides_the_far_clip_on_Low_and_Medium()
    {
        foreach (var q in new[] { GameplayQuality.Low, GameplayQuality.Medium })
        {
            // Exponential squared fog: what is left of the scene's colour at the far clip.
            float left = Mathf.Exp(-Mathf.Pow(q.fogFloor * q.farClip, 2f));
            Assert.Less(left, 0.06f, "at least 94 % fog where the view is cut off (" + q.farClip + " m)");
        }
    }

    [Test]
    public void Builds_keep_the_fog_the_missions_turn_on_from_code()
    {
        // Left to itself Unity looks for fog in the saved scenes, finds none, and builds every shader without it. The Editor never shows that.
        var settings = new UnityEditor.SerializedObject(UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        Assert.AreEqual(1, settings.FindProperty("m_FogStripping").intValue, "chosen by hand, not from the scenes");
        Assert.IsTrue(settings.FindProperty("m_FogKeepExp2").boolValue, "the weather's kind of fog");
    }

    [Test]
    public void A_wide_lens_keeps_the_houses_out_there_without_drawing_more_of_the_map()
    {
        const float aspect = 16f / 9f;
        Assert.AreEqual(1f, GameplayQuality.WideView(60f, aspect), 1e-4f, "the boat's own lens");
        Assert.AreEqual(1f, GameplayQuality.WideView(65f, aspect), 1e-4f, "the swimmer's own lens");
        float Area(float degrees)
        {
            float tall = Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad), reach = GameplayQuality.WideView(degrees, aspect) / tall;
            return reach * reach * Mathf.Atan(tall * aspect);
        }
        foreach (float degrees in new[] { 75f, 90f, 110f, 115f })
        {
            Assert.Greater(GameplayQuality.WideView(degrees, aspect), 1f, degrees + " degrees");
            Assert.AreEqual(1f, Area(degrees) / Area(65f), 1e-3f, "as much of the map as before at " + degrees);
        }
        // A row house, 6 m, is dropped below 0.015 of the screen's height.
        float seen = 6f * GameplayQuality.Medium.lodBias * GameplayQuality.WideView(110f, aspect) / (2f * 0.015f * Mathf.Tan(55f * Mathf.Deg2Rad));
        Assert.Greater(seen, 100f, "metres on Medium at the widest");
    }

    [Test]
    public void Thinning_draws_a_share_and_can_drop_a_lone_plant()
    {
        InstancedFoliage.DensityScale = 1f;
        Assert.AreEqual(7, InstancedFoliage.DrawnOf(7));
        InstancedFoliage.DensityScale = 0.35f;
        Assert.AreEqual(35, InstancedFoliage.DrawnOf(100));
        Assert.AreEqual(0, InstancedFoliage.DrawnOf(1), "one plant of a kind in a tile is not worth a draw call on Low");
        Assert.LessOrEqual(InstancedFoliage.DrawnOf(3), 3);
    }

    [Test]
    public void A_tile_is_shuffled_the_same_way_every_time()
    {
        List<Matrix4x4> Make() => Enumerable.Range(0, 50).Select(i => Matrix4x4.Translate(new Vector3(i, 0f, 0f))).ToList();
        var a = Make(); var b = Make();
        InstancedFoliage.Shuffle(a, 1234);
        InstancedFoliage.Shuffle(b, 1234);
        CollectionAssert.AreEqual(a, b);
        CollectionAssert.AreEquivalent(Make(), a, "nothing lost or doubled");
        CollectionAssert.AreNotEqual(Make(), a, "and the order really changes");
    }
}
