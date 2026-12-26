using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// PLAY's screens: Game Mode → Category (Flood, Earthquake, Fire) → Mission (two each), BACK one step at a time, and
/// a mission with no scene (or Multiplayer) opens the blank page. Built on a canvas of their own, no scene needed.
/// </summary>
public class PlaySelectionTests
{
    GameObject canvasRoot;
    PlaySelection selection;
    bool exited;

    [UnitySetUp]
    public IEnumerator Open()
    {
        UiKit.EnsureEventSystem();
        var safe = UiKit.NewCanvas("PlaySelectionTest", 0, out var canvas);
        canvasRoot = canvas.gameObject;
        exited = false;
        selection = PlaySelection.Open(safe, () => exited = true);
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Close()
    {
        if (canvasRoot != null) Object.Destroy(canvasRoot);
        yield return null;
    }

    Transform Page => selection.transform.GetChild(selection.transform.childCount - 1);

    void Tap(string name)
    {
        var target = Find(selection.transform, name);
        Assert.IsNotNull(target, "no '" + name + "' on the " + selection.Current + " screen");
        target.GetComponentInChildren<Button>().onClick.Invoke();
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var f = Find(c, name);
            if (f != null) return f;
        }
        return null;
    }

    [Test]
    public void The_catalogue_is_Flood_Earthquake_Fire_with_two_missions_each()
    {
        var all = DisasterCategory.All();
        CollectionAssert.AreEqual(new[] { "flood", "earthquake", "fire" }, System.Array.ConvertAll(all, c => c.id));
        foreach (var c in all)
        {
            Assert.AreEqual(2, c.missions.Length, c.id);
            Assert.IsNotNull(c.image, c.id + " has its picture");
        }
        Assert.AreEqual(SceneFlow.Loadout, all[0].missions[0].scene, "Flood Mission 1 is the flood rescue, through the loadout");
        Assert.AreEqual(SceneFlow.Loadout, all[1].missions[0].scene, "Earthquake Mission 1 too");
        Assert.AreEqual(MapChoice.QuakeId, all[1].missions[0].mapId, "on a map of its own");
        Assert.AreEqual(SceneFlow.Loadout, all[2].missions[0].scene, "and Fire Mission 1");
        Assert.AreEqual(MapChoice.FireId, all[2].missions[0].mapId, "on a map of its own");
        Assert.IsTrue(string.IsNullOrEmpty(all[0].missions[0].mapId), "the flood's maps are picked in the loadout");
        for (int i = 0; i < all.Length; i++)
            Assert.IsTrue(all[i].missions[1].IsPlaceholder, all[i].missions[1].id + " is a placeholder for now");
    }

    [UnityTest]
    public IEnumerator Next_and_back_walk_the_screens_one_step_at_a_time()
    {
        Assert.AreEqual("Mode", selection.Current);
        Assert.IsNotNull(Find(Page, "Card_OFFLINE"));
        Assert.IsNotNull(Find(Page, "Card_MULTIPLAYER"));

        Tap("Button_NEXT");                     // Offline is picked first
        yield return null;
        Assert.AreEqual("Category", selection.Current);
        var cards = Find(Page, "Cards");
        Assert.AreEqual("Card_FLOOD", cards.GetChild(0).name, "Flood first");
        Assert.AreEqual("Card_EARTHQUAKE", cards.GetChild(1).name, "then Earthquake");
        Assert.AreEqual("Card_FIRE", cards.GetChild(2).name, "then Fire");

        Tap("Card_EARTHQUAKE");                 // a tap picks it (green)...
        yield return null;
        Assert.IsNotNull(Find(Find(Page, "Card_EARTHQUAKE"), "Glow"), "the picked card glows");
        Assert.IsNull(Find(Find(Page, "Card_FLOOD"), "Glow"));
        Tap("Button_NEXT");                     // ...and NEXT opens its missions
        yield return null;
        Assert.AreEqual("Mission", selection.Current);
        Assert.IsNotNull(Find(Page, "Card_MISSION 1"));
        Assert.IsNotNull(Find(Page, "Card_MISSION 2"));

        Tap("Card_MISSION 2");
        yield return null;
        Tap("Button_NEXT");                     // an empty mission: the blank page, with only BACK
        yield return null;
        Assert.AreEqual("Blank", selection.Current);
        Assert.AreEqual(1, Page.GetComponentsInChildren<Button>().Length, "the blank page has BACK and nothing else");

        Tap("Button_BACK");
        yield return null;
        Assert.AreEqual("Mission", selection.Current);
        selection.Back();                       // what Esc does
        yield return null;
        Assert.AreEqual("Category", selection.Current);
        Assert.IsNotNull(Find(Find(Page, "Card_EARTHQUAKE"), "Glow"), "back on Category, Earthquake is still picked");
        selection.Back();
        yield return null;
        Assert.AreEqual("Mode", selection.Current);
        Assert.IsFalse(exited);
        selection.Back();
        yield return null;
        Assert.IsTrue(exited, "BACK on Game Mode returns to the main menu");
    }

    [UnityTest]
    public IEnumerator Multiplayer_opens_the_blank_page()
    {
        Tap("Card_MULTIPLAYER");
        yield return null;
        Tap("Button_NEXT");
        yield return null;
        Assert.AreEqual("Blank", selection.Current);
        Tap("Button_BACK");
        yield return null;
        Assert.AreEqual("Mode", selection.Current);
    }
}
