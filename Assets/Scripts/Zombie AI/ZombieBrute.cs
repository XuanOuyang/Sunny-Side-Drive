using UnityEngine;

/// BRUTE: a ZombieNew that takes half damage and charges.
/// When the car is at medium range it plants its feet, glows red and swells (the telegraph),
/// then charges in a straight line.
///   - Hit the car: big damage and a shove.
///   - Miss (or hit a wall): stunned, armor off. That's your chance.
/// Set Max Health, Move Speed, Attack Damage and Attack Interval in the inspector for the
/// Brute's size and close-range melee, as on any ZombieNew.
public class ZombieNewBrute : ZombieNew
{
    [Header("Brute armor")]
    [Tooltip("Damage taken normally (0.5 = half). Stunned = full damage.")]
    [Range(0.1f, 1f)] public float armorMultiplier = 0.5f;

    [Header("Brute charge")]
    public float chargeMinRange = 6f;
    public float chargeMaxRange = 16f;
    [Tooltip("Telegraph time: it glows red and swells before charging")]
    public float windUpTime = 1f;
    [Tooltip("How much it swells during the wind-up (0.15 = 15% bigger)")]
    public float windUpSwell = 0.15f;
    public float chargeSpeed = 12f;
    public float chargeDuration = 1.3f;
    public float chargeCooldown = 5f;
    public float chargeHitDistance = 2.6f;
    public float chargeDamage = 25f;
    [Tooltip("How hard the charge shoves the car (m/s)")]
    public float chargeShove = 7f;
    [Tooltip("Missed charge = stunned this long, armor off")]
    public float stunnedTime = 2.5f;
    public Color windUpColor = new Color(1f, 0.1f, 0.05f);
    public Color stunnedColor = new Color(0.4f, 0.6f, 1f);

    private enum BruteState { Normal, WindUp, Charge, Stunned }
    private BruteState bs = BruteState.Normal;
    private float timer, cooldownTimer;
    private Vector3 chargeDir;
    private Vector3 baseScale;

    protected override void Awake()
    {
        base.Awake();
        baseScale = transform.localScale;
    }

    // Runs every physics tick before the normal roam/chase. Returning false = normal zombie behaviour.
    protected override bool TakeOverBehaviour(ref Vector3 pos, float dt, out float animSpeed)
    {
        animSpeed = 0f;
        if (cooldownTimer > 0f) cooldownTimer -= dt;

        switch (bs)
        {
            case BruteState.Normal:
                if (!ChargeReady(pos)) return false;
                Enter(BruteState.WindUp);
                return true;

            case BruteState.WindUp:
            {
                // stand still, face the car, swell up
                Vector3 face = Flat(car.position - pos);
                if (face.sqrMagnitude > 0.001f) RotateTowards(face.normalized, dt);

                timer -= dt;
                float t = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, windUpTime));
                transform.localScale = baseScale * (1f + windUpSwell * t);

                if (timer <= 0f) Enter(BruteState.Charge);
                return true;
            }

            case BruteState.Charge:
            {
                // straight line in the direction locked in at the start: step aside and it misses
                bool wallAhead = Blocked(pos + Vector3.up * 0.4f, chargeDir);
                if (!wallAhead) pos += chargeDir * chargeSpeed * dt;
                RotateTowards(chargeDir, dt);
                timer -= dt;
                animSpeed = 1f;

                if (!carCtrl.IsWrecked && Flat(car.position - pos).magnitude <= chargeHitDistance)
                {
                    HitCar();
                    Enter(BruteState.Normal);
                }
                else if (wallAhead || timer <= 0f)
                {
                    Enter(BruteState.Stunned);   // missed
                }
                return true;
            }

            case BruteState.Stunned:
                timer -= dt;
                // wobble so you can see it's dazed
                rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, Mathf.Sin(Time.time * 20f) * 2f, 0f));
                if (timer <= 0f) Enter(BruteState.Normal);
                return true;
        }
        return false;
    }

    private bool ChargeReady(Vector3 pos)
    {
        if (!IsAware || cooldownTimer > 0f || carCtrl == null || carCtrl.IsWrecked) return false;
        float d = Flat(car.position - pos).magnitude;
        return d >= chargeMinRange && d <= chargeMaxRange;
    }

    private void Enter(BruteState next)
    {
        if (bs == BruteState.WindUp) transform.localScale = baseScale;   // shrink back after the telegraph
        bs = next;

        switch (next)
        {
            case BruteState.WindUp:
                timer = windUpTime;
                Flash(windUpColor, windUpTime);        // red = "charge incoming"
                SetAnimTrigger("WindUp");
                break;

            case BruteState.Charge:
            {
                Vector3 dir = Flat(car.position - transform.position);
                chargeDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Flat(transform.forward).normalized;
                timer = chargeDuration;
                cooldownTimer = chargeCooldown;
                SetAnimTrigger("Charge");
                break;
            }

            case BruteState.Stunned:
                timer = stunnedTime;
                Flash(stunnedColor, 0.5f);             // blue = "vulnerable"
                SetAnimTrigger("Stunned");
                break;
        }
    }

    private void HitCar()
    {
        carCtrl.TakeDamage(chargeDamage);
        if (carRb != null)
            carRb.AddForce(chargeDir * chargeShove + Vector3.up * 2f, ForceMode.VelocityChange);
        CameraFollow.Shake(0.35f, 0.3f);
        SetAnimTrigger("Attack");
    }

    protected override float ModifyIncomingDamage(float amount)
        => bs == BruteState.Stunned ? amount : amount * armorMultiplier;

    protected override bool CanBeStaggered => false;   // too heavy to be knocked around

    // don't paint over the red / blue telegraph glow with the hit flash
    protected override bool SuppressHitFlash => bs == BruteState.WindUp || bs == BruteState.Stunned;

    protected override void OnDeath()
    {
        transform.localScale = baseScale;
        bs = BruteState.Normal;
    }
}