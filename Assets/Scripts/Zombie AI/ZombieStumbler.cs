using UnityEngine;

/// STUMBLER: a ZombieNew that keeps tripping while it chases. While it's on the ground it takes
/// DOUBLE damage, so you can run it over while it's down.
/// Suggested ZombieNew values: Max Health 80, Move Speed 4.2, Roam Speed Multiplier 0.24,
/// Sight Range 14, Hearing Range 14, View Angle 360 (so it only notices you up close).
public class ZombieNewStumbler : ZombieNew
{
    [Header("Clumsiness")]
    [Tooltip("Chance per second of tripping while chasing")]
    [Range(0f, 1f)] public float tripChancePerSecond = 0.25f;
    [Tooltip("Doesn't trip when it's already this close to the car (so it can still attack)")]
    public float tripMinDistance = 4f;
    [Tooltip("Getting hit (but not killed) knocks it over this often")]
    [Range(0f, 1f)] public float fallWhenHitChance = 1f;
    public float fallenTime = 2.5f;
    public float getUpTime = 0.8f;
    public float fallenDamageMultiplier = 2f;
    public Color fallColor = new Color(0.4f, 0.6f, 1f);

    private enum StumbleState { Normal, Fallen, GettingUp }
    private StumbleState ss = StumbleState.Normal;
    private float timer;
    private Quaternion uprightRotation, fallenRotation;

    protected override bool TakeOverBehaviour(ref Vector3 pos, float dt, out float animSpeed)
    {
        animSpeed = 0f;

        switch (ss)
        {
            case StumbleState.Normal:
                if (IsChasing && Flat(car.position - pos).magnitude > tripMinDistance
                    && Random.value < tripChancePerSecond * dt)
                {
                    Enter(StumbleState.Fallen);
                    return true;
                }
                return false;

            case StumbleState.Fallen:
                // tip over quickly, then lie there
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, fallenRotation, 12f * dt));
                timer -= dt;
                if (timer <= 0f) Enter(StumbleState.GettingUp);
                return true;

            case StumbleState.GettingUp:
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, uprightRotation, 6f * dt));
                timer -= dt;
                if (timer <= 0f)
                {
                    rb.MoveRotation(uprightRotation);
                    ss = StumbleState.Normal;
                }
                return true;
        }
        return false;
    }

    private void Enter(StumbleState next)
    {
        ss = next;
        switch (next)
        {
            case StumbleState.Fallen:
                Vector3 facing = Flat(transform.forward);
                if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
                uprightRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
                fallenRotation = uprightRotation * Quaternion.Euler(85f, 0f, 0f);
                timer = fallenTime;
                Flash(fallColor, 0.4f);
                SetAnimTrigger("Fall");
                break;

            case StumbleState.GettingUp:
                timer = getUpTime;
                SetAnimTrigger("GetUp");
                break;
        }
    }

    // Double damage while lying on the ground
    protected override float ModifyIncomingDamage(float amount)
        => ss == StumbleState.Fallen ? amount * fallenDamageMultiplier : amount;

    // The fall is its reaction to being hit, so no extra stagger push
    protected override bool CanBeStaggered => false;

    protected override void OnHurt(Vector3 hitVelocity)
    {
        if (ss == StumbleState.Normal && Random.value < fallWhenHitChance)
            Enter(StumbleState.Fallen);
    }
}