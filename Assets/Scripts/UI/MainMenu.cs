using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Title screen + main menu for Sunny Side Drive.
// Put this on an empty GameObject in the MainMenu scene. It builds the whole screen by itself.
public class MainMenu : MonoBehaviour
{
    [Tooltip("Scene loaded by Continue (must be in File > Build Profiles > Scene List)")]
    [SerializeField] private string gameSceneName = "WhiteBox";
    [Tooltip("Scene loaded by Play / New Game on a fresh start")]
    [SerializeField] private string storySceneName = "Story";
    [Tooltip("Must match SaveManager's file name")]
    [SerializeField] private string saveFileName = "sunnyside_save.json";

    private enum MenuScreen { Intro, Menu, Settings }
    private MenuScreen current = MenuScreen.Intro;

    private RectTransform introRoot, menuRoot, settingsRoot, titleBlock;
    private Text pressAnyKey, bestScoreText;
    private Selectable firstMenuButton, firstSettingsControl;
    private readonly List<RectTransform> roadDashes = new List<RectTransform>();
    private RectTransform sunRt;
    private float menuSlide;   // 0 -> 1 when the menu slides in
    private Selectable pendingSelect;   // selected one frame later, so the key that opened the menu doesn't also press a button
    private int pendingSelectFrame;

    private string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        GameSettings.Apply();

        Camera cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = UIKit.Sun; }

        Build();
        ShowIntro();
    }

    // building the screen
    private void Build()
    {
        Canvas canvas = UIKit.CreateCanvas("Main Menu Canvas", 0);
        Transform root = canvas.transform;

        // Sky: warm sunny gradient
        var sky = UIKit.Img(root, "Sky", UIKit.MakeGradient(UIKit.Hex("FFB347"), UIKit.Hex("FFE29A")), Color.white);
        UIKit.Stretch(sky.rectTransform);

        // Big sun with a soft glow
        var glow = UIKit.Img(root, "Sun Glow", UIKit.Circle, UIKit.WithAlpha(Color.white, 0.25f));
        UIKit.Place(glow.rectTransform, new Vector2(0.78f, 0.68f), Vector2.zero, new Vector2(620, 620));
        glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        var sun = UIKit.Img(root, "Sun", UIKit.Circle, UIKit.Hex("FFF1B8"));
        UIKit.Place(sun.rectTransform, new Vector2(0.78f, 0.68f), Vector2.zero, new Vector2(380, 380));
        sun.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        sunRt = sun.rectTransform;

        // Simple town skyline
        float[] heights = { 220, 320, 260, 400, 180, 300, 360, 240, 280, 200, 340, 260 };
        float x = 0f;
        for (int i = 0; i < heights.Length; i++)
        {
            float w = 150f + (i % 3) * 30f;
            var b = UIKit.Img(root, "Building", UIKit.Square, UIKit.WithAlpha(UIKit.Hex("C8553D"), 0.55f + 0.1f * (i % 2)));
            b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(0f, 0f);
            b.rectTransform.pivot = new Vector2(0f, 0f);
            b.rectTransform.anchoredPosition = new Vector2(x, 200f);
            b.rectTransform.sizeDelta = new Vector2(w, heights[i]);
            x += w + 8f;
        }

        // Road with scrolling dashes
        var road = UIKit.Img(root, "Road", UIKit.Square, UIKit.Hex("2E2A3D"));
        road.rectTransform.anchorMin = new Vector2(0f, 0f);
        road.rectTransform.anchorMax = new Vector2(1f, 0f);
        road.rectTransform.pivot = new Vector2(0.5f, 0f);
        road.rectTransform.anchoredPosition = Vector2.zero;
        road.rectTransform.sizeDelta = new Vector2(0f, 200f);
        for (int i = 0; i < 12; i++)
        {
            var dash = UIKit.Img(road.rectTransform, "Dash", UIKit.Rounded, UIKit.Sun);
            dash.rectTransform.anchorMin = dash.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dash.rectTransform.pivot = new Vector2(0f, 0.5f);
            dash.rectTransform.sizeDelta = new Vector2(110, 16);
            dash.rectTransform.anchoredPosition = new Vector2(i * 200f, 0f);
            roadDashes.Add(dash.rectTransform);
        }

        // Title (shared by intro and menu, moves up when the menu opens)
        titleBlock = UIKit.NewRect("Title", root);
        UIKit.Center(titleBlock, new Vector2(0, 90), new Vector2(1400, 300));
        Text t1 = UIKit.ShadowLabel(titleBlock, "SUNNY SIDE", 150, UIKit.Cream);
        UIKit.Center(t1.rectTransform, new Vector2(0, 60), new Vector2(1400, 170));
        Text t2 = UIKit.ShadowLabel(titleBlock, "DRIVE", 150, UIKit.Ink);
        UIKit.Center(t2.rectTransform, new Vector2(0, -80), new Vector2(1400, 170));
        Text tag = UIKit.Label(titleBlock, "SURVIVE THE ZOMBIE TOWN", 34, UIKit.WithAlpha(UIKit.Ink, 0.8f));
        UIKit.Center(tag.rectTransform, new Vector2(0, -175), new Vector2(1400, 50));

        // Intro: "press any key"
        introRoot = UIKit.NewRect("Intro", root);
        UIKit.Stretch(introRoot);
        pressAnyKey = UIKit.ShadowLabel(introRoot, "PRESS ANY KEY TO START", 42, UIKit.Cream);
        UIKit.Place(pressAnyKey.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 260), new Vector2(1200, 60));

        // Menu buttons
        menuRoot = UIKit.NewRect("Menu", root);
        UIKit.Stretch(menuRoot);
        var col = UIKit.Column(menuRoot, "Buttons", 18);
        UIKit.Place(col, new Vector2(0.5f, 0f), new Vector2(0, 250), new Vector2(480, 380));

        bool hasSave = File.Exists(SavePath);
        if (hasSave)
        {
            firstMenuButton = UIKit.MakeButton(col, "Continue", Continue);   // -> game
            UIKit.MakeButton(col, "New Game", NewGame);                      // -> story
        }
        else
        {
            firstMenuButton = UIKit.MakeButton(col, "Play", NewGame);        // fresh start -> story
        }
        UIKit.MakeButton(col, "Settings", ShowSettings);
        UIKit.MakeButton(col, "Quit", Quit);

        // Best score from the save file (moved right, tilted left, pulsed in Update)
        string best = ReadBestScore();
        if (best != null)
        {
            bestScoreText = UIKit.ShadowLabel(menuRoot, best, 30, UIKit.Cream);
            UIKit.Place(bestScoreText.rectTransform, new Vector2(0.5f, 0f), new Vector2(350, 640), new Vector2(900, 44));
            bestScoreText.rectTransform.localEulerAngles = new Vector3(0f, 0f, -12f);
        }

        Text hint = UIKit.Label(menuRoot, "WASD DRIVE   ·   SPACE DRIFT   ·   R Radio Station   ·   ESC PAUSE", 24, UIKit.WithAlpha(UIKit.Cream, 0.85f));
        UIKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(1600, 40));

        // Settings (dark overlay + shared panel)
        settingsRoot = UIKit.NewRect("Settings", root);
        UIKit.Stretch(settingsRoot);
        var dim = UIKit.Img(settingsRoot, "Dim", UIKit.Square, new Color(0f, 0f, 0f, 0.55f));
        UIKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true;   // blocks clicks on the menu behind it
        GameSettings.BuildPanel(settingsRoot, ShowMenu, out firstSettingsControl);
    }

    private string ReadBestScore()
    {
        if (!File.Exists(SavePath)) return null;
        try
        {
            SaveData d = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (d == null || d.zombiesKilled == 0) return null;

            return "BEST RUN: " + d.bestRunKills + " KILLS   ·   ALL TIME: " + d.zombiesKilled;
        }
        catch { return null; }
    }

    // switching screens
    private void ShowIntro()
    {
        current = MenuScreen.Intro;
        introRoot.gameObject.SetActive(true);
        menuRoot.gameObject.SetActive(false);
        settingsRoot.gameObject.SetActive(false);
    }

    private void ShowMenu()
    {
        current = MenuScreen.Menu;
        introRoot.gameObject.SetActive(false);
        menuRoot.gameObject.SetActive(true);
        settingsRoot.gameObject.SetActive(false);
        SelectNextFrame(firstMenuButton);
    }

    private void ShowSettings()
    {
        current = MenuScreen.Settings;
        settingsRoot.gameObject.SetActive(true);
        SelectNextFrame(firstSettingsControl);
    }

    private void SelectNextFrame(Selectable s)
    {
        pendingSelect = s;
        pendingSelectFrame = Time.frameCount;
    }

    // buttons

    // Continue: straight into the game, keeps the save
    private void Continue()
    {
        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError("Scene '" + gameSceneName + "' isn't in File > Build Profiles > Scene List.");
            return;
        }
        SceneManager.LoadScene(gameSceneName);
    }

    // Play (no save) and New Game: wipe any save, go to the story first
    private void NewGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(storySceneName))
        {
            Debug.LogError("Scene '" + storySceneName + "' isn't in File > Build Profiles > Scene List.");
            return;
        }
        if (File.Exists(SavePath)) File.Delete(SavePath);
        SceneManager.LoadScene(storySceneName);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // animation + input
    private void Update()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        if (pendingSelect != null && Time.frameCount > pendingSelectFrame)
        {
            UIKit.Select(pendingSelect);
            pendingSelect = null;
        }

        // Road dashes scroll left forever
        foreach (RectTransform d in roadDashes)
        {
            Vector2 p = d.anchoredPosition;
            p.x -= 420f * dt;
            if (p.x < -200f) p.x += 200f * roadDashes.Count;
            d.anchoredPosition = p;
        }

        // Sun gently pulses
        float s = 1f + Mathf.Sin(t * 1.5f) * 0.03f;
        sunRt.localScale = new Vector3(s, s, 1f);

        // Minecraft-style shrink/grow pulse on the tilted best score label
        if (bestScoreText != null)
        {
            float pulse = 1f + Mathf.Abs(Mathf.Sin(t * 5f)) * 0.14f;
            bestScoreText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
        }

        // Title bobs on the intro, slides up when the menu is open
        menuSlide = Mathf.MoveTowards(menuSlide, current == MenuScreen.Intro ? 0f : 1f, dt * 3f);
        float ease = menuSlide * menuSlide * (3f - 2f * menuSlide);
        float bob = current == MenuScreen.Intro ? Mathf.Sin(t * 2f) * 10f : 0f;
        titleBlock.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, 300f, ease) + bob);
        float ts = Mathf.Lerp(1f, 0.75f, ease);
        titleBlock.localScale = new Vector3(ts, ts, 1f);

        switch (current)
        {
            case MenuScreen.Intro:
                pressAnyKey.color = UIKit.WithAlpha(UIKit.Cream, 0.55f + 0.45f * Mathf.Sin(t * 4f));
                if (UIKit.AnyKeyOrClick()) ShowMenu();
                break;
            case MenuScreen.Settings:
                if (UIKit.EscapePressed()) ShowMenu();
                break;
        }
    }
}