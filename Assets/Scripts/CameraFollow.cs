using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Camera Positioning")]
    [Tooltip("Distance behind the car.")]
    public float distance = 3f;
    [Tooltip("Height above the car.")]
    public float height = 1.8f;

    [Header("Smoothness")]
    [Tooltip("How smoothly the camera catches up to position (higher = faster).")]
    public float positionSmoothSpeed = 10f;
    [Tooltip("How smoothly the camera rotates to follow the car's heading.")]
    public float rotationSmoothSpeed = 10f;

    // ---- Camera shake (called by zombies when you hit them) ----
    private static CameraFollow instance;
    private float shakeTime, shakeDuration, shakeStrength;
    private Vector3 smoothPosition;   // where the camera would be without shake

    public static void Shake(float strength, float duration)
    {
        if (instance == null) return;
        // a bigger hit replaces a smaller one
        if (strength >= instance.shakeStrength * (instance.shakeTime / Mathf.Max(instance.shakeDuration, 0.0001f)))
        {
            instance.shakeStrength = strength;
            instance.shakeDuration = duration;
            instance.shakeTime = duration;
        }
    }

    private void Awake()
    {
        instance = this;
        smoothPosition = transform.position;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // 1. Calculate desired position behind the car's local rotation
        // We use -target.forward to position it behind the car
        Vector3 targetPosition = target.position - (target.forward * distance) + (Vector3.up * height);

        // Smoothly move the camera towards the target position
        smoothPosition = Vector3.Lerp(smoothPosition, targetPosition, positionSmoothSpeed * Time.deltaTime);
        transform.position = smoothPosition;

        // 2. Rotate the camera to look ahead at the car
        // Look slightly above the car's pivot point so it centers nicely on screen
        Vector3 lookAtTarget = target.position + (Vector3.up * 1f);
        Quaternion targetRotation = Quaternion.LookRotation(lookAtTarget - transform.position, Vector3.up);

        // Smoothly rotate toward the car's heading
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSmoothSpeed * Time.deltaTime);

        // 3. Shake on top (doesn't mess up the smoothing)
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTime / shakeDuration);
            transform.position = smoothPosition + Random.insideUnitSphere * shakeStrength * fade;
        }
    }
}