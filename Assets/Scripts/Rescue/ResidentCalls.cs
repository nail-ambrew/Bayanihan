using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A resident calls out the moment the crew first spots them (Survivor.Discovered), in their own voice from where they
/// are, with the line as a subtitle when Subtitles is on (always, if there is no recording: then it is all there is). Voices come from <see cref="ResidentVoices"/>; a resident with no
/// entry (the kids and the elders, for now) stays silent. One call at a time: two spotted together are heard one after
/// the other. Calls wait while a cutscene holds the mission or the game is paused, and are dropped for anybody already
/// rescued by then. Loudness follows the master and Sound Effects volumes.
/// One lives for the whole game (made at start-up, as MusicPlayer is) and listens whenever there are residents, so no
/// scene has to be set up for it; it forgets who it has heard when a new scene loads (a restarted mission calls again).
/// </summary>
public class ResidentCalls : MonoBehaviour
{
    /// <summary>How loud a call is, before the volume settings.</summary>
    const float Volume = 1f;
    /// <summary>The subtitle stays up this much longer than the clip (seconds), so it can be read to the end.</summary>
    const float SubtitleHold = 0.8f;
    /// <summary>The gap between one call and the next (seconds).</summary>
    const float Gap = 0.35f;

    /// <summary>The one in the scene, or null.</summary>
    public static ResidentCalls Instance { get; private set; }

    /// <summary>Who is calling out now (their full name), or null.</summary>
    public string Speaking { get; private set; }

    /// <summary>The subtitle on screen now, or null (with Subtitles off, only a call nobody has recorded is shown).</summary>
    public string SubtitleShown => subtitleBox != null && subtitleBox.gameObject.activeSelf ? subtitle.text : null;

    readonly HashSet<Survivor> heard = new HashSet<Survivor>();
    readonly Queue<Survivor> waiting = new Queue<Survivor>();
    AudioSource source;
    float busyUntil, subtitleUntil;         // game time, which stands still in a pause as the voice does
    bool hasLine;
    RectTransform subtitleBox;
    TMPro.TMP_Text subtitle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    // Made once, at start-up. (Waiting for a scene with a mission to load is not enough: the mission's manager can come
    // into being after the scene has loaded, behind the intro.)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (Instance != null) return;
        var go = new GameObject("ResidentCalls");
        DontDestroyOnLoad(go);
        go.AddComponent<ResidentCalls>();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        // A new mission (or a restarted one): nobody has been heard, nothing is waiting, nobody is talking.
        heard.Clear();
        waiting.Clear();
        source.Stop();
        busyUntil = 0f;
        Speaking = null;
        ShowSubtitle(null);
    }

    void Awake()
    {
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0.6f;             // from where they are, but still heard clearly across the street
        source.minDistance = 12f;
        source.maxDistance = 90f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.priority = 16;
        BuildSubtitle();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
        if (subtitleBox != null) Destroy(subtitleBox.root.gameObject);
    }

    void Update()
    {
        // Who has just been spotted: each is heard once.
        foreach (var s in Survivor.All)
        {
            if (s == null || !s.Discovered || heard.Contains(s)) continue;
            heard.Add(s);
            if (VoiceOf(s) != null || WordsOf(s) != null) waiting.Enqueue(s);
        }

        float now = Time.time;
        if (hasLine && now >= subtitleUntil) ShowSubtitle(null);
        subtitleBox.gameObject.SetActive(hasLine && Time.timeScale > 0f);       // not over the pause menu; back after it
        if (now >= busyUntil) Speaking = null;
        // Higher while somebody is being checked on land: the rule for the tags stands where the line would be.
        subtitleBox.anchoredPosition = new Vector2(0f, LandMission.Instance != null && LandMission.Instance.Check != null ? -58f : -104f);

        bool held = CutsceneHold.Active || Time.timeScale == 0f;
        if (held || now < busyUntil) return;
        while (waiting.Count > 0)
        {
            var s = waiting.Dequeue();
            if (s == null || s.IsRescued) continue;         // brought in before their turn came
            Call(s);
            break;
        }
    }

    /// <summary>The voice of a resident, or null if they have none (or no line to say).</summary>
    static ResidentVoice VoiceOf(Survivor s)
    {
        var voices = ResidentVoices.Current;
        var v = voices != null ? voices.For(s.DisplayName) : null;
        return v != null && v.lines.Exists(l => l.clip != null) ? v : null;
    }

    /// <summary>What somebody with no recorded voice calls out, on screen only (the missions on land), or null.</summary>
    static string WordsOf(Survivor s)
    {
        var c = s.GetComponent<LandCase>();
        return c != null && !string.IsNullOrEmpty(c.call) ? c.call : null;
    }

    void Call(Survivor s)
    {
        var voice = VoiceOf(s);
        if (voice == null)
        {
            // shortcut: no recordings for these residents yet; put their voices in ResidentVoices and this is not used
            Speaking = s.DisplayName;
            busyUntil = Time.time + 2.4f + Gap;
            subtitleUntil = Time.time + 2.4f + SubtitleHold;
            ShowSubtitle(s.DisplayName.Split(' ')[0] + ": " + WordsOf(s), always: true);
            return;
        }
        var takes = voice.lines.FindAll(l => l.clip != null);
        var line = takes[Random.Range(0, takes.Count)];

        transform.position = s.SightPoint;
        float volume = Volume * GameSettings.SfxVolume;
        if (volume > 0f) source.PlayOneShot(line.clip, volume);

        Speaking = s.DisplayName;
        float length = line.clip.length;
        busyUntil = Time.time + length + Gap;
        subtitleUntil = Time.time + length + SubtitleHold;
        string firstName = s.DisplayName.Split(' ')[0];
        ShowSubtitle(firstName + ": " + (string.IsNullOrWhiteSpace(line.text) ? "(calls for help)" : line.text.Trim()));
    }

    // ------------------------------------------------------------------ the subtitle

    /// <summary>
    /// A box in the upper middle of the view, over the HUD (the markers gather just under the top chips, the prompts at
    /// the bottom), on a dark backing that reads over anything, as the cutscenes' subtitles do.
    /// </summary>
    void BuildSubtitle()
    {
        var safe = UiKit.NewCanvas("ResidentCallSubtitles", 12, out var canvas, centred: false);
        DontDestroyOnLoad(canvas.gameObject);           // lives as long as this does
        subtitleBox = UiKit.Rect("Subtitle", safe);
        subtitleBox.anchorMin = subtitleBox.anchorMax = subtitleBox.pivot = new Vector2(0.5f, 1f);
        subtitleBox.anchoredPosition = new Vector2(0f, -104f);
        subtitleBox.sizeDelta = new Vector2(440f, 30f);
        var back = UiKit.Panel("Backing", subtitleBox, new Color(0f, 0f, 0f, 0.72f), 6f);
        back.raycastTarget = false;
        UiKit.Stretch(back.rectTransform);
        subtitle = UiKit.Label("Line", subtitleBox, "", UiTheme.BodySize + 2, Color.white, TextAnchor.MiddleCenter);
        subtitle.Shrink(9);
        UiKit.Inset(subtitle.rectTransform, 10, 3, 10, 3);
        subtitleBox.gameObject.SetActive(false);
    }

    void ShowSubtitle(string line, bool always = false)
    {
        hasLine = !string.IsNullOrEmpty(line) && (always || GameSettings.Subtitles);
        subtitleBox.gameObject.SetActive(hasLine);
        if (!hasLine) return;
        subtitle.text = line;
        // As wide as the line needs, up to most of the screen: a short call is not a long bar.
        subtitleBox.sizeDelta = new Vector2(Mathf.Clamp(subtitle.GetPreferredValues(line, 1000f, 30f).x + 28f, 160f, 560f), 30f);
    }
}
