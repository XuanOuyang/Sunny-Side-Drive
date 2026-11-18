using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Movement Stats")]
    public float moveSpeed = 15f;
    public float turnSpeed = 100f;
    
    [Header("Game Stats for Saving")]
    public float currentHealth = 100f;
    public float currentFuel = 100f;

    private Rigidbody rb;
    private float moveInput;
    private float turnInput;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true; // Keep the car upright
    }

    private void Update()
    {
        // Grab basic input (WASD or Arrow keys)
        moveInput = Input.GetAxis("Vertical"); // W/S or Up/Down
        turnInput = Input.GetAxis("Horizontal"); // A/D or Left/Right
    }

    private void FixedUpdate()
    {
        // Move forward/backward
        Vector3 moveDirection = transform.forward * moveInput * moveSpeed * Time.fixedDeltaTime;
        rb.MovePosition(rb.position + moveDirection);

        // Turn left/right
        float turn = turnInput * turnSpeed * Time.fixedDeltaTime;
        Quaternion turnRotation = Quaternion.Euler(0f, turn, 0f);
        rb.MoveRotation(rb.rotation * turnRotation);
    }

    // Methods to hook into your save system later
    public void SetHealth(float health) => currentHealth = health;
    public void SetFuel(float fuel) => currentFuel = fuel;
}