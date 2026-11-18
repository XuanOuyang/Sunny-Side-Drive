
using System;
using System.IO;
using UnityEngine;

// Saves and loads the car's state (health, fuel, position) to a local JSON file.

public class SaveManager : MonoBehaviour
{
    [SerializeField] private CarController car;
    [SerializeField] private string fileName = "sunnyside_save.json";
    [SerializeField] private bool showDebugPanel = true;

    private SaveData data = new SaveData();

    public string SavePath => Path.Combine(Application.persistentDataPath, fileName);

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

    // EXPORT: car state -> JSON file 
    public void Save()
    {
        if (car == null) return;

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

    // import: JSON file -> car state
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

        car.SetHealth(data.health);
        car.SetFuel(data.fuel);

        if (data.hasSavedPosition)
        {
            Quaternion rot = Quaternion.Euler(0f, data.rotationY, 0f);
            Rigidbody rb = car.GetComponent<Rigidbody>();
            rb.position = data.position;
            rb.rotation = rot;
            car.transform.SetPositionAndRotation(data.position, rot);
        }

        Debug.Log("[SaveManager] Loaded from " + SavePath);
    }

    public void ResetSave()
    {
        data = new SaveData();
        if (File.Exists(SavePath)) File.Delete(SavePath);
        if (car != null)
        {
            car.SetHealth(100f);
            car.SetFuel(100f);
        }
        Debug.Log("[SaveManager] Save deleted.");
    }

    // this auto saves when the game closes or when i stop play mode
    private void OnApplicationQuit()
    {
        Save();
    }

    // top left on screen panel
    private void OnGUI()
    {
        if (!showDebugPanel || car == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 300, Screen.height - 20));
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("SUNNY SIDE DRIVE - SAVE");
        GUILayout.Label("Health: " + car.currentHealth.ToString("F0"));
        GUILayout.Label("Fuel: " + car.currentFuel.ToString("F0"));
        GUILayout.Label("Position: " + car.transform.position.ToString("F1"));
        GUILayout.Label("Times loaded: " + data.timesLoaded);
        GUILayout.Label("Last saved: " + data.lastSaved);

        // these are test buttons to test that save acutally works
        if (GUILayout.Button("-10 Health (test)")) car.SetHealth(car.currentHealth - 10f);
        if (GUILayout.Button("-10 Fuel (test)")) car.SetFuel(car.currentFuel - 10f);

        if (GUILayout.Button("Save")) Save();
        if (GUILayout.Button("Load")) Load();
        if (GUILayout.Button("Reset save")) ResetSave();

        GUILayout.EndVertical();
        GUILayout.EndArea();
    }
}
