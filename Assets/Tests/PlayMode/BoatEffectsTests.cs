using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>The wake and the bow spray: where they start, in the real Gameplay scene.</summary>
public class BoatEffectsTests
{
    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return LoadGameplay();
        yield return WaitSeconds(0.5f);
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTest]
    public IEnumerator The_wake_and_the_bow_spray_start_at_the_water_not_under_it()
    {
        var boat = Boat();
        var effects = boat.GetComponent<BoatEffects>();
        Assert.IsNotNull(effects, "the boat has no BoatEffects");
        Assert.IsNotNull(WaterSurface.Instance);

        foreach (var name in new[] { "Wake", "BowSpray" })
        {
            var emitter = boat.transform.Find(name);
            Assert.IsNotNull(emitter, "the boat has no '" + name + "'");

            // The hull's origin sits below the surface and the boat pitches with the waves: an emitter fixed to it
            // used to end up under the water, where the spray could not be seen.
            float above = emitter.position.y - WaterSurface.Instance.GetHeight(emitter.position);
            Assert.That(above, Is.InRange(0.02f, 0.3f), name + " starts " + above.ToString("0.00") + " m above the water");
        }
        yield break;
    }

    [UnityTest]
    public IEnumerator They_stay_at_the_stern_and_the_bow_however_long_the_boat_rocks()
    {
        var boat = Boat();
        boat.enabled = false;
        boat.GetComponent<Rigidbody>().isKinematic = true;
        var box = boat.GetComponent<BoxCollider>();
        Vector3 bow = boat.LocalBow * Mathf.Abs(Vector3.Dot(box.size * 0.5f, boat.LocalBow)), at = boat.transform.position;
        Vector3 across = Vector3.Cross(Vector3.up, boat.LocalBow);
        Quaternion level = boat.transform.rotation;
        // Heaving and pitching out of step, as on waves: this is what used to carry them along the hull.
        for (int i = 0; i < 190; i++)
        {
            boat.transform.SetPositionAndRotation(at + Vector3.up * (0.3f * Mathf.Cos(i * 0.2f)), level * Quaternion.AngleAxis(10f * Mathf.Sin(i * 0.2f), across));
            yield return null;
        }
        boat.transform.SetPositionAndRotation(at, level);
        yield return null;
        yield return null;
        foreach (var (name, rest) in new[] { ("Wake", box.center - bow), ("BowSpray", box.center + bow) })
        {
            Vector3 off = boat.transform.Find(name).position - boat.transform.TransformPoint(rest);
            Assert.Less(new Vector2(off.x, off.z).magnitude, 0.1f, name + " has crept along the hull");
        }
    }

    [UnityTest]
    public IEnumerator Low_draws_less_foam_behind_the_boat()
    {
        var boat = Boat();
        Board(Player());
        TouchInput.Stick = Vector2.up;
        yield return WaitUntil(() => boat.ForwardSpeed > 2f, 10f, "the boat to be under way");
        var wake = boat.transform.Find("Wake").GetComponent<ParticleSystem>();
        float Share() => wake.emission.rateOverTime.constant / (boat.GetComponent<BoatEffects>().wakeRate * boat.ForwardSpeed / boat.maxSpeed);
        try
        {
            GameplayQuality.Apply(GameplayQuality.High);
            yield return null;
            float high = Share();
            GameplayQuality.Apply(GameplayQuality.Low);
            yield return null;
            float low = Share();
            Assert.Less(low, high * 0.6f);
            Assert.Greater(low, high * 0.3f, "but there still is a wake");
        }
        finally
        {
            TouchInput.Reset();
            GameplayQuality.Apply();
        }
    }
}
