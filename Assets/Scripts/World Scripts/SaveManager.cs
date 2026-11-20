using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Saves and loads the game to a local JSON file:
//   - the car (health, fuel, position, facing direction)
//   - which zombies have been killed, so they stay dead when you load
public class SaveManager : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private string fileName = "sunnyside_save.json";
    [SerializeField] private bool showDebugPanel = true;
    [SerializeField] private bool autoSaveOnZombieKill = true;

    private SaveData data = new SaveData();
    private bool resetting;

    // Every zombie in the scene, remembered by name.
    // When one gets destroyed (run over), its entry turns null, which is how we know it died.
    private readonly Dictionary<string, ZombieDummy> zombies = new Dictionary<string, ZombieDummy>();

    public string SavePath => Path.Combine(Application.persistentDataPath, fileName);

    private void Start()
    {
        if (car == null) car = FindFirstObjectByType<CarController>();
        if (car == null)
        {
            Debug.LogWarning("[SaveManager] No CarController found in the scene.");
            return;
        }

        // Remember every zombie by name (names need to be unique, like "Zombie (1)", "Zombie (2)"...)
        foreach (ZombieDummy z in FindObjectsByType<ZombieDummy>(FindObjectsSortMode.None))
        {
            if (zombies.ContainsKey(z.name))
                Debug.LogWarning("[SaveManager] Two zombies are both named '" + z.name + "'. Rename one so saving works right.");
            else
                zombies.Add(z.name, z);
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
        if (resetting) return;

        // Check if any zombie died since last frame
        if (CheckForDeadZombies() && autoSaveOnZombieKill)
            Save();
    }

    // Adds any newly destroyed zombies to the save data. Returns true if something new died.
    private bool CheckForDeadZombies()
    {
        bool somethingDied = false;
        foreach (var pair in zombies)
        {
            // Unity treats destroyed objects as null
            if (pair.Value == null && !data.killedZombies.Contains(pair.Key))
            {
                data.killedZombies.Add(pair.Key);
                data.zombiesKilled = data.killedZombies.Count;
                somethingDied = true;
            }
        }
        return somethingDied;
    }

    // EXPORT: game state -> JSON file
    public void Save()
    {
        if (car == null || resetting) return;

        CheckForDeadZombies();

        data.health = car.currentHealth;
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
        if (data.killedZombies == null) data.killedZombies = new List<string>();

        // Car stats
        car.SetHealth(data.health);
        car.SetFuel(data.fuel);

        // Car position. Skip it if the car was saved after falling off the map.
        if (data.hasSavedPosition && data.position.y > -20f)
        {
            Quaternion rot = Quaternion.Euler(0f, data.rotationY, 0f);   // always load upright
            Vector3 pos = data.position + Vector3.up * 0.3f;               // tiny lift so the wheels don't start inside the ground

            Rigidbody rb = car.GetComponent<Rigidbody>();
            rb.linearVelocity = Vector3.zero;     // the new car uses real physics, so kill any leftover speed
            rb.angularVelocity = Vector3.zero;
            rb.position = pos;
            rb.rotation = rot;
            car.transform.SetPositionAndRotation(pos, rot);
        }

        // Zombies that were already killed get removed again
        foreach (string zombieName in data.killedZombies)
        {
            if (zombies.TryGetValue(zombieName, out ZombieDummy z) && z != null)
                Destroy(z.gameObject);
        }
        data.zombiesKilled = data.killedZombies.Count;

        Debug.Log("[SaveManager] Loaded from " + SavePath);
    }

    // Full reset: deletes the save file and reloads the scene,
    // so the car goes back to the start and every zombie comes back.
    public void ResetSave()
    {
        resetting = true;   // stops Update/auto save from writing a new file before the reload
        data = new SaveData();
        if (File.Exists(SavePath)) File.Delete(SavePath);
        Debug.Log("[SaveManager] Save deleted, reloading scene.");

        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        if (sceneIndex >= 0)
        {
            SceneManager.LoadScene(sceneIndex);
        }
        else
        {
            // Scene isn't in the build list, so Unity won't reload it
            resetting = false;
            Debug.LogWarning("[SaveManager] Save was deleted, but the scene couldn't reload. " +
                             "Add GrayBox to File > Build Profiles > Scene List, or just stop and press Play again.");
        }
    }

    // auto saves when the game closes or when you stop play mode
    private void OnApplicationQuit()
    {
        Save();
    }

    // on screen panel, top RIGHT (the car's speed readout is in the top left)
    private void OnGUI()
    {
        if (!showDebugPanel || car == null) return;

        GUILayout.BeginArea(new Rect(Screen.width - 310, 10, 300, Screen.height - 20));
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("SUNNY SIDE DRIVE - SAVE");
        GUILayout.Label("Health: " + car.currentHealth.ToString("F0"));
        GUILayout.Label("Fuel: " + car.currentFuel.ToString("F0"));
        GUILayout.Label("Zombies killed: " + data.zombiesKilled + " / " + zombies.Count);
        GUILayout.Label("Position: " + car.transform.position.ToString("F1"));
        GUILayout.Label("Times loaded: " + data.timesLoaded);
        GUILayout.Label("Last saved: " + data.lastSaved);

        // test buttons to prove saving actually works
        if (GUILayout.Button("-10 Health (test)")) car.SetHealth(car.currentHealth - 10f);
        if (GUILayout.Button("-10 Fuel (test)")) car.SetFuel(car.currentFuel - 10f);

        if (GUILayout.Button("Save")) Save();
        if (GUILayout.Button("Load")) Load();
        if (GUILayout.Button("Reset everything")) ResetSave();

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }
}