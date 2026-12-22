using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static GameplayTestHelpers;

/// <summary>Smoke climbs, dust stays low: the two plumes kept ready for the fire and earthquake missions.</summary>
public class PlumeTests
{
    [UnityTest]
    public IEnumerator Smoke_climbs_and_dust_stays_low()
    {
        var smoke = Plume.Create(Plume.Kind.Smoke, Vector3.zero, 2f);
        var dust = Plume.Create(Plume.Kind.Dust, Vector3.right * 50f, 2f);
        yield return WaitSeconds(2.5f);

        float smokeTop = Top(smoke), dustTop = Top(dust);
        Object.Destroy(smoke.gameObject);
        Object.Destroy(dust.gameObject);
        Assert.Greater(smokeTop, 3f, "smoke rises");
        Assert.Greater(dustTop, 0f, "dust hangs over the ground");
        Assert.Less(dustTop, smokeTop, "and stays under the smoke");
    }

    static float Top(Plume plume)
    {
        var system = plume.GetComponent<ParticleSystem>();
        var all = new ParticleSystem.Particle[system.main.maxParticles];
        int n = system.GetParticles(all);
        Assert.Greater(n, 0, plume.name + " has started");
        float top = float.MinValue;
        for (int i = 0; i < n; i++) top = Mathf.Max(top, all[i].position.y);
        return top;
    }
}
