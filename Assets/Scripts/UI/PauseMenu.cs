using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// In-game pause menu. Esc (or P) opens and closes it.
// GameHUD adds this automatically, so no scene setup is needed.
//
// Screens:
//   Closed    game running                                        -> Paused on Esc/P
//   Paused    Resume / Settings / Restart Run / Main Menu / Quit  -> Closed on Esc/P or Resume
//   Settings  shared settings panel                               -> Paused on Back or Esc
public class PauseMenu : MonoBehaviour
{
    [SerializeField] private string mainMenuScene = "MainMenu";

    public static bool IsPaused { get; private set; }

    private enum PauseScreen { Closed, Paused, Settings }
    private PauseScreen current = PauseScreen.Closed;

    private RectTransform root, pausePanel, settingsRoot;
    private Selectable firstPauseButton, firstSettingsControl;
    private SaveManager saveManager;

    private void Start()
    {
        saveManager = FindFirstObjectByType<SaveManager>();
        Build();
        SetScreen(PauseScreen.Closed);
    }

    private void Build()
    {
        Canvas canvas = UIKit.CreateCanvas("Pause Canvas", 50);   // draws on top of the HUD
        root = (RectTransform)canvas.transform;

        var dim = UIKit.Img(root, "Dim", UIKit.Square, new Color(0.05f, 0.04f, 0.08f, 0.6f));
        UIKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // the game can't be clicked through it

        pausePanel = UIKit.NewRect("Pause Panel", root);
        UIKit.Center(pausePanel, Vector2.zero, new Vector2(620, 680));
        var bg = pausePanel.gameObject.AddComponent<Image>();
        bg.sprite = UIKit.Rounded; bg.type = Image.Type.Sliced; bg.color = UIKit.PanelDark;

        // yellow stripe on top, like the main menu's road dashes
        var stripe = UIKit.Img(pausePanel, "Stripe", UIKit.Rounded, UIKit.Sun);
        UIKit.Place(stripe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(160, 12));

        Text title = UIKit.Label(pausePanel, "PAUSED", 64, UIKit.Cream);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(600, 90));

        var col = UIKit.Column(pausePanel, "Buttons", 16);
        UIKit.Center(col, new Vector2(0, -50), new Vector2(460, 480));
        firstPauseButton = UIKit.MakeButton(col, "Resume", Resume);
        UIKit.MakeButton(col, "Settings", () => SetScreen(PauseScreen.Settings));
        UIKit.MakeButton(col, "Restart Run", RestartRun);
        UIKit.MakeButton(col, "Main Menu", GoToMainMenu);
        UIKit.MakeButton(col, "Quit Game", QuitGame);

        settingsRoot = UIKit.NewRect("Settings", root);
        UIKit.Stretch(settingsRoot);
        GameSettings.BuildPanel(settingsRoot, () => SetScreen(PauseScreen.Paused), out firstSettingsControl);
    }

    private void Update()
    {
        if (!UIKit.PausePressed()) return;

        switch (current)
        {
            case PauseScreen.Closed: SetScreen(PauseScreen.Paused); break;
            case PauseScreen.Paused: Resume(); break;
            case PauseScreen.Settings: SetScreen(PauseScreen.Paused); break;
        }
    }

    private void SetScreen(PauseScreen next)
    {
        current = next;
        bool open = next != PauseScreen.Closed;

        root.gameObject.SetActive(open);
        pausePanel.gameObject.SetActive(next == PauseScreen.Paused);
        settingsRoot.gameObject.SetActive(next == PauseScreen.Settings);

        // Freeze the game while the menu is open
        IsPaused = open;
        Time.timeScale = open ? 0f : 1f;
        AudioListener.pause = open;

        if (next == PauseScreen.Paused) UIKit.Select(firstPauseButton);
        if (next == PauseScreen.Settings) UIKit.Select(firstSettingsControl);
    }

    private void Resume() => SetScreen(PauseScreen.Closed);

    private void RestartRun()
    {
        SetScreen(PauseScreen.Closed);
        if (saveManager != null) saveManager.RestartRun();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
        {
            Debug.LogError("Scene '" + mainMenuScene + "' isn't in File > Build Profiles > Scene List.");
            return;
        }
        if (saveManager != null) saveManager.Save();   // keep progress
        SetScreen(PauseScreen.Closed);
        SceneManager.LoadScene(mainMenuScene);
    }

    private void QuitGame()
    {
        if (saveManager != null) saveManager.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        // never leave the game frozen when this scene unloads
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }
}
