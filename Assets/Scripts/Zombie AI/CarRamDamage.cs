using System.Collections.Generic;
using UnityEngine;

/// When the car's HITBOX touches anything that is IDamageable (the Stalker, Stumbler and Brute zombies),
/// it deals damage based on how fast the car is moving INTO it.
/// Only the collider assigned to "Hitbox" can deal damage. The rest of the car is harmless.
[RequireComponent(typeof(Rigidbody))]
public class CarRamDamage : MonoBehaviour
{
    [Header("Hitbox")]
    [Tooltip("The ONLY collider that can damage zombies. Put it on a CHILD object of the car (e.g. a trigger box at the front bumper).")]
    public Collider hitbox;

    [Header("Ram damage (car -> zombies)")]
    [Tooltip("3 = about 34 km/h one-shots a 100 HP zombie")]
    public float damagePerKmh = 3f;
    [Tooltip("Hits slower than this do no damage")]
    public float minDamageSpeedKmh = 8f;
    [Tooltip("Seconds before the same zombie can be hit again")]
    public float hitCooldown = 0.4f;

    [Header("How much speed the car loses")]
    public float slowOnKill = 0.08f;
    public float slowOnBump = 0.4f;

    [Header("Sound effects")]
    [Tooltip("Played when the hit does NOT kill. One is picked at random.")]
    public AudioClip[] hitSounds;
    [Tooltip("Played when the hit kills. Falls back to Hit Sounds if empty.")]
    public AudioClip[] killSounds;
    [Range(0f, 1f)] public float minVolume = 0.5f;
    [Range(0f, 1f)] public float maxVolume = 1f;
    [Tooltip("Impact speed (km/h) at which the sound reaches max volume")]
    public float maxVolumeSpeedKmh = 60f;
    [Tooltip("Random pitch range so repeated hits don't sound identical")]
    public Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    [Header("Visual effects")]
    [Tooltip("Prefab spawned on hit (particles, decal, etc.)")]
    public GameObject hitVfxPrefab;
    [Tooltip("Optional different prefab for kills. Falls back to Hit Vfx Prefab if empty.")]
    public GameObject killVfxPrefab;
    [Tooltip("Spawn position in the car's local space (x = right, y = up, z = forward)")]
    public Vector3 vfxLocalOffset = new Vector3(0f, 0.5f, 2f);
    [Tooltip("Seconds before the spawned effect is destroyed")]
    public float vfxLifetime = 2f;

    private Rigidbody rb;
    private CarController car;
    private AudioSource audioSource;
    private readonly Dictionary<IDamageable, float> lastHitTime = new Dictionary<IDamageable, float>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        car = GetComponent<CarController>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;

        SetupHitbox();
    }

    private void SetupHitbox()
    {
        if (hitbox == null)
        {
            Debug.LogError("CarRamDamage: no Hitbox assigned, the car won't damage anything.", this);
            return;
        }

        if (hitbox.gameObject == gameObject)
        {
            Debug.LogWarning("CarRamDamage: the Hitbox is on the same object as the Rigidbody, so every collider on this object would count. Move it to a child object.", this);
        }

        CarHitboxRelay relay = hitbox.GetComponent<CarHitboxRelay>();
        if (relay == null) relay = hitbox.gameObject.AddComponent<CarHitboxRelay>();
        relay.owner = this;
    }

    // Called only by the relay on the hitbox collider
    public void HandleHit(Collider other)
    {
        if (other == null) return;

        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null || target.IsDead) return;

        if (lastHitTime.TryGetValue(target, out float last) && Time.time - last < hitCooldown) return;
        lastHitTime[target] = Time.time;

        // Impact speed = how fast the car is moving toward the target
        Vector3 toTarget = other.transform.position - rb.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f) toTarget = transform.forward;
        toTarget.Normalize();
        float impactKmh = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, toTarget)) * 3.6f;
        if (impactKmh < minDamageSpeedKmh) return;

        target.TakeDamage(impactKmh * damagePerKmh, rb.linearVelocity);

        bool killed = target.IsDead;
        if (car != null) car.LoseSpeed(killed ? slowOnKill : slowOnBump);
        CameraFollow.Shake(killed ? Mathf.Clamp(impactKmh / 150f, 0.1f, 0.4f) : 0.12f, killed ? 0.25f : 0.15f);

        PlayHitSound(killed, impactKmh);
        SpawnHitVfx(killed);
    }

    private void PlayHitSound(bool killed, float impactKmh)
    {
        AudioClip[] pool = (killed && killSounds != null && killSounds.Length > 0) ? killSounds : hitSounds;
        if (pool == null || pool.Length == 0) return;

        AudioClip clip = pool[Random.Range(0, pool.Length)];
        if (clip == null) return;

        float t = Mathf.Clamp01(impactKmh / Mathf.Max(1f, maxVolumeSpeedKmh));
        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(clip, Mathf.Lerp(minVolume, maxVolume, t));
    }

    private void SpawnHitVfx(bool killed)
    {
        GameObject prefab = (killed && killVfxPrefab != null) ? killVfxPrefab : hitVfxPrefab;
        if (prefab == null) return;

        Vector3 pos = transform.TransformPoint(vfxLocalOffset);
        GameObject fx = Instantiate(prefab, pos, transform.rotation);
        Destroy(fx, vfxLifetime);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(vfxLocalOffset), 0.15f);
    }
#endif
}

/// Added automatically to the hitbox collider. Forwards its contacts to CarRamDamage.
public class CarHitboxRelay : MonoBehaviour
{
    [HideInInspector] public CarRamDamage owner;

    private void OnTriggerEnter(Collider other)
    {
        if (owner != null) owner.HandleHit(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (owner != null) owner.HandleHit(collision.collider);
    }
}