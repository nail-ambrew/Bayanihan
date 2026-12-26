using UnityEngine;

/// <summary>
/// The front of a store across the street, that the fire heats from the other side. Five seconds of water save it, and whoever is
/// inside dares to come out. Left alone for four minutes it catches fire itself, and then that has to be put out first.
/// </summary>
public class HeatingWall : WetTarget
{
    public float catchesAfter = 240f, waterNeeded = 5f, waterAlight = 8f, width = 3f;
    public Material flame;
    [Tooltip("Paint that blisters on it as it heats.")]
    public Renderer scorch;

    /// <summary>0..1: how near it is to catching fire. 1 = alight.</summary>
    public float Heat01 { get; private set; }
    public bool Alight { get; private set; }
    public override string Task => Alight ? "put out the store's wall" : "wet the store's wall";
    public override string Hint => Alight ? "The store's wall burns - put it out with water first" : "The heat keeps her in - wet the store's wall first";
    public override string Aim => Alight ? "aim at the wall" : "wet the wall";
    public override Vector3 AimFrom(Vector3 nozzle) => transform.position + Vector3.up * 1.4f;

    static readonly int ColourId = Shader.PropertyToID("_BaseColor");
    float wet, shown = -1f;
    FlameCard[] flames;
    AudioSource roar;

    void Start()
    {
        if (flame != null) flames = new[] { new FlameCard(transform, flame, new Vector3(-width * 0.25f, 0.4f, 0.12f), Vector3.forward * 0.2f, 1.5f, 2.2f), new FlameCard(transform, flame, new Vector3(width * 0.28f, 0.7f, 0.12f), Vector3.forward * 0.2f, 1.3f, 2.5f) };
        roar = QuakeSounds.Loop(QuakeSound.Fire, transform);
    }

    public override void Douse(float seconds)
    {
        if (Cleared) return;
        wet += seconds / (Alight ? waterAlight : waterNeeded);
        if (wet < 1f) return;
        QuakeSounds.At(QuakeSound.Steam, transform.position, 0.8f);
        LandMission.Instance.SetStatus("The store is safe. Joan is coming out.", 3f);
        Clear();
    }

    void Update()
    {
        var mission = RescueManager.Instance;
        if (CutsceneHold.Active || mission == null || mission.GameOver) { QuakeSounds.Set(roar, 0f, 1f); return; }
        bool burns = FireGround.Instance != null && FireGround.Instance.AnyBurning;
        if (!Cleared && !Alight && burns)
        {
            Heat01 = Mathf.Min(1f, Heat01 + Time.deltaTime / catchesAfter);
            if (Heat01 >= 1f)
            {
                Alight = true;
                wet = 0f;
                FireGround.Say("The store's wall is on fire! Joan is still in there!");
            }
        }
        float now = Alight && !Cleared ? 1f - wet * 0.8f : 0f;
        if (flames != null) foreach (var f in flames) f.Show(now);
        QuakeSounds.Set(roar, 0.45f * now, 1f);
        if (!Cleared && Heat01 > 0.5f && Time.frameCount % 24 == 0) QuakeFx.Steam(transform.position + Vector3.up * 2.6f, 0.25f);
        if (scorch == null || Mathf.Abs(shown - Heat01) < 0.01f) return;
        shown = Heat01;
        var block = new MaterialPropertyBlock();
        block.SetColor(ColourId, new Color(1f, 1f, 1f, Heat01 * 0.85f));
        scorch.SetPropertyBlock(block);
        scorch.enabled = Heat01 > 0.01f;
    }
}
