using UnityEngine;
using UnityEngine.UI;

// Player settings, saved with PlayerPrefs so they stick between sessions.
// Changed from the Settings screen in the main menu or the pause menu.
public static class GameSettings
{
    private const string VolumeKey = "settings_volume";
    private const string QualityKey = "settings_quality";
    private const string FullscreenKey = "settings_fullscreen";
    private const string MphKey = "settings_mph";
    private const string ShakeKey = "settings_shake";
    private const string BabyModeKey = "settings_babymode";

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); Apply(); }
    }

    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        set { PlayerPrefs.SetInt(QualityKey, value); Apply(); }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0); Apply(); }
    }

    // Speedometer in mph instead of km/h.
    public static bool UseMph
    {
        get => PlayerPrefs.GetInt(MphKey, 0) == 1;
        set => PlayerPrefs.SetInt(MphKey, value ? 1 : 0);
    }

    // Baby mode: unlocks F (flip the car back over) and Tab (save panel). Off by default
    public static bool BabyMode
    {
        get => PlayerPrefs.GetInt(BabyModeKey, 0) == 1;
        set => PlayerPrefs.SetInt(BabyModeKey, value ? 1 : 0);
    }

    public static bool ScreenShake
    {
        get => PlayerPrefs.GetInt(ShakeKey, 1) == 1;
        set => PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0);
    }

    // Pushes the saved settings into Unity (volume, graphics, fullscreen).
    public static void Apply()
    {
        AudioListener.volume = Volume;
        if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != Quality)
            QualitySettings.SetQualityLevel(Quality, true);
        if (!Application.isEditor && Screen.fullScreen != Fullscreen)
            Screen.fullScreen = Fullscreen;
    }


    // Builds the Settings screen (used by both the main menu and the pause menu).
    public static RectTransform BuildPanel(Transform parent, UnityEngine.Events.UnityAction onBack, out Selectable firstSelectable)
    {
        var panel = UIKit.NewRect("Settings Panel", parent);
        UIKit.Center(panel, Vector2.zero, new Vector2(900, 790));
        var bg = panel.gameObject.AddComponent<Image>();
        bg.sprite = UIKit.Rounded; bg.type = Image.Type.Sliced; bg.color = UIKit.PanelDark;

        Text title = UIKit.Label(panel, "SETTINGS", 56, UIKit.Sun);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(800, 80));

        var col = UIKit.Column(panel, "Options", 14);
        UIKit.Center(col, new Vector2(0, -5), new Vector2(760, 540));

        Slider volume = UIKit.MakeSlider(col, "Master Volume", Volume, v => Volume = v);

        string[] q = QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Default" };
        UIKit.MakeChoice(col, "Graphics", q, Quality, i => Quality = i);
        UIKit.MakeChoice(col, "Fullscreen", new[] { "Off", "On" }, Fullscreen ? 1 : 0, i => Fullscreen = i == 1);
        UIKit.MakeChoice(col, "Speed Units", new[] { "km/h", "mph" }, UseMph ? 1 : 0, i => UseMph = i == 1);
        UIKit.MakeChoice(col, "Screen Shake", new[] { "Off", "On" }, ScreenShake ? 1 : 0, i => ScreenShake = i == 1);
        UIKit.MakeChoice(col, "Baby Mode", new[] { "Off", "On" }, BabyMode ? 1 : 0, i => BabyMode = i == 1);   // unlocks F + Tab

        Button back = UIKit.MakeButton(panel, "Back", onBack, 320, 70);
        UIKit.Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(320, 70));

        firstSelectable = volume;
        return panel;
    }
}