using UnityEngine;

/// BRUTE: a ZombieNew that takes half damage and has two separate moves.
///   CHARGE (medium range): glows red, swells, charges in a straight line. Damage + shove.
///   FLING (close range): glows yellow, swells, throws the car up and turns it.
/// Missing either one leaves it stunned with armor off.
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
    [Tooltip("How much it swells during a wind-up (0.15 = 15% bigger)")]
    public float windUpSwell = 0.15f;
    public float chargeSpeed = 12f;
    public float chargeDuration = 1.3f;
    public float chargeCooldown = 5f;
    public float chargeHitDistance = 2.6f;
    public float chargeDamage = 25f;
    [Tooltip("How hard the charge shoves the car (m/s)")]
    public float chargeShove = 7f;
    public Color windUpColor = new Color(1f, 0.1f, 0.05f);

    [Header("Brute car fling")]
    public float bruteFlingRange = 4f;
    public float bruteFlingWindUp = 0.7f;
    public float bruteFlingCooldown = 6f;
    public float bruteFlingDamage = 15f;
    [Tooltip("Upward speed given to the car (m/s)")]
    public float bruteFlingUp = 9f;
    [Tooltip("Spin left/right (rad/s)")]
    public float bruteFlingSpin = 3.5f;
    [Tooltip("Sideways tilt (rad/s). Raise it to roll the car more")]
    public float bruteFlingRoll = 1f;
    public Color bruteFlingColor = Color.yellow;

    [Header("Brute stun")]
    [Tooltip("Minimum gap after one move hits before the other can start")]
    public float delayBetweenMoves = 2f;
    [Tooltip("Missed move = stunned this long, armor off")]
    public float stunnedTime = 2.5f;
    public Color stunnedColor = new Color(0.4f, 0.6f, 1f);

    private enum BruteState { Normal, WindUp, Charge, Stunned, FlingWindUp }
    private BruteState bs = BruteState.Normal;
    private float timer, cooldownTimer, bruteFlingTimer;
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
        if (bruteFlingTimer > 0f) bruteFlingTimer -= dt;

        switch (bs)
        {
            case BruteState.Normal:
                if (FlingReady(pos)) { Enter(BruteState.FlingWindUp); return true; }
                if (ChargeReady(pos)) { Enter(BruteState.WindUp); return true; }
                return false;

            case BruteState.WindUp:
                // stand still, face the car, swell up
                FaceAndSwell(pos, dt, windUpTime);
                if (timer <= 0f) Enter(BruteState.Charge);
                return true;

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
                    bruteFlingTimer = Mathf.Max(bruteFlingTimer, delayBetweenMoves);
                    Enter(BruteState.Normal);
                }
                else if (wallAhead || timer <= 0f)
                {
                    Enter(BruteState.Stunned);   // missed
                }
                return true;
            }

            case BruteState.FlingWindUp:
            {
                FaceAndSwell(pos, dt, bruteFlingWindUp);
                if (timer > 0f) return true;

                Vector3 toCar = Flat(car.position - pos);
                if (!carCtrl.IsWrecked && toCar.magnitude <= bruteFlingRange)
                {
                    BruteFling(toCar.normalized);
                    cooldownTimer = Mathf.Max(cooldownTimer, delayBetweenMoves);
                    Enter(BruteState.Normal);
                }
                else Enter(BruteState.Stunned);   // missed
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

    private void FaceAndSwell(Vector3 pos, float dt, float duration)
    {
        Vector3 face = Flat(car.position - pos);
        if (face.sqrMagnitude > 0.001f) RotateTowards(face.normalized, dt);

        timer -= dt;
        float t = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));
        transform.localScale = baseScale * (1f + windUpSwell * t);
    }

    private bool ChargeReady(Vector3 pos)
    {
        if (!IsAware || cooldownTimer > 0f || carCtrl == null || carCtrl.IsWrecked) return false;
        float d = Flat(car.position - pos).magnitude;
        return d >= chargeMinRange && d <= chargeMaxRange;
    }

    private bool FlingReady(Vector3 pos)
    {
        if (!IsAware || bruteFlingTimer > 0f || carCtrl == null || carCtrl.IsWrecked) return false;
        return Flat(car.position - pos).magnitude <= bruteFlingRange;
    }

    private void Enter(BruteState next)
    {
        // shrink back after a telegraph
        if (bs == BruteState.WindUp || bs == BruteState.FlingWindUp) transform.localScale = baseScale;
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

            case BruteState.FlingWindUp:
                timer = bruteFlingWindUp;
                bruteFlingTimer = bruteFlingCooldown;
                Flash(bruteFlingColor, bruteFlingWindUp);   // yellow = "fling incoming"
                SetAnimTrigger("WindUp");
                break;

            case BruteState.Stunned:
                timer = stunnedTime;
                Flash(stunnedColor, 0.5f);             // blue = "vulnerable"
                SetAnimTrigger("Stunned");
                break;
        }
    }

    // charge: damage and shove only
    private void HitCar()
    {
        carCtrl.TakeDamage(chargeDamage);
        if (carRb != null)
            carRb.AddForce(chargeDir * chargeShove + Vector3.up * 2f, ForceMode.VelocityChange);
        CameraFollow.Shake(0.35f, 0.3f);
        SetAnimTrigger("Attack");
    }

    // separate move: throw the car up and turn it
    private void BruteFling(Vector3 away)
    {
        carCtrl.TakeDamage(bruteFlingDamage);
        float side = Random.value < 0.5f ? -1f : 1f;   // random spin direction
        Transform c = carCtrl.transform;
        carCtrl.Fling(away * 2f + Vector3.up * bruteFlingUp,
                      c.up * (bruteFlingSpin * side) + c.forward * (bruteFlingRoll * side));
        CameraFollow.Shake(0.45f, 0.35f);
        SetAnimTrigger("Attack");
    }

    protected override float ModifyIncomingDamage(float amount)
        => bs == BruteState.Stunned ? amount : amount * armorMultiplier;

    protected override bool CanBeStaggered => false;   // too heavy to be knocked around

    // don't paint over the telegraph / stun glow with the hit flash
    protected override bool SuppressHitFlash => bs != BruteState.Normal && bs != BruteState.Charge;

    protected override void OnDeath()
    {
        transform.localScale = baseScale;
        bs = BruteState.Normal;
    }
}