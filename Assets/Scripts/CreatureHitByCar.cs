using UnityEngine;

// Put this on the horse, next to CreatureMover / CreatureFleeCar.
[RequireComponent(typeof(CharacterController))]
public class CreatureHitByCar : MonoBehaviour
{
    [Header("Hit detection")]
    [Tooltip("Car must be going at least this fast to count as a hit")]
    public float minHitSpeedKmh = 5f;
    [Tooltip("How close (metres) the car has to be to the horse's CharacterController")]
    public float hitMargin = 0.2f;
    public float hitCooldown = 2f;

    [Header("Penalty")]
    public float sanityDamage = 15f;
    public int pointsLost = 5;

    [Header("Effects")]
    public GameObject hitPrefab;
    public float spawnHeight = 1f;
    [Tooltip("Seconds before the spawned prefab is removed. 0 = keep it")]
    public float prefabLifetime = 5f;
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitVolume = 1f;

    private CharacterController body;
    private CarController car;
    private Rigidbody carRb;
    private SaveManager saveManager;
    private readonly Collider[] overlaps = new Collider[32];
    private float nextHitTime;
    private float lastCarSpeedKmh;

    private void Start()
    {
        body = GetComponent<CharacterController>();
        car = FindFirstObjectByType<CarController>();
        if (car != null) carRb = car.GetComponent<Rigidbody>();
        saveManager = FindFirstObjectByType<SaveManager>();
    }

    private void FixedUpdate()
    {
        if (carRb == null) return;

        // Also remember last step's speed, because the impact itself slows the car
        float currentKmh = carRb.linearVelocity.magnitude * 3.6f;
        float impactKmh = Mathf.Max(currentKmh, lastCarSpeedKmh);
        lastCarSpeedKmh = currentKmh;

        if (Time.time < nextHitTime || impactKmh < minHitSpeedKmh || car.IsWrecked) return;
        if (TouchingCar()) Hit();
    }

    private bool TouchingCar()
    {
        Bounds b = body.bounds;
        int n = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * hitMargin, overlaps,
                                           Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (overlaps[i].attachedRigidbody == carRb) return true;
        return false;
    }

    private void Hit()
    {
        nextHitTime = Time.time + hitCooldown;

        // points first, so a fatal hit already counts the lower score
        if (saveManager != null) saveManager.LosePoints(pointsLost);
        car.TakeDamage(sanityDamage);

        if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, transform.position, hitVolume);

        if (hitPrefab != null)
        {
            GameObject fx = Instantiate(hitPrefab, transform.position + Vector3.up * spawnHeight, Quaternion.identity);
            if (prefabLifetime > 0f) Destroy(fx, prefabLifetime);
        }
        Destroy(gameObject);   // remove the horse
    }
}