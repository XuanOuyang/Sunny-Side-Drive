using UnityEngine;

// Anything the car can hurt by ramming it. The car's CarRamDamage script looks for this.
public interface IDamageable
{
    bool IsDead { get; }

    // <param name="amount">Damage to take.</param>
    // <param name="hitVelocity">Velocity of whatever hit it (used to send the body flying).</param>
    void TakeDamage(float amount, Vector3 hitVelocity);
}
