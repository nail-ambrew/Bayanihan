using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

/// <summary>
/// Nothing of the flood and no plant is seen inside the boat, however it leans and however deep it sits. The boat is drawn from
/// above twice, with and without the water (or the plants): over the deck the two pictures must be the same. The same is
/// done with BoatHull off, where they must differ, or the comparison would prove nothing.
/// </summary>
public class BoatHullTests
{
    const int Size = 256;
    SimpleBoat boat;
    Camera eye;
    RenderTexture target;

    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return MabuhayTestHelpers.LoadMabuhay();
        boat = Object.FindFirstObjectByType<SimpleBoat>();
        var body = boat.GetComponent<Rigidbody>();
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        Object.FindFirstObjectByType<TyphoonWeather>().autoLightning = false;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type != LightType.Directional) l.range = 0.01f;      // a wire's flicker is not water
        target = new RenderTexture(Size, Size, 24);
        eye = new GameObject("From above").AddComponent<Camera>();
        eye.enabled = false;
        eye.targetTexture = target;
        eye.orthographic = true;
        eye.orthographicSize = 3f;
        eye.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;      // bloom carries light over the edge
    }

    [UnityTearDown]
    public IEnumerator Restore()
    {
        Time.timeScale = 1f;
        Object.Destroy(eye.gameObject);
        Object.Destroy(target);
        MabuhayTestHelpers.Restore();
        yield return null;
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator No_water_is_seen_inside_the_boat_however_it_leans()
    {
        var wet = WaterSurface.Instance.GetComponentsInChildren<Renderer>()
            .Append(GameObject.Find("Splashes").GetComponent<Renderer>())       // on the flood; the rain itself may fall in
            .Concat(new[] { "Wake", "BowSpray" }.Select(n => boat.transform.Find(n).GetComponent<Renderer>()))
            .Concat(Object.FindObjectsByType<LiveWireZone>(FindObjectsSortMode.None).Select(z => z.transform.Find("Danger disc").GetComponent<Renderer>())).ToArray();
        // In the live water of a wire, where the red disc lies round the boat too.
        var at = Object.FindObjectsByType<LiveWireZone>(FindObjectsSortMode.None).First().transform.position + new Vector3(2f, 0f, 2f);
        foreach (var name in new[] { "Wake", "BowSpray" }) boat.transform.Find(name).GetComponent<ParticleSystem>().Emit(60);
        yield return Compare(at, on => { foreach (var r in wet) r.enabled = on; });
    }

    [UnityTest, Timeout(180000)]
    public IEnumerator Reeds_lie_down_under_the_boat()
    {
        // Where the most plants stand under it.
        var field = Object.FindObjectsByType<GrassField>(FindObjectsSortMode.None).Single();
        var tall = field.instances.Where((v, i) => GreeneryPlants.All[(int)v.w].height * field.sizes[i] + field.heights[i] + field.groundY > 0.6f && field.heights[i] + field.groundY < -0.8f
                                                   && GreeneryPlants.All[(int)v.w].use == GreenUse.Patch).Select(v => new Vector2(v.x, v.y)).ToList();
        var best = tall.OrderByDescending(p => tall.Count(q => (q - p).sqrMagnitude < 4f)).First();
        yield return Compare(new Vector3(best.x, 0f, best.y), on =>
        {
            field.enabled = on;
            foreach (var f in Object.FindObjectsByType<InstancedFoliage>(FindObjectsInactive.Include, FindObjectsSortMode.None)) f.enabled = on;
        });
    }

    IEnumerator Compare(Vector3 at, System.Action<bool> show)
    {
        var hull = boat.GetComponent<BoatHull>();
        Assert.IsNotNull(hull, "the boat keeps its water out");
        var deck = CharacterRig.FindDeep(boat.transform, BoatHull.DeckName);
        Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;      // the plants are drawn for it
        float without = 0f;
        foreach (var lean in new[] { Vector3.zero, new Vector3(9f, 40f, 0f), new Vector3(-9f, 160f, 0f), new Vector3(3f, 250f, 14f), new Vector3(-4f, 300f, -14f) })
        foreach (float sunk in new[] { 0f, 0.35f })
        {
            Time.timeScale = 1f;
            at.y = WaterSurface.Instance.GetHeight(at) - 0.2f - sunk;
            boat.transform.SetPositionAndRotation(at, Quaternion.Euler(lean));
            eye.transform.SetPositionAndRotation(at + Vector3.up * 8f, Quaternion.Euler(90f, 0f, 0f));
            Camera.main.transform.SetPositionAndRotation(at + Vector3.up * 8f, Quaternion.Euler(90f, 0f, 0f));
            Time.timeScale = 0f;                    // the waves, the wind and the rain stand still between the pictures
            show(true); yield return null; yield return null;
            var with = Shot();
            show(false); yield return null; yield return null;
            var bare = Shot();
            show(true); hull.enabled = false; yield return null; yield return null;
            var open = Shot();
            hull.enabled = true;

            float seen = Different(deck, with, bare);
            without = Mathf.Max(without, Different(deck, open, bare));
            Assert.Less(seen, 0.004f, (seen * 100f).ToString("0.0") + " % of the deck shows something that should not be in the boat, leaning " + lean + ", " + sunk + " m deep");
        }
        Assert.Greater(without, 0.1f, "with BoatHull off it must show, or this test sees nothing");
    }

    Color32[] Shot()
    {
        eye.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        var pixels = picture.GetPixels32();
        Object.Destroy(picture);
        return pixels;
    }

    /// <summary>The share of the deck, tube to tube, that is not the same in both pictures.</summary>
    float Different(Transform deck, Color32[] a, Color32[] b)
    {
        int points = 0, different = 0;
        for (float z = -1.5f; z <= 1.65f; z += 0.05f)
        for (float x = -0.8f; x <= 0.8f; x += 0.05f)
        {
            if (Mathf.Abs(x) > 0.8f + Mathf.Min(0f, z + 0.9f)) continue;       // the bow narrows
            var p = eye.WorldToScreenPoint(deck.TransformPoint(new Vector3(x, -0.1f, z)));
            int i = Mathf.RoundToInt(p.y) * Size + Mathf.RoundToInt(p.x);
            points++;
            if (Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)) > 10) different++;
        }
        return different / (float)points;
    }
}
