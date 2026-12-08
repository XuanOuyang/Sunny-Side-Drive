using UnityEngine;

// In-world damage feedback (diegetic UI - for the extra credit thing): the car itself shows how hurt it is, no HUD needed.
[RequireComponent(typeof(CarController))]
public class CarDamageEffects : MonoBehaviour
{
    [Header("Where things go (relative to the car)")]
    public Vector3 smokeOffset = new Vector3(0f, 0.35f, 0.55f);
    [Tooltip("Finds the back of the car body and puts the taillights there. Turn off to use Taillight Offset instead.")]
    public bool autoPlaceTaillights = true;
    [Tooltip("Right taillight position (used when auto place is off). The left one is mirrored (x flipped).")]
    public Vector3 taillightOffset = new Vector3(0.25f, 0.25f, -1.0f);

    [Header("When it kicks in (fraction of max SANITY)")]
    [Range(0f, 1f)] public float smokeStartsAt = 0.5f;
    [Range(0f, 1f)] public float criticalAt = 0.25f;

    [Header("Smoke")]
    [Tooltip("Optional. Leave empty and a simple one is made. If the smoke shows up pink, assign a URP Particles/Unlit material here.")]
    public Material particleMaterial;
    public float lightSmokeRate = 6f;
    public float heavySmokeRate = 40f;

    [Header("Taillight toggle")]
    [Tooltip("Untick to have no taillights. Set before pressing Play.")]
    public bool useTaillights = true;
    [Header("Taillights")]
    public Color taillightColor = new Color(1f, 0.12f, 0.1f);
    [Tooltip("Size of each taillight (width, height, depth)")]
    public Vector3 taillightSize = new Vector3(0.16f, 0.08f, 0.03f);
    [Tooltip("Red glow on the ground behind the car")]
    public float glowIntensity = 1.5f;
    public float glowRange = 3f;

    private CarController car;
    private ParticleSystem smoke, sparks, tailSparks;
    private Light leftLight, rightLight;
    private Renderer leftBulb, rightBulb;
    private float sparkTimer, tailSparkTimer;
    private bool leftDead;

    private void Start()
    {
        car = GetComponent<CarController>();
        if (particleMaterial == null) particleMaterial = MakeParticleMaterial();

        smoke = MakeSmoke();
        sparks = MakeSparks();

        if (!useTaillights) return;

        Vector3 tail = autoPlaceTaillights ? FindTaillightSpot() : taillightOffset;
        rightLight = MakeTaillight("Taillight R", tail, out rightBulb);
        Vector3 leftPos = new Vector3(-tail.x, tail.y, tail.z);
        leftLight = MakeTaillight("Taillight L", leftPos, out leftBulb);
        tailSparks = MakeSparks(leftPos);   // the left one sparks when it breaks
    }

    private void Update()
    {
        if (car == null) return;
        float hp = car.maxSANITY > 0f ? Mathf.Clamp01(car.currentSANITY / car.maxSANITY) : 1f;
        bool wrecked = car.IsWrecked;

        // 0 = just started smoking, 1 = about to die
        float damage = wrecked ? 1f : Mathf.InverseLerp(smokeStartsAt, 0f, hp);
        bool smoking = wrecked || hp < smokeStartsAt;
        bool critical = wrecked || hp < criticalAt;

        // Smoke: more, bigger and darker as SANITY drops
        var emission = smoke.emission;
        emission.rateOverTime = smoking ? Mathf.Lerp(lightSmokeRate, heavySmokeRate, damage) : 0f;
        var main = smoke.main;
        main.startColor = Color.Lerp(new Color(0.8f, 0.8f, 0.8f, 0.5f), new Color(0.08f, 0.08f, 0.08f, 0.85f), damage);
        main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.2f, 0.45f, damage), Mathf.Lerp(0.4f, 0.9f, damage));

        // Sparks: random bursts when critical
        if (critical)
        {
            sparkTimer -= Time.deltaTime;
            if (sparkTimer <= 0f)
            {
                sparks.Emit(Random.Range(6, 14));
                sparkTimer = Random.Range(0.3f, 1.2f);
            }
        }

        // Taillights 
        float right = 1f, left = 1f;
        if (wrecked)
        {
            right = left = 0f;
        }
        else if (smoking)
        {
            right = Flicker(0.3f, damage);
            left = critical ? 0f : Flicker(7.7f, damage);   // left light dies when critical
        }
        SetTaillight(rightLight, rightBulb, right);
        SetTaillight(leftLight, leftBulb, left);
        
        if (tailSparks == null) return;   // taillights are turned off
        // Left taillight pops when it breaks, then sparks now and then while broken
        if (critical && !leftDead) { tailSparks.Emit(20); tailSparkTimer = Random.Range(1f, 2.5f); }
        leftDead = critical;
        if (leftDead)
        {
            tailSparkTimer -= Time.deltaTime;
            if (tailSparkTimer <= 0f) { tailSparks.Emit(Random.Range(3, 8)); tailSparkTimer = Random.Range(1f, 2.5f); }
        }
    }

    // Mostly on, with random dropouts that get more frequent as damage goes up
    private float Flicker(float seed, float damage)
    {
        float n = Mathf.PerlinNoise(Time.time * 14f, seed);
        float dropoutChance = Mathf.Lerp(0.15f, 0.55f, damage);
        if (n < dropoutChance) return 0.08f;
        return 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 30f, seed + 3f);   // slight buzz
    }

    private void SetTaillight(Light l, Renderer bulb, float level)
    {
        if (l != null) l.intensity = glowIntensity * level;
        if (bulb != null)
        {
            Color off = new Color(0.22f, 0.05f, 0.05f);   // dark red = broken / off
            bulb.material.color = Color.Lerp(off, taillightColor, level);
        }
    }

    // Measures the car body mesh and returns a spot on its back face
    private Vector3 FindTaillightSpot()
    {
        MeshFilter body = null;
        float bestVolume = 0f;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.name.ToLower().Contains("wheel")) continue;
            Vector3 sz = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
            float vol = sz.x * sz.y * sz.z;
            if (vol > bestVolume) { bestVolume = vol; body = mf; }
        }
        if (body == null) return taillightOffset;

        // Body box corners, converted into the car's own space
        Bounds b = body.sharedMesh.bounds;
        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 local = transform.InverseTransformPoint(body.transform.TransformPoint(corner));
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }

        float halfWidth = (max.x - min.x) * 0.5f;
        float centerX = (max.x + min.x) * 0.5f;
        return new Vector3(centerX + halfWidth * 0.65f,
                           Mathf.Lerp(min.y, max.y, 0.55f),
                           min.z - 0.01f);
    }

    // Building the effects 
    private ParticleSystem MakeSmoke()
    {
        ParticleSystem ps = NewSystem("Damage Smoke", smokeOffset);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.08f;   // drifts upward
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // trails behind when driving
        main.maxParticles = 300;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.08f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));   // puffs grow

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = FadeInOut();

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        ps.Play();
        return ps;
    }

    private ParticleSystem MakeSparks() => MakeSparks(smokeOffset);

    private ParticleSystem MakeSparks(Vector3 localPos)
    {
        ParticleSystem ps = NewSystem("Damage Sparks", localPos);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.5f, 0.1f));
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 100;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.05f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = FadeInOut();

        var emission = ps.emission;
        emission.rateOverTime = 0f;   // only bursts from Update()
        ps.Play();
        return ps;
    }

    private ParticleSystem NewSystem(string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // cone points up
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var r = go.GetComponent<ParticleSystemRenderer>();
        if (particleMaterial != null) r.material = particleMaterial;
        return ps;
    }

    private static ParticleSystem.MinMaxGradient FadeInOut()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    private Light MakeTaillight(string name, Vector3 localPos, out Renderer bulb)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;

        // Small red glow behind the car
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = glowRange;
        l.color = taillightColor;
        l.intensity = glowIntensity;
        l.shadows = LightShadows.None;

        // The visible light itself: a thin bright red box on the back of the car
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = name + " Lens";
        Collider c = b.GetComponent<Collider>();
        c.enabled = false;
        Destroy(c);
        b.transform.SetParent(go.transform, false);
        b.transform.localScale = taillightSize;
        bulb = b.GetComponent<Renderer>();
        Shader unlit = Shader.Find("Sprites/Default");   // unlit, so it looks lit up even in shade
        if (unlit != null) bulb.material = new Material(unlit);
        bulb.material.color = taillightColor;
        return l;
    }

    // Soft round puff texture on a simple unlit shader
    private static Material MakeParticleMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.Clamp01(1f - d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();

        var m = new Material(shader);
        m.mainTexture = tex;
        return m;
    }
}