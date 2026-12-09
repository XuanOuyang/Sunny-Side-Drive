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

    [Header("Player distance")]
    [Tooltip("Won't spawn while the player is closer than this (metres) to the spawner. 0 = always spawn")]
    public float minPlayerDistance = 25f;
    [Tooltip("The player. Left empty, it finds the car automatically")]
    public Transform player;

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
        if (player == null)
        {
            CarController car = FindFirstObjectByType<CarController>();
            if (car != null) player = car.transform;
        }
    }

    private bool PlayerTooClose()
    {
        if (player == null || minPlayerDistance <= 0f) return false;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude < minPlayerDistance * minPlayerDistance;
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

        // Player is right next to the spawner: wait until they drive away (so zombies don't pop in on screen)
        if (PlayerTooClose()) return;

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
        if (minPlayerDistance > 0f)
        {
            Gizmos.color = Color.red;   // no-spawn zone around the spawner
            Gizmos.DrawWireSphere(transform.position, minPlayerDistance);
        }
    }
}