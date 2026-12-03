using UnityEngine;

/// SHY: runs away when the camera is pointed at it, sneaks up on you when you look away.
/// This replaces ZombieNew's roam/chase behaviour entirely. It keeps the body (health, death,
/// ground following, animation). Set Max Health 60, Attack Damage 7, Attack Interval 1.
public class ZombieNewShy : ZombieNew
{
    [Header("Shy movement")]
    public float sneakSpeed = 2.2f;
    public float fleeSpeed = 4.5f;

    [Header("Shy senses")]
    public float detectRange = 30f;
    [Tooltip("Stops running once it's this far away")]
    public float safeDistance = 25f;
    [Tooltip("How close to the center of the screen counts as 'staring' (degrees)")]
    public float stareAngle = 20f;

    [Header("Shy attack")]
    [Tooltip("Distance from the car's pivot at which it starts attacking")]
    public float attackRange = 2.8f;

    private enum ShyState { Idle, Sneak, Flee, Attack }
    private ShyState ss = ShyState.Idle;
    private Camera cam;

    protected override bool TakeOverBehaviour(ref Vector3 pos, float dt, out float animSpeed)
    {
        animSpeed = 0f;
        if (cam == null) cam = Camera.main;

        float dist = Flat(car.position - pos).magnitude;
        bool watched = IsBeingWatched();

        switch (ss)
        {
            case ShyState.Idle:
                if (watched && dist < safeDistance) Enter(ShyState.Flee);        // too close and you're looking
                else if (!watched && dist < detectRange) Enter(ShyState.Sneak);  // you looked away
                break;

            case ShyState.Sneak:
                if (watched) { Enter(ShyState.Flee); break; }
                if (dist <= attackRange) { Enter(ShyState.Attack); break; }
                Walk(ref pos, Flat(car.position - pos).normalized, sneakSpeed, dt);
                animSpeed = sneakSpeed / Mathf.Max(0.01f, fleeSpeed);
                break;

            case ShyState.Flee:
                if (!watched) { Enter(ShyState.Sneak); break; }
                if (dist > safeDistance) { Enter(ShyState.Idle); break; }
                Vector3 away = Flat(pos - car.position);
                if (away.sqrMagnitude < 0.0001f) away = Flat(transform.forward);
                Walk(ref pos, away.normalized, fleeSpeed, dt);
                animSpeed = 1f;
                break;

            case ShyState.Attack:
                Vector3 face = Flat(car.position - pos);
                if (face.sqrMagnitude > 0.001f) RotateTowards(face.normalized, dt);
                TryAttack(dt);
                if (watched) Enter(ShyState.Flee);
                else if (dist > attackRange * 1.3f) Enter(ShyState.Sneak);
                break;
        }
        return true;   // this zombie always overrides the normal roam/chase
    }

    private void Walk(ref Vector3 pos, Vector3 dir, float speed, float dt)
    {
        dir = AvoidWalls(pos, dir);
        pos += dir * speed * dt;
        RotateTowards(dir, dt);
    }

    // "Staring" = the camera is pointed at it (within stareAngle of the middle of the screen)
    private bool IsBeingWatched()
    {
        if (cam == null) return false;
        Vector3 toMe = transform.position - cam.transform.position;
        return Vector3.Angle(cam.transform.forward, toMe) < stareAngle;
    }

    private void Enter(ShyState next)
    {
        ss = next;
        if (next == ShyState.Flee)
        {
            Flash(Color.white, 0.3f);
            SetAnimTrigger("Flee");
        }
    }

    // A Stalker screamed: start sneaking over
    public override void HearAlert(Vector3 source)
    {
        if (ss == ShyState.Idle) Enter(ShyState.Sneak);
    }

    // Getting hit scares it off
    protected override void OnHurt(Vector3 hitVelocity) => Enter(ShyState.Flee);
}