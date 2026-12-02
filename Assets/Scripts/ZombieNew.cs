using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ZombieCar : MonoBehaviour
{
    public static event Action<ZombieCar> Killed;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [Tooltip("Animator float parameter, 0 = idle, 1 = full walk")]
    public string moveSpeedParam = "MoveSpeed";
    private readonly float animInterpolation = 10f;

    [Header("Hit")]
    [Tooltip("Hits slower than this just nudge the zombie and don't destroy it")]
    public float minHitSpeedKmh = 8f;
    public float destroyDelay = 1f;
    [Tooltip("Knockback speed = car impact speed * this")]
    public float knockbackMultiplier = 0.8f;
    public float minKnockbackSpeed = 4f;
    public float flingUp = 4f;
    [Tooltip("How much speed the car loses on a hit")]
    public float carSlowOnHit = 0.15f;
    public Color hitFlashColor = new Color(1f, 0.25f, 0.2f);

    [Header("Chasing")]
    [Tooltip("Slow zombie walk speed")]
    public float moveSpeed = 1.4f;
    public float speedVariation = 0.3f;
    [Tooltip("Degrees per second")]
    public float turnSpeed = 200f;
    public float separationRadius = 1.4f;
    public float carHalfWidth = 1.0f;
    public float carHalfLength = 2.2f;

    [Header("Attacking the car")]
    public float attackDamage = 6f;
    public float attackInterval = 1f;
    public float attackReach = 0.9f;
    public float maxCarSpeedToAttackKmh = 12f;

    [Header("Ground")]
    [Tooltip("Tick if the model's pivot is at its feet (most character models). Untick if the pivot is at the center.")]
    public bool pivotAtFeet = true;
    public string groundTag = "Ground";

    public bool IsDead { get; private set; }

    private static readonly List<ZombieCar> alive = new List<ZombieCar>();
    private static readonly RaycastHit[] hits = new RaycastHit[8];

    private Rigidbody rb;
    private Collider col;
    private Renderer[] renderers;
    private Renderer mainRenderer;
    private Color baseColor;
    private bool hasColor;

    private CarController carCtrl;
    private Rigidbody carRb;
    private Transform car;
    private Collider[] carColliders;

    private float groundOffset;
    private float mySpeed;
    private float currentAnimSpeed;
    private float flashTimer, hitCooldown, attackTimer;

    private void Awake()
    {
        col = GetComponent<Collider>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (animator == null) animator = GetComponentInChildren<Animator>();

        renderers = GetComponentsInChildren<Renderer>();
        mainRenderer = renderers.Length > 0 ? renderers[0] : null;
        if (mainRenderer != null)
        {
            Material m = mainRenderer.material;
            if (m.HasProperty("_BaseColor")) { baseColor = m.GetColor("_BaseColor"); hasColor = true; }
            else if (m.HasProperty("_Color")) { baseColor = m.color; hasColor = true; }
        }

        groundOffset = pivotAtFeet ? 0f : col.bounds.extents.y;
        mySpeed = moveSpeed + UnityEngine.Random.Range(-speedVariation, speedVariation);
    }

    private void OnEnable() { if (!alive.Contains(this)) alive.Add(this); }
    private void OnDisable() { alive.Remove(this); }

    private void Start()
    {
        carCtrl = FindFirstObjectByType<CarController>();
        if (carCtrl != null)
        {
            car = carCtrl.transform;
            carRb = carCtrl.GetComponent<Rigidbody>();
            carColliders = carCtrl.GetComponentsInChildren<Collider>();
        }
    }

    private void Update()
    {
        if (hitCooldown > 0f) hitCooldown -= Time.deltaTime;

        if (flashTimer > 0f && hasColor)
        {
            flashTimer -= Time.deltaTime;
            SetColor(Color.Lerp(baseColor, hitFlashColor, Mathf.Clamp01(flashTimer / 0.25f)));
        }
    }

    private void FixedUpdate()
    {
        if (IsDead || car == null) return;

        float dt = Time.fixedDeltaTime;
        Vector3 pos = rb.position;
        float distToCar = Flat(car.position - pos).magnitude;

        // Far away: head for the car (a bit ahead of it). Close: go to a spot on its side or back.
        Vector3 target;
        bool atAttackSpot = false;
        if (distToCar > 8f)
        {
            target = car.position + Flat(carCtrl.Velocity) * 0.6f;
        }
        else
        {
            target = AttackSpot(pos);
            atAttackSpot = Flat(target - pos).magnitude < attackReach;
        }

        Vector3 toTarget = Flat(target - pos);
        Vector3 desired = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.zero;

        // Spread out from other zombies
        Vector3 push = Vector3.zero;
        foreach (ZombieCar other in alive)
        {
            if (other == this || other.IsDead) continue;
            Vector3 away = Flat(pos - other.rb.position);
            float d = away.magnitude;
            if (d > 0.001f && d < separationRadius) push += away / d * (1f - d / separationRadius);
        }
        desired = Flat(desired + push * 1.5f);

        float targetAnimSpeed = 0f;

        if (!atAttackSpot && desired.sqrMagnitude > 0.0001f)
        {
            Vector3 dir = AvoidWalls(pos, desired.normalized);
            pos += dir * mySpeed * dt;

            Quaternion next = Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * dt);
            rb.MoveRotation(next);

            targetAnimSpeed = 1f; // moving at its own full speed
        }
        else
        {
            // At the car: face it and attack
            Vector3 face = Flat(car.position - pos);
            if (face.sqrMagnitude > 0.001f)
            {
                Quaternion next = Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), turnSpeed * dt);
                rb.MoveRotation(next);
            }
            TryAttack(dt);
        }

        pos.y = GroundHeight(pos);
        rb.MovePosition(pos);

        currentAnimSpeed = Mathf.Lerp(currentAnimSpeed, targetAnimSpeed, dt * animInterpolation);
        if (animator != null) animator.SetFloat(moveSpeedParam, currentAnimSpeed);
    }

    private Vector3 AttackSpot(Vector3 pos)
    {
        Vector3 local = car.InverseTransformPoint(pos);
        Vector3 spotLocal;
        if (local.z < -carHalfLength)
        {
            spotLocal = new Vector3(Mathf.Clamp(local.x, -carHalfWidth, carHalfWidth), 0f, -(carHalfLength + 0.6f));
        }
        else
        {
            float side = local.x >= 0f ? 1f : -1f;
            spotLocal = new Vector3(side * (carHalfWidth + 0.6f), 0f, Mathf.Clamp(local.z, -carHalfLength + 0.3f, carHalfLength * 0.3f));
        }
        return car.TransformPoint(spotLocal);
    }

    private void TryAttack(float dt)
    {
        if (carCtrl.IsWrecked) return;
        if (carCtrl.SpeedKmh > maxCarSpeedToAttackKmh) { attackTimer = attackInterval * 0.5f; return; }

        attackTimer -= dt;
        if (attackTimer > 0f) return;
        attackTimer = attackInterval;

        carCtrl.TakeDamage(attackDamage);
        CameraFollow.Shake(0.06f, 0.12f);
    }

    private Vector3 AvoidWalls(Vector3 pos, Vector3 dir)
    {
        float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
        Vector3 eye = pos + Vector3.up * 0.4f;
        foreach (float a in angles)
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * dir;
            if (!Blocked(eye, d)) return d;
        }
        return dir;
    }

    private bool Blocked(Vector3 from, Vector3 dir)
    {
        int n = Physics.RaycastNonAlloc(from, dir, hits, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c == col || IsCar(c) || c.CompareTag(groundTag)) continue;
            return true;
        }
        return false;
    }

    private float GroundHeight(Vector3 pos)
    {
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 1.2f, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = pos.y;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider == col || IsCar(hits[i].collider)) continue;
            if (hits[i].distance < best) { best = hits[i].distance; y = hits[i].point.y + groundOffset; }
        }
        return y;
    }

    private bool IsCar(Collider c) => carRb != null && c.attachedRigidbody == carRb;
    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // Getting hit
    private void OnTriggerEnter(Collider other)
    {
        if (IsDead || hitCooldown > 0f) return;

        Rigidbody hitRb = other.attachedRigidbody;
        if (hitRb == null) return;
        CarController hitCar = hitRb.GetComponent<CarController>();
        if (hitCar == null) return;

        hitCooldown = 0.4f; // the car has several colliders, only count one hit

        Vector3 carVel = hitRb.linearVelocity;
        Vector3 toZombie = Flat(transform.position - hitRb.position);
        if (toZombie.sqrMagnitude < 0.0001f) toZombie = hitRb.transform.forward;
        toZombie.Normalize();

        float impactKmh = Mathf.Max(0f, Vector3.Dot(carVel, toZombie)) * 3.6f;
        if (impactKmh < minHitSpeedKmh) return; // too slow, just a bump

        GetHit(toZombie, impactKmh);
        hitCar.LoseSpeed(carSlowOnHit);
        CameraFollow.Shake(Mathf.Clamp(impactKmh / 150f, 0.1f, 0.4f), 0.25f);
    }

    private void GetHit(Vector3 hitDir, float impactKmh)
    {
        IsDead = true;
        flashTimer = 0.25f;
        alive.Remove(this);

        if (animator != null) animator.SetFloat(moveSpeedParam, 0f);

        // Switch from kinematic walker to physics body and knock it back
        col.isTrigger = false;
        SetIgnoreCar(true);
        rb.isKinematic = false;
        rb.mass = 60f;

        float knockSpeed = Mathf.Max(minKnockbackSpeed, impactKmh / 3.6f * knockbackMultiplier);
        rb.linearVelocity = hitDir * knockSpeed + Vector3.up * (flingUp + impactKmh * 0.03f);
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;

        Killed?.Invoke(this);
        Destroy(gameObject, destroyDelay);
    }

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