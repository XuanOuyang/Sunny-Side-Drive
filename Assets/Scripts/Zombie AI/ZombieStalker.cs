using System;
using UnityEngine;

/// STALKER: the "high alert" zombie.
/// Sees the car from far away. When it spots you it stops, screams (a visible telegraph),
/// and wakes up every zombie nearby. Then it hunts you down.

public class ZombieStalker : ZombieBase
{
    // data
    [Serializable]
    public class Stats
    {
        [Header("Health")]
        public float maxHealth = 120f;

        [Header("Movement")]
        public float patrolSpeed = 1.5f;
        public float chaseSpeed = 3.4f;
        public float patrolRadius = 10f;
        public float idleTimeMin = 1f;
        public float idleTimeMax = 3f;

        [Header("Senses")]
        [Tooltip("Much farther than a normal zombie, that's the point of this one")]
        public float detectRange = 35f;
        public float loseRange = 55f;
        [Tooltip("How long it stands and screams before chasing")]
        public float alertDuration = 1.0f;
        [Tooltip("Other zombies inside this radius are alerted by the scream")]
        public float screamRadius = 25f;

        [Header("Attack")]
        public float attackRange = 3f;
        public float attackDamage = 8f;
        public float attackCooldown = 1.2f;
        [Tooltip("Can't attack the car if it's going faster than this")]
        public float maxCarSpeedToAttackKmh = 12f;

        [Header("Drops")]
        [Range(0f, 1f)] public float fuelDropChance = 1f;
        [Range(0f, 1f)] public float repairDropChance = 0.3f;
    }

    public Stats stats = new Stats();
    protected override float MaxHealth => stats.maxHealth;

    // state machine
    public enum State { Idle, Patrol, Alert, Chase, Attack, Dead }
    public State CurrentState { get; private set; } = State.Idle;

    private float stateTimer;       // general-purpose timer for the current state
    private float attackTimer;
    private Vector3 patrolTarget;
    private bool hasScreamed;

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

        switch (CurrentState)
        {
            case State.Idle:
                StandStill();
                stateTimer -= dt;
                if (distToCar < stats.detectRange) ChangeState(State.Alert);
                else if (stateTimer <= 0f) ChangeState(State.Patrol);
                break;

            case State.Patrol:
                bool arrived = MoveTo(patrolTarget, stats.patrolSpeed);
                if (distToCar < stats.detectRange) ChangeState(State.Alert);
                else if (arrived) ChangeState(State.Idle);
                break;

            case State.Alert:
                // Telegraph: stops, turns to the car, flashes, then screams halfway through
                StandStill();
                FaceCar();
                stateTimer -= dt;
                if (!hasScreamed && stateTimer <= stats.alertDuration * 0.5f) Scream();
                if (stateTimer <= 0f) ChangeState(State.Chase);
                break;

            case State.Chase:
                MoveTo(carTransform.position, stats.chaseSpeed, stats.attackRange * 0.8f);
                if (distToCar <= stats.attackRange) ChangeState(State.Attack);
                else if (distToCar > stats.loseRange) ChangeState(State.Patrol);
                break;

            case State.Attack:
                StandStill();
                FaceCar();
                attackTimer -= dt;
                if (attackTimer <= 0f && TryHitCar(stats.attackDamage, stats.maxCarSpeedToAttackKmh))
                    attackTimer = stats.attackCooldown;
                if (distToCar > stats.attackRange * 1.3f) ChangeState(State.Chase);
                break;
        }
    }

    private void ChangeState(State next)
    {
        LogState(CurrentState.ToString(), next.ToString());
        CurrentState = next;

        switch (next)
        {
            case State.Idle:
                stateTimer = UnityEngine.Random.Range(stats.idleTimeMin, stats.idleTimeMax);
                break;
            case State.Patrol:
                patrolTarget = RandomPointNear(homePosition, stats.patrolRadius);
                break;
            case State.Alert:
                stateTimer = stats.alertDuration;
                hasScreamed = false;
                Flash(new Color(1f, 0.9f, 0.2f), stats.alertDuration);   // yellow = "I see you"
                SetAnimTrigger("Alert");
                break;
            case State.Attack:
                attackTimer = 0.3f;   // small delay before the first hit
                break;
        }
    }

    // Wakes up every zombie (Stalker, Stumbler, Brute) within the scream radius.
    private void Scream()
    {
        hasScreamed = true;
        SetAnimTrigger("Scream");
        Collider[] nearby = Physics.OverlapSphere(transform.position, stats.screamRadius, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider c in nearby)
        {
            ZombieBase other = c.GetComponentInParent<ZombieBase>();
            if (other != null && other != this && !other.IsDead) other.HearAlert(transform.position);
        }
        if (logStateChanges) Debug.Log(name + " screamed!");
    }

    public override void HearAlert(Vector3 source)
    {
        if (CurrentState == State.Idle || CurrentState == State.Patrol) ChangeState(State.Chase);
    }

    // Getting hit wakes it up too
    protected override void OnHurt(Vector3 hitVelocity)
    {
        if (CurrentState == State.Idle || CurrentState == State.Patrol) ChangeState(State.Alert);
    }

    protected override void OnDeath() => ChangeState(State.Dead);

    protected override void DropLoot()
    {
        if (UnityEngine.Random.value < stats.fuelDropChance) SpawnDrop(true, Vector3.zero);
        if (UnityEngine.Random.value < stats.repairDropChance) SpawnDrop(false, new Vector3(1f, 0f, 0f));
    }
}
