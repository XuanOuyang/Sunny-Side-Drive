using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ZombieNew : MonoBehaviour, IDamageable
{
    public static event Action<ZombieNew> Killed;

    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("Brief stagger when hit but not killed")]
    public float staggerTime = 0.25f;
    [Tooltip("Stagger push speed = car speed * this")]
    public float staggerKnockbackMultiplier = 0.3f;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [Tooltip("Animator float parameter, 0 = idle, 1 = full walk")]
    public string moveSpeedParam = "MoveSpeed";
    private readonly float animInterpolation = 10f;

    [Header("Death knockback")]
    [Tooltip("Knockback speed = car impact speed * this")]
    public float knockbackMultiplier = 0.8f;
    public float minKnockbackSpeed = 4f;
    public float flingupnew = 4f;
    public float destroyDelay = 1f;
    public Color hitFlashColor = new Color(1f, 0.25f, 0.2f);
    [Header("Death drop (optional)")]
    [Tooltip("Leave empty to drop nothing")]
    public GameObject deathDropPrefab;
    [Range(0f, 1f)] public float deathDropChance = 1f;
    [Tooltip("Height above the zombie's feet")]
    public float deathDropHeight = 0.7f;

    [Header("Detecting the car")]
    [Tooltip("How far it can see the car (needs a clear line of sight)")]
    public float sightRange = 25f;
    [Tooltip("Total field of view in degrees")]
    [Range(30f, 360f)] public float viewAngle = 140f;
    [Tooltip("Notices the car within this distance even without seeing it (hearing)")]
    public float hearingRange = 10f;
    [Tooltip("Height of the eyes above the zombie's pivot")]
    public float eyeHeight = 1.5f;
    [Tooltip("Seconds between detection checks")]
    public float senseInterval = 0.2f;
    [Tooltip("After losing the car, it heads to where it last saw it for this long, then gives up")]
    public float forgetTime = 6f;

    [Header("Roaming")]
    [Tooltip("Roam walk speed as a fraction of the normal walk speed")]
    [Range(0.1f, 1f)] public float roamSpeedMultiplier = 0.5f;
    [Tooltip("How far from itself it picks the next wander point")]
    public float roamRadius = 12f;
    [Tooltip("If it drifts further than this from where it spawned, it wanders back toward home")]
    public float leashRadius = 40f;
    public Vector2 roamPauseRange = new Vector2(1f, 4f);
    [Tooltip("Picks a new point if it can't reach the current one in this time (stuck on a wall)")]
    public float roamPointTimeout = 10f;

    [Header("Chasing")]
    [Tooltip("Slow zombie walk speed")]
    public float moveSpeed = 1.4f;
    public float speedVariation = 0.3f;
    [Tooltip("Degrees per second")]
    public float turnSpeed = 200f;
    public float separationRadius = 1.4f;
    public float carHalfWidth = 1.0f;
    public float carHalfLength = 2.2f;
    [Tooltip("How far it sways side to side while approaching, so it doesn't run in a perfect line. 0 = straight")]
    [Range(0f, 1f)] public float weaveAmount = 0.35f;
    public float weaveFrequency = 1.2f;

    [Header("Attacking the car")]
    public float attackDamage = 6f;
    public float attackInterval = 1f;
    public float attackReach = 0.9f;
    public float maxCarSpeedToAttackKmh = 12f;

    [Header("Ground")]
    [Tooltip("Tick if the model's pivot is at its feet (most character models). Untick if the pivot is at the center.")]
    public bool pivotAtFeet = true;
    public string groundTag = "Ground";

    [Header("Falling")]
    [Tooltip("Gravity applied when the zombie is above the ground")]
    public float fallGravity = 25f;
    [Tooltip("Within this distance above the ground it snaps down instead of falling (handles slopes)")]
    public float groundSnapDistance = 0.5f;
    [Tooltip("If it falls below this world height it is destroyed")]
    public float killY = -100f;

    public bool IsDead { get; private set; }
    public float CurrentHealth { get; private set; }

    private enum State { Roam, Chase }

    private static readonly List<ZombieNew> alive = new List<ZombieNew>();
    private static readonly RaycastHit[] hits = new RaycastHit[8];
    private static readonly RaycastHit[] losHits = new RaycastHit[16];
    private static readonly RaycastHit[] groundHits = new RaycastHit[32];

    protected Rigidbody rb;
    private Collider col;
    private Renderer[] renderers;
    private Renderer mainRenderer;
    private Color baseColor;
    private bool hasColor;
    private readonly HashSet<string> animParams = new HashSet<string>();

    protected CarController carCtrl;
    protected Rigidbody carRb;
    protected Transform car;
    private Collider[] carColliders;

    private float groundOffset;
    private float mySpeed;
    private float currentAnimSpeed;
    private float attackTimer;
    private float staggerTimer;
    private Vector3 staggerVelocity;
    private float verticalVelocity;

    // hit flash (also used for the Brute's red/blue glows etc.)
    private float flashTimer;
    private float flashDuration = 0.25f;
    private Color flashColor;

    // AI state
    private State state = State.Roam;
    private bool aware;                 // can sense the car right now
    private float senseTimer;
    private float timeSinceSensed;
    private Vector3 lastKnownCarPos;
    private Vector3 home;
    private Vector3 roamTarget;
    private bool hasRoamTarget;
    private float roamPauseTimer, roamPointTimer;
    private float weavePhase;

    protected virtual void Awake()
    {
        CurrentHealth = maxHealth;
        flashColor = hitFlashColor;

        col = GetComponent<Collider>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters) animParams.Add(p.name);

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

        home = transform.position;
        weavePhase = UnityEngine.Random.value * 100f;
        senseTimer = UnityEngine.Random.value * senseInterval;          // spread checks across zombies
        roamPauseTimer = UnityEngine.Random.Range(roamPauseRange.x, roamPauseRange.y);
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
        if (flashTimer > 0f && hasColor)
        {
            flashTimer -= Time.deltaTime;
            SetColor(Color.Lerp(baseColor, flashColor, Mathf.Clamp01(flashTimer / flashDuration)));
        }
    }

    private void FixedUpdate()
    {
        if (IsDead || car == null) return;

        float dt = Time.fixedDeltaTime;
        Vector3 pos = rb.position;

        // Staggered after a non-lethal hit: get pushed, can't move or attack
        if (staggerTimer > 0f)
        {
            staggerTimer -= dt;
            pos += staggerVelocity * dt;
            staggerVelocity = Vector3.MoveTowards(staggerVelocity, Vector3.zero, 20f * dt);
            pos.y = ApplyGravity(pos, dt);
            rb.MovePosition(pos);

            currentAnimSpeed = Mathf.Lerp(currentAnimSpeed, 0f, dt * animInterpolation);
            if (animator != null) animator.SetFloat(moveSpeedParam, currentAnimSpeed);
            return;
        }

        UpdateAwareness(dt);

        // Special zombie types (Brute, Stalker, ...) can take over; the plain zombie never does.
        float targetAnimSpeed;
        if (!TakeOverBehaviour(ref pos, dt, out targetAnimSpeed))
        {
            targetAnimSpeed = state == State.Chase
                ? UpdateChase(ref pos, dt)
                : UpdateRoam(ref pos, dt);
        }

        pos.y = ApplyGravity(pos, dt);
        rb.MovePosition(pos);

        currentAnimSpeed = Mathf.Lerp(currentAnimSpeed, targetAnimSpeed, dt * animInterpolation);
        if (animator != null) animator.SetFloat(moveSpeedParam, currentAnimSpeed);
    }

    // awareness
    private void UpdateAwareness(float dt)
    {
        senseTimer -= dt;
        if (senseTimer <= 0f)
        {
            senseTimer = senseInterval;
            aware = CanSenseCar();
        }

        if (aware)
        {
            state = State.Chase;
            lastKnownCarPos = car.position;
            timeSinceSensed = 0f;
        }
        else if (state == State.Chase)
        {
            timeSinceSensed += dt;
        }
    }

    private bool CanSenseCar()
    {
        if (carCtrl == null || carCtrl.IsWrecked) return false;

        Vector3 eye = rb.position + Vector3.up * eyeHeight;
        Vector3 targetPoint = car.position + Vector3.up * 0.6f;
        Vector3 toCar = targetPoint - eye;
        Vector3 flatToCar = Flat(toCar);
        float flatDist = flatToCar.magnitude;

        // Hearing: very close = always notices
        if (flatDist <= hearingRange) return true;
        if (flatDist > sightRange) return false;

        // Field of view
        Vector3 fwd = Flat(rb.rotation * Vector3.forward);
        if (fwd.sqrMagnitude > 0.0001f && Vector3.Angle(fwd, flatToCar) > viewAngle * 0.5f) return false;

        // Line of sight: anything solid between the eyes and the car blocks it
        float dist = toCar.magnitude;
        int n = Physics.RaycastNonAlloc(eye, toCar / dist, losHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = losHits[i].collider;
            if (c == col || IsCar(c) || c.CompareTag(groundTag)) continue;
            return false;
        }
        return true;
    }

    // roaming
    private float UpdateRoam(ref Vector3 pos, float dt)
    {
        if (roamPauseTimer > 0f)
        {
            roamPauseTimer -= dt;
            return 0f;   // standing around
        }

        if (!hasRoamTarget) PickRoamPoint();

        roamPointTimer -= dt;
        Vector3 toTarget = Flat(roamTarget - pos);
        if (toTarget.magnitude < 0.8f || roamPointTimer <= 0f)
        {
            hasRoamTarget = false;
            roamPauseTimer = UnityEngine.Random.Range(roamPauseRange.x, roamPauseRange.y);
            return 0f;
        }

        Vector3 desired = Flat(toTarget.normalized + SeparationPush(pos) * 1.5f);
        if (desired.sqrMagnitude < 0.0001f) return 0f;

        Vector3 dir = AvoidWalls(pos, desired.normalized);
        pos += dir * mySpeed * roamSpeedMultiplier * dt;
        RotateTowards(dir, dt);
        return roamSpeedMultiplier;
    }

    private void PickRoamPoint()
    {
        Vector3 center = Flat(rb.position - home).magnitude > leashRadius ? home : rb.position;
        Vector2 offset = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(roamRadius * 0.4f, roamRadius);
        roamTarget = center + new Vector3(offset.x, 0f, offset.y);
        roamPointTimer = roamPointTimeout;
        hasRoamTarget = true;
    }

    // chasing
    private float UpdateChase(ref Vector3 pos, float dt)
    {
        // Lost the car for too long: give up and wander again
        bool reachedLastKnown = !aware && Flat(lastKnownCarPos - pos).magnitude < 1.5f;
        if (!aware && (timeSinceSensed > forgetTime || reachedLastKnown))
        {
            state = State.Roam;
            hasRoamTarget = false;
            roamPauseTimer = UnityEngine.Random.Range(roamPauseRange.x, roamPauseRange.y);
            return 0f;
        }

        float distToCar = Flat(car.position - pos).magnitude;

        Vector3 target;
        bool atAttackSpot = false;
        bool closeEnoughToAttack = aware && distToCar <= 8f;

        if (closeEnoughToAttack)
        {
            target = AttackSpot(pos);
            atAttackSpot = Flat(target - pos).magnitude < attackReach;
        }
        else if (aware)
        {
            target = car.position + Flat(carCtrl.Velocity) * 0.6f;   // a bit ahead of the car
        }
        else
        {
            target = lastKnownCarPos;                                 // go where it last saw it
        }

        Vector3 toTarget = Flat(target - pos);
        Vector3 desired = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.zero;

        // Sway side to side while approaching, so it doesn't come in a perfectly straight line
        if (!closeEnoughToAttack && desired.sqrMagnitude > 0.0001f && weaveAmount > 0f)
        {
            Vector3 sideways = Vector3.Cross(Vector3.up, desired);
            float weave = Mathf.Sin(Time.time * weaveFrequency + weavePhase) * weaveAmount;
            desired = Flat(desired + sideways * weave);
        }

        desired = Flat(desired + SeparationPush(pos) * 1.5f);

        if (!atAttackSpot && desired.sqrMagnitude > 0.0001f)
        {
            Vector3 dir = AvoidWalls(pos, desired.normalized);
            pos += dir * mySpeed * dt;
            RotateTowards(dir, dt);
            return 1f;
        }

        // At the car: face it and attack
        Vector3 face = Flat(car.position - pos);
        if (face.sqrMagnitude > 0.001f) RotateTowards(face.normalized, dt);
        if (closeEnoughToAttack) TryAttack(dt);
        return 0f;
    }

    private Vector3 SeparationPush(Vector3 pos)
    {
        Vector3 push = Vector3.zero;
        foreach (ZombieNew other in alive)
        {
            if (other == this || other.IsDead) continue;
            Vector3 away = Flat(pos - other.rb.position);
            float d = away.magnitude;
            if (d > 0.001f && d < separationRadius) push += away / d * (1f - d / separationRadius);
        }
        return push;
    }

    protected void RotateTowards(Vector3 dir, float dt)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion next = Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir, Vector3.up), turnSpeed * dt);
        rb.MoveRotation(next);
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

    protected void TryAttack(float dt)
    {
        if (carCtrl.IsWrecked) return;
        if (carCtrl.SpeedKmh > maxCarSpeedToAttackKmh) { attackTimer = attackInterval * 0.5f; return; }

        attackTimer -= dt;
        if (attackTimer > 0f) return;
        attackTimer = attackInterval;

        carCtrl.TakeDamage(attackDamage);
        CameraFollow.Shake(0.06f, 0.12f);
        SetAnimTrigger("Attack");
    }

    protected Vector3 AvoidWalls(Vector3 pos, Vector3 dir)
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

    protected bool Blocked(Vector3 from, Vector3 dir)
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

    // ground + gravity
    private bool TryGetGroundY(Vector3 pos, out float y)
    {
        int n = Physics.RaycastNonAlloc(pos + Vector3.up * 1.2f, Vector3.down, groundHits, 300f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        y = 0f;
        for (int i = 0; i < n; i++)
        {
            if (groundHits[i].collider == col || IsCar(groundHits[i].collider)) continue;
            if (groundHits[i].distance < best)
            {
                best = groundHits[i].distance;
                y = groundHits[i].point.y + groundOffset;
            }
        }
        return best != float.MaxValue;
    }

    private float ApplyGravity(Vector3 pos, float dt)
    {
        if (pos.y < killY) { Destroy(gameObject); return pos.y; }

        float groundY;
        bool found = TryGetGroundY(pos, out groundY);

        // On (or very near) the ground: stick to it
        if (found && pos.y <= groundY + groundSnapDistance)
        {
            verticalVelocity = 0f;
            return groundY;
        }

        // In the air: fall
        verticalVelocity -= fallGravity * dt;
        float y = pos.y + verticalVelocity * dt;
        if (found && y <= groundY)
        {
            y = groundY;
            verticalVelocity = 0f;
        }
        return y;
    }

    private bool IsCar(Collider c) => carRb != null && c.attachedRigidbody == carRb;
    protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // hooks for special zombie types (Brute, Stalker, Stumbler, Shy). The plain zombie leaves them alone.
    protected bool IsAware => aware;
    protected bool IsChasing => state == State.Chase;

    // Return true to replace the normal roam/chase this tick (and set animSpeed 0..1)
    protected virtual bool TakeOverBehaviour(ref Vector3 pos, float dt, out float animSpeed) { animSpeed = 0f; return false; }
    protected virtual float ModifyIncomingDamage(float amount) => amount;
    protected virtual bool CanBeStaggered => true;
    protected virtual bool SuppressHitFlash => false;
    protected virtual void OnHurt(Vector3 hitVelocity) { }
    protected virtual void OnDeath() { }

    // Another zombie (e.g. a Stalker's scream) sends this one to the car. Also callable from other scripts.
    public virtual void HearAlert(Vector3 source)
    {
        if (IsDead || state != State.Roam) return;
        state = State.Chase;
        lastKnownCarPos = source;
        timeSinceSensed = 0f;
    }

    protected void Flash(Color color, float duration)
    {
        flashColor = color;
        flashDuration = Mathf.Max(0.01f, duration);
        flashTimer = flashDuration;
    }

    protected void SetAnimTrigger(string triggerName)
    {
        if (animator != null && animParams.Contains(triggerName)) animator.SetTrigger(triggerName);
    }

    // IDamageable: called by CarRamDamage (only from the car's hitbox)
    public void TakeDamage(float amount, Vector3 hitVelocity)
    {
        if (IsDead) return;

        amount = ModifyIncomingDamage(amount);
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);

        Vector3 flatVel = Flat(hitVelocity);
        float speedMs = flatVel.magnitude;
        Vector3 hitDir = speedMs > 0.01f ? flatVel / speedMs : transform.forward;

        if (CurrentHealth <= 0f)
        {
            Die(hitDir, speedMs * 3.6f);
        }
        else
        {
            if (!SuppressHitFlash) Flash(hitFlashColor, 0.25f);

            if (CanBeStaggered)
            {
                staggerTimer = staggerTime;
                staggerVelocity = hitDir * speedMs * staggerKnockbackMultiplier;
            }

            // Getting hit makes it aware of the car even if it hadn't noticed it
            if (car != null)
            {
                aware = true;
                state = State.Chase;
                lastKnownCarPos = car.position;
                timeSinceSensed = 0f;
            }
            OnHurt(hitVelocity);
        }
    }

    private void Die(Vector3 hitDir, float impactKmh)
    {
        IsDead = true;
        OnDeath();
        Flash(hitFlashColor, 0.25f);
        alive.Remove(this);

        if (animator != null) animator.SetFloat(moveSpeedParam, 0f);

        // Switch from kinematic walker to physics body and knock it back
        col.isTrigger = false;
        SetIgnoreCar(true);
        rb.isKinematic = false;
        rb.mass = 60f;

        float knockSpeed = Mathf.Max(minKnockbackSpeed, impactKmh / 3.6f * knockbackMultiplier);
        rb.linearVelocity = hitDir * knockSpeed + Vector3.up * (flingupnew + impactKmh * 0.03f);
        rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;

        if (deathDropPrefab != null && UnityEngine.Random.value < deathDropChance)
        {
            Vector3 dropPos = transform.position + Vector3.up * (deathDropHeight - groundOffset);
            Instantiate(deathDropPrefab, dropPos, Quaternion.identity);
        }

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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, hearingRange);
        if (Application.isPlaying && state == State.Roam && hasRoamTarget)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, roamTarget);
        }
    }
}