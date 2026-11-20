using System;
using System.Collections.Generic;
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

    // World state
    public int zombiesKilled;                                   // how many zombies have been run over
    public List<string> killedZombies = new List<string>();     // names of the dead zombies so they stay dead after loading

    // Meta info
    public bool hasSavedPosition;   // false on a brand new save so the car doesn't teleport to (0,0,0)
    public int timesLoaded;         // how many times the game has started with this save
    public string lastSaved = "never";
}