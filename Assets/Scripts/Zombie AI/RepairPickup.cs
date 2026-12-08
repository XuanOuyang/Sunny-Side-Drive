using UnityEngine;

// A repair kit. Drive into it to get SANITY back. Works like FuelPickup.
[RequireComponent(typeof(Collider))]
public class RepairPickup : MonoBehaviour
{
    public float healAmount = 30f;
    [Tooltip("Seconds until it comes back. 0 = gone after pickup")]
    public float respawnSeconds = 0f;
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
        if (car == null || car.currentSANITY >= car.maxSANITY) return;   // full SANITY: leave it

        car.SetSANITY(car.currentSANITY + healAmount);
        Debug.Log("Picked up repair kit, SANITY now " + car.currentSANITY.ToString("0"));

        if (respawnSeconds > 0f) { respawnTimer = respawnSeconds; SetAvailable(false); }
        else Destroy(gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        OnTriggerEnter(other);   // keep checking while the car is inside
    }

    private void SetAvailable(bool value)
    {
        available = value;
        col.enabled = value;
        foreach (Renderer r in renderers) r.enabled = value;
    }
}