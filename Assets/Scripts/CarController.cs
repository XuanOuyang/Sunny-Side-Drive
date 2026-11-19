using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    // ───────────────────────── Inspector ─────────────────────────
    [Header("Wheels (separate objects, colliders on them are disabled automatically)")]
    public Transform frontLeftWheel;
    public Transform frontRightWheel;
    public Transform rearLeftWheel;
    public Transform rearRightWheel;
    [Tooltip("0 = measure automatically from the wheel mesh")]
    public float wheelRadiusOverride = 0f;

    [Header("Ground")]
    public LayerMask groundLayers = ~0;

    [Header("Mass distribution")]
    [Range(0.3f, 0.7f)] public float frontWeightShare = 0.5f;
    [Tooltip("Height of the center of mass above the axle line")]
    public float centerOfMassHeight = 0.1f;

    [Header("Suspension")]
    public float suspensionRestLength = 0.35f;   // wheel hangs this far below its mount when airborne
    public float suspensionFrequency = 1.8f;     // Hz, higher = stiffer
    [Range(0.2f, 1.2f)] public float dampingRatio = 0.6f;
    public float antiRollStiffness = 15000f;     // N per metre of left/right difference
    public float bumpStopLength = 0.05f;

    [Header("Drivetrain")]
    public float enginePowerKw = 110f;
    public float maxDriveForce = 8000f;          // total N at the wheels
    public float maxSpeedKmh = 160f;
    public float maxReverseSpeedKmh = 40f;
    [Range(0f, 1f)] public float frontDriveShare = 0.5f;  // 0 = RWD, 0.5 = 4WD, 1 = FWD
    public float throttleResponse = 8f;

    [Header("Brakes")]
    public float maxBrakeForce = 16000f;         // total N
    [Range(0f, 1f)] public float frontBrakeShare = 0.6f;
    public float coastingResistance = 600f;      // engine braking + rolling resistance, total N
    public bool holdWhenStopped = true;         // stays put on slopes when no input

    [Header("Steering")]
    public float maxSteerAngle = 32f;
    public float highSpeedSteerAngle = 6f;
    public float highSpeedKmh = 120f;
    public float steerRate = 140f;               // deg/s
    public float steerReturnRate = 200f;         // deg/s

    [Header("Tires")]
    public float tireFriction = 1.1f;            // ~1.0 dry asphalt, lower = slippery
    [Range(0.1f, 1f)] public float slipStiffness = 0.5f; // lower = softer, higher = snappier

    [Header("Aerodynamics")]
    public float dragCoefficient = 0.45f;        // N per (m/s)^2
    public float downforceCoefficient = 0.3f;

    [Header("Input / Debug")]
    public bool useBuiltInInput = true;
    public bool showDebugHUD = true;

    [Header("Game Stats for Saving")]
    public float currentHealth = 100f;
    public float currentFuel = 100f;

    public float SpeedKmh => Mathf.Abs(forwardSpeed) * 3.6f;

    // ───────────────────────── Internals ─────────────────────────
    private class Wheel
    {
        public Transform pivot;
        public bool front, left;
        public float radius, cornerMass, springK, damper;
        public Vector3 centerLocal;   // static wheel centre, car space
        public Vector3 anchorLocal;   // top of suspension, car space

        public bool grounded;
        public float length, prevLength, visualLength;
        public float load;
        public Vector3 hub, normal;
        public float steerDeg, spinDeg, spinSpeed;
    }

    private Rigidbody rb;
    private Wheel[] wheels;
    private Wheel fl, fr, rl, rr;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[8];

    private float wheelBase, trackWidth;
    private float rawThrottle, rawSteer, throttle, steerAngle;
    private bool handbrake, recoverRequested;
    private float forwardSpeed, speed;
    private float driveInput, brakeInput, driveForce;
    private int groundedCount;

    // ───────────────────────── Setup ─────────────────────────
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (rb.isKinematic) Debug.LogError("Rigidbody 'Is Kinematic' must be OFF.", this);
        if (rb.mass < 500f) Debug.LogWarning("Rigidbody mass is " + rb.mass + ". Set it to about 1300 for these defaults.", this);
        if ((transform.lossyScale - Vector3.one).sqrMagnitude > 0.001f)
            Debug.LogWarning("Car root scale should be (1,1,1). Scale the model on a child instead.", this);

        if (groundLayers.value == 0)
        {
            groundLayers = ~0;
            Debug.LogWarning("Ground Layers was 'Nothing', using 'Everything' instead.", this);
        }

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        if (!BuildWheels())
        {
            enabled = false;
            return;
        }
    }

    private bool BuildWheels()
    {
        Transform[] sources = { frontLeftWheel, frontRightWheel, rearLeftWheel, rearRightWheel };
        wheels = new Wheel[4];

        for (int i = 0; i < 4; i++)
        {
            if (sources[i] == null)
            {
                Debug.LogError("A wheel slot is empty on " + name + ". Assign all 4 wheels.", this);
                return false;
            }

            Wheel w = new Wheel();
            Bounds b;
            if (TryGetLocalBounds(sources[i], out b))
            {
                w.centerLocal = b.center;
                Vector3 e = b.extents;
                // Median extent = tire radius, whichever axis the axle is on
                w.radius = e.x + e.y + e.z
                    - Mathf.Min(e.x, Mathf.Min(e.y, e.z))
                    - Mathf.Max(e.x, Mathf.Max(e.y, e.z));
            }
            else
            {
                w.centerLocal = transform.InverseTransformPoint(sources[i].position);
                w.radius = 0.3f;
                Debug.LogWarning(sources[i].name + " has no MeshFilter, using radius 0.3. Set Wheel Radius Override.", this);
            }
            if (wheelRadiusOverride > 0f) w.radius = wheelRadiusOverride;
            wheels[i] = w;
        }

        // Work out which wheel is front/rear and left/right from where they actually sit
        float avgX = 0f, avgZ = 0f;
        foreach (Wheel w in wheels) { avgX += w.centerLocal.x; avgZ += w.centerLocal.z; }
        avgX *= 0.25f; avgZ *= 0.25f;

        int fronts = 0, lefts = 0;
        float frontZ = 0f, rearZ = 0f, leftX = 0f, rightX = 0f;
        foreach (Wheel w in wheels)
        {
            w.front = w.centerLocal.z > avgZ;
            w.left = w.centerLocal.x < avgX;
            if (w.front) { fronts++; frontZ += w.centerLocal.z; } else rearZ += w.centerLocal.z;
            if (w.left) { lefts++; leftX += w.centerLocal.x; } else rightX += w.centerLocal.x;
        }
        if (fronts != 2 || lefts != 2)
        {
            Debug.LogError("The 4 wheels must form a 2x2 layout (2 front/2 rear, 2 left/2 right) in the car's local space.", this);
            return false;
        }
        frontZ *= 0.5f; rearZ *= 0.5f; leftX *= 0.5f; rightX *= 0.5f;
        wheelBase = frontZ - rearZ;
        trackWidth = rightX - leftX;

        // Suspension tuning from mass
        float g = Physics.gravity.magnitude;
        float omega = 2f * Mathf.PI * suspensionFrequency;
        float sag = g / (omega * omega);
        float staticLength = Mathf.Max(bumpStopLength + 0.02f, suspensionRestLength - sag);

        for (int i = 0; i < 4; i++)
        {
            Wheel w = wheels[i];
            Transform src = sources[i];

            w.cornerMass = rb.mass * (w.front ? frontWeightShare : 1f - frontWeightShare) * 0.5f;
            w.springK = w.cornerMass * omega * omega;
            w.damper = 2f * dampingRatio * Mathf.Sqrt(w.springK * w.cornerMass);
            w.anchorLocal = w.centerLocal + Vector3.up * staticLength;
            w.length = w.prevLength = w.visualLength = staticLength;

            // Car-aligned pivot that we move, steer and spin
            GameObject p = new GameObject(src.name + "_Pivot");
            w.pivot = p.transform;
            w.pivot.SetParent(transform, false);
            w.pivot.localPosition = w.centerLocal;
            w.pivot.localRotation = Quaternion.identity;
            src.SetParent(w.pivot, true);

            // Wheels must not have their own physics
            foreach (Collider c in src.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (Rigidbody r in src.GetComponentsInChildren<Rigidbody>()) Destroy(r);

            if (w.front) { if (w.left) fl = w; else fr = w; }
            else { if (w.left) rl = w; else rr = w; }
        }

        // Center of mass relative to the wheels
        float axleY = 0f;
        foreach (Wheel w in wheels) axleY += w.centerLocal.y;
        axleY *= 0.25f;
        rb.centerOfMass = new Vector3(avgX, axleY + centerOfMassHeight, rearZ + frontWeightShare * wheelBase);

        Debug.Log("Car ready: wheel radius " + wheels[0].radius.ToString("0.00") + " m, wheelbase "
                  + wheelBase.ToString("0.00") + " m, track " + trackWidth.ToString("0.00") + " m.", this);
        return true;
    }

    private bool TryGetLocalBounds(Transform wheel, out Bounds result)
    {
        result = new Bounds();
        bool found = false;
        Matrix4x4 toCar = transform.worldToLocalMatrix;

        foreach (MeshFilter mf in wheel.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = toCar * mf.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (c & 1) == 0 ? -1f : 1f,
                    (c & 2) == 0 ? -1f : 1f,
                    (c & 4) == 0 ? -1f : 1f));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!found) { result = new Bounds(p, Vector3.zero); found = true; }
                else result.Encapsulate(p);
            }
        }
        return found;
    }

    // ───────────────────────── Input ─────────────────────────
    private void Update()
    {
        if (useBuiltInInput) ReadInput();
    }

    /// <summary>Call this from your own input code if useBuiltInInput is off.</summary>
    public void SetInput(float throttleInput, float steerInput, bool handbrakeInput)
    {
        rawThrottle = Mathf.Clamp(throttleInput, -1f, 1f);
        rawSteer = Mathf.Clamp(steerInput, -1f, 1f);
        handbrake = handbrakeInput;
    }

    private void ReadInput()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        Keyboard k = Keyboard.current;
        if (k == null) return;
        rawThrottle = Axis(k.wKey.isPressed || k.upArrowKey.isPressed, k.sKey.isPressed || k.downArrowKey.isPressed);
        rawSteer = Axis(k.dKey.isPressed || k.rightArrowKey.isPressed, k.aKey.isPressed || k.leftArrowKey.isPressed);
        handbrake = k.spaceKey.isPressed;
        if (k.rKey.wasPressedThisFrame) recoverRequested = true;
#else
        rawThrottle = Input.GetAxisRaw("Vertical");
        rawSteer = Input.GetAxisRaw("Horizontal");
        handbrake = Input.GetKey(KeyCode.Space);
        if (Input.GetKeyDown(KeyCode.R)) recoverRequested = true;
#endif
    }

    private static float Axis(bool positive, bool negative)
    {
        return (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }

    // ───────────────────────── Physics ─────────────────────────
    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 up = transform.up;

        if (recoverRequested) { Recover(); recoverRequested = false; }

        Vector3 vel = rb.GetPointVelocity(rb.worldCenterOfMass);
        speed = vel.magnitude;
        forwardSpeed = Vector3.Dot(vel, transform.forward);

        // Settle residual tilt when resting on a side at near-zero speed
        if (Mathf.Abs(up.y) < 0.35f && speed < 0.25f)
        {
            rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, Vector3.zero, 10f * dt);
        }

        UpdateSteering(dt);
        throttle = Mathf.MoveTowards(throttle, rawThrottle, throttleResponse * dt);
        ComputeDrive();

        // 1) Suspension
        groundedCount = 0;
        foreach (Wheel w in wheels)
        {
            Suspension(w, dt, up);
            if (w.grounded) groundedCount++;
        }
        AntiRoll(fl, fr);
        AntiRoll(rl, rr);

        foreach (Wheel w in wheels)
        {
            if (!w.grounded) continue;
            w.load = Mathf.Max(0f, w.load);
            rb.AddForceAtPosition(up * w.load, w.hub);
        }

        // 2) Tires
        foreach (Wheel w in wheels)
        {
            if (w.grounded) Tire(w, dt);
            else w.spinSpeed = Mathf.MoveTowards(w.spinSpeed, 0f, 8f * dt);
        }

        // 3) Aerodynamics
        if (speed > 0.1f)
            rb.AddForce(-vel.normalized * dragCoefficient * speed * speed);
        if (groundedCount > 0)
            rb.AddForce(-up * downforceCoefficient * speed * speed);
    }

    private void UpdateSteering(float dt)
    {
        float t = Mathf.InverseLerp(0f, highSpeedKmh / 3.6f, Mathf.Abs(forwardSpeed));
        float maxAngle = Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, t);
        float target = rawSteer * maxAngle;
        float rate = Mathf.Abs(target) < Mathf.Abs(steerAngle) ? steerReturnRate : steerRate;
        steerAngle = Mathf.MoveTowards(steerAngle, target, rate * dt);

        // Ackermann: the inside front wheel turns more than the outside one
        float a = Mathf.Abs(steerAngle);
        float inner = a, outer = a;
        if (a > 0.01f && wheelBase > 0.01f)
        {
            float tn = Mathf.Tan(a * Mathf.Deg2Rad);
            float half = 0.5f * trackWidth;
            inner = Mathf.Atan(wheelBase * tn / Mathf.Max(0.01f, wheelBase - half * tn)) * Mathf.Rad2Deg;
            outer = Mathf.Atan(wheelBase * tn / (wheelBase + half * tn)) * Mathf.Rad2Deg;
        }
        bool turningRight = steerAngle > 0f;
        foreach (Wheel w in wheels)
        {
            if (!w.front) { w.steerDeg = 0f; continue; }
            bool isInner = turningRight ? !w.left : w.left;
            float mag = isInner ? inner : outer;
            w.steerDeg = turningRight ? mag : -mag;
        }
    }

    private void ComputeDrive()
    {
        float t = throttle;
        bool opposing = Mathf.Abs(t) > 0.05f && Mathf.Abs(forwardSpeed) > 0.5f
                        && Mathf.Sign(t) != Mathf.Sign(forwardSpeed);

        brakeInput = opposing ? Mathf.Abs(t) : 0f;
        driveInput = t;
        driveForce = 0f;

        if (Mathf.Abs(driveInput) > 0.01f)
        {
            bool reverse = driveInput < 0f;
            float limit = (reverse ? maxReverseSpeedKmh : maxSpeedKmh) / 3.6f;
            float v = Mathf.Abs(forwardSpeed);
            float available = Mathf.Min(maxDriveForce, enginePowerKw * 1000f / Mathf.Max(v, 1f));
            float taper = opposing ? 1f : Mathf.Clamp01((limit - v) / (limit * 0.08f));
            driveForce = driveInput * available * taper * (reverse ? 0.6f : 1f);
        }
    }

    private void Suspension(Wheel w, float dt, Vector3 up)
    {
        Vector3 anchor = transform.TransformPoint(w.anchorLocal);
        float rayLength = suspensionRestLength + w.radius;

        w.grounded = false;
        w.load = 0f;

        int count = Physics.RaycastNonAlloc(anchor, -up, hitBuffer, rayLength, groundLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        RaycastHit bestHit = default(RaycastHit);
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (h.collider.attachedRigidbody == rb) continue;   // ignore the car itself
            if (h.distance < best) { best = h.distance; bestHit = h; }
        }

        if (best == float.MaxValue)
        {
            w.length = w.prevLength = suspensionRestLength;
            w.hub = anchor - up * w.length;
            return;
        }

        w.grounded = true;
        w.normal = bestHit.normal;
        w.length = Mathf.Clamp(best - w.radius, 0f, suspensionRestLength);
        w.hub = anchor - up * w.length;

        float compressionSpeed = (w.prevLength - w.length) / dt;
        float force = w.springK * (suspensionRestLength - w.length) + w.damper * compressionSpeed;
        if (w.length < bumpStopLength)
            force += w.springK * 8f * (bumpStopLength - w.length);

        w.load = force;
        w.prevLength = w.length;
    }

    private void AntiRoll(Wheel a, Wheel b)
    {
        float compA = a.grounded ? suspensionRestLength - a.length : 0f;
        float compB = b.grounded ? suspensionRestLength - b.length : 0f;
        float diff = (compA - compB) * antiRollStiffness;
        if (a.grounded) a.load += diff;
        if (b.grounded) b.load -= diff;
    }

    private void Tire(Wheel w, float dt)
    {
        Quaternion steer = Quaternion.AngleAxis(w.steerDeg, transform.up);
        Vector3 fwd = Vector3.ProjectOnPlane(steer * transform.forward, w.normal);
        if (fwd.sqrMagnitude < 1e-4f) return;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(w.normal, fwd);

        Vector3 pointVel = rb.GetPointVelocity(w.hub);
        float vLong = Vector3.Dot(pointVel, fwd);
        float vLat = Vector3.Dot(pointVel, right);

        float maxF = tireFriction * w.load;
        float k = w.cornerMass / dt * slipStiffness;
        float stopForce = -vLong * k;       // force that would stop this wheel rolling
        bool locked = handbrake && !w.front;
        float fx;

        float share = w.front ? frontDriveShare : 1f - frontDriveShare;
        float wheelDriveForce = driveForce * share * 0.5f;

        if (locked)
        {
            fx = stopForce;                 // friction circle limits it
        }
        else if (brakeInput > 0.01f)
        {
            float brakeShare = w.front ? frontBrakeShare : 1f - frontBrakeShare;
            float limit = maxBrakeForce * brakeShare * 0.5f * brakeInput;
            fx = Mathf.Clamp(stopForce, -limit, limit);

            // Blend in drive force at low speeds so the car reverses direction without stalling
            if (Mathf.Abs(driveInput) > 0.01f && Mathf.Abs(vLong) < 3f)
            {
                float lowSpeedBlend = 1f - (Mathf.Abs(vLong) / 3f);
                fx += wheelDriveForce * lowSpeedBlend;
            }
        }
        else if (Mathf.Abs(driveInput) > 0.01f)
        {
            fx = wheelDriveForce;
        }
        else
        {
            float limit = coastingResistance * 0.25f;
            if (holdWhenStopped && speed < 0.5f) limit = maxF;
            fx = Mathf.Clamp(stopForce, -limit, limit);
        }

        float fy = -vLat * k;               // resists sliding sideways

        // Friction circle: driving/braking and cornering share the same grip
        Vector2 f = new Vector2(fx, fy);
        if (f.sqrMagnitude > maxF * maxF) f = f.normalized * maxF;

        rb.AddForceAtPosition(fwd * f.x + right * f.y, w.hub);

        w.spinSpeed = locked ? 0f : vLong / w.radius;
    }

   public void Recover()
{
    float upOffset = 0.5f;
    float forwardOffset = 0.25f;

    Vector3 facingFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
    if (facingFlat.sqrMagnitude < 0.0001f)
    {
        facingFlat = Vector3.forward;
    }

    rb.position = rb.position + Vector3.up * upOffset + facingFlat * forwardOffset;
    rb.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    rb.linearVelocity = Vector3.zero;
}

    // ───────────────────────── Visuals ─────────────────────────
    private void LateUpdate()
    {
        if (wheels == null) return;
        float dt = Time.deltaTime;
        float smooth = 1f - Mathf.Exp(-25f * dt);

        foreach (Wheel w in wheels)
        {
            w.visualLength = Mathf.Lerp(w.visualLength, w.length, smooth);
            w.spinDeg = Mathf.Repeat(w.spinDeg + w.spinSpeed * Mathf.Rad2Deg * dt, 360f);
            w.pivot.localPosition = w.anchorLocal - Vector3.up * w.visualLength;
            w.pivot.localRotation = Quaternion.Euler(0f, w.steerDeg, 0f) * Quaternion.Euler(w.spinDeg, 0f, 0f);
        }
    }

    private void OnGUI()
    {
        if (!showDebugHUD || wheels == null) return;
        GUI.Label(new Rect(10f, 10f, 420f, 50f),
            "Speed: " + SpeedKmh.ToString("0") + " km/h\nWheels on ground: " + groundedCount + "/4");
    }

    private void OnDrawGizmosSelected()
    {
        if (wheels == null) return;
        foreach (Wheel w in wheels)
        {
            Gizmos.color = w.grounded ? Color.green : Color.red;
            Gizmos.DrawLine(transform.TransformPoint(w.anchorLocal), w.hub);
            Gizmos.DrawWireSphere(w.hub, w.radius);
        }
    }

    public void SetHealth(float health) => currentHealth = health;
    public void SetFuel(float fuel) => currentFuel = fuel;
}