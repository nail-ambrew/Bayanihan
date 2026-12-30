using NUnit.Framework;
using UnityEngine;

/// <summary>The light looks: what the shaders and the storm rely on (Docs/ART_BIBLE.md, Light presets).</summary>
public class LightLookTests
{
    [Test]
    public void Every_look_keeps_its_sun_above_the_horizon_and_its_people_readable(
        [Values("Clear", "Flood", "Storm", "Dusk", "Fire", "Earthquake")] string name)
    {
        var look = LightLook.Load(name);
        Assert.IsNotNull(look, name);
        Assert.GreaterOrEqual(look.sunHeight, 8f, "a lower sun would leave the streets in the dark and throw endless shadows");
        Assert.Greater(look.ambientSide.grayscale, 0.25f, "enough light in the shade to find somebody");
    }

    [Test]
    public void Fog_is_warm_towards_the_sun_and_darker_away_from_it()
    {
        var look = LightLook.Load("Flood");
        Vector3 sun = Quaternion.Euler(-look.sunHeight, look.sunBearing, 0f) * Vector3.forward;
        Color towards = look.FogTowards(sun, sun), away = look.FogTowards(-sun, sun);
        Assert.Greater(towards.r - towards.b, 0.1f, "warm");
        Assert.Less(away.r, away.b, "cool");
        Assert.Less(away.grayscale, towards.grayscale);
    }

    [Test]
    public void People_have_their_own_kind_of_surface()
    {
        var person = Resources.Load<Material>("Looks/Person");
        Assert.IsNotNull(person);
        Assert.IsTrue(person.IsKeywordEnabled("_BAYANIHAN_PERSON"), "without it people go as dark as the walls, and a build drops the variant");
    }
}
