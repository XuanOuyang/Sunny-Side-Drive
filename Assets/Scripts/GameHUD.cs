using UnityEngine;

//  - Health and fuel bars at the bottom center
//  - Speed in the bottom right
//  - Kills this run + best run in the top left
//  - Red flash when a zombie hits the car
//  - "DRIFT", "OUT OF FUEL" and "WRECKED" messages (Enter restarts the run)
public class GameHUD : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private SaveManager saveManager;
    [SerializeField] private bool hideCarDebugText = true;

    private Color dark = new Color(0.11f, 0.10f, 0.09f, 0.75f);
    private Color healthColor = new Color(0.85f, 0.25f, 0.2f);
    private Color fuelColor = new Color(0.95f, 0.65f, 0.15f);
    private Color emptyColor = new Color(0.3f, 0.28f, 0.25f, 0.9f);
    private Color driftColor = new Color(0.48f, 0.78f, 0.3f);

    private GUIStyle label, bigNumber, smallLabel, centerMsg, centerHint;

    private void Start()
    {
        if (car == null) car = FindFirstObjectByType<CarController>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (car != null && hideCarDebugText) car.showDebugHUD = false;
    }

    private void Update()
    {
        if (car == null || saveManager == null) return;
        // Enter restarts the run once you're wrecked or out of fuel
        if ((car.IsWrecked || car.OutOfFuel) && EnterPressed())
            saveManager.RestartRun();
    }

    private static bool EnterPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    private void MakeStyles(float s)
    {
        label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * s), fontStyle = FontStyle.Bold };
        label.normal.textColor = Color.white;
        smallLabel = new GUIStyle(label) { fontSize = Mathf.RoundToInt(18 * s) };
        bigNumber = new GUIStyle(label) { fontSize = Mathf.RoundToInt(64 * s), alignment = TextAnchor.LowerRight };
        centerMsg = new GUIStyle(label) { fontSize = Mathf.RoundToInt(52 * s), alignment = TextAnchor.MiddleCenter };
        centerHint = new GUIStyle(smallLabel) { fontSize = Mathf.RoundToInt(22 * s), alignment = TextAnchor.MiddleCenter };
    }

    private void OnGUI()
    {
        if (car == null) return;

        float s = Screen.height / 1080f;   // scale everything with screen size
        MakeStyles(s);

        // Red flash when hit 
        float sinceHit = Time.time - car.LastDamageTime;
        if (sinceHit < 0.35f)
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.8f, 0.05f, 0.05f, 0.25f * (1f - sinceHit / 0.35f)));

        // Health + fuel (bottom center)
        float barW = 420 * s, barH = 22 * s, pad = 16 * s;
        float panelW = barW + pad * 2;
        float panelH = (barH + 30 * s) * 2 + pad * 2;
        float px = (Screen.width - panelW) / 2f;
        float py = Screen.height - panelH - 24 * s;
        DrawRect(new Rect(px, py, panelW, panelH), dark);

        float y = py + pad;
        bool lowHealth = car.currentHealth / car.maxHealth < 0.25f && !car.IsWrecked;
        DrawBar(px + pad, y, barW, barH, "HEALTH", car.currentHealth, car.maxHealth, healthColor, lowHealth);
        y += barH + 30 * s;
        bool lowFuel = car.currentFuel / car.maxFuel < 0.2f && !car.OutOfFuel;
        DrawBar(px + pad, y, barW, barH, "FUEL", car.currentFuel, car.maxFuel, fuelColor, lowFuel);

        // Speed (bottom right)
        float spW = 260 * s;
        GUI.Label(new Rect(Screen.width - spW - 32 * s, Screen.height - 110 * s, spW, 80 * s), car.SpeedKmh.ToString("0"), bigNumber);
        GUIStyle unit = new GUIStyle(smallLabel) { alignment = TextAnchor.UpperRight };
        GUI.Label(new Rect(Screen.width - spW - 32 * s, Screen.height - 34 * s, spW, 30 * s), "km/h", unit);

        // Kills (top left) 
        if (saveManager != null)
        {
            DrawRect(new Rect(20 * s, 20 * s, 300 * s, 50 * s), dark);
            GUI.Label(new Rect(36 * s, 28 * s, 290 * s, 40 * s),
                      "KILLS  " + saveManager.RunKills + "     BEST  " + saveManager.BestRunKills, label);
        }

        // Messages (center)
        if (car.IsWrecked)
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.45f));
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 70 * s), "WRECKED", centerMsg);
            string score = saveManager != null ? "Kills this run: " + saveManager.RunKills + "   Best: " + saveManager.BestRunKills : "";
            GUI.Label(new Rect(0, Screen.height * 0.3f + 70 * s, Screen.width, 34 * s), score, centerHint);
            GUI.Label(new Rect(0, Screen.height * 0.3f + 110 * s, Screen.width, 34 * s), "Press Enter to try again", centerHint);
        }
        else if (car.OutOfFuel)
        {
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 70 * s), "OUT OF FUEL", centerMsg);
            GUI.Label(new Rect(0, Screen.height * 0.3f + 70 * s, Screen.width, 34 * s),
                      "Roll into a gas can, or press Enter to start over", centerHint);
        }
        else if (car.IsDrifting)
        {
            GUIStyle drift = new GUIStyle(centerMsg);
            drift.normal.textColor = driftColor;
            GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 70 * s), "DRIFT!", drift);
        }
    }

    private void DrawBar(float x, float y, float w, float h, string name, float value, float max, Color fill, bool flash)
    {
        float pct = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        float labelH = 26 * (h / 22f);
        GUI.Label(new Rect(x, y, w, labelH), name + "  " + Mathf.CeilToInt(value), smallLabel);
        DrawRect(new Rect(x, y + labelH, w, h), emptyColor);

        Color c = fill;
        if (flash && Mathf.Repeat(Time.time, 0.6f) < 0.3f) c = Color.white;   // blink when low
        DrawRect(new Rect(x, y + labelH, w * pct, h), c);
    }

    private static void DrawRect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}