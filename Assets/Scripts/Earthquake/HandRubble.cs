using System.Collections;
using UnityEngine;

/// <summary>
/// Light rubble that needs no vehicle, only hands: a piece at a time, by the crew or by the neighbours. What has been taken away
/// stays away, so letting go half way loses nothing.
/// </summary>
public class HandRubble : Obstacle
{
    [Tooltip("The pieces, in the order they are taken away.")]
    public Transform[] pieces = new Transform[0];
    [Tooltip("Where they are put.")]
    public Transform aside;
    /// <summary>All of it by the crew, and all of it by the neighbours (seconds).</summary>
    public const float ByHand = 10f, ByNeighbours = 4f;

    int taken;

    public override VehicleKind ClearedBy => VehicleKind.None;
    public override string Hint => "Rubble blocks the gate - clear it by hand first";
    public override string Task => "clear the rubble";
    public int Left => pieces.Length - taken;

    public override bool Offer(FootRescuer by, out LandAction a)
    {
        a = default;
        if (Cleared || new Vector2(by.transform.position.x - transform.position.x, by.transform.position.z - transform.position.z).magnitude > LandCase.Reach) return false;
        a.text = "to clear the rubble by hand (" + Left + " left)";
        a.hold = ByHand / pieces.Length;
        a.kneel = true;
        a.at = transform.position;
        a.done = TakeAway;
        return true;
    }

    /// <summary>One piece less.</summary>
    public void TakeAway()
    {
        if (Cleared) return;
        StartCoroutine(PutAside(pieces[taken], taken));
        taken++;
        if (taken == pieces.Length) Clear();
    }

    IEnumerator PutAside(Transform piece, int n)
    {
        foreach (var c in piece.GetComponentsInChildren<Collider>()) c.enabled = false;
        QuakeSounds.At(QuakeSound.Debris, piece.position, 0.35f);
        QuakeFx.Puff(piece.position, 0.25f);
        Vector3 from = piece.position, to = aside.TransformPoint(new Vector3(n % 3 * 0.35f - 0.35f, n / 3 * 0.15f, 0f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            piece.position = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.6f);
            yield return null;
        }
        piece.position = to;
    }
}
