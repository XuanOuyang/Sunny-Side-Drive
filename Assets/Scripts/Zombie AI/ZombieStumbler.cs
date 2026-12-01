using System;
using UnityEngine;

/// STUMBLER: the "dumb" zombie.
/// Fast but clumsy: it only notices the car when it's close, and while chasing it keeps
/// tripping and falling flat on its face. While it's on the ground it takes DOUBLE damage,
/// so players can run it over while it's down.

public class ZombieStumbler : ZombieBase
{
    // data
    [Serializable]
    public class Stats
    {
        [Header("Health")]
        public float maxHealth = 80f;

        [Header("Movement")]
        public float wanderSpeed = 1.0f;
        [Tooltip("Faster than a normal zombie...")]
        public float chaseSpeed = 4.2f;
        public float wanderRadius = 8f;
        public float wanderPauseMax = 2f;

        [Header("Senses")]
        [Tooltip("...but doesn't notice you until you're close")]
        public float detectRange = 14f;
        public float loseRange = 24f;

        [Header("Clumsiness")]
        [Tooltip("Chance per second of tripping while chasing")]
        [Range(0f, 1f)] public float tripChancePerSecond = 0.25f;
        [Tooltip("Getting hit (but not killed) knocks it over this often")]
        [Range(0f, 1f)] public float fallWhenHitChance = 1f;
        public float fallenTime = 2.5f;
        public float getUpTime = 0.8f;
        public float fallenDamageMultiplier = 2f;

        [Header("Attack")]
        public float attackRange = 2.6f;
        public float attackDamage = 5f;
        public float attackCooldown = 0.9f;
        public float maxCarSpeedToAttackKmh = 12f;

        [Header("Drops")]
        [Range(0f, 1f)] public float repairDropChance = 0.75f;
    }

    public Stats stats = new Stats();
    protected override float MaxHealth => stats.maxHealth;

    // state machine
    public enum State { Wander, Chase, Attack, Fallen, GettingUp, Dead }
    public State CurrentState { get; private set; } = State.Wander;

    private float stateTimer;
    private float attackTimer;
    private Vector3 wanderTarget;
    private Quaternion uprightRotation;
    private Quaternion fallenRotation;

    protected override void Start()
    {
        base.Start();
        ChangeState(State.Wander);
    }

    private void FixedUpdate()
    {
        if (!HasCar || CurrentState == State.Dead) return;
        float dt = Time.fixedDeltaTime;
        float distToCar = DistanceToCar();

        switch (CurrentState)
        {
            case State.Wander:
                if (stateTimer > 0f) { stateTimer -= dt; StandStill(); }        // pausing
                else if (MoveTo(wanderTarget, stats.wanderSpeed))                 // arrived: pick a new spot and pause
                {
                    wanderTarget = RandomPointNear(homePosition, stats.wanderRadius);
                    stateTimer = UnityEngine.Random.Range(0f, stats.wanderPauseMax);
                }
                if (distToCar < stats.detectRange) ChangeState(State.Chase);
                break;

            case State.Chase:
                MoveTo(carTransform.position, stats.chaseSpeed, stats.attackRange * 0.8f);
                if (UnityEngine.Random.value < stats.tripChancePerSecond * dt) ChangeState(State.Fallen);
                else if (distToCar <= stats.attackRange) ChangeState(State.Attack);
                else if (distToCar > stats.loseRange) ChangeState(State.Wander);
                break;

            case State.Attack:
                StandStill();
                FaceCar();
                attackTimer -= dt;
                if (attackTimer <= 0f && TryHitCar(stats.attackDamage, stats.maxCarSpeedToAttackKmh))
                    attackTimer = stats.attackCooldown;
                if (distToCar > stats.attackRange * 1.3f) ChangeState(State.Chase);
                break;

            case State.Fallen:
                // Tip over quickly, then lie there
                StandStill();
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, fallenRotation, 12f * dt));
                stateTimer -= dt;
                if (stateTimer <= 0f) ChangeState(State.GettingUp);
                break;

            case State.GettingUp:
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, uprightRotation, 6f * dt));
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    rb.MoveRotation(uprightRotation);
                    ChangeState(distToCar < stats.loseRange ? State.Chase : State.Wander);
                }
                break;
        }
    }

    private void ChangeState(State next)
    {
        LogState(CurrentState.ToString(), next.ToString());
        CurrentState = next;

        switch (next)
        {
            case State.Wander:
                wanderTarget = RandomPointNear(homePosition, stats.wanderRadius);
                stateTimer = 0f;
                break;
            case State.Attack:
                attackTimer = 0.3f;
                break;
            case State.Fallen:
                Vector3 facing = Flat(transform.forward);
                if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
                uprightRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
                fallenRotation = uprightRotation * Quaternion.Euler(85f, 0f, 0f);
                stateTimer = stats.fallenTime;
                Flash(new Color(0.4f, 0.6f, 1f), 0.4f);
                SetAnimTrigger("Fall");
                break;
            case State.GettingUp:
                stateTimer = stats.getUpTime;
                SetAnimTrigger("GetUp");
                break;
        }
    }

    // Double damage while lying on the ground
    protected override float ModifyIncomingDamage(float amount)
    {
        return CurrentState == State.Fallen ? amount * stats.fallenDamageMultiplier : amount;
    }

    protected override void OnHurt(Vector3 hitVelocity)
    {
        if (CurrentState != State.Fallen && CurrentState != State.GettingUp
            && UnityEngine.Random.value < stats.fallWhenHitChance)
            ChangeState(State.Fallen);
    }

    public override void HearAlert(Vector3 source)
    {
        if (CurrentState == State.Wander) ChangeState(State.Chase);
    }

    protected override void OnDeath() => ChangeState(State.Dead);

    protected override void DropLoot()
    {
        if (UnityEngine.Random.value < stats.repairDropChance) SpawnDrop(false, Vector3.zero);
    }
}
