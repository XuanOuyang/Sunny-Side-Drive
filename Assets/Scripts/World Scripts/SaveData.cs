using System;
using UnityEngine;

// all of this gets written to the JSON save file.
[Serializable]
public class SaveData
{
    // Player (car) state
    public float health = 100f;
    public float fuel = 100f;
    public Vector3 position;        // where the car was when saved
    public float rotationY;         // which way the car was facing

    // Meta info
    public bool hasSavedPosition;   // false on a brand new save so the car doesn't teleport to (0,0,0)
    public int timesLoaded;         // how many times the game has started with this save
    public string lastSaved = "never";
}