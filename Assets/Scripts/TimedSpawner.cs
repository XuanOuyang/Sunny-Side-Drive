using System.Collections.Generic;
using UnityEngine;

public class TimedSpawner : MonoBehaviour
{
    [Header("What to spawn")]
    public GameObject prefab;
    public int countPerSpawn = 1;

    [Header("Timing")]
    [Tooltip("Seconds before the first spawn")]
    public float startDelay = 5f;
    [Tooltip("Off = spawn once, then stop")]
    public bool repeat = true;
    [Tooltip("Seconds between spawns (when Repeat is on)")]
    public float interval = 10f;

    [Header("Limits (0 = unlimited)")]
    public int maxTotalSpawns = 0;
    [Tooltip("Won't spawn while this many of its spawned objects are still alive")]
    public int maxAlive = 10;

    [Header("Position")]
    [Tooltip("Random spread around the spawner, in metres")]
    public float spawnRadius = 3f;
    public bool snapToGround = true;
    public LayerMask groundLayers = ~0;
    [Tooltip("How far above the spawn point to start the ground check")]
    public float groundCheckHeight = 10f;
    public float heightOffset = 0f;
    public bool randomYRotation = true;

    private float timer;
    private int totalSpawned;
    private readonly List<GameObject> alive = new List<GameObject>();

    private void Start()
    {
        timer = startDelay;
    }

    private void Update()
    {
        if (prefab == null) return;
        if (maxTotalSpawns > 0 && totalSpawned >= maxTotalSpawns) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        alive.RemoveAll(g => g == null);

        // Too many alive: wait and re-check next frame
        if (maxAlive > 0 && alive.Count >= maxAlive) return;

        int count = countPerSpawn;
        if (maxAlive > 0) count = Mathf.Min(count, maxAlive - alive.Count);
        if (maxTotalSpawns > 0) count = Mathf.Min(count, maxTotalSpawns - totalSpawned);

        for (int i = 0; i < count; i++) Spawn();

        if (repeat) timer = interval;
        else enabled = false;
    }

    private void Spawn()
    {
        Vector2 offset = Random.insideUnitCircle * spawnRadius;
        Vector3 pos = transform.position + new Vector3(offset.x, 0f, offset.y);

        if (snapToGround)
        {
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * groundCheckHeight, Vector3.down, out hit, groundCheckHeight + 200f, groundLayers, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;
        }
        pos.y += heightOffset;

        Quaternion rot = randomYRotation ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) : transform.rotation;

        GameObject go = Instantiate(prefab, pos, rot);
        alive.Add(go);
        totalSpawned++;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}