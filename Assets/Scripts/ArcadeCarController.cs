using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class ArcadeCarController : MonoBehaviour
{
    [Header("Controls")]
    public bool autoAccelerate = true;
    public float acceleration = 22f;
    public float maxSpeed = 16f;

    [Header("Smooth Steering & Drift")]
    public float turnSpeed = 200f;
    public float steerSmoothness = 9f; // Higher = snappier wheel turn
    [Range(0f, 1f)] public float straightGrip = 0.10f;
    [Range(0f, 1f)] public float cornerDriftGrip = 0.88f;

    [Header("Tire Skid Trails (Auto-created if empty)")]
    public TrailRenderer[] skidTrails;
    public float rearWheelSpacing = 0.24f;
    public float rearWheelOffset = -0.35f;
    public float skidSlipThreshold = 2.0f;

    [Header("Center Racing Line Trail")]
    public bool showCenterRacingLine = true;
    public Color racingLineColor = new Color(0.18f, 0.83f, 0.75f, 0.72f); // Crisp teal-cyan
    public float racingLineWidth = 0.16f;
    public float racingLineTime = 5.5f;

    [Header("Optional Smoke & Rail Sparks")]
    public ParticleSystem driftSmoke;
    public ParticleSystem railSparks;
    public Color sparkColor = new Color(1f, 0.78f, 0.28f, 1f);
    public RaceAudio raceAudio;

    private Rigidbody2D rb;
    public  TrailRenderer racingLineTrail;
    private Material sharedTrailMaterial;
    private float moveInput;
    private float currentSteer;
    private float lastSparkEmitTime;

    public bool IsSliding { get; private set; }
    public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            sharedTrailMaterial = new Material(spriteShader);

        if (skidTrails == null || skidTrails.Length == 0)
        {
            skidTrails = new TrailRenderer[]
            {
                CreateTireTrail("SkidLeft",  new Vector3(-rearWheelSpacing, rearWheelOffset, 0f), 0.13f, 0.07f, 1.4f,
                    new Color(0.03f, 0.05f, 0.09f, 0.48f), 4),
                CreateTireTrail("SkidRight", new Vector3( rearWheelSpacing, rearWheelOffset, 0f), 0.13f, 0.07f, 1.4f,
                    new Color(0.03f, 0.05f, 0.09f, 0.48f), 4)
            };
        }

        if (showCenterRacingLine)
        {
            racingLineTrail = CreateTireTrail(
                "RacingLineTrail",
                new Vector3(0f, -0.25f, 0f),
                racingLineWidth,
                racingLineWidth * 0.72f,
                racingLineTime,
                racingLineColor,
                3
            );
        }

        if (railSparks == null)
            railSparks = CreateRailSparkSystem();
    }

    void OnDestroy()
    {
        if (railSparks != null && railSparks.transform.parent == null)
            Destroy(railSparks.gameObject);

        if (sharedTrailMaterial != null)
        {
            Destroy(sharedTrailMaterial);
            sharedTrailMaterial = null;
        }
    }

    public void ResetForTrack(Vector3 worldPos, Vector2 forwardDir)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        transform.position = worldPos;
        rb.position = worldPos;

        if (forwardDir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(forwardDir.y, forwardDir.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            rb.rotation = angle;
        }

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        currentSteer = 0f;
        moveInput = 0f;
        ClearTrails();
    }

    public void ClearTrails()
    {
        if (skidTrails != null)
        {
            foreach (var trail in skidTrails)
            {
                if (trail != null)
                {
                    trail.emitting = false;
                    trail.Clear();
                }
            }
        }

        if (racingLineTrail != null)
        {
            racingLineTrail.emitting = false;
            racingLineTrail.Clear();
        }
    }

    void OnEnable()
    {
        if (racingLineTrail != null && showCenterRacingLine)
            racingLineTrail.emitting = true;
    }

    void OnDisable()
    {
        if (skidTrails != null)
        {
            foreach (var trail in skidTrails)
                if (trail != null) trail.emitting = false;
        }
        if (racingLineTrail != null) racingLineTrail.emitting = false;
        if (driftSmoke != null && driftSmoke.isPlaying) driftSmoke.Stop();
        currentSteer = 0f;
        IsSliding = false;
    }

    void Update()
    {
        float targetSteer = Input.GetAxisRaw("Horizontal");
        if (targetSteer == 0f && Input.GetMouseButton(0))
        {
            targetSteer = Input.mousePosition.x < Screen.width * 0.5f ? -1f : 1f;
        }

        currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, steerSmoothness * Time.deltaTime);
        moveInput = autoAccelerate ? 1f : Input.GetAxisRaw("Vertical");

        float sidewaysSpeed = Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right));
        bool isSliding = sidewaysSpeed > skidSlipThreshold && rb.linearVelocity.magnitude > 3.5f;
        IsSliding = isSliding;

        if (skidTrails != null)
        {
            foreach (var trail in skidTrails)
                if (trail != null) trail.emitting = isSliding;
        }

        if (racingLineTrail != null)
            racingLineTrail.emitting = showCenterRacingLine && enabled;

        if (driftSmoke != null)
        {
            if (isSliding && !driftSmoke.isPlaying) driftSmoke.Play();
            else if (!isSliding && driftSmoke.isPlaying) driftSmoke.Stop();
        }
    }

    void FixedUpdate()
    {
        float forwardSpeed = Vector2.Dot(rb.linearVelocity, transform.up);

        bool canAccelerateForward = moveInput > 0f && forwardSpeed < maxSpeed;
        bool canAccelerateBackward = moveInput < 0f && forwardSpeed > -maxSpeed * 0.5f;
        if (canAccelerateBackward || canAccelerateForward)
        {
            rb.AddForce(transform.up * moveInput * acceleration, ForceMode2D.Force);
        }

        Vector2 forwardVel = transform.up * Vector2.Dot(rb.linearVelocity, transform.up);
        Vector2 rightVel = transform.right * Vector2.Dot(rb.linearVelocity, transform.right);

        float grip = Mathf.Lerp(straightGrip, cornerDriftGrip, Mathf.Abs(currentSteer));
        rb.linearVelocity = forwardVel + rightVel * grip;

        float speedFactor = Mathf.Clamp01(rb.linearVelocity.magnitude / 2.5f);
        float reverseSign = forwardSpeed >= -0.25f ? 1f : -1f;
        float rotation = -currentSteer * turnSpeed * speedFactor * reverseSign * Time.fixedDeltaTime;
        rb.MoveRotation(rb.rotation + rotation);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.contactCount == 0) return;
        float impact = collision.relativeVelocity.magnitude;
        if (impact < 1.2f) return;

        ContactPoint2D contact = collision.GetContact(0);
        int burst = Mathf.Clamp(Mathf.RoundToInt(impact * 2.2f), 6, 18);
        EmitRailSparks(contact.point, contact.normal, burst);

        if (raceAudio != null)
            raceAudio.PlayWallBump(impact / Mathf.Max(1f, maxSpeed));
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.contactCount == 0 || rb == null) return;
        if (rb.linearVelocity.magnitude < 2.2f) return;
        if (Time.time - lastSparkEmitTime < 0.045f) return;

        ContactPoint2D contact = collision.GetContact(0);
        EmitRailSparks(contact.point, contact.normal, 4);
    }

    void EmitRailSparks(Vector2 point, Vector2 normal, int count)
    {
        if (railSparks == null) return;
        lastSparkEmitTime = Time.time;

        Vector2 dir = normal;
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.5f)
            dir = (normal - rb.linearVelocity.normalized * 0.65f).normalized;

        var emitParams = new ParticleSystem.EmitParams
        {
            position = new Vector3(point.x, point.y, 0f),
            applyShapeToPosition = false
        };

        for (int i = 0; i < count; i++)
        {
            float spreadAngle = Random.Range(-38f, 38f) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(spreadAngle);
            float sin = Mathf.Sin(spreadAngle);
            Vector2 sparkDir = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
            float speed = Random.Range(3.5f, 9.5f);

            emitParams.velocity = new Vector3(sparkDir.x * speed, sparkDir.y * speed, 0f);
            emitParams.startLifetime = Random.Range(0.14f, 0.34f);
            emitParams.startSize = Random.Range(0.10f, 0.22f);
            emitParams.startColor = Color.Lerp(sparkColor, Color.white, Random.Range(0f, 0.45f));
            railSparks.Emit(emitParams, 1);
        }
    }

    ParticleSystem CreateRailSparkSystem()
    {
        GameObject go = new GameObject("RailSparks");
        go.transform.SetParent(null); // World space container so sparks stay where the car hit

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.gravityModifier = 0f;
        main.startSpeed = 0f;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.enabled = false;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = g;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sortingOrder = 6; // On top of track and car edge
        if (sharedTrailMaterial != null)
            psr.material = sharedTrailMaterial;

        return ps;
    }

    TrailRenderer CreateTireTrail(
        string trailName,
        Vector3 localOffset,
        float startW,
        float endW,
        float lifetime,
        Color color,
        int sortOrder)
    {
        GameObject go = new GameObject(trailName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localOffset;

        var tr = go.AddComponent<TrailRenderer>();
        tr.time = lifetime;
        tr.startWidth = startW;
        tr.endWidth = endW;
        tr.minVertexDistance = 0.08f;
        tr.sortingOrder = sortOrder;
        tr.emitting = false;
        tr.material = sharedTrailMaterial;

        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(0f, 1f) }
        );
        tr.colorGradient = g;

        return tr;
    }
}
