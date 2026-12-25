using UnityEngine;

/// <summary>
/// The check of somebody who is hurt: down on one knee beside them, three signs come up one after the other, and then the player
/// gives the tag. <see cref="LandMission"/> runs it and the HUD draws it. The signs are read off the tag the rules give at that
/// moment, so what is shown and what is right cannot disagree.
/// </summary>
public sealed class TagCheck
{
    /// <summary>Walking, breathing, answering.</summary>
    public const int Signs = 3;
    /// <summary>Seconds from one sign to the next, and from the last to the tags.</summary>
    public const float SignSeconds = 1f, ThenTags = 0.4f;
    /// <summary>Further than this from where they knelt, and the player has left it (metres).</summary>
    const float Leaves = 0.7f;

    /// <summary>What the tags mean, in one line, for a player who has never seen them.</summary>
    public const string Rule = "Walks alone: green. Needs help, but breathes and answers well: yellow. Breathing or answers are wrong: red.";

    public readonly LandCase Who;
    /// <summary>The tag the signs stand for.</summary>
    public readonly Triage Right;
    readonly Vector3 from;
    readonly float startedAt;

    public TagCheck(LandCase who, Vector3 kneelsAt)
    {
        Who = who;
        Right = who.MostUrgent;
        from = kneelsAt;
        startedAt = Time.time;
    }

    /// <summary>How many of the signs are showing (1 to 3).</summary>
    public int Shown => Mathf.Clamp(1 + Mathf.FloorToInt((Time.time - startedAt) / SignSeconds), 1, Signs);
    /// <summary>All three have been seen: the tags can be tapped.</summary>
    public bool Ready => Time.time - startedAt >= (Signs - 1) * SignSeconds + ThenTags;
    public string Words(int sign) => Who.Sign(Right, sign);
    public bool LeftBy(Vector3 player) => (player - from).sqrMagnitude > Leaves * Leaves;
}
