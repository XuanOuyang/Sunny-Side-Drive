using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DeathZone : MonoBehaviour
{
    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return;

        CarController car = rb.GetComponent<CarController>();
        if (car == null || car.IsWrecked) return;

        car.TakeDamage(car.currentSANITY); // sets SANITY to 0
    }
}