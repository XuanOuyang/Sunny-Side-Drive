using System.Collections.Generic;
using UnityEngine;

/// When the car drives into anything that is IDamageable (the Stalker, Stumbler and Brute zombies),
/// it deals damage based on how fast the car is moving INTO it:
/// Head-on hits count fully, side scrapes barely count.
[RequireComponent(typeof(Rigidbody))]
public class CarRamDamage : MonoBehaviour
{
    [Header("Ram damage (car -> zombies)")]
    [Tooltip("3 = about 34 km/h one-shots a 100 HP zombie")]
    public float damagePerKmh = 3f;
    [Tooltip("Hits slower than this do no damage")]
    public float minDamageSpeedKmh = 8f;
    [Tooltip("Seconds before the same zombie can be hit again (the car has several colliders)")]
    public float hitCooldown = 0.4f;

    [Header("How much speed the car loses")]
    public float slowOnKill = 0.08f;
    public float slowOnBump = 0.4f;

    private Rigidbody rb;
    private CarController car;
    private readonly Dictionary<IDamageable, float> lastHitTime = new Dictionary<IDamageable, float>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        car = GetComponent<CarController>();
    }

    // Zombies use trigger colliders, but this also works if one is solid
    private void OnTriggerEnter(Collider other) => TryHit(other);
    private void OnCollisionEnter(Collision collision) => TryHit(collision.collider);

    private void TryHit(Collider other)
    {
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
    }
}
