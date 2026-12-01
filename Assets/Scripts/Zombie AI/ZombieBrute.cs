using System;
using UnityEngine;

/// BRUTE: the tank.
/// Slow and armored (takes half damage). When the car is at medium range it plants its feet,
/// glows red and swells up (the telegraph), then CHARGES in a straight line.
///   - If the charge hits the car: big damage and a shove.
///   - If it misses: it's stunned for a few seconds and its armor is gone. That's your chance.

public class ZombieBrute : ZombieBase
{
    // data
    [Serializable]
    public class Stats
    {
        [Header("Health / Armor")]
        public float maxHealth = 300f;
        [Tooltip("Damage taken normally (0.5 = half). Stunned = full damage.")]
        [Range(0.1f, 1f)] public float armorMultiplier = 0.5f;

        [Header("Movement")]
        public float chaseSpeed = 1.8f;

        [Header("Senses")]
        public float detectRange = 25f;
        public float loseRange = 40f;

        [Header("Charge")]
        public float chargeMinRange = 6f;
        public float chargeMaxRange = 16f;
        [Tooltip("Telegraph time: it glows red and swells before charging")]
        public float windUpTime = 1.0f;
        public float chargeSpeed = 12f;
        public float chargeDuration = 1.3f;
        public float chargeCooldown = 5f;
        public float chargeHitDistance = 2.6f;
        public float chargeDamage = 25f;
        [Tooltip("How hard the charge shoves the car (m/s)")]
        public float chargeShove = 7f;
        public float stunnedTime = 2.5f;

        [Header("Slam (close attack)")]
        public float slamRange = 3.2f;
        public float slamDamage = 12f;
        public float slamCooldown = 2f;
        public float maxCarSpeedToSlamKmh = 12f;

        [Header("Drops")]
        public bool dropFuel = true;
        public bool dropRepair = true;
    }

    public Stats stats = new Stats();
    protected override float MaxHealth => stats.maxHealth;

    // state machine
    public enum State { Idle, Chase, WindUp, Charge, Stunned, Slam, Dead }
    public State CurrentState { get; private set; } = State.Idle;

    private float stateTimer;
    private float chargeCooldownTimer;
    private float slamTimer;
    private Vector3 chargeDirection;
    private bool chargeHit;
    private Vector3 baseScale;

    protected override void Awake()
    {
        base.Awake();
        baseScale = transform.localScale;
    }

    protected override void Start()
    {
        base.Start();
        ChangeState(State.Idle);
    }

    private void FixedUpdate()
    {
        if (!HasCar || CurrentState == State.Dead) return;
        float dt = Time.fixedDeltaTime;
        float distToCar = DistanceToCar();
        if (chargeCooldownTimer > 0f) chargeCooldownTimer -= dt;

        switch (CurrentState)
        {
            case State.Idle:
                StandStill();
                if (distToCar < stats.detectRange) ChangeState(State.Chase);
                break;

            case State.Chase:
                MoveTo(carTransform.position, stats.chaseSpeed, stats.slamRange * 0.8f);
                bool chargeReady = chargeCooldownTimer <= 0f
                                   && distToCar >= stats.chargeMinRange && distToCar <= stats.chargeMaxRange;
                if (chargeReady) ChangeState(State.WindUp);
                else if (distToCar <= stats.slamRange) ChangeState(State.Slam);
                else if (distToCar > stats.loseRange) ChangeState(State.Idle);
                break;

            case State.WindUp:
                // face the car, glow red, swell up
                StandStill();
                FaceCar(10f);
                stateTimer -= dt;
                float t = 1f - stateTimer / stats.windUpTime;
                transform.localScale = baseScale * (1f + 0.15f * t);
                if (stateTimer <= 0f) ChangeState(State.Charge);
                break;

            case State.Charge:
                MoveInDirection(chargeDirection, stats.chargeSpeed);
                stateTimer -= dt;
                if (!chargeHit && distToCar <= stats.chargeHitDistance) HitCarWithCharge();
                if (chargeHit) ChangeState(distToCar <= stats.slamRange ? State.Slam : State.Chase);
                else if (stateTimer <= 0f) ChangeState(State.Stunned);   // missed
                break;

            case State.Stunned:
                StandStill();
                stateTimer -= dt;
                // wobble so you can see it's dazed
                rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, Mathf.Sin(Time.time * 20f) * 2f, 0f));
                if (stateTimer <= 0f) ChangeState(State.Chase);
                break;

            case State.Slam:
                StandStill();
                FaceCar();
                slamTimer -= dt;
                if (slamTimer <= 0f && TryHitCar(stats.slamDamage, stats.maxCarSpeedToSlamKmh))
                    slamTimer = stats.slamCooldown;
                if (distToCar > stats.slamRange * 1.3f) ChangeState(State.Chase);
                break;
        }
    }

    private void ChangeState(State next)
    {
        LogState(CurrentState.ToString(), next.ToString());
        State previous = CurrentState;
        CurrentState = next;

        if (previous == State.WindUp) transform.localScale = baseScale;   // shrink back after the telegraph

        switch (next)
        {
            case State.WindUp:
                stateTimer = stats.windUpTime;
                Flash(new Color(1f, 0.1f, 0.05f), stats.windUpTime);   // red glow = "charge incoming"
                SetAnimTrigger("WindUp");
                break;
            case State.Charge:
                // Locks in its direction: if you move out of the way, it misses
                chargeDirection = Flat(carTransform.position - transform.position).normalized;
                stateTimer = stats.chargeDuration;
                chargeHit = false;
                chargeCooldownTimer = stats.chargeCooldown;
                SetAnimTrigger("Charge");
                break;
            case State.Stunned:
                stateTimer = stats.stunnedTime;
                Flash(new Color(0.4f, 0.6f, 1f), 0.5f);   // blue = "vulnerable"
                SetAnimTrigger("Stunned");
                break;
            case State.Slam:
                slamTimer = 0.5f;
                break;
        }
    }

    private void HitCarWithCharge()
    {
        chargeHit = true;
        if (car.IsWrecked) return;
        car.TakeDamage(stats.chargeDamage);
        if (carRb != null) carRb.AddForce(chargeDirection * stats.chargeShove + Vector3.up * 2f, ForceMode.VelocityChange);
        CameraFollow.Shake(0.35f, 0.3f);
        SetAnimTrigger("Attack");
        if (logStateChanges) Debug.Log(name + " charge HIT the car!");
    }

    // Armor: half damage unless stunned
    protected override float ModifyIncomingDamage(float amount)
    {
        return CurrentState == State.Stunned ? amount : amount * stats.armorMultiplier;
    }

    // Too tough to be bothered by small hits; just turns toward the car
    protected override void OnHurt(Vector3 hitVelocity)
    {
        if (CurrentState == State.Idle) ChangeState(State.Chase);
    }

    public override void HearAlert(Vector3 source)
    {
        if (CurrentState == State.Idle) ChangeState(State.Chase);
    }

    protected override void OnDeath()
    {
        transform.localScale = baseScale;
        ChangeState(State.Dead);
    }

    protected override void DropLoot()
    {
        if (stats.dropFuel) SpawnDrop(true, new Vector3(-0.8f, 0f, 0f));
        if (stats.dropRepair) SpawnDrop(false, new Vector3(0.8f, 0f, 0f));
    }
}
