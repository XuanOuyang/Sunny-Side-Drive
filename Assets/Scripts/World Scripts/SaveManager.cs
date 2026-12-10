using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Saves and loads the game to a local JSON file (press Tab in game to show the save panel):
//   - the car (SANITY, fuel, position, facing direction)
//   - kills: this run, best run (high score) and all-time
public class SaveManager : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private string fileName = "sunnyside_save.json";
    [SerializeField] private bool showDebugPanel = true;
    [SerializeField] private bool autoSaveOnZombieKill = true;

    private SaveData data = new SaveData();
    private bool resetting;
    private bool panelVisible;   // hidden by default, Tab shows it

    public string SavePath => Path.Combine(Application.persistentDataPath, fileName);

    // Used by the HUD
    public int RunKills => data.runKills;
    public int BestRunKills => data.bestRunKills;
    public int TotalKills => data.zombiesKilled;

    private void OnEnable()
    {
        ZombieDummy.Killed += OnZombieKilled;
        ZombieBase.Died += OnSpecialZombieKilled;
        ZombieNew.Killed += OnNewZombieKilled;
    }

    private void OnDisable()
    {
        ZombieDummy.Killed -= OnZombieKilled;
        ZombieBase.Died -= OnSpecialZombieKilled;
        ZombieNew.Killed -= OnNewZombieKilled;
    }

    private void Start()
    {
        if (car == null) car = FindFirstObjectByType<CarController>();
        if (car == null)
        {
            Debug.LogWarning("[SaveManager] No CarController found in the scene.");
            return;
        }

        // Load the save as soon as the game starts
        if (File.Exists(SavePath))
        {
            Load();
            data.timesLoaded++;
            Save();
        }
        else
        {
            Debug.Log("[SaveManager] No save file yet, starting fresh.");
        }
    }

    private void Update()
    {
        if (TabPressed()) panelVisible = !panelVisible;
    }

    private void OnSpecialZombieKilled(ZombieBase z) => CountKill(z.gameObject);
    private void OnZombieKilled(ZombieDummy z) => CountKill(z.gameObject);
    private void OnNewZombieKilled(ZombieNew z) => CountKill(z.gameObject);

    private readonly Dictionary<GameObject, float> lastKillTime = new Dictionary<GameObject, float>();

    private void CountKill(GameObject zombie)
    {
        if (resetting) return;
        if (lastKillTime.TryGetValue(zombie, out float t) && Time.time - t < 1f) return;
        lastKillTime[zombie] = Time.time;

        data.zombiesKilled++;
        data.runKills++;
        if (data.runKills > data.bestRunKills) data.bestRunKills = data.runKills;
        if (autoSaveOnZombieKill) Save();
    }

    public void LosePoints(int amount)
    {
        if (resetting) return;
        data.runKills = Mathf.Max(0, data.runKills - amount);
        if (autoSaveOnZombieKill) Save();
    }

    // EXPORT: game state -> JSON file
    public void Save()
    {
        if (car == null || resetting) return;

        data.SANITY = car.currentSANITY;
        data.fuel = car.currentFuel;
        data.position = car.transform.position;
        data.rotationY = car.transform.eulerAngles.y;
        data.hasSavedPosition = true;
        data.lastSaved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(SavePath, json);
        Debug.Log("[SaveManager] Saved to " + SavePath + "\n" + json);
    }

    // IMPORT: JSON file -> game state
    public void Load()
    {
        if (car == null || !File.Exists(SavePath)) return;

        try
        {
            string json = File.ReadAllText(SavePath);
            data = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
        }
        catch (Exception e)
        {
            // If the file is broken, don't crash the game, just start over
            Debug.LogWarning("[SaveManager] Save file was unreadable, starting fresh. " + e.Message);
            data = new SaveData();
            return;
        }

        // Saved while wrecked or out of fuel? Start a fresh run instead of loading a dead car.
        if (data.SANITY <= 0f || data.fuel <= 0f)
        {
            StartFreshRunData();
            Debug.Log("[SaveManager] Last run had ended, starting a new run.");
        }

        car.SetSANITY(data.SANITY);
        car.SetFuel(data.fuel);

        // Car position. Skip it if the car was saved after falling off the map.
        if (data.hasSavedPosition && data.position.y > -20f)
        {
            Quaternion rot = Quaternion.Euler(0f, data.rotationY, 0f);   // always load upright
            Vector3 pos = data.position + Vector3.up * 0.3f;               // tiny lift so the wheels don't start inside the ground

            Rigidbody rb = car.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;     // the car uses real physics, so kill any leftover speed
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
            car.transform.SetPositionAndRotation(pos, rot);
        }

        Debug.Log("[SaveManager] Loaded from " + SavePath);
    }

    private void StartFreshRunData()
    {
        data.SANITY = car != null ? car.maxSANITY : 100f;
        data.fuel = car != null ? car.maxFuel : 100f;
        data.hasSavedPosition = false;
        data.runKills = 0;
    }

    // After getting wrecked: new run (full SANITY/fuel, back at the start), but keep kills and the high score.
    public void RestartRun()
    {
        StartFreshRunData();
        data.lastSaved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        ReloadScene();
    }

    // Full reset: deletes the save file (including high score) and reloads the scene.
    public void ResetSave()
    {
        data = new SaveData();
        if (File.Exists(SavePath)) File.Delete(SavePath);
        Debug.Log("[SaveManager] Save deleted, reloading scene.");
        ReloadScene();
    }

    private void ReloadScene()
    {
        resetting = true;   // stops auto save from writing over what we just did
        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        if (sceneIndex >= 0)
        {
            SceneManager.LoadScene(sceneIndex);
        }
        else
        {
            resetting = false;
            if (car != null) { car.SetSANITY(data.SANITY); car.SetFuel(data.fuel); }
            Debug.LogWarning("[SaveManager] The scene couldn't reload. " +
                             "Add GrayBox to File > Build Profiles > Scene List, or just stop and press Play again.");
        }
    }

    // auto saves when the game closes or when you stop play mode
    private void OnApplicationQuit()
    {
        Save();
    }

    private static bool TabPressed()
    {
        if (!GameSettings.BabyMode) return false;   // Tab save panel only in Baby Mode
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        return UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.tabKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Tab);
#endif
    }

    // on screen save panel, top right (Tab to show/hide)
    private void OnGUI()
    {
        if (!showDebugPanel || !panelVisible || car == null || !GameSettings.BabyMode) return;

        GUILayout.BeginArea(new Rect(Screen.width - 310, 160, 300, Screen.height - 170));   // below the zombie counter
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("SUNNY SIDE DRIVE - SAVE");
        GUILayout.Label("SANITY: " + car.currentSANITY.ToString("F0"));
        GUILayout.Label("Fuel: " + car.currentFuel.ToString("F0"));
        GUILayout.Label("Kills this run: " + data.runKills + "   Best: " + data.bestRunKills);
        GUILayout.Label("All-time kills: " + data.zombiesKilled);
        GUILayout.Label("Position: " + car.transform.position.ToString("F1"));
        GUILayout.Label("Times loaded: " + data.timesLoaded);
        GUILayout.Label("Last saved: " + data.lastSaved);

        // test buttons to prove saving actually works
        if (GUILayout.Button("-10 SANITY (test)")) car.SetSANITY(car.currentSANITY - 10f);
        if (GUILayout.Button("-10 Fuel (test)")) car.SetFuel(car.currentFuel - 10f);

        if (GUILayout.Button("Save")) Save();
        if (GUILayout.Button("Load")) Load();
        if (GUILayout.Button("Restart run")) RestartRun();
        if (GUILayout.Button("Reset everything")) ResetSave();

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }
}