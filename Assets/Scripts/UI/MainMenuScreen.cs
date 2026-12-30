using UnityEngine;

/// <summary>
/// The Figma "Main Menu" frame: the logo, and HOW TO PLAY, PLAY, SETTINGS, CREDITS, QUIT down the left over the
/// flooded street. PLAY opens the Game Mode, Category and Mission screens (<see cref="PlaySelection"/>); the other
/// pages open on the board to the right; QUIT asks
/// Return to Login / Exit Game / CANCEL.
/// The whole UI is built in code: the only setup is this component on an empty object in the MainMenu scene.
/// </summary>
public class MainMenuScreen : MonoBehaviour
{
    RectTransform safe, menu, logo;
    GameObject page, dialog;
    PlaySelection selection;

    void Start()
    {
        Time.timeScale = 1f;
        GamePause.Clear();
        UiKit.EnsureEventSystem();
        safe = UiKit.NewCanvas("MainMenuCanvas", 0, out var canvas);
        // The moving storm behind the menu (Scene_MenuCinematic), with a vignette so the words read; the still
        // flooded street if the cinematic is not in this build or never starts.
        if (MenuBackdrop.Load())
        {
            MenuParallax.Vignette(canvas.transform);
            StartCoroutine(FallBackIfNoCinematic(canvas.transform));
        }
        else UiKit.Background(canvas.transform);

        logo = UiKit.Logo(safe, UiKit.TopLeft, new Vector2(92, -28), 164f);
        LogoFx.Add(logo);
        UiKit.Version(safe);

        menu = UiKit.MenuColumn(safe, new Vector2(92, -110), 38f, 15f, 174f);
        MenuParallax.Add(menu);
        UiKit.MenuItem(menu, "HOW TO PLAY", () => Open(MenuPages.HowToPlay(safe, ClosePage)), 38f, 174f);
        UiKit.MenuItem(menu, "PLAY", Play, 38f, 174f);
        UiKit.MenuItem(menu, "SETTINGS", () => Open(MenuPages.Settings(safe, ClosePage, SignOut)), 38f, 174f);
        UiKit.MenuItem(menu, "CREDITS", () => Open(MenuPages.Credits(safe, ClosePage)), 38f, 174f);
        UiKit.MenuItem(menu, "QUIT", AskQuit, 38f, 174f);

        // The menu lines come in one after another, top to bottom, so the eye is led down the list.
        for (int i = 0; i < menu.childCount; i++) UiMotion.Of(menu.GetChild(i).gameObject).Enter(0.07f * i);
    }

    /// <summary>The still background after all, if the cinematic has not started within a few seconds.</summary>
    System.Collections.IEnumerator FallBackIfNoCinematic(Transform canvasRoot)
    {
        float until = Time.unscaledTime + 5f;
        while (Time.unscaledTime < until)
        {
            if (MenuCinematic.Current != null && MenuCinematic.Current.Started) yield break;
            yield return null;
        }
        Debug.LogWarning("MainMenuScreen: the menu cinematic did not start; showing the still background.");
        UiKit.Background(canvasRoot);
    }

    void Update()
    {
        if (!InputHelper.BackPressed()) return;
        if (selection != null) selection.Back();
        else if (dialog != null) CloseDialog();
        else if (page != null) ClosePage();
        else AskQuit();
    }

    void Open(GameObject next)
    {
        if (page != null) Destroy(page);
        page = next;
        // A page slides in from the right, over the menu, as it opens.
        UiMotion.Of(next).Enter(slideFrom: new Vector2(60f, 0f));
    }

    /// <summary>The page's back arrow, Esc and Android's Back: the page goes and its menu line is no longer lit.</summary>
    void ClosePage()
    {
        if (page != null) Destroy(page);
        page = null;
        UiMenuItem.ClearHighlight();
    }

    /// <summary>CANCEL and Esc: the question goes and QUIT is no longer lit.</summary>
    void CloseDialog()
    {
        if (dialog != null) Destroy(dialog);
        dialog = null;
        UiMenuItem.ClearHighlight();
    }

    void Play()
    {
        if (page != null) { Destroy(page); page = null; }
        if (selection != null) return;
        // The selection screens take the screen: the logo and the menu step aside until BACK brings them back.
        SetMenuShown(false);
        selection = PlaySelection.Open(safe, () => { selection = null; SetMenuShown(true); UiMenuItem.ClearHighlight(); });
    }

    void SetMenuShown(bool shown)
    {
        if (menu != null) menu.gameObject.SetActive(shown);
        if (logo != null) logo.gameObject.SetActive(shown);
    }

    void AskQuit()
    {
        if (dialog != null) return;
        dialog = UiKit.Choices(safe,
            ("Return to Login", ButtonStyle.Secondary, () => { dialog = null; SignOut(); }),
            ("Exit Game", ButtonStyle.Secondary, () => { dialog = null; Exit(); }),
            ("CANCEL", ButtonStyle.Primary, CloseDialog));
    }

    bool signingOut;

    /// <summary>Settings' SIGN OUT and the quit dialog's Return to Login. A second tap while it runs does nothing.</summary>
    async void SignOut()
    {
        if (signingOut) return;
        signingOut = true;
        try
        {
            await AccountService.SignOutAsync();
            SceneFlow.Load(SceneFlow.Account);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MainMenu] Sign out failed: " + e.Message);
            if (this != null) dialog = UiKit.Notice(safe, "Couldn't sign out", "Check your internet connection and try again.", "OK", () => dialog = null);
        }
        finally { signingOut = false; }
    }

    static void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
