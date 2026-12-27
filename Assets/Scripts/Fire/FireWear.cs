using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the people of a fire wear and hold, and how the smoke shows on them: the crew's Maskara, the neighbours' cloths, Celso's
/// cane, a child's hand in the player's, and the coughing. One in the scene, beside the <see cref="FireGround"/>. It finds
/// everybody by itself, makes the few meshes once, in code, and leaves whoever is far off alone.
/// </summary>
// After the player has moved and posed (-10), before the animators sample (0): hands and cane are never a frame behind.
[DefaultExecutionOrder(-5)]
public class FireWear : MonoBehaviour
{
    [Tooltip("Residents who breathed smoke and cough now and then. Whoever the smoke has overcome starts once they are treated.")]
    public string[] coughs = { "ana", "jomar", "rico" };
    [Tooltip("The resident who walks with a cane.")]
    public string cane = "celso";
    [Tooltip("Seconds between two coughs of the same person.")]
    public Vector2 coughEvery = new Vector2(8f, 15f);
    [Tooltip("Seconds the crew keeps the Maskara on after coming out of the smoke.")]
    public float maskStays = 8f;

    /// <summary>Further from the player than this, nothing is worn or moved (metres).</summary>
    const float Near = 35f;
    /// <summary>A child this near takes the player's hand, and lets go a little further off (metres).</summary>
    const float TakesHand = 1.15f, LetsGo = 1.4f;

    static FireWear instance;

    readonly Dictionary<LandCase, CharacterAnimator> people = new Dictionary<LandCase, CharacterAnimator>();
    readonly List<Mask> masks = new List<Mask>();
    readonly List<(Neighbour who, GameObject cloth)> cloths = new List<(Neighbour, GameObject)>();
    readonly List<Cougher> coughers = new List<Cougher>();
    Mesh maskMesh;
    Material[] maskLook;
    float nextLookAt;
    bool handedOut;

    class Mask { public CharacterAnimator on; public GameObject thing; public float until; }
    class Cougher { public LandCase who; public CharacterAnimator anim; public float nextAt, since = -1f; }

    void OnEnable() => instance = this;
    void OnDisable() { if (instance == this) instance = null; }

    void Start()
    {
        if (FireGround.Instance == null) return;            // no fire: nobody wears anything, and Update does nothing either
        // Now, while each still has theirs: a Survivor who is taken along gives up the animator.
        foreach (var c in LandCase.All)
        {
            var visual = c.GetComponent<SurvivorVisual>();
            if (visual == null || visual.Animator == null) continue;
            people[c] = visual.Animator;
            if (System.Array.IndexOf(coughs, c.id) >= 0) coughers.Add(new Cougher { who = c, anim = visual.Animator, nextAt = Time.time + Random.Range(2f, coughEvery.y) });
            if (c.id == cane) { walker = c; MakeCane(); }
        }
    }

    void Update()
    {
        var me = FootRescuer.Instance;
        if (FireGround.Instance == null || me == null || me.Animator == null) return;
        Cane(me);
        HoldHands(me);
        foreach (var c in coughers) Cough(c, me);
        if (Time.time < nextLookAt) return;
        nextLookAt = Time.time + 0.25f;
        Masks(me);
        Cloths(me);
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static bool Does(CharacterAnimator a, PoseOverlay any) => (a.Overlays & any) != 0;

    // ------------------------------------------------------------------ the Maskara

    void Masks(FootRescuer me)
    {
        bool packed = LoadoutState.Has(RescueItemId.Mask);
        Wear(me.Animator, me.transform.position, packed);
        var partner = LandMission.Instance != null ? LandMission.Instance.partner : null;
        if (partner != null && partner.Animator != null) Wear(partner.Animator, partner.transform.position, packed);
    }

    /// <summary>On in the smoke, and for a while after it: nobody pulls it off in the doorway.</summary>
    void Wear(CharacterAnimator who, Vector3 at, bool packed)
    {
        var m = masks.Find(x => x.on == who);
        if (packed && FireGround.Instance.RoomAt(at) is FireRoom r && r.smoke > 0.2f)
        {
            if (m == null) masks.Add(m = new Mask { on = who, thing = PutOn(who) });
            m.until = Time.time + maskStays;
        }
        if (m == null || m.thing == null) return;
        bool on = packed && Time.time < m.until;
        if (m.thing.activeSelf != on) m.thing.SetActive(on);
    }

    GameObject PutOn(CharacterAnimator who)
    {
        if (maskMesh == null)
        {
            maskMesh = MaskMesh();
            maskLook = new[] { ProceduralArt.Lit(new Color(0.16f, 0.17f, 0.19f)), ProceduralArt.Lit(new Color(0.56f, 0.59f, 0.62f)) };
        }
        var body = who.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var skin = CharacterSkin.Load();
        bool rescuer = body != null && skin != null && body.sharedMesh == skin.mesh;
        return OnFace(who, "Maskara", maskMesh, rescuer ? RescuerMouth : CharacterPoses.MouthAt, rescuer ? RescuerSize : 1f, maskLook);
    }

    /// <summary>The player's own model (<see cref="CharacterSkin"/>) sits on C24's bones, but its head is two thirds of the size, and its mouth is higher over the bone.</summary>
    public static readonly Vector3 RescuerMouth = new Vector3(0f, 0.175f, 0.106f);
    public const float RescuerSize = 0.66f;

    /// <summary>Something at the mouth. It hangs on the Head bone, so it follows every pose, and goes with a hidden head.</summary>
    static GameObject OnFace(CharacterAnimator who, string name, Mesh mesh, Vector3 mouth, float size, params Material[] look)
    {
        var head = who.Bone("Head");
        if (head == null) return null;
        var go = Thing(name, head, mesh, look);
        float facing = who.ForwardSign();
        go.transform.localPosition = new Vector3(mouth.x * facing, mouth.y, mouth.z * facing);
        go.transform.localRotation = facing < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        go.transform.localScale = Vector3.one * size;
        return go;
    }

    static GameObject Thing(string name, Transform on, Mesh mesh, params Material[] look)
    {
        var go = new GameObject(name);
        go.transform.SetParent(on, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = look;
        PeopleLook.Dress(r);            // lit like the person who wears it
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // ------------------------------------------------------------------ cloths

    /// <summary>Every other one of the crowd and of the neighbours close to the fire has something to hold over their mouth, as long as it smokes.</summary>
    void Cloths(FootRescuer me)
    {
        if (!handedOut) { handedOut = true; HandOut(); }
        bool smokes = FireGround.Instance.AnyHot;
        foreach (var (who, cloth) in cloths)
        {
            bool on = smokes && !who.Working && Flat(who.transform.position, me.transform.position) < Near
                      && !Does(who.Animator, PoseOverlay.Cover | PoseOverlay.Kneel | PoseOverlay.Carry);
            if (cloth.activeSelf == on) continue;
            cloth.SetActive(on);
            if (on) who.Animator.Overlays |= PoseOverlay.HandToFace; else who.Animator.Overlays &= ~PoseOverlay.HandToFace;
        }
    }

    void HandOut()
    {
        var line = FindFirstObjectByType<CrowdLine>();
        var who = new List<Neighbour>();
        if (line != null) who.AddRange(line.crowd);
        // Whoever has a job needs their hands: the tanod, the volunteer, those who work or wave.
        var fire = FireGround.Instance;
        foreach (var n in Neighbour.All)
            if (!who.Contains(n) && (line == null || n != line.tanod) && !n.works && !n.waves && !Helpers.All.Exists(h => h.first == n || h.second == n)
                && System.Array.Exists(fire.units, u => Flat(u.transform.position, n.transform.position) < 45f)) who.Add(n);
        var mesh = ClothMesh();
        // A shirt, a face towel, a rag. Pale, and never orange: that is for the crew.
        var look = new[] { ProceduralArt.Lit(new Color(0.86f, 0.86f, 0.83f)), ProceduralArt.Lit(new Color(0.72f, 0.80f, 0.86f)), ProceduralArt.Lit(new Color(0.88f, 0.84f, 0.72f)) };
        for (int i = 0; i < who.Count; i += 2)
        {
            if (who[i].Animator == null) continue;
            var cloth = OnFace(who[i].Animator, "Cloth", mesh, CharacterPoses.MouthAt, 1f, look[i / 2 % look.Length]);
            if (cloth == null) continue;
            cloth.SetActive(false);
            cloths.Add((who[i], cloth));
        }
    }

    // ------------------------------------------------------------------ coughing

    const float CoughLasts = 1.7f;

    /// <summary>This one coughs now, with the sound: the heat has just driven them back.</summary>
    public static void Cough(LandCase who)
    {
        var c = instance != null ? instance.coughers.Find(x => x.who == who) : null;
        if (c != null && c.since < 0f) instance.Begin(c);
    }

    void Begin(Cougher c)
    {
        c.since = 0f;
        QuakeSounds.At(QuakeSound.Cough, c.anim.Bone("Head").position, 0.5f, 22f);
    }

    void Cough(Cougher c, FootRescuer me)
    {
        if (c.since < 0f)
        {
            if (Time.time < c.nextAt) return;
            c.nextAt = Time.time + Random.Range(coughEvery.x, coughEvery.y) * (GameSettings.ReduceMotion ? 2f : 1f);
            if (Coughs(c, me)) Begin(c); else return;
        }
        c.since += Time.deltaTime;
        bool over = c.since >= CoughLasts || !c.anim.gameObject.activeInHierarchy || Does(c.anim, HandsFull);
        // The hand comes up, two or three short bends, and down again. With Reduce Motion one slow, small one.
        float up = Mathf.Clamp01(Mathf.Min(c.since / 0.25f, (CoughLasts - c.since) / 0.35f));
        float bend = Mathf.Sin(Mathf.PI * Mathf.Clamp01(c.since / CoughLasts));
        c.anim.HandToFaceWeight = Mathf.SmoothStep(0f, 1f, up);
        c.anim.Cough = over ? 0f : GameSettings.ReduceMotion ? bend * 0.3f : bend * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(c.since * 6.5f)));
        if (over) { c.since = -1f; c.anim.Overlays &= ~PoseOverlay.HandToFace; } else c.anim.Overlays |= PoseOverlay.HandToFace;
    }

    const PoseOverlay HandsFull = PoseOverlay.Support | PoseOverlay.HoldOn | PoseOverlay.Cover;

    bool Coughs(Cougher c, FootRescuer me)
    {
        var s = c.who.State;
        return (s == LandCase.Step.Waiting || s == LandCase.Step.Following || s == LandCase.Step.HandedOver || s == LandCase.Step.Safe) && !CutsceneHold.Active
               && !c.who.Showing.HasValue                       // while the crew reads their signs, the signs are all they show
               && (!c.who.overcome || c.who.Survivor.Treated) && c.anim.gameObject.activeInHierarchy && !Does(c.anim, HandsFull)
               && Flat(c.anim.transform.position, me.transform.position) < Near;
    }

    // ------------------------------------------------------------------ a child's hand

    LandCase child;
    float held;
    bool mineIsRight, theirsIsRight;

    /// <summary>The nearest child who comes along takes the player's near hand. Nobody else has to do anything for it: it leaves the other hand free.</summary>
    void HoldHands(FootRescuer me)
    {
        LandCase nearest = null;
        if (!me.IsMounted && !Does(me.Animator, HandsFull | PoseOverlay.Kneel | PoseOverlay.Carry | PoseOverlay.ShoutCall))
        {
            float least = float.MaxValue;
            foreach (var pair in people)
            {
                var c = pair.Key;
                if (c == null || c.State != LandCase.Step.Following || c.With != null || c.Carrier != null || c.Survivor.category != CharacterCategory.Kid || Does(pair.Value, PoseOverlay.Cover | PoseOverlay.HandToFace)) continue;
                float away = Flat(c.transform.position, me.transform.position);
                if (away > (c == child ? LetsGo : TakesHand) || away >= least) continue;
                least = away;
                nearest = c;
            }
        }
        // One child's hand goes down before another's comes up.
        if (child == null || held <= 0f)
        {
            if (child != nearest && child != null) people[child].HeldHand = null;
            if (child != nearest) mineIsRight = theirsIsRight = false;
            child = nearest;
        }
        held = Mathf.MoveTowards(held, child != null && child == nearest ? 1f : 0f, Time.deltaTime * 3f);
        if (child == null || held <= 0f) { me.Animator.HeldHand = null; if (child != null) people[child].HeldHand = null; return; }

        var kid = people[child];
        // Each gives the hand that is nearer. Straight behind, that would change with every step, so there it stays as it is.
        mineIsRight = Side(me.transform, kid.transform.position, mineIsRight);
        theirsIsRight = Side(child.transform, me.transform.position, theirsIsRight);
        Arm(me.Animator, mineIsRight, out Vector3 mine, out float reach);
        Arm(kid, theirsIsRight, out Vector3 theirs, out float little);
        // Between the two shoulders, by how long each arm is, and hanging down as far as the slack lets them.
        float both = reach + little, slack = Mathf.Sqrt(Mathf.Max(0f, both * both - (mine - theirs).sqrMagnitude));
        Vector3 at = Vector3.Lerp(theirs, mine, little / both) + Vector3.down * (0.25f * slack);
        float eased = Mathf.SmoothStep(0f, 1f, held);
        me.Animator.HeldHand = new HandHeld { right = mineIsRight, at = at + Vector3.up * 0.05f, weight = eased };
        kid.HeldHand = new HandHeld { right = theirsIsRight, at = at + Vector3.down * 0.03f, weight = eased };
    }

    static bool Side(Transform of, Vector3 other, bool was)
    {
        float right = Vector3.Dot(other - of.position, of.right);
        return Mathf.Abs(right) < 0.15f ? was : right > 0f;
    }

    static void Arm(CharacterAnimator a, bool right, out Vector3 shoulder, out float length)
    {
        var upper = a.Bone(right ? "UpperArmR" : "UpperArmL");
        shoulder = upper.position;
        length = CharacterPoses.ArmLength(upper, a.Bone(right ? "ForearmR" : "ForearmL"), a.Bone(right ? "HandR" : "HandL"));
    }

    // ------------------------------------------------------------------ the cane

    LandCase walker;
    Transform stick, grip;
    Vector3 tip, from, was;
    float swing = 1f, pace;

    void MakeCane()
    {
        stick = Thing("Cane", transform, CaneMesh(), ProceduralArt.Lit(new Color(0.42f, 0.27f, 0.15f))).transform;
        grip = new GameObject("Cane hand").transform;
        grip.SetParent(transform, false);
        stick.gameObject.SetActive(false);
    }

    /// <summary>It stands where it was put while he walks past it, and then swings forward: it never slides along the ground.</summary>
    void Cane(FootRescuer me)
    {
        if (walker == null) return;
        var a = people[walker];
        var s = walker.State;
        bool on = !walker.Lies && s != LandCase.Step.Loaded && s != LandCase.Step.Supported && a.gameObject.activeInHierarchy
                  && !Does(a, PoseOverlay.Seated | PoseOverlay.Cover) && Flat(walker.transform.position, me.transform.position) < Near;
        if (on != stick.gameObject.activeSelf)
        {
            stick.gameObject.SetActive(on);
            a.HandTarget = on ? grip : null;
            if (on) a.Overlays |= PoseOverlay.HoldTiller; else a.Overlays &= ~PoseOverlay.HoldTiller;       // the right hand on something that moves
            tip = new Vector3(0f, -999f, 0f);
        }
        if (!on) return;

        float facing = a.ForwardSign();
        Vector3 body = walker.transform.position, forward = Vector3.ProjectOnPlane(a.transform.forward * facing, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, forward);
        bool low = Does(a, PoseOverlay.Crouch);
        Vector3 rest = body + right * 0.29f + forward * (low ? 0.36f : 0.24f);
        if (Time.deltaTime > 0f) { pace = Mathf.Lerp(pace, Mathf.Min(Flat(body, was) / Time.deltaTime, 3f), 1f - Mathf.Exp(-8f * Time.deltaTime)); was = body; }

        float lift = 0f;
        if ((tip - rest).sqrMagnitude > 1f) { tip = rest; swing = 1f; }
        if (swing < 1f)
        {
            swing = Mathf.Min(1f, swing + Time.deltaTime / 0.24f);
            tip = Vector3.Lerp(from, rest + forward * Mathf.Min(0.16f, pace * 0.15f), Mathf.SmoothStep(0f, 1f, swing));
            lift = Mathf.Sin(swing * Mathf.PI) * 0.05f;
        }
        else if (Vector3.Dot(rest - tip, forward) > 0.16f || Flat(rest, tip) > 0.24f) { from = tip; swing = 0f; }

        // Upright he holds it by the handle; bent low under smoke, further down the stick.
        float up = low ? 0.5f : 0.74f;
        Vector3 hand = body + right * 0.27f + forward * (low ? 0.34f : 0.2f), foot = tip + Vector3.up * lift;
        float lean = Flat(hand, foot);
        hand.y = foot.y + Mathf.Sqrt(Mathf.Max(0.04f, up * up - lean * lean));
        Vector3 along = (hand - foot).normalized;
        stick.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, along), along));
        grip.position = hand - forward * 0.08f;             // the wrist; the palm is what lies on it
    }

    // ------------------------------------------------------------------ the meshes

    /// <summary>
    /// A half mask over nose, mouth and chin with a filter on each side, a valve in front and a strap round the back of the head.
    /// The origin is the mouth, +Z is forward, and it is made to the size of the library's heads. Rubber first, then the filters.
    /// </summary>
    public static Mesh MaskMesh()
    {
        var v = new List<Vector3>();
        List<int> rubber = new List<int>(), filters = new List<int>();
        // Each row from the chin up to the bridge of the nose: height, half its width, and how far out it is at its ends and in the middle.
        var rows = new[]
        {
            new Vector4(-0.066f, 0.040f, -0.035f, -0.004f), new Vector4(-0.050f, 0.072f, -0.040f, 0.034f), new Vector4(-0.014f, 0.090f, -0.044f, 0.066f),
            new Vector4(0.022f, 0.080f, -0.034f, 0.078f), new Vector4(0.046f, 0.052f, -0.006f, 0.062f), new Vector4(0.064f, 0.026f, 0.012f, 0.040f)
        };
        Sheet(v, rubber, rows.Length, 8, (r, u) => new Vector3(u * rows[r].y, rows[r].x, Mathf.Lerp(rows[r].w, rows[r].z, Mathf.Pow(Mathf.Abs(u), 2.4f))));
        foreach (float side in new[] { 1f, -1f }) Round(v, filters, new Vector3(0.045f * side, -0.020f, 0.022f), new Vector3(0.75f * side, -0.30f, 0.60f), 0.036f, 0.034f, 10);
        Round(v, rubber, new Vector3(0f, -0.006f, 0.066f), new Vector3(0f, -0.12f, 1f), 0.020f, 0.010f, 8);
        Sheet(v, rubber, 2, 14, (r, u) =>
        {
            float round = (180f + u * 136f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(round) * 0.170f, 0.030f * (0.5f + 0.5f * Mathf.Cos(u * Mathf.PI)) + (r - 0.5f) * 0.02f, -0.150f + Mathf.Cos(round) * 0.182f);
        });
        return Made("Maskara", v, rubber, filters);
    }

    /// <summary>A towel bunched over nose and mouth, hanging down past the chin. Both sides are drawn.</summary>
    public static Mesh ClothMesh()
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        System.Func<int, float, Vector3> fold = (r, u) =>
        {
            float down = r / 5f, i = (u + 1f) * 3f;
            float wide = 0.085f + 0.013f * Mathf.Sin(r * 1.7f) - 0.022f * down;
            float deep = 0.060f - 0.05f * Mathf.Max(0f, down - 0.35f) - (0.075f + 0.02f * down) * u * u + 0.007f * Mathf.Sin(i * 2.3f + r * 0.9f);
            return new Vector3(u * wide, 0.056f - 0.165f * down - 0.012f * Mathf.Cos(i * 1.9f) * down, deep);
        };
        Sheet(v, t, 6, 6, (r, u) => fold(5 - r, u));
        Sheet(v, t, 6, 6, fold);
        return Made("Cloth", v, t);
    }

    /// <summary>A stick with a handle across its top. The origin is its tip, up along it; the handle points forward.</summary>
    static Mesh CaneMesh()
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        Round(v, t, Vector3.zero, Vector3.up, 0.011f, 0.74f, 6);
        Round(v, t, new Vector3(0f, 0.755f, -0.05f), Vector3.forward, 0.014f, 0.115f, 6);
        return Made("Cane", v, t);
    }

    /// <summary>Rows of quads from the lowest up, each from left (-1) to right (+1). It faces forward.</summary>
    static void Sheet(List<Vector3> v, List<int> t, int rows, int across, System.Func<int, float, Vector3> at)
    {
        int first = v.Count;
        for (int r = 0; r < rows; r++) for (int i = 0; i <= across; i++) v.Add(at(r, i * 2f / across - 1f));
        for (int r = 0; r < rows - 1; r++)
            for (int i = 0; i < across; i++)
            {
                int a = first + r * (across + 1) + i, b = a + across + 1;
                t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }
    }

    /// <summary>A round rod or a short canister, its far edge taken off. The near end is open: it is always inside something or on the ground.</summary>
    static void Round(List<Vector3> v, List<int> t, Vector3 from, Vector3 way, float radius, float length, int sides)
    {
        way.Normalize();
        Vector3 x = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up, way).normalized, y = Vector3.Cross(way, x);
        int first = v.Count;
        foreach (var (r, l) in new[] { (radius, 0f), (radius, length), (radius * 0.78f, length + radius * 0.22f) })
            for (int i = 0; i < sides; i++)
            {
                float round = i * Mathf.PI * 2f / sides;
                v.Add(from + way * l + (x * Mathf.Cos(round) + y * Mathf.Sin(round)) * r);
            }
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < sides; i++)
            {
                int a = first + ring * sides + i, b = first + ring * sides + (i + 1) % sides;
                t.AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
            }
        for (int i = 1; i < sides - 1; i++) t.AddRange(new[] { first + 2 * sides, first + 2 * sides + i, first + 2 * sides + i + 1 });
    }

    static Mesh Made(string name, List<Vector3> v, params List<int>[] parts)
    {
        var m = new Mesh { name = name };
        m.SetVertices(v);
        m.SetUVs(0, new Vector2[v.Count]);
        m.subMeshCount = parts.Length;
        for (int i = 0; i < parts.Length; i++) m.SetTriangles(parts[i], i);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
