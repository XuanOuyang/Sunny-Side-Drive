using System;
using UnityEngine;

// Shy zombie: runs away if you stare at it.
// When the camera is looking at it, it panics and runs away.
// When you look away, it sneaks up behind you and attacks.

public class ZombieShy : ZombieBase
{
    // data
    [Serializable]
    public class Stats
    {
        [Header("Health")]
        public float maxHealth = 60f;

        [Header("Movement")]
        public float sneakSpeed = 2.2f;
        public float fleeSpeed = 4.5f;

        [Header("Senses")]
        public float detectRange = 30f;
        [Tooltip("Stops running once it's this far away")]
        public float safeDistance = 25f;
        [Tooltip("How close to the center of the screen counts as 'staring' (degrees)")]
        public float stareAngle = 20f;

        [Header("Attack")]
        public float attackRange = 2.8f;
        public float attackDamage = 7f;
        public float attackCooldown = 1f;
        public float maxCarSpeedToAttackKmh = 12f;

        [Header("Drops")]
        [Range(0f, 1f)] public float fuelDropChance = 1f;
    }

    public Stats stats = new Stats();
    protected override float MaxHealth => stats.maxHealth;

    // STATE MACHINE
    public enum State { Idle, Sneak, Flee, Attack, Dead }
    public State CurrentState { get; private set; } = State.Idle;

    private float attackTimer;
    private Camera cam;

    protected override void Start()
    {
        base.Start();
        cam = Camera.main;
        ChangeState(State.Idle);
    }

    private void FixedUpdate()
    {
        if (!HasCar || CurrentState == State.Dead) return;
        float dt = Time.fixedDeltaTime;
        float distToCar = DistanceToCar();
        bool watched = IsBeingWatched();

        switch (CurrentState)
        {
            case State.Idle:
                StandStill();
                if (watched && distToCar < stats.safeDistance) ChangeState(State.Flee);       // too close and you're looking
                else if (!watched && distToCar < stats.detectRange) ChangeState(State.Sneak); // you looked away
                break;

            case State.Sneak:
                MoveTo(carTransform.position, stats.sneakSpeed, stats.attackRange * 0.8f);
                if (watched) ChangeState(State.Flee);
                else if (distToCar <= stats.attackRange) ChangeState(State.Attack);
                break;

            case State.Flee:
                // run straight away from the car
                Vector3 away = Flat(transform.position - carTransform.position).normalized;
                MoveTo(transform.position + away * 5f, stats.fleeSpeed, 0f);
                if (!watched) ChangeState(State.Sneak);
                else if (distToCar > stats.safeDistance) ChangeState(State.Idle);
                break;

            case State.Attack:
                StandStill();
                FaceCar();
                attackTimer -= dt;
                if (attackTimer <= 0f && TryHitCar(stats.attackDamage, stats.maxCarSpeedToAttackKmh))
                    attackTimer = stats.attackCooldown;
                if (watched) ChangeState(State.Flee);
                else if (distToCar > stats.attackRange * 1.3f) ChangeState(State.Sneak);
                break;
        }
    }

    // "Staring" = the camera is pointed at it (within stareAngle of the middle of the screen)
    private bool IsBeingWatched()
    {
        if (cam == null) return false;
        Vector3 toMe = transform.position - cam.transform.position;
        return Vector3.Angle(cam.transform.forward, toMe) < stats.stareAngle;
    }

    private void ChangeState(State next)
    {
        LogState(CurrentState.ToString(), next.ToString());
        CurrentState = next;

        switch (next)
        {
            case State.Flee:
                Flash(new Color(1f, 1f, 1f), 0.3f);
                SetAnimTrigger("Flee");
                break;
            case State.Attack:
                attackTimer = 0.3f;
                break;
        }
    }

    // stalker screamed: start sneaking over
    public override void HearAlert(Vector3 source)
    {
        if (CurrentState == State.Idle) ChangeState(State.Sneak);
    }

    // Getting hit scares it off
    protected override void OnHurt(Vector3 hitVelocity)
    {
        ChangeState(State.Flee);
    }

    protected override void OnDeath() => ChangeState(State.Dead);

    protected override void DropLoot()
    {
        if (UnityEngine.Random.value < stats.fuelDropChance) SpawnDrop(true, Vector3.zero);
    }
}
