using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ZombieDummy : MonoBehaviour
{
    public static event Action<ZombieDummy> Killed;

    [Header("Health / Damage taken")]
    public float maxHealth = 100f;
    [Tooltip("Damage per km/h of impact speed. 3 = one-hit kill at about 34 km/h")]
    public float damagePerKmh = 3f;
    [Tooltip("Hits slower than this do no damage (just a bump)")]
    public float minDamageSpeedKmh = 8f;

    [Header("Chasing")]
    [Tooltip("Inside this range they move at full speed, outside it they shuffle at half speed")]
    public float detectRange = 40f;
    public float moveSpeed = 2.6f;
    [Tooltip("Each zombie gets a random speed of moveSpeed +/- this")]
    public float speedVariation = 0.6f;
    public float turnSpeed = 6f;
    public float separationRadius = 1.4f;
    [Tooltip("Rough size of the car, used to find its sides and back")]
    public float carHalfWidth = 1.0f;
    public float carHalfLength = 2.2f;

    [Header("Attacking the car")]
    public float attackDamage = 6f;
    public float attackInterval = 1f;
    [Tooltip("How close to its spot next to the car it has to be to attack")]
    public float attackReach = 0.9f;
    [Tooltip("If the car is faster than this, zombies can't hold on to attack")]
    public float maxCarSpeedToAttackKmh = 12f;

    [Header("Hit Feedback")]
    public float stunTime = 0.8f;
    public float flingUp = 5f;
    [Tooltip("How much speed the car loses: on a kill / when the zombie survives")]
    public float carSlowOnKill = 0.08f;
    public float carSlowOnBump = 0.4f;
    public Color hitFlashColor = new Color(1f, 0.25f, 0.2f);

    [Header("Respawn")]
    public bool respawn = true;
    [Tooltip("Seconds the body flies around before disappearing")]
    public float hideAfterDeath = 3f;
    public float respawnDelayMin = 4f;
    public float respawnDelayMax = 8f;
    public float spawnDistanceMin = 25f;
    public float spawnDistanceMax = 40f;
    [Tooltip("Zombies only respawn on objects with this tag (your Temp Ground is tagged Ground)")]
    public string groundTag = "Ground";

    public bool IsDead { get; private set; }
    public float Health { get; private set; }

    private static readonly List<ZombieDummy> alive = new List<ZombieDummy>();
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

    private Vector3 startPos;
    private float halfHeight;
    private float mySpeed;
    private float flashTimer, stunTimer, hitCooldown, attackTimer;
    private float deadTimer, respawnTimer;
    private bool hidden;
    private Vector3 knockVelocity;

    //  setup
    private void Awake()
    {
        Health = maxHealth;
        col = GetComponent<Collider>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        renderers = GetComponentsInChildren<Renderer>();
        mainRenderer = renderers.Length > 0 ? renderers[0] : null;
        if (mainRenderer != null)
        {
            Material m = mainRenderer.material;
            if (m.HasProperty("_BaseColor")) { baseColor = m.GetColor("_BaseColor"); hasColor = true; }
            else if (m.HasProperty("_Color")) { baseColor = m.color; hasColor = true; }
        }

        startPos = transform.position;
        halfHeight = col.bounds.extents.y;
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

    // timers
    private void Update()
    {
        float dt = Time.deltaTime;
        if (hitCooldown > 0f) hitCooldown -= dt;

        if (flashTimer > 0f && hasColor)
        {
            flashTimer -= dt;
            SetColor(Color.Lerp(baseColor, hitFlashColor, Mathf.Clamp01(flashTimer / 0.25f)));
        }

        if (!IsDead) return;

        if (!hidden)
        {
            deadTimer -= dt;
            if (deadTimer <= 0f)
            {
                if (!respawn) { Destroy(gameObject); return; }
                Hide();
            }
        }
        else
        {
            respawnTimer -= dt;
            if (respawnTimer <= 0f) Respawn();
        }
    }

    // movement plus attacking
    private void FixedUpdate()
    {
        if (IsDead || car == null) return;
        float dt = Time.fixedDeltaTime;
        Vector3 pos = rb.position;

        // Knocked back and stunned
        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            knockVelocity = Vector3.Lerp(knockVelocity, Vector3.zero, 5f * dt);
            pos += knockVelocity * dt;
            pos.y = GroundHeight(pos);
            rb.MovePosition(pos);
            return;
        }

        float distToCar = Flat(car.position - pos).magnitude;

        // Where to go: far away = head for the car (aim a bit ahead of it), close = a spot on its side or back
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
        foreach (ZombieDummy other in alive)
        {
            if (other == this || other.IsDead) continue;
            Vector3 away = Flat(pos - other.rb.position);
            float d = away.magnitude;
            if (d > 0.001f && d < separationRadius) push += away / d * (1f - d / separationRadius);
        }
        desired = Flat(desired + push * 1.5f);

        if (!atAttackSpot && desired.sqrMagnitude > 0.0001f)
        {
            Vector3 dir = AvoidWalls(pos, desired.normalized);
            float speed = distToCar < detectRange ? mySpeed : mySpeed * 0.5f;
            pos += dir * speed * dt;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * dt));
        }
        else
        {
            // At the car: face it and attack
            Vector3 face = Flat(car.position - pos);
            if (face.sqrMagnitude > 0.001f)
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), turnSpeed * dt));
            TryAttack(dt);
        }

        pos.y = GroundHeight(pos);
        rb.MovePosition(pos);
    }

    // A spot next to the car's left/right side, or behind it. Zombies in front walk around to the side.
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

    // If something solid is right in front, try turning a bit left or right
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

    // Stand on whatever is under us (ground, ramps), but not on the car
    private float GroundHeight(Vector3 pos)
    {
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 1.2f, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, y = pos.y;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider == col || IsCar(hits[i].collider)) continue;
            if (hits[i].distance < best) { best = hits[i].distance; y = hits[i].point.y + halfHeight; }
        }
        return y;
    }

    private bool IsCar(Collider c) => carRb != null && c.attachedRigidbody == carRb;

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // getting hit
    private void OnTriggerEnter(Collider other)
    {
        // Unity still sends trigger events to disabled scripts. If this zombie uses ZombieNew instead
        // (ZombieDummy switched off on the prefab), ignore the hit so the kill isn't counted twice.
        if (!enabled) return;
        if (IsDead || hitCooldown > 0f) return;

        Rigidbody hitRb = other.attachedRigidbody;
        if (hitRb == null) return;
        CarController hitCar = hitRb.GetComponent<CarController>();
        if (hitCar == null) return;

        hitCooldown = 0.4f;   // the car has several colliders, only count one hit

        // Impact speed = how fast the car is moving TOWARD the zombie.
        Vector3 carVel = hitRb.linearVelocity;
        Vector3 toZombie = Flat(transform.position - hitRb.position);
        if (toZombie.sqrMagnitude < 0.0001f) toZombie = hitRb.transform.forward;
        toZombie.Normalize();
        float impactKmh = Mathf.Max(0f, Vector3.Dot(carVel, toZombie)) * 3.6f;

        if (impactKmh < minDamageSpeedKmh)
        {
            // Too slow to hurt it. If the car is actually moving, nudge it aside.
            if (carVel.magnitude > 1f) Knockback(toZombie * 2f);
            return;
        }

        float damage = impactKmh * damagePerKmh;
        Health -= damage;
        flashTimer = 0.25f;

        if (Health <= 0f)
        {
            Die(carVel, impactKmh);
            hitCar.LoseSpeed(carSlowOnKill);
            CameraFollow.Shake(Mathf.Clamp(impactKmh / 150f, 0.1f, 0.4f), 0.25f);
        }
        else
        {
            Knockback(toZombie * (impactKmh / 3.6f) * 0.6f);
            hitCar.LoseSpeed(carSlowOnBump);
            CameraFollow.Shake(0.12f, 0.15f);
        }
    }

    private void Knockback(Vector3 velocity)
    {
        knockVelocity = velocity;
        stunTimer = stunTime;
    }

    private void Die(Vector3 carVel, float impactKmh)
    {
        IsDead = true;
        deadTimer = hideAfterDeath;
        alive.Remove(this);

        col.isTrigger = false;
        SetIgnoreCar(true);
        rb.isKinematic = false;
        rb.mass = 60f;
        rb.linearVelocity = carVel * 1.1f + Vector3.up * (flingUp + impactKmh * 0.05f);
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;

        Killed?.Invoke(this);
    }

    // respawning
    private void Hide()
    {
        hidden = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        col.enabled = false;
        foreach (Renderer r in renderers) r.enabled = false;
        respawnTimer = UnityEngine.Random.Range(respawnDelayMin, respawnDelayMax);
    }

    private void Respawn()
    {
        Vector3 p = FindSpawnPoint();
        rb.position = p;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));

        Health = maxHealth;
        IsDead = false;
        hidden = false;
        stunTimer = 0f;
        knockVelocity = Vector3.zero;
        flashTimer = 0f;
        attackTimer = attackInterval;
        mySpeed = moveSpeed + UnityEngine.Random.Range(-speedVariation, speedVariation);

        col.enabled = true;
        col.isTrigger = true;
        SetIgnoreCar(false);
        foreach (Renderer r in renderers) r.enabled = true;
        if (hasColor) SetColor(baseColor);

        if (!alive.Contains(this)) alive.Add(this);
    }

    private Vector3 FindSpawnPoint()
    {
        if (car == null) return startPos;
        Camera cam = Camera.main;

        for (int i = 0; i < 25; i++)
        {
            float angle = UnityEngine.Random.Range(0f, 360f);
            float dist = UnityEngine.Random.Range(spawnDistanceMin, spawnDistanceMax);
            Vector3 p = car.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * dist;

            // First tries: skip spots the camera can see, so zombies don't pop in on screen
            if (i < 15 && cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f) continue;
            }

            if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.CompareTag(groundTag))
                return hit.point + Vector3.up * halfHeight;
        }
        return startPos;   // couldn't find a spot, go back to where it started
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