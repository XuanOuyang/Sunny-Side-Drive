using UnityEngine;
using ithappy.Animals_FREE;

[RequireComponent(typeof(CreatureMover))]
public class CreatureFleeCar : MonoBehaviour
{
    [Header("Senses")]
    [Tooltip("Starts running when the car is closer than this (and visible)")]
    public float seeRange = 30f;
    [Tooltip("Keeps running until the car is farther than this. Keep it bigger than See Range")]
    public float safeRange = 45f;
    public bool requireLineOfSight = true;
    public float eyeHeight = 1f;

    [Header("Fleeing")]
    public bool run = true;
    [Tooltip("How far ahead it checks for walls and obstacles")]
    public float avoidDistance = 2f;

    public bool IsFleeing { get; private set; }

    private CreatureMover mover;
    private CarController car;
    private Rigidbody carRb;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };

    private void Awake()
    {
        mover = GetComponent<CreatureMover>();
    }

    private void Start()
    {
        car = FindFirstObjectByType<CarController>();
        if (car != null) carRb = car.GetComponent<Rigidbody>();
    }

    private void Update()
    {
        Vector3 pos = transform.position;
        Vector3 lookAhead = pos + transform.forward * 10f;

        if (car == null)
        {
            mover.SetInput(Vector2.zero, lookAhead, false, false);
            return;
        }

        Vector3 away = pos - car.transform.position;
        away.y = 0f;
        float dist = away.magnitude;

        if (!IsFleeing && dist < seeRange && CanSeeCar(dist)) IsFleeing = true;
        else if (IsFleeing && dist > safeRange) IsFleeing = false;

        if (!IsFleeing || dist < 0.01f)
        {
            // Idle: no movement, keep looking where it's already facing
            mover.SetInput(Vector2.zero, lookAhead, false, false);
            return;
        }

        Vector3 dir = AvoidObstacles(pos, away / dist);

        // CreatureMover (Space.Self) moves "forward" toward its target point,
        // so put the target ahead of us in the flee direction and push forward.
        mover.SetInput(new Vector2(0f, 1f), pos + dir * 10f, run, false);
    }

    private bool CanSeeCar(float dist)
    {
        if (!requireLineOfSight) return true;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 toCar = (car.transform.position + Vector3.up * 0.5f) - eye;
        int n = Physics.RaycastNonAlloc(eye, toCar.normalized, hits, toCar.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(transform) || IsCar(c)) continue;
            return false;
        }
        return true;
    }

    // If something solid is in the way, try turning left or right
    private Vector3 AvoidObstacles(Vector3 pos, Vector3 dir)
    {
        Vector3 from = pos + Vector3.up * 0.5f;
        foreach (float a in angles)
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * dir;
            if (!Blocked(from, d)) return d;
        }
        return dir;
    }

    private bool Blocked(Vector3 from, Vector3 dir)
    {
        int n = Physics.RaycastNonAlloc(from, dir, hits, avoidDistance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(transform) || IsCar(c)) continue;
            return true;
        }
        return false;
    }

    private bool IsCar(Collider c) => carRb != null && c.attachedRigidbody == carRb;
}