using System;
using System.Collections.Generic;
using UnityEngine;

/// Shared body for the higher-tier zombies (Stalker, Stumbler, Brute).
/// This class has NO behavior of its own. It only gives the three AI scripts common tools:
/// health, taking damage, dying + dropping loot, moving on the ground, hitting the car
[RequireComponent(typeof(Collider))]
public abstract class ZombieBase : MonoBehaviour, IDamageable
{
    public static event Action<ZombieBase> Died;

    [Header("Loot (optional: if empty, a simple colored box is spawned)")]
    public GameObject fuelDropPrefab;     // Gas Can prefab
    public GameObject repairDropPrefab;   // a Repair Kit prefab

    [Header("Animation (optional)")]
    [Tooltip("If set, the AI sets a 'Speed' float and fires triggers named after its states. Missing parameters are skipped.")]
    public Animator animator;

    [Header("Debug")]
    public bool logStateChanges = true;

    public bool IsDead { get; private set; }
    public float Health { get; protected set; }

    protected abstract float MaxHealth { get; }

    protected Rigidbody rb;
    protected Collider col;
    protected CarController car;
    protected Transform carTransform;
    protected Rigidbody carRb;
    protected Vector3 homePosition;

    private Collider[] carColliders;
    private float feetOffset;              // distance from the pivot down to the bottom of the collider
    private Renderer mainRenderer;
    private Color baseColor;
    private bool hasColor;
    private Color flashColor;
    private float flashTimer, flashDuration;
    private readonly HashSet<string> animParams = new HashSet<string>();
    private static readonly RaycastHit[] groundHits = new RaycastHit[8];

    // setup
    protected virtual void Awake()
    {
        Health = MaxHealth;
        col = GetComponent<Collider>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;   // moved by code while alive
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        homePosition = transform.position;
        feetOffset = transform.position.y - col.bounds.min.y;

        mainRenderer = GetComponentInChildren<Renderer>();
        if (mainRenderer != null)
        {
            Material m = mainRenderer.material;
            if (m.HasProperty("_BaseColor")) { baseColor = m.GetColor("_BaseColor"); hasColor = true; }
            else if (m.HasProperty("_Color")) { baseColor = m.color; hasColor = true; }
        }

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters) animParams.Add(p.name);
    }

    protected virtual void Start()
    {
        car = FindFirstObjectByType<CarController>();
        if (car != null)
        {
            carTransform = car.transform;
            carRb = car.GetComponent<Rigidbody>();
            carColliders = car.GetComponentsInChildren<Collider>();
        }
    }

    protected virtual void Update()
    {
        // Color flash fades back to normal
        if (flashTimer > 0f && hasColor)
        {
            flashTimer -= Time.deltaTime;
            SetColor(Color.Lerp(baseColor, flashColor, Mathf.Clamp01(flashTimer / flashDuration)));
        }
    }

    // damage + death
    public void TakeDamage(float amount, Vector3 hitVelocity)
    {
        if (IsDead) return;

        amount = ModifyIncomingDamage(amount);   // armor, weak spots, etc.
        Health -= amount;
        Flash(new Color(1f, 0.25f, 0.2f), 0.25f);
        if (logStateChanges) Debug.Log(name + " took " + amount.ToString("0") + " damage (" + Mathf.Max(0f, Health).ToString("0") + " HP left)");

        if (Health <= 0f) Die(hitVelocity);
        else OnHurt(hitVelocity);
    }

    protected virtual float ModifyIncomingDamage(float amount) => amount;

    // Called when hit but not killed.
    protected virtual void OnHurt(Vector3 hitVelocity) { }

    // Each zombie decides what it drops.
    protected abstract void DropLoot();

    // Called right when it dies, before the body flies (switch to the Dead state here).
    protected abstract void OnDeath();

    private void Die(Vector3 hitVelocity)
    {
        IsDead = true;
        OnDeath();
        SetAnimTrigger("Die");
        DropLoot();

        // Body goes flying, then disappears
        col.isTrigger = false;
        SetIgnoreCar(true);
        rb.isKinematic = false;
        rb.mass = 60f;
        rb.linearVelocity = hitVelocity * 1.1f + Vector3.up * 6f;
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
        Destroy(gameObject, 3f);

        Died?.Invoke(this);
    }

    // Spawns a pickup where the zombie died. fuel = gas can, otherwise repair kit.
    protected void SpawnDrop(bool fuel, Vector3 offset)
    {
        Vector3 pos = transform.position + offset;
        pos.y = GroundHeightAt(pos) + 0.6f;
        GameObject prefab = fuel ? fuelDropPrefab : repairDropPrefab;
        GameObject drop;

        if (prefab != null)
        {
            drop = Instantiate(prefab, pos, Quaternion.identity);
        }
        else
        {
            // No prefab set: make a simple box so the drop still works
            drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drop.name = fuel ? "Dropped Gas Can" : "Dropped Repair Kit";
            drop.transform.position = pos;
            drop.transform.localScale = fuel ? new Vector3(0.5f, 0.7f, 0.35f) : new Vector3(0.6f, 0.6f, 0.6f);
            drop.GetComponent<Renderer>().material.color = fuel ? new Color(0.95f, 0.45f, 0.1f) : new Color(0.2f, 0.8f, 0.3f);
            if (fuel) drop.AddComponent<FuelPickup>();
            else drop.AddComponent<RepairPickup>();
        }

        // Dropped pickups are one-time
        // and can't be grabbed for a moment, otherwise the car (which is right there) picks it up instantly
        FuelPickup fp = drop.GetComponent<FuelPickup>();
        if (fp != null) { fp.respawnSeconds = 0f; fp.pickupDelay = 1.2f; }
        RepairPickup rp = drop.GetComponent<RepairPickup>();
        if (rp != null) { rp.respawnSeconds = 0f; rp.pickupDelay = 1.2f; }

        Debug.Log(name + " dropped a " + (fuel ? "gas can" : "repair kit") + " at " + pos.ToString("F1"));
    }

    // Hearing other zombies
    // Called when a Stalker screams nearby.
    public virtual void HearAlert(Vector3 source) { }

    protected bool HasCar => carTransform != null;

    protected float DistanceToCar()
    {
        if (!HasCar) return float.MaxValue;
        return Flat(carTransform.position - transform.position).magnitude;
    }

    // Walks toward a point on the ground. Returns true once it's within stopDistance.
    protected bool MoveTo(Vector3 target, float speed, float stopDistance = 0.3f)
    {
        Vector3 pos = rb.position;
        Vector3 toTarget = Flat(target - pos);
        float dist = toTarget.magnitude;
        if (dist <= stopDistance)
        {
            SetAnimFloat("Speed", 0f);
            return true;
        }

        Vector3 dir = toTarget / dist;
        pos += dir * Mathf.Min(speed * Time.fixedDeltaTime, dist);
        pos.y = GroundHeightAt(pos) + feetOffset;
        rb.MovePosition(pos);
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(dir, Vector3.up), 8f * Time.fixedDeltaTime));
        SetAnimFloat("Speed", speed);
        return false;
    }

    // Moves in a fixed direction (used by the Brute's charge).
    protected void MoveInDirection(Vector3 dir, float speed)
    {
        Vector3 pos = rb.position + Flat(dir).normalized * speed * Time.fixedDeltaTime;
        pos.y = GroundHeightAt(pos) + feetOffset;
        rb.MovePosition(pos);
        SetAnimFloat("Speed", speed);
    }

    protected void StandStill()
    {
        SetAnimFloat("Speed", 0f);
    }

    protected void FaceCar(float turnSpeed = 8f)
    {
        if (!HasCar) return;
        Vector3 dir = Flat(carTransform.position - rb.position);
        if (dir.sqrMagnitude < 0.001f) return;
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), turnSpeed * Time.fixedDeltaTime));
    }

    // Damages the car, but only if it's going slow enough for the zombie to hang on.
    protected bool TryHitCar(float damage, float maxCarSpeedKmh)
    {
        if (car == null || car.IsWrecked || car.SpeedKmh > maxCarSpeedKmh) return false;
        car.TakeDamage(damage);
        CameraFollow.Shake(Mathf.Clamp(damage / 100f, 0.05f, 0.3f), 0.15f);
        SetAnimTrigger("Attack");
        return true;
    }

    protected Vector3 RandomPointNear(Vector3 center, float radius)
    {
        Vector2 r = UnityEngine.Random.insideUnitCircle * radius;
        return center + new Vector3(r.x, 0f, r.y);
    }

    // Height of the ground (or ramp) under a point. Ignores the car and itself.
    protected float GroundHeightAt(Vector3 pos)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(pos.x, pos.y + 1.5f, pos.z), Vector3.down, groundHits, 8f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = pos.y - feetOffset;
        for (int i = 0; i < n; i++)
        {
            Collider c = groundHits[i].collider;
            if (c == col || (carRb != null && c.attachedRigidbody == carRb)) continue;
            if (groundHits[i].distance < best) { best = groundHits[i].distance; y = groundHits[i].point.y; }
        }
        return y;
    }

    protected void Flash(Color color, float duration)
    {
        flashColor = color;
        flashDuration = Mathf.Max(0.01f, duration);
        flashTimer = flashDuration;
    }

    protected void SetAnimFloat(string param, float value)
    {
        if (animator != null && animParams.Contains(param)) animator.SetFloat(param, value);
    }

    protected void SetAnimTrigger(string param)
    {
        if (animator != null && animParams.Contains(param)) animator.SetTrigger(param);
    }

    protected void LogState(string from, string to)
    {
        if (logStateChanges) Debug.Log(name + ": " + from + " -> " + to);
    }

    protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void SetIgnoreCar(bool ignore)
    {
        if (carColliders == null) return;
        foreach (Collider c in carColliders)
            if (c != null) Physics.IgnoreCollision(col, c, ignore);
    }

    private void SetColor(Color c)
    {
        if (mainRenderer == null) return;
        Material m = mainRenderer.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else m.color = c;
    }
}