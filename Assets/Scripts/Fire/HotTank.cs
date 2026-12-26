using UnityEngine;

/// <summary>
/// An LPG tank by a back door that the fire next door has heated. It hisses, and nobody can stand the heat round it until five
/// seconds of water have cooled it. In this mission it never bursts.
/// </summary>
public class HotTank : WetTarget
{
    [Tooltip("Seconds of water it takes, and how near anybody can stand while it is hot (metres).")]
    public float waterNeeded = 5f, keepsOff = 3f;

    /// <summary>1 = too hot to go near, 0 = cool.</summary>
    public float Heat { get; private set; } = 1f;
    public override string Task => "cool the tank";
    public override string Hint => "The LPG tank is too hot to pass - cool it with the hose line";
    public override string Aim => "cool the tank";
    public override Vector3 AimFrom(Vector3 nozzle) => transform.position + Vector3.up * 0.6f;

    AudioSource hiss;
    SphereCollider heat;

    void Start()
    {
        hiss = QuakeSounds.Loop(QuakeSound.TankHiss, transform);
        // Solid to people, not to eyes, water or paths.
        heat = new GameObject("Heat").AddComponent<SphereCollider>();
        heat.gameObject.layer = 2;
        heat.transform.SetParent(transform, false);
        heat.radius = keepsOff;
    }

    public override void Douse(float seconds)
    {
        if (Cleared) return;
        Heat = Mathf.Max(0f, Heat - seconds / waterNeeded);
        QuakeFx.Steam(transform.position + Vector3.up * 0.8f, 0.8f);
        if (Heat > 0f) return;
        heat.enabled = false;
        QuakeSounds.At(QuakeSound.Steam, transform.position, 0.8f);
        LandMission.Instance.SetStatus("The tank is cool. The back door is safe.", 3f);
        Clear();
    }

    void Update()
    {
        bool quiet = Cleared || CutsceneHold.Active || (RescueManager.Instance != null && RescueManager.Instance.GameOver);
        QuakeSounds.Set(hiss, quiet ? 0f : 0.35f + 0.25f * Heat, 1f);
        if (!Cleared && Time.frameCount % 20 == 0) QuakeFx.Steam(transform.position + Vector3.up * 1.05f, 0.18f);
    }
}
