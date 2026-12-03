using UnityEngine;

/// STALKER: a ZombieNew that screams when it first spots the car (or gets hit),
/// waking every zombie nearby, then hunts you down.
/// Suggested ZombieNew values: Max Health 120, Move Speed 3.4, Sight Range 35.
public class ZombieNewStalker : ZombieNew
{
    [Header("Stalker alert")]
    [Tooltip("How long it stands and screams before chasing")]
    public float alertDuration = 1f;
    [Tooltip("Other zombies inside this radius are alerted by the scream")]
    public float screamRadius = 25f;
    public Color alertColor = new Color(1f, 0.9f, 0.2f);   // yellow = "I see you"

    private bool alerted;       // already screamed for this hunt
    private bool inAlert;
    private bool hasScreamed;
    private float timer;

    protected override bool TakeOverBehaviour(ref Vector3 pos, float dt, out float animSpeed)
    {
        animSpeed = 0f;

        // Back to roaming: arm the scream again for the next time it spots you
        if (!IsChasing) { alerted = false; return false; }

        if (!inAlert)
        {
            if (alerted) return false;   // already screamed: normal chase

            alerted = true;
            inAlert = true;
            hasScreamed = false;
            timer = alertDuration;
            Flash(alertColor, alertDuration);
            SetAnimTrigger("Alert");
        }

        // Telegraph: stand still, face the car, scream halfway through
        Vector3 face = Flat(car.position - pos);
        if (face.sqrMagnitude > 0.001f) RotateTowards(face.normalized, dt);

        timer -= dt;
        if (!hasScreamed && timer <= alertDuration * 0.5f) Scream();
        if (timer <= 0f) inAlert = false;
        return true;
    }

    private void Scream()
    {
        hasScreamed = true;
        SetAnimTrigger("Scream");

        Collider[] nearby = Physics.OverlapSphere(transform.position, screamRadius, ~0, QueryTriggerInteraction.Collide);
        foreach (Collider c in nearby)
        {
            ZombieBase oldType = c.GetComponentInParent<ZombieBase>();
            if (oldType != null && !oldType.IsDead) oldType.HearAlert(transform.position);

            ZombieNew newType = c.GetComponentInParent<ZombieNew>();
            if (newType != null && newType != this && !newType.IsDead) newType.HearAlert(transform.position);
        }
    }

    // Woken by another Stalker's scream: go straight to hunting, don't scream again
    public override void HearAlert(Vector3 source)
    {
        base.HearAlert(source);
        alerted = true;
    }
}