using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fills Resources/Audio/ResidentVoices from the takes in Assets/Audio/Voices, which are named
/// &lt;FirstName&gt;_&lt;Voice&gt;_&lt;n&gt;.mp3 (Ben_ReyMark_1.mp3). Who is cast as whom is the table below: one voice
/// per resident, so a resident always sounds like the same person. Kids and elders are left out until there are child
/// and elder voices. Subtitle text already typed into the asset is kept when it is built again.
/// </summary>
public static class ResidentVoicesBuilder
{
    const string VoicesFolder = "Assets/Audio/Voices";
    const string AssetPath = "Assets/Resources/" + ResidentVoices.ResourcePath + ".asset";

    /// <summary>Full name as the missions spell it, and the voice it is recorded with (the files' middle part).</summary>
    static readonly (string resident, string voice, string label)[] Cast =
    {
        ("Ben Dela Cruz",    "ReyMark",  "Rey Mark - Tagalog Narration (ElevenLabs)"),
        ("Lito Reyes",       "Laurence", "Laurence - Deadpan, Muffled, and Serious (ElevenLabs)"),
        ("Jun Bautista",     "RoRaza",   "Ro Raza - Friendly (ElevenLabs)"),
        ("Celia Bautista",   "Carmela",  "Carmela - Serious and Natural (ElevenLabs)"),
        ("Rosa Santos",      "Amihan",   "Amihan Reyes - Filipina Storyteller (ElevenLabs)"),
        ("Tessa Villanueva", "Cielle",   "Cielle - Calm & Natural Filipino (ElevenLabs)"),
    };

    [MenuItem("Bayanihan/Audio/Build Resident Voices")]
    public static void BuildMenu() => Debug.Log("ResidentVoicesBuilder: " + Build());

    /// <summary>Builds the asset and returns a line saying who has how many takes.</summary>
    public static string Build()
    {
        var asset = AssetDatabase.LoadAssetAtPath<ResidentVoices>(AssetPath);
        if (asset == null)
        {
            PlaceholderBaker.EnsureFolder(Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<ResidentVoices>();
            AssetDatabase.CreateAsset(asset, AssetPath);
        }

        // Keep what has been typed: the text of each clip already in the asset.
        var typed = new Dictionary<AudioClip, string>();
        foreach (var v in asset.voices)
            foreach (var l in v.lines)
                if (l.clip != null && !string.IsNullOrWhiteSpace(l.text)) typed[l.clip] = l.text;

        var summary = new List<string>();
        asset.voices = new List<ResidentVoice>();
        foreach (var (resident, voice, label) in Cast)
        {
            string first = resident.Split(' ')[0];
            var entry = new ResidentVoice { resident = resident, voice = label };
            for (int n = 1; n <= 9; n++)
            {
                string path = VoicesFolder + "/" + first + "_" + voice + "_" + n + ".mp3";
                if (!File.Exists(path)) continue;
                Import(path);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                entry.lines.Add(new VoiceLine { clip = clip, text = typed.TryGetValue(clip, out var t) ? t : "" });
            }
            asset.voices.Add(entry);
            summary.Add(first + " " + entry.lines.Count);
        }
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return "takes: " + string.Join(", ", summary) + ".";
    }

    /// <summary>A short call: mono (it is placed in the world), kept compressed in memory, ready before it is needed.</summary>
    static void Import(string path)
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        if (importer == null) return;
        var s = importer.defaultSampleSettings;
        bool changed = !importer.forceToMono || s.loadType != AudioClipLoadType.CompressedInMemory || !s.preloadAudioData;
        if (!changed) return;
        importer.forceToMono = true;
        s.loadType = AudioClipLoadType.CompressedInMemory;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.7f;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
        importer.SaveAndReimport();
    }
}
