using UnityEngine;

public class ZombieDummy : MonoBehaviour
{
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            Debug.Log("Zombie hit by player vehicle!");
            Destroy(gameObject); // Pop the zombie when run over
        }
    }
}