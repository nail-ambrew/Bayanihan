using UnityEngine;

/// <summary>
/// The crew calls out, stands still and listens. The nearest person nobody has found yet knocks: louder the nearer they are, and in
/// words and as an arc on screen too. Far off only the side can be told, nearer the direction, and close by they are found, even
/// behind a wall.
/// </summary>
public sealed class Listening
{
    /// <summary>How long they listen, and how long after a call the next one can be made (seconds).</summary>
    public const float Seconds = 6f, ReadyAfter = 8f;
    /// <summary>From how far an answer is heard at all, from how far its direction is plain, and within which they are found (metres).</summary>
    public const float Far = 60f, Clear = 35f, Found = 15f;
    const float FirstKnock = 1.2f, BetweenKnocks = 1.4f, MayMove = 0.45f, StaysShown = 3f;

    float calledAt = -100f, knockAt, shownUntil;
    Vector3 stoodAt, faintWay;

    /// <summary>Standing still and listening, right now.</summary>
    public bool Active { get; private set; }
    public float ReadyIn => Mathf.Max(0f, calledAt + ReadyAfter - Time.time);
    /// <summary>Who answers. Null while nobody does.</summary>
    public LandCase Answering { get; private set; }
    /// <summary>The answer is on screen: while they listen, and a moment longer.</summary>
    public bool Shown => Answering != null && (Active || Time.time < shownUntil);
    /// <summary>How near, 0 at the edge of hearing to 1 close by.</summary>
    public float Strength { get; private set; }
    public bool IsClear { get; private set; }
    Vector3 Way => IsClear ? Vector3.ProjectOnPlane(Answering.transform.position - stoodAt, Vector3.up) : faintWay;

    /// <summary>Where the answer comes from, as the camera looks now: 0 ahead, 90 right, -90 left (degrees).</summary>
    public float Bearing => Vector3.SignedAngle(Ahead, Way, Vector3.up);

    static Vector3 Ahead => Vector3.ProjectOnPlane(FootRescuer.Instance.LookDirection, Vector3.up);

    /// <summary>The line on screen while they listen, or null. It always shows: the game cannot be played by ear alone.</summary>
    public string Line
    {
        get
        {
            if (Shown)
            {
                float b = Bearing;
                string side = Mathf.Abs(b) < 45f ? "ahead" : Mathf.Abs(b) > 135f ? "behind you" : b > 0f ? "right" : "left";
                return "(knocking, " + side + ", " + (IsClear ? "clear" : "faint") + ")";
            }
            return Active ? "Listening. Stand still  " + Mathf.CeilToInt(calledAt + Seconds - Time.time) : null;
        }
    }

    /// <summary>Calls out, and starts to listen.</summary>
    public void Call(LandMission mission, Vector3 at)
    {
        if (Active || ReadyIn > 0f) return;
        calledAt = Time.time;
        knockAt = Time.time + FirstKnock;
        stoodAt = at;
        Active = true;
        Answering = null;
        QuakeSounds.Hush(true);
        // There is no voice yet: the words are the subtitle of one.
        if (GameSettings.Subtitles) mission.SetStatus("\"May tao ba diyan? Kumatok kayo!\"", 2.5f);
    }

    /// <summary>The call itself, for the pose.</summary>
    public bool Calling => Active && Time.time < calledAt + 1f;

    public void Stop()
    {
        if (!Active) return;
        Active = false;
        shownUntil = Time.time + StaysShown;
        QuakeSounds.Hush(false);
    }

    /// <summary>Each frame. <paramref name="can"/> is false when something else has the crew's attention.</summary>
    public void Tick(LandMission mission, Vector3 at, bool can)
    {
        if (!Active) return;
        if (!can) { Stop(); return; }
        if (new Vector2(at.x - stoodAt.x, at.z - stoodAt.z).magnitude > MayMove)
        {
            Stop();
            if (Answering == null) mission.SetStatus("Stand still to hear an answer.", 2.5f);
            return;
        }
        if (Time.time >= knockAt)
        {
            knockAt = Time.time + BetweenKnocks;
            if (Knock(mission, at)) return;
        }
        if (Time.time < calledAt + Seconds) return;
        Stop();
        if (Answering == null) mission.SetStatus("No answer here. Try somewhere else.", 3f);
    }

    /// <summary>The nearest of them knocks. True if that is close enough to be found.</summary>
    bool Knock(LandMission mission, Vector3 at)
    {
        float nearest = float.MaxValue;
        LandCase who = null;
        foreach (var c in LandCase.All)
        {
            if (!c.IsUnfound) continue;
            float d = Vector3.Distance(c.transform.position, at);
            if (d <= Mathf.Min(Far, c.answersWithin) && d < nearest) { nearest = d; who = c; }
        }
        if (who == null) return false;
        if (who != Answering)
        {
            // Far off only the side can be told: the nearest of ahead, behind, left and right.
            Vector3 way = Vector3.ProjectOnPlane(who.transform.position - at, Vector3.up);
            faintWay = Quaternion.AngleAxis(Mathf.Round(Vector3.SignedAngle(Ahead, way, Vector3.up) / 90f) * 90f, Vector3.up) * Ahead;
        }
        Answering = who;
        Strength = Mathf.InverseLerp(Far, Found, nearest);
        IsClear = nearest <= Clear;
        QuakeSounds.At(who.Knocks, who.transform.position, 1f, 75f);
        if (nearest > Found) return false;
        Stop();
        mission.FoundByListening(at, Found);
        return true;
    }
}
