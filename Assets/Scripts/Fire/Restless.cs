using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Somebody who will not stay outside while one of theirs is still in there: every so often they run for the door, and the heat
/// drives them back. The crew stops them first, and hears where the missing one is; or the tanod holds them back with the crowd.
/// </summary>
public class Restless : MonoBehaviour
{
    [Tooltip("The resident's id, and whom they are after.")]
    public string id, after;
    [Tooltip("Where the heat turns them back.")]
    public Transform door;
    public float every = 25f, runs = 3.2f;
    [Tooltip("What they say when the crew has stopped them.")]
    [TextArea] public string tells = "";

    public static readonly List<Restless> All = new List<Restless>();
    /// <summary>Somebody has stopped them: they will stay outside.</summary>
    public bool Stopped { get; private set; }
    /// <summary>The tanod has them behind the rope.</summary>
    public bool Held { get; set; }
    /// <summary>Times they ran for the door.</summary>
    public int Dashes { get; private set; }

    LandCase who, other;
    float nextAt;
    bool running;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => All.Clear();

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);

    /// <summary>What keeps this one from coming along, or null.</summary>
    public static Restless For(string id) { foreach (var r in All) if (r.id == id && !r.Stopped) return r; return null; }

    void Update()
    {
        if (who == null) { who = LandCase.All.Find(c => c.id == id); other = LandCase.All.Find(c => c.id == after); nextAt = Time.time + every * 0.5f; return; }
        // The one they are after is out: nothing to run for, and nothing to tell.
        if (!Stopped && !running && other != null && other.Survivor.IsRescued) Stopped = true;
        if (Stopped || Held || running || CutsceneHold.Active || who.State != LandCase.Step.Waiting || Time.time < nextAt) return;
        StartCoroutine(Dash());
    }

    IEnumerator Dash()
    {
        running = true;
        Dashes++;
        Vector3 home = who.transform.position;
        Quaternion facing = who.transform.rotation;
        yield return who.Run(door.position, runs, () => !Stopped);
        if (!Stopped)
        {
            FireWear.Cough(who);
            yield return new WaitForSeconds(0.9f);
        }
        // Back with a hand over the face; stopped, they stay where they are.
        yield return who.Run(home, 2f, () => !Stopped);
        if (!Stopped) who.transform.rotation = facing;
        running = false;
        nextAt = Time.time + every;
    }

    public void Stop()
    {
        Stopped = true;
        if (other != null && other.Survivor.IsRescued) return;
        if (other != null) other.NarrowSearch();
        LandMission.Instance.SetStatus(who.FirstName + ": " + tells, 5f);
    }
}
