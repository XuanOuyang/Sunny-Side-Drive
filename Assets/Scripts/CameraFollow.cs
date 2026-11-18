using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera Positioning")]
    [Tooltip("Distance behind the car.")]
    public float distance = 6f;
    [Tooltip("Height above the car.")]
    public float height = 2.5f;

    [Header("Smoothness")]
    [Tooltip("How smoothly the camera catches up to position (higher = faster).")]
    public float positionSmoothSpeed = 10f;
    [Tooltip("How smoothly the camera rotates to follow the car's heading.")]
    public float rotationSmoothSpeed = 10f;

    private void LateUpdate()
    {
        if (target == null) return;

        // 1. Calculate desired position behind the car's local rotation
        // We use -target.forward to position it behind the car
        Vector3 targetPosition = target.position - (target.forward * distance) + (Vector3.up * height);

        // Smoothly move the camera towards the target position
        transform.position = Vector3.Lerp(transform.position, targetPosition, positionSmoothSpeed * Time.deltaTime);

        // 2. Rotate the camera to look ahead at the car
        // Look slightly above the car's pivot point so it centers nicely on screen
        Vector3 lookAtTarget = target.position + (Vector3.up * 1f);
        Quaternion targetRotation = Quaternion.LookRotation(lookAtTarget - transform.position, Vector3.up);
        
        // Smoothly rotate toward the car's heading
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSmoothSpeed * Time.deltaTime);
    }
}