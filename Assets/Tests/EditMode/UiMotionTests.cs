using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The menu animations: the ease lands exactly on the end, and with Reduce Motion on a menu appears at once, fully
/// shown, with nothing to wait for. The hover and press growth itself runs in Play mode, so it is not checked here.
/// </summary>
public class UiMotionTests
{
    bool reduceBefore;
    GameObject go;

    [SetUp]
    public void Remember()
    {
        reduceBefore = GameSettings.ReduceMotion;
    }

    [TearDown]
    public void Restore()
    {
        GameSettings.ReduceMotion = reduceBefore;
        if (go != null) Object.DestroyImmediate(go);
    }

    [Test]
    public void EaseStartsAtZeroEndsAtOneAndNeverGoesBack()
    {
        Assert.AreEqual(0f, UiMotion.Ease(0f), 1e-6f);
        Assert.AreEqual(1f, UiMotion.Ease(1f), 1e-6f);
        float last = 0f;
        for (int i = 1; i <= 100; i++)
        {
            float v = UiMotion.Ease(i / 100f);
            Assert.GreaterOrEqual(v, last, "the ease only moves forward");
            last = v;
        }
    }

    [Test]
    public void ReduceMotionShowsAMenuAtOnce()
    {
        GameSettings.ReduceMotion = true;
        go = new GameObject("Menu", typeof(RectTransform));
        var motion = go.AddComponent<UiMotion>().Enter(0.5f, new Vector2(60f, 0f));

        var group = go.GetComponent<CanvasGroup>();
        Assert.IsNotNull(group, "an entrance gives the menu a fade");
        Assert.AreEqual(1f, group.alpha, 1e-6f, "with Reduce Motion it is fully shown straight away");
        Assert.AreEqual(Vector3.one, go.transform.localScale, "and it is not sprung in from smaller");
    }

    [Test]
    public void AMenuFadesInFromInvisible()
    {
        GameSettings.ReduceMotion = false;
        go = new GameObject("Menu", typeof(RectTransform));
        go.AddComponent<UiMotion>().Enter();

        Assert.AreEqual(0f, go.GetComponent<CanvasGroup>().alpha, 1e-6f, "it starts invisible and is faded in over time");
    }
}
