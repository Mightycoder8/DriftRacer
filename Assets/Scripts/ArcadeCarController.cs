using System.Collections.Generic;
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
    public Color racingLineColor = new Color(0f, 0.898f, 1f, 0.82f); // Glowing cyan (#00E5FF)
    public float racingLineWidth = 0.16f;
    public float racingLineTime = 5.5f;
    public float trailMinVertexDistance = 0.04f; // Smooth hairpins with no kinks

    [Header("Car Visual Juice")]
    public bool enableCarVisualJuice = true;
    public float visualBodyRollAmount = 0.06f;

    [Header("Optional Smoke & Rail Sparks")]
    public ParticleSystem driftSmoke;
    public ParticleSystem railSparks;
    public Color sparkColor = new Color(1f, 0.78f, 0.28f, 1f);
    public RaceAudio raceAudio;

    private Rigidbody2D rb;
    public TrailRenderer racingLineTrail;
    private Material sharedTrailMaterial;
    private readonly List<Object> runtimeAssets = new List<Object>();

    private Transform shadowTransform;
    private SpriteRenderer tailGlowLeft;
    private SpriteRenderer tailGlowRight;
    private Vector3 baseLocalScale = Vector3.one;
    private bool baseScaleCaptured;

    private float moveInput;
    private float currentSteer;
    private float lastSparkEmitTime;
    private float lastSmokeEmitTime;

    public bool IsSliding { get; private set; }
    public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;
    public float CurrentSidewaysSpeed => rb != null ? Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right)) : 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        EnsureBaseScale();

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            sharedTrailMaterial = new Material(spriteShader);

        if (skidTrails == null || skidTrails.Length == 0)
        {
            skidTrails = new TrailRenderer[]
            {
                CreateTireTrail("SkidLeft",  new Vector3(-rearWheelSpacing, rearWheelOffset, 0f), 0.13f, 0.07f, 1.4f,
                    new Color(0.03f, 0.05f, 0.09f, 0.52f), 4),
                CreateTireTrail("SkidRight", new Vector3( rearWheelSpacing, rearWheelOffset, 0f), 0.13f, 0.07f, 1.4f,
                    new Color(0.03f, 0.05f, 0.09f, 0.52f), 4)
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

        if (driftSmoke == null && enableCarVisualJuice)
            driftSmoke = CreateDriftSmokeSystem();

        if (enableCarVisualJuice)
            SetupCarVisualAccessories();
    }

    void OnDestroy()
    {
        if (railSparks != null && railSparks.transform.parent == null)
            Destroy(railSparks.gameObject);

        if (driftSmoke != null && driftSmoke.transform.parent == null)
            Destroy(driftSmoke.gameObject);

        if (sharedTrailMaterial != null)
        {
            Destroy(sharedTrailMaterial);
            sharedTrailMaterial = null;
        }

        for (int i = 0; i < runtimeAssets.Count; i++)
        {
            if (runtimeAssets[i] != null) Destroy(runtimeAssets[i]);
        }
        runtimeAssets.Clear();
    }

    void EnsureBaseScale()
    {
        if (baseScaleCaptured) return;
        Vector3 s = transform.localScale;
        if (Mathf.Abs(s.x) > 0.001f && Mathf.Abs(s.y) > 0.001f)
            baseLocalScale = s;
        else
            baseLocalScale = Vector3.one;
        baseScaleCaptured = true;
    }

    public void ResetForTrack(Vector3 worldPos, Vector2 forwardDir)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        EnsureBaseScale();

        transform.position = worldPos;
        rb.position = worldPos;
        transform.localScale = baseLocalScale;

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
        IsSliding = false;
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
        if (baseScaleCaptured)
            transform.localScale = baseLocalScale;
        UpdateTailGlow(0.25f);
    }

    void Update()
    {
        float targetSteer = Input.GetAxisRaw("Horizontal");

        // Mobile / WebGL touch steering: hold left half to steer left, right half to steer right
        if (Mathf.Abs(targetSteer) < 0.01f && Input.touchCount > 0)
        {
            float halfW = Screen.width * 0.5f;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) continue;
                // Ignore touches near the top HUD bar (pause button area)
                if (touch.position.y > Screen.height * 0.86f) continue;
                targetSteer = touch.position.x < halfW ? -1f : 1f;
                break;
            }
        }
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

        if (isSliding && driftSmoke != null && Time.time - lastSmokeEmitTime >= 0.035f)
        {
            lastSmokeEmitTime = Time.time;
            EmitDriftSmokeAtRearWheels();
        }

        if (enableCarVisualJuice)
            UpdateCarVisualJuice(isSliding, sidewaysSpeed);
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

    void UpdateCarVisualJuice(bool isSliding, float sidewaysSpeed)
    {
        // Keep drop shadow grounded at a consistent world-space offset
        if (shadowTransform != null)
        {
            Vector3 worldOffset = new Vector3(0.11f, -0.15f, 0f);
            shadowTransform.position = transform.position + worldOffset;
        }

        // Subtle body-roll squeeze on hard cornering/drifting (guarded against zero scale)
        EnsureBaseScale();
        float rollIntensity = Mathf.Clamp01(Mathf.Abs(currentSteer) * (isSliding ? 1f : 0.45f));
        float sx = baseLocalScale.x * (1f + rollIntensity * visualBodyRollAmount);
        float sy = baseLocalScale.y * (1f - rollIntensity * visualBodyRollAmount * 0.5f);
        transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(sx, sy, baseLocalScale.z), Time.deltaTime * 12f);

        // Brighten brake/drift tail glow during slides or braking
        float targetGlow = isSliding ? 0.95f : (moveInput < 0f ? 0.85f : 0.25f);
        UpdateTailGlow(targetGlow);
    }

    void UpdateTailGlow(float alpha)
    {
        if (tailGlowLeft != null)
        {
            Color c = tailGlowLeft.color;
            c.a = Mathf.Lerp(c.a, alpha, Time.deltaTime * 14f);
            tailGlowLeft.color = c;
        }
        if (tailGlowRight != null)
        {
            Color c = tailGlowRight.color;
            c.a = Mathf.Lerp(c.a, alpha, Time.deltaTime * 14f);
            tailGlowRight.color = c;
        }
    }

    void SetupCarVisualAccessories()
    {
        Sprite softOval = CreateSoftOvalSprite(32, 48);
        Sprite coneSprite = CreateHeadlightConeSprite(32, 64);

        // Grounded offset drop shadow
        GameObject shadow = new GameObject("CarShadow");
        shadow.transform.SetParent(transform, false);
        shadow.transform.localPosition = new Vector3(0.11f, -0.15f, 0f);
        shadow.transform.localScale = new Vector3(0.86f, 1.44f, 1f);
        var ssr = shadow.AddComponent<SpriteRenderer>();
        ssr.sprite = softOval;
        ssr.color = new Color(0f, 0f, 0f, 0.46f);
        ssr.sortingOrder = 3;
        shadowTransform = shadow.transform;

        // Subtle dual headlight cones casting light onto the dark night asphalt
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject beam = new GameObject(side < 0 ? "HeadlightLeft" : "HeadlightRight");
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(side * 0.20f, 1.65f, 0f);
            beam.transform.localScale = new Vector3(0.95f, 2.35f, 1f);
            var bsr = beam.AddComponent<SpriteRenderer>();
            bsr.sprite = coneSprite;
            bsr.color = new Color(0.85f, 0.96f, 1f, 0.16f);
            bsr.sortingOrder = 3;
        }

        // Subtle brake / drift tail light glow dots
        tailGlowLeft = CreateTailGlow("TailGlowLeft", softOval, new Vector3(-0.20f, -0.62f, 0f));
        tailGlowRight = CreateTailGlow("TailGlowRight", softOval, new Vector3(0.20f, -0.62f, 0f));
    }

    SpriteRenderer CreateTailGlow(string objName, Sprite spr, Vector3 localPos)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(0.28f, 0.24f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.color = new Color(1f, 0.18f, 0.22f, 0.25f);
        sr.sortingOrder = 6;
        return sr;
    }

    void EmitDriftSmokeAtRearWheels()
    {
        Vector3 leftWheel = transform.TransformPoint(new Vector3(-rearWheelSpacing, rearWheelOffset, 0f));
        Vector3 rightWheel = transform.TransformPoint(new Vector3(rearWheelSpacing, rearWheelOffset, 0f));
        Vector2 driftVel = rb != null ? -rb.linearVelocity * 0.12f : Vector2.zero;

        EmitSingleSmokePuff(leftWheel, driftVel);
        EmitSingleSmokePuff(rightWheel, driftVel);
    }

    void EmitSingleSmokePuff(Vector3 worldPos, Vector2 baseVel)
    {
        var ep = new ParticleSystem.EmitParams
        {
            position = worldPos,
            velocity = new Vector3(baseVel.x + Random.Range(-0.8f, 0.8f), baseVel.y + Random.Range(-0.8f, 0.8f), 0f),
            startSize = Random.Range(0.22f, 0.36f),
            startLifetime = Random.Range(0.28f, 0.45f),
            startColor = new Color(0.88f, 0.94f, 1f, 0.26f),
            applyShapeToPosition = false
        };
        driftSmoke.Emit(ep, 1);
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
        go.transform.SetParent(null);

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
        psr.sortingOrder = 6;
        if (sharedTrailMaterial != null)
            psr.material = sharedTrailMaterial;

        return ps;
    }

    ParticleSystem CreateDriftSmokeSystem()
    {
        GameObject go = new GameObject("DriftSmokeFX");
        go.transform.SetParent(null);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;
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
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.82f, 0.92f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = g;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 2.6f));

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sortingOrder = 4;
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
        tr.minVertexDistance = Mathf.Max(0.01f, trailMinVertexDistance);
        tr.numCornerVertices = 4;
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

    Sprite CreateSoftOvalSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float rx = (w - 1) * 0.5f;
        float ry = (h - 1) * 0.5f;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                float nx = (x - rx) / rx;
                float ny = (y - ry) / ry;
                float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                float a = Mathf.Pow(1f - d, 1.8f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        runtimeAssets.Add(tex);
        Sprite spr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
        runtimeAssets.Add(spr);
        return spr;
    }

    Sprite CreateHeadlightConeSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0 = near bumper, 1 = far beam
                float halfWidth = Mathf.Lerp(0.14f, 0.50f, v);
                float dx = Mathf.Abs((x / (float)(w - 1)) - 0.5f);
                float sideMask = Mathf.Clamp01(1f - dx / Mathf.Max(0.01f, halfWidth));
                float fadeLen = Mathf.Pow(1f - v, 1.4f);
                float a = sideMask * sideMask * fadeLen;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        runtimeAssets.Add(tex);
        Sprite spr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
        runtimeAssets.Add(spr);
        return spr;
    }
}
