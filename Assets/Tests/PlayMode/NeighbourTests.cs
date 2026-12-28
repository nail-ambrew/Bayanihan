using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>What the neighbours do of their own accord: a few steps and back, a talk, and out of a vehicle's way.</summary>
public class NeighbourTests
{
    static FootRescuer Me => FootRescuer.Instance;

    [UnitySetUp]
    public IEnumerator Load() => EarthquakeMissionTests.LoadQuake(RescueItemId.FirstAid);

    [UnityTearDown]
    public IEnumerator Put_everything_back()
    {
        TouchInput.Reset();
        Time.timeScale = 1f;
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static float FromTheRoad(Vector3 p)
    {
        var road = LandMission.Instance.road;
        float nearest = float.MaxValue;
        for (int i = 0; i + 1 < road.Length; i++)
        {
            Vector3 a = road[i], way = road[i + 1] - a;
            if (way.sqrMagnitude > 36f) continue;           // from one street to the next
            way.y = 0f;
            nearest = Mathf.Min(nearest, Flat(p, a + way * Mathf.Clamp01(Vector3.Dot(p - a, way) / Mathf.Max(0.01f, way.sqrMagnitude))));
        }
        return nearest;
    }

    [UnityTest]
    [Timeout(240000)]
    public IEnumerator A_neighbour_strolls_comes_back_and_steps_out_of_a_vehicles_way()
    {
        // Those with nothing to do: nobody of a pair that can be asked, no staff, nobody who sits or digs.
        var free = Neighbour.All.Where(n => n.roams > 0f && !n.sits && !n.works && !n.waves && !Helpers.All.Any(h => h.first == n || h.second == n)).ToArray();
        Assert.IsNotEmpty(free);
        var asked = Helpers.All.SelectMany(h => new[] { h.first, h.second }).ToDictionary(n => n, n => n.transform.position);

        // Beyond 40 m they stand still. Up to each in turn, until one goes for a stroll.
        Neighbour who = null;
        Vector3 home = Vector3.zero;
        Time.timeScale = 3f;
        foreach (var n in free)
        {
            home = n.transform.position;
            Assert.IsFalse(n.IsStrolling && Flat(Me.transform.position, home) > 41f, "nobody is there to see it");
            Me.Teleport(LandMission.Instance.road.OrderBy(p => Mathf.Abs(Flat(p, home) - 12f)).First(), 0f);
            for (float t = 0f; t < 50f && !n.IsStrolling; t += Time.deltaTime) yield return null;
            if (!n.IsStrolling) continue;
            who = n;
            break;
        }
        Assert.IsNotNull(who, "none of " + free.Length + " takes a step");

        float furthest = 0f, onTheRoad = float.MaxValue;
        bool back = false;
        for (float t = 0f; t < 150f && !back; t += Time.deltaTime)
        {
            furthest = Mathf.Max(furthest, Flat(who.transform.position, home));
            onTheRoad = Mathf.Min(onTheRoad, FromTheRoad(who.transform.position));
            back = furthest > 1.2f && !who.IsStrolling && Flat(who.transform.position, home) < 0.05f;
            yield return null;
        }
        Assert.IsTrue(back, "gone " + furthest + " m, now " + Flat(who.transform.position, home) + " m from home");
        Assert.LessOrEqual(furthest, who.roams + 2.5f, "too far from their place");
        Assert.Greater(onTheRoad, Mathf.Min(2f, FromTheRoad(home) - 0.1f), "in the vehicles' way");
        foreach (var pair in asked) Assert.Less(Flat(pair.Key.transform.position, pair.Value), 0.1f, "those who can be asked stay where they are found");

        // In the middle of the street, before the ambulance: they step aside by themselves and it gets past.
        Time.timeScale = 1f;
        var bot = new QuakeBot();
        var ambulance = QuakeBot.Vehicle(VehicleKind.Ambulance);
        Me.Teleport(ambulance.ExitPoint(1), 0f);
        yield return bot.GetIn(VehicleKind.Ambulance);
        Vector3 on = ambulance.transform.forward, from = ambulance.transform.position, before = from + on * 9f;
        who.transform.position = new Vector3(before.x, who.transform.position.y, before.z);
        yield return null;
        TouchInput.Stick = Vector2.up;
        yield return WaitUntil(() => Vector3.Dot(ambulance.transform.position - from, on) > 14f, 15f, "the ambulance to get past, held up: " + ambulance.HeldForPeople);
        TouchInput.Stick = Vector2.zero;
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Two_who_stand_together_talk_in_turns_and_stop_when_the_ground_shakes()
    {
        var pair = Helpers.All.First(h => h.street == "the school lane");       // nothing to clear here, for which they would wave instead
        Me.Teleport(LandMission.Instance.road.OrderBy(p => Mathf.Abs(Flat(p, pair.Middle) - 14f)).First(), 0f);
        Time.timeScale = 3f;
        yield return WaitUntil(() => pair.first.TalksWith == pair.second, 60f, "them to talk");
        Assert.AreSame(pair.first, pair.second.TalksWith);
        yield return WaitUntil(() => pair.first.TalksWith == null || Facing(pair.first, pair.second) < 15f && Facing(pair.second, pair.first) < 15f, 10f, "them to face each other");
        Assert.IsNotNull(pair.first.TalksWith, "they stopped before they had turned round");
        Time.timeScale = 1f;
        EarthquakeMissionTests.JumpTo(MissionDefinition.Current.aftershockAt - Aftershock.WarningSeconds + 0.1f);
        yield return WaitUntil(() => pair.first.TalksWith == null && pair.second.TalksWith == null, 4f, "the talk to end at the warning");
    }

    static float Facing(Neighbour a, Neighbour b) => Vector3.Angle(a.transform.forward, Vector3.ProjectOnPlane(b.transform.position - a.transform.position, Vector3.up));
}
