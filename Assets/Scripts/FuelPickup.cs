using UnityEngine;

// A gas can. Drive into it to refuel.
// Put this on any object with a collider (a Cube works). It sets itself up as a trigger.
[RequireComponent(typeof(Collider))]
public class FuelPickup : MonoBehaviour
{
    public float fuelAmount = 35f;
    [Tooltip("Seconds until it comes back. 0 = never comes back")]
    public float respawnSeconds = 20f;
    [Tooltip("Seconds after spawning before it can be picked up (so a zombie's drop isn't grabbed instantly)")]
    public float pickupDelay = 0f;
    public float spinSpeed = 90f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;

    private Collider col;
    private Renderer[] renderers;
    private Vector3 startPos;
    private bool available = true;
    private float respawnTimer;
    private float spawnTime;

    private void Awake()
    {
        col = GetComponent<Collider>();
        col.isTrigger = true;
        renderers = GetComponentsInChildren<Renderer>();
        startPos = transform.position;
        spawnTime = Time.time;
    }

    private void Update()
    {
        // Spin and bob so it's easy to spot
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.position = startPos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);

        if (!available && respawnSeconds > 0f)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f) SetAvailable(true);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!available || other.attachedRigidbody == null) return;
        if (Time.time - spawnTime < pickupDelay) return;   // just dropped, wait a moment

        CarController car = other.attachedRigidbody.GetComponent<CarController>();
        if (car == null || car.currentFuel >= car.maxFuel) return;   // full tank: leave it for later

        car.AddFuel(fuelAmount);
        Debug.Log("Picked up fuel, now at " + car.currentFuel.ToString("0"));

        if (respawnSeconds > 0f)
        {
            respawnTimer = respawnSeconds;
            SetAvailable(false);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void SetAvailable(bool value)
    {
        available = value;
        col.enabled = value;
        foreach (Renderer r in renderers) r.enabled = value;
    }
}