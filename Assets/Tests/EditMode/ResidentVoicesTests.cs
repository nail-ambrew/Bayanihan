using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// The residents' voices (Resources/Audio/ResidentVoices, built by Bayanihan > Audio > Build Resident Voices) belong to
/// real residents of the missions, each has a take to play, and nobody is voiced who has no voice of their age yet: the
/// kids and the elders stay silent until there are child and elder voices.
/// </summary>
public class ResidentVoicesTests
{
    static ResidentVoices Voices()
    {
        var voices = ResidentVoices.Current;
        Assert.IsNotNull(voices, "there is no Resources/" + ResidentVoices.ResourcePath + ". Run Bayanihan > Audio > Build Resident Voices.");
        return voices;
    }

    /// <summary>Every resident of both maps, by full name (the same person can be in both).</summary>
    static Dictionary<string, ResidentSpec> Residents()
    {
        var all = new Dictionary<string, ResidentSpec>(System.StringComparer.OrdinalIgnoreCase);
        var missions = new[] { MapChoice.Find(MapChoice.MabuhayId).LoadMission(), MissionDefinition.LoadShipped() };
        foreach (var mission in missions.Where(m => m != null))
            foreach (var r in mission.residents)
                all[r.displayName] = r;
        return all;
    }

    [Test]
    public void Every_voice_is_a_resident_of_a_mission()
    {
        var residents = Residents();
        foreach (var v in Voices().voices)
            Assert.IsTrue(residents.ContainsKey(v.resident), "'" + v.resident + "' is voiced but is in no mission (a misspelt name is never heard)");
    }

    [Test]
    public void No_kid_or_elder_is_voiced()
    {
        var residents = Residents();
        foreach (var v in Voices().voices)
        {
            if (!residents.TryGetValue(v.resident, out var r)) continue;
            Assert.AreNotEqual(CharacterCategory.Kid, r.category, v.resident + " is a kid: there is no child voice yet");
            Assert.AreNotEqual(CharacterCategory.Elder, r.category, v.resident + " is an elder: there is no elder voice yet");
        }
    }

    [Test]
    public void Every_voiced_resident_has_a_take_and_one_voice()
    {
        var voices = Voices().voices;
        Assert.Greater(voices.Count, 0, "nobody is voiced");
        foreach (var v in voices)
        {
            Assert.Greater(v.lines.Count(l => l.clip != null), 0, v.resident + " has no take to play");
            Assert.IsFalse(string.IsNullOrWhiteSpace(v.voice), v.resident + " does not say whose voice it is");
        }
        var names = voices.Select(v => v.resident.ToLowerInvariant()).ToList();
        Assert.AreEqual(names.Count, names.Distinct().Count(), "a resident is listed twice: they would not always sound like the same person");
    }

    [Test]
    public void A_voice_is_found_by_the_name_the_mission_gives()
    {
        var voices = Voices();
        var first = voices.voices[0];
        Assert.AreSame(first, voices.For(first.resident));
        Assert.AreSame(first, voices.For(first.resident.ToUpperInvariant()), "names match whatever their case");
        Assert.IsNull(voices.For("Nobody Here"));
    }
}
