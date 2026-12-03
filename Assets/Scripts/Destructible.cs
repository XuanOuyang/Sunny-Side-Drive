using UnityEngine;

public class Destructible : MonoBehaviour
{
    [Header("Breaking")]
    [Tooltip("The car must hit it at least this fast (km/h) to break it. Slower = just a bump.")]
    public float minBreakSpeedKmh = 3f;
    [Tooltip("What gets destroyed. Leave empty to destroy this object. Use this if the script is on a child collider of a bigger fence/lamppost.")]
    public GameObject destroyTarget;

    [Header("Effects")]
    [Tooltip("Particles, dust, sparks etc. spawned at the point of impact")]
    public GameObject breakEffectPrefab;
    public float effectLifetime = 3f;
    [Tooltip("Optional broken version (splintered fence, bent pole, debris pieces). Spawned where the original stood.")]
    public GameObject brokenPrefab;
    [Tooltip("Pushes any Rigidbodies in the broken prefab away from the impact")]
    public float debrisForce = 4f;
    public float brokenLifetime = 8f;

    [Header("Sound")]
    public AudioClip breakSound;
    [Range(0f, 1f)] public float soundVolume = 0.5f;

    [Header("Car reaction")]
    [Tooltip("Fraction of the car's speed lost when it smashes this (0 = none, 1 = stops it)")]
    [Range(0f, 1f)] public float slowCar = 0.1f;
    [Tooltip("How much of its pre-impact speed the car keeps when it smashes this (1 = plough straight through)")]
    [Range(0f, 5f)] public float keepMomentum = 0.85f;
    public bool shakeCamera = true;

    private bool broken;

    private void OnCollisionEnter(Collision collision)
    {
        if (broken) return;

        Rigidbody body = collision.rigidbody;
        if (body == null) return;
        CarController car = body.GetComponent<CarController>();
        if (car == null) return;   // only the car breaks it

        float impactKmh = collision.relativeVelocity.magnitude * 3.6f;
        if (impactKmh < minBreakSpeedKmh) return;

        broken = true;
        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;

        if (breakEffectPrefab != null)
        {
            GameObject fx = Instantiate(breakEffectPrefab, point, Quaternion.identity);
            if (effectLifetime > 0f) Destroy(fx, effectLifetime);
        }

        GameObject target = destroyTarget != null ? destroyTarget : gameObject;

        if (brokenPrefab != null)
        {
            GameObject debris = Instantiate(brokenPrefab, target.transform.position, target.transform.rotation);
            foreach (Rigidbody r in debris.GetComponentsInChildren<Rigidbody>())
                r.AddExplosionForce(debrisForce * Mathf.Max(1f, impactKmh / 30f), point, 4f, 0.5f, ForceMode.Impulse);
            if (brokenLifetime > 0f) Destroy(debris, brokenLifetime);
        }

        if (breakSound != null)
            AudioSource.PlayClipAtPoint(breakSound, point, soundVolume);

        // Turn off the colliders now so the car can't keep colliding with it before it is destroyed
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
            c.enabled = false;

        car.KeepMomentum(keepMomentum);
        if (slowCar > 0f) car.LoseSpeed(slowCar);
        if (shakeCamera) CameraFollow.Shake(Mathf.Clamp(impactKmh / 200f, 0.08f, 0.3f), 0.2f);

        Destroy(target);
            }
}