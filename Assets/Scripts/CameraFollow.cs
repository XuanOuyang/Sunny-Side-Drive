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

    [Header("Reverse view")]
    [Tooltip("Swing the camera around to face backward while reversing, so you can see where you're going")]
    public bool flipWhenReversing = true;
    [Tooltip("Backward speed (km/h) that counts as reversing")]
    public float reverseSpeedKmh = 5f;
    [Tooltip("Seconds of reversing before the camera swings around (so small bumps backward don't flip it)")]
    public float reverseDelay = 0.4f;
    [Tooltip("How fast the camera swings around. 2 = about half a second")]
    public float flipSpeed = 2f;

    private Rigidbody targetRb;
    private float reverseTimer;
    private bool flipped;
    private float flipAmount;   // 0 = behind the car, 1 = in front looking back

    // Camera shake (called by zombies when you hit them) 
    private static CameraFollow instance;
    private float shakeTime, shakeDuration, shakeStrength;
    private Vector3 smoothPosition;   // where the camera would be without shake

    public static void Shake(float strength, float duration)
    {
        if (instance == null || !GameSettings.ScreenShake) return;   // can be turned off in Settings
        // a bigger hit replaces a smaller one
        if (strength >= instance.shakeStrength * (instance.shakeTime / Mathf.Max(instance.shakeDuration, 0.0001f)))
        {
            instance.shakeStrength = strength;
            instance.shakeDuration = duration;
            instance.shakeTime = duration;
        }
    }

    private void UpdateReverseView()
    {
        if (targetRb == null) targetRb = target.GetComponentInParent<Rigidbody>();
        float forwardSpeed = targetRb != null ? Vector3.Dot(targetRb.linearVelocity, target.forward) : 0f;

        if (!flipWhenReversing)
        {
            flipped = false;
        }
        else if (!flipped)
        {
            // flip after reversing for a moment
            reverseTimer = forwardSpeed < -reverseSpeedKmh / 3.6f ? reverseTimer + Time.deltaTime : 0f;
            if (reverseTimer > reverseDelay) flipped = true;
        }
        else if (forwardSpeed > 0.5f)
        {
            // flip back once you drive forward again (stays flipped while stopped)
            flipped = false;
            reverseTimer = 0f;
        }

        flipAmount = Mathf.MoveTowards(flipAmount, flipped ? 1f : 0f, flipSpeed * Time.deltaTime);
    }

    private void Awake()
    {
        instance = this;
        smoothPosition = transform.position;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Reverse camera
        UpdateReverseView();
        float eased = flipAmount * flipAmount * (3f - 2f * flipAmount);                    // smooth start and stop
        Vector3 viewForward = Quaternion.AngleAxis(180f * eased, Vector3.up) * target.forward; // orbits around the side

        Vector3 targetPosition = target.position - (viewForward * distance) + (Vector3.up * height);

        smoothPosition = Vector3.Lerp(smoothPosition, targetPosition, positionSmoothSpeed * Time.deltaTime);
        transform.position = smoothPosition;

        Vector3 lookAtTarget = target.position + (Vector3.up * 1f);
        Quaternion targetRotation = Quaternion.LookRotation(lookAtTarget - transform.position, Vector3.up);

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSmoothSpeed * Time.deltaTime);

        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float fade = Mathf.Clamp01(shakeTime / shakeDuration);
            transform.position = smoothPosition + Random.insideUnitSphere * shakeStrength * fade;
        }
    }
}