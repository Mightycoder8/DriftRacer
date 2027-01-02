using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class ArcadeCarController : MonoBehaviour
{
    [Header("Controls (Smooth Mini Racer Arcade Handling)")]
    public bool autoAccelerate = true;
    public float acceleration = 32f;
    public float maxSpeed = 19.0f;

    [Header("Responsive Grip, Drift & Flow")]
    public float turnSpeed = 176f;
    public float steerSmoothness = 11.5f;         // Smooth progressive Mini Racer turn-in (zero twitchiness)
    public float steerReleaseSmoothness = 14.5f;  // Graceful self-centering on release
    public float straightLateralDamp = 13.5f;     // Smoothly planted straightaways
    public float cornerLateralDamp = 5.2f;        // Flowing Mini Racer rear-end sweep (zero washout, zero snap)
    [Range(15f, 45f)] public float maxSlipAngleDeg = 30f;
    [Tooltip("Natural Mini Racer cornering speed scrub settles the car cleanly into hairpins (78-94% speed).")]
    public float cornerTurnDrag = 0.16f;
    public float cornerSlipScrub = 0.34f;
    [Range(0.65f, 0.96f)] public float minCornerSpeedRatio = 0.78f;
    [Range(0f, 1f)] public float straightGrip = 0.10f;
    [Range(0f, 1f)] public float cornerDriftGrip = 0.86f;

    public event System.Action<float> HardCrashOccurred;

    [Header("Boost-State Handling Control")]
    [Tooltip("Gentle extra steering authority while Mini-Turbo or Boost Pad is active (smooth, non-twitchy).")]
    public float boostTurnMultiplier = 1.08f;
    [Tooltip("Extra lateral tire grip while boosting so high-speed turns stay planted and controllable.")]
    public float boostLateralGripMultiplier = 1.35f;
    [Tooltip("Subtle steering smoothness boost while boosting to handle fast corrections smoothly.")]
    public float boostSteerSmoothMultiplier = 1.08f;
    [Range(10f, 35f)] public float boostMaxSlipAngleDeg = 22f;

    [Header("Tire Skid Trails (Auto-created if empty)")]
    public TrailRenderer[] skidTrails;
    public float rearWheelSpacing = 0.24f;
    public float rearWheelOffset = -0.35f;
    public float skidSlipThreshold = 2.0f;
    public float skidTrailLifetime = 4.2f;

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
    private SpriteRenderer exhaustFlameLeft;
    private SpriteRenderer exhaustFlameRight;
    private float backfireTimer;
    private Color backfireColor = new Color(1.0f, 0.52f, 0.08f, 1f);
    private Vector3 baseLocalScale = Vector3.one;
    private bool baseScaleCaptured;

    private float moveInput;
    private float currentSteer;
    private float lastSparkEmitTime;
    private float lastSmokeEmitTime;
    private float lastHardCrashTime;
    private int driftZoneOverlapCount;
    private float hydroplaneTimer;
    private float empSlowTimer;
    private float surfaceStraightDampOverride = -1f;
    private float surfaceCornerDampOverride = -1f;
    private float surfaceMaxSlipOverride = -1f;
    private float surfaceSpeedMultiplier = 1f;
    private float surfaceAccelMultiplier = 1f;
    private float surfaceTurnMultiplier = 1f;
    private float surfaceSteerSmoothMult = 1f;
    private Gradient defaultSkidGradient;
    private Gradient iceSkidGradient;
    private Gradient hotSkidGradient;
    private bool usingIceSkids;
    private bool usingHotSkidColor;

    public bool IsSliding { get; private set; }
    public bool IsBoostControlling { get; private set; }
    public bool IsHydroplaning => hydroplaneTimer > 0f;
    public bool InDriftZone => driftZoneOverlapCount > 0;
    public float DriftIntensity { get; private set; }
    public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;
    public float CurrentSidewaysSpeed => rb != null ? Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right)) : 0f;
    public float EffectiveMaxSpeed => maxSpeed * surfaceSpeedMultiplier;
    public float EffectiveAcceleration => acceleration * surfaceAccelMultiplier;

    public void SetTrackSurfaceProfile(TrackGenerator.TrackHazardMode mode)
    {
        hydroplaneTimer = 0f;
        empSlowTimer = 0f;
        surfaceStraightDampOverride = -1f;
        surfaceCornerDampOverride = -1f;
        surfaceMaxSlipOverride = -1f;
        surfaceSpeedMultiplier = 1f;
        surfaceAccelMultiplier = 1f;
        surfaceTurnMultiplier = 1f;
        surfaceSteerSmoothMult = 1f;
        usingIceSkids = false;

        switch (mode)
        {
            case TrackGenerator.TrackHazardMode.IceCircuit:
                // True glossy ice: low straight damping (glides sideways!) + wider icy drift angle
                surfaceStraightDampOverride = 2.6f;
                surfaceCornerDampOverride = 1.7f;
                surfaceMaxSlipOverride = 46f;
                surfaceAccelMultiplier = 0.78f;
                surfaceSteerSmoothMult = 0.68f;
                usingIceSkids = true;
                break;

            case TrackGenerator.TrackHazardMode.RainStorm:
                // Wet storm asphalt: slightly looser recovery + water puddles trigger hydroplane skids
                surfaceStraightDampOverride = 9.0f;
                surfaceCornerDampOverride = 2.9f;
                surfaceMaxSlipOverride = 41f;
                break;

            case TrackGenerator.TrackHazardMode.NeonVoid:
                // Cyber Overdrive: +16% top speed & razor-sharp reflex steering!
                surfaceSpeedMultiplier = 1.16f;
                surfaceAccelMultiplier = 1.18f;
                surfaceTurnMultiplier = 1.14f;
                surfaceSteerSmoothMult = 1.22f;
                break;

            case TrackGenerator.TrackHazardMode.LavaAbyss:
                // Tight Mini Racer precision around rail-less molten edges
                surfaceSpeedMultiplier = 0.96f;
                break;
        }

        RefreshSkidGradient();
    }

    public void TriggerWaterPuddleHydroplane(float duration = 0.55f)
    {
        if (rb == null || !enabled) return;
        hydroplaneTimer = Mathf.Max(hydroplaneTimer, duration);

        // Kick rear slightly sideways in current turn direction (or gentle random slip) so puddle skid is unmistakable!
        float dir = Mathf.Abs(currentSteer) > 0.1f ? -Mathf.Sign(currentSteer) : (Random.value < 0.5f ? -1f : 1f);
        rb.AddForce(transform.right * dir * 2.4f, ForceMode2D.Impulse);
        EmitWaterSplash();

        if (raceAudio != null)
            raceAudio.PlayWaterSplash();
    }

    public void TriggerVoidEmpSlow(float duration = 0.65f)
    {
        if (rb == null || !enabled) return;
        empSlowTimer = Mathf.Max(empSlowTimer, duration);
        rb.linearVelocity *= 0.76f;
        EmitHazardSplash(new Color(0.95f, 0.20f, 0.95f, 1f));
        if (raceAudio != null)
            raceAudio.PlaySplit(false);
    }

    public void SetDriftZoneOverlap(bool entered)
    {
        driftZoneOverlapCount = Mathf.Max(0, driftZoneOverlapCount + (entered ? 1 : -1));
    }

    public void SetBoostControlState(bool active)
    {
        IsBoostControlling = active;
    }

    public void SetHotTireMarks(bool hot)
    {
        if (usingHotSkidColor == hot) return;
        usingHotSkidColor = hot;
        RefreshSkidGradient();
    }

    void RefreshSkidGradient()
    {
        if (skidTrails == null) return;
        Gradient g = usingHotSkidColor ? hotSkidGradient : (usingIceSkids ? iceSkidGradient : defaultSkidGradient);
        if (g == null) return;
        foreach (var trail in skidTrails)
            if (trail != null) trail.colorGradient = g;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        EnsureBaseScale();

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            sharedTrailMaterial = new Material(spriteShader);

        defaultSkidGradient = BuildSkidGradient(new Color(0.02f, 0.03f, 0.05f, 0.78f));
        iceSkidGradient = BuildSkidGradient(new Color(0.68f, 0.92f, 1.00f, 0.65f));
        hotSkidGradient = BuildSkidGradient(new Color(0.96f, 0.56f, 0.08f, 0.72f));

        if (skidTrails == null || skidTrails.Length == 0)
        {
            skidTrails = new TrailRenderer[]
            {
                CreateTireTrail("SkidLeft",  new Vector3(-rearWheelSpacing, rearWheelOffset, 0f), 0.17f, 0.13f, skidTrailLifetime,
                    new Color(0.02f, 0.03f, 0.05f, 0.78f), 4),
                CreateTireTrail("SkidRight", new Vector3( rearWheelSpacing, rearWheelOffset, 0f), 0.17f, 0.13f, skidTrailLifetime,
                    new Color(0.02f, 0.03f, 0.05f, 0.78f), 4)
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

    /// <summary>Triggers a crisp twin-tailpipe exhaust backfire flame pop on Mini-Turbo or Boost Pad!</summary>
    public void TriggerExhaustBackfire(bool superBlue = false, float duration = 0.36f)
    {
        backfireTimer = Mathf.Max(backfireTimer, duration);
        backfireColor = superBlue
            ? new Color(0.18f, 0.90f, 1.0f, 1f)
            : new Color(1.0f, 0.56f, 0.08f, 1f);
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
        hydroplaneTimer = 0f;
        empSlowTimer = 0f;
        driftZoneOverlapCount = 0;
        IsSliding = false;
        IsBoostControlling = false;
        DriftIntensity = 0f;
        SetHotTireMarks(false);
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
        hydroplaneTimer = 0f;
        empSlowTimer = 0f;
        driftZoneOverlapCount = 0;
        IsSliding = false;
        IsBoostControlling = false;
        DriftIntensity = 0f;
        SetHotTireMarks(false);
        if (baseScaleCaptured)
            transform.localScale = baseLocalScale;
        backfireTimer = 0f;
        UpdateExhaustFlames();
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

        if (hydroplaneTimer > 0f)
            hydroplaneTimer -= Time.deltaTime;
        if (empSlowTimer > 0f)
            empSlowTimer -= Time.deltaTime;

        float baseSteerRate = Mathf.Abs(targetSteer) > 0.01f ? steerSmoothness : steerReleaseSmoothness;
        float boostSteerMult = IsBoostControlling ? boostSteerSmoothMultiplier : 1f;
        float activeSteerSmooth = baseSteerRate * surfaceSteerSmoothMult * boostSteerMult;
        currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, activeSteerSmooth * Time.deltaTime);
        moveInput = autoAccelerate ? 1f : Input.GetAxisRaw("Vertical");

        float sidewaysSpeed = Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right));
        // Water puddle hydroplaning is a wet skid hazard — NEVER counts as a clean drift!
        bool isSliding = hydroplaneTimer <= 0f && sidewaysSpeed > skidSlipThreshold && rb.linearVelocity.magnitude > 4.5f;
        IsSliding = isSliding;
        DriftIntensity = isSliding ? Mathf.Clamp01((sidewaysSpeed - skidSlipThreshold) / 3.5f) : 0f;

        if (skidTrails != null)
        {
            foreach (var trail in skidTrails)
                if (trail != null) trail.emitting = isSliding;
        }

        if (racingLineTrail != null)
            racingLineTrail.emitting = showCenterRacingLine && enabled;

        if (isSliding && driftSmoke != null && Time.time - lastSmokeEmitTime >= 0.026f)
        {
            lastSmokeEmitTime = Time.time;
            EmitDriftSmokeAtRearWheels();
        }

        if (enableCarVisualJuice)
            UpdateCarVisualJuice(isSliding, sidewaysSpeed);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector2 forwardDir = transform.up;
        Vector2 rightDir = transform.right;

        float fwd = Vector2.Dot(rb.linearVelocity, forwardDir);
        float lat = Vector2.Dot(rb.linearVelocity, rightDir);

        float effMaxSpeed = maxSpeed * surfaceSpeedMultiplier * (hydroplaneTimer > 0f ? 0.90f : 1f) * (empSlowTimer > 0f ? 0.74f : 1f);
        float effAccel = acceleration * surfaceAccelMultiplier * (empSlowTimer > 0f ? 0.68f : 1f);
        float steerMag = Mathf.Abs(currentSteer);

        // 1. Mini Racer auto-throttle + natural cornering speed scrub (no brake button needed!)
        // Strong punchy recovery out of hairpins, tapering smoothly near top speed
        if (moveInput > 0f)
        {
            if (fwd < effMaxSpeed)
            {
                float spdRatio = Mathf.Clamp01(fwd / Mathf.Max(1f, effMaxSpeed));
                float punchAccel = effAccel * Mathf.Max(0.28f, 1.0f - spdRatio * 0.68f);
                fwd = Mathf.Min(effMaxSpeed, fwd + punchAccel * dt);
            }
            // Steering & tire slip naturally scrub speed down to ~60-72% in tight hairpins, shrinking turning radius!
            float minCornerSpd = effMaxSpeed * minCornerSpeedRatio;
            if (steerMag > 0.05f && fwd > minCornerSpd)
            {
                float scrub = (cornerTurnDrag * steerMag * fwd + cornerSlipScrub * Mathf.Abs(lat)) * dt;
                fwd = Mathf.Max(minCornerSpd, fwd - scrub);
            }
        }
        else if (moveInput < 0f && fwd > -effMaxSpeed * 0.5f)
        {
            fwd -= effAccel * 0.7f * dt;
        }

        // 2. Mini Racer planted lateral grip:
        //    - Straight / release: dead-planted ~0 deg slip (zero fishtailing!)
        //    - Hard turns: tight, controllable 15-27 deg inward slip that hugs the inside curb!
        float baseStraightDamp = surfaceStraightDampOverride >= 0f ? surfaceStraightDampOverride : straightLateralDamp;
        // Slightly modulate corner damping from car's cornerDriftGrip stat so Garage cars still feel distinct
        float carSlipTuning = Mathf.Lerp(1.20f, 0.85f, Mathf.InverseLerp(0.82f, 0.92f, cornerDriftGrip));
        float baseCornerDamp = surfaceCornerDampOverride >= 0f
            ? surfaceCornerDampOverride
            : (cornerLateralDamp * carSlipTuning);

        float latDamp = Mathf.Lerp(baseStraightDamp, baseCornerDamp, Mathf.Pow(steerMag, 1.15f));
        if (IsBoostControlling && hydroplaneTimer <= 0f)
            latDamp *= boostLateralGripMultiplier; // Extra high-speed tire bite during boost!
        if (hydroplaneTimer > 0f)
            latDamp = Mathf.Min(latDamp, 2.6f); // Water puddle hydroplane skid!

        float nextLat = lat * Mathf.Exp(-latDamp * dt);

        // Cap lateral slip cleanly (tighter while boosting so fast movements stay razor-accurate!)
        float maxSlipDeg = surfaceMaxSlipOverride > 0f ? surfaceMaxSlipOverride : maxSlipAngleDeg;
        if (IsBoostControlling && hydroplaneTimer <= 0f)
            maxSlipDeg = Mathf.Min(maxSlipDeg, boostMaxSlipAngleDeg);
        if (hydroplaneTimer > 0f) maxSlipDeg = Mathf.Max(maxSlipDeg, 38f);
        float maxLatAllowed = Mathf.Max(1.4f, Mathf.Abs(fwd) * Mathf.Tan(maxSlipDeg * Mathf.Deg2Rad));
        nextLat = Mathf.Clamp(nextLat, -maxLatAllowed, maxLatAllowed);

        Vector2 nextVel = forwardDir * fwd + rightDir * nextLat;
        rb.linearVelocity = nextVel;

        // 3. Smooth progressive Mini Racer turning (gentle micro-adjustments on taps, flowing carve when held!)
        float speedFactor = Mathf.Clamp01(nextVel.magnitude / 6.5f);
        float reverseSign = (autoAccelerate || fwd >= -0.25f) ? 1f : -1f;
        float boostTurnMult = IsBoostControlling ? boostTurnMultiplier : 1f;
        float activeTurn = turnSpeed * surfaceTurnMultiplier * boostTurnMult * (hydroplaneTimer > 0f ? 0.82f : 1f);
        float curvedSteer = Mathf.Sign(currentSteer) * Mathf.Pow(Mathf.Abs(currentSteer), 1.18f);
        float rotation = -curvedSteer * activeTurn * speedFactor * reverseSign * dt;
        rb.MoveRotation(rb.rotation + rotation);
        rb.angularVelocity = 0f;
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
        UpdateExhaustFlames();
    }

    void UpdateExhaustFlames()
    {
        if (backfireTimer > 0f)
            backfireTimer = Mathf.Max(0f, backfireTimer - Time.unscaledDeltaTime);

        bool active = backfireTimer > 0f && enabled;
        float flicker = active ? (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 68f)) : 0f;
        float fade = active ? Mathf.Clamp01(backfireTimer / 0.16f) : 0f;
        float lenScale = active ? Mathf.Lerp(0.45f, 1.25f, flicker * fade) : 0f;

        ApplyFlameVisual(exhaustFlameLeft, active, fade * flicker, lenScale);
        ApplyFlameVisual(exhaustFlameRight, active, fade * flicker, lenScale);
    }

    void ApplyFlameVisual(SpriteRenderer sr, bool active, float alpha, float lenScale)
    {
        if (sr == null) return;
        sr.enabled = active;
        if (!active) return;
        Color c = Color.Lerp(backfireColor, Color.white, 0.28f * alpha);
        c.a = Mathf.Clamp01(alpha * 0.96f);
        sr.color = c;
        sr.transform.localScale = new Vector3(0.24f, 0.62f * lenScale, 1f);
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

        // Twin rear exhaust backfire flame sprites (pop brightly on Mini-Turbo & Boost Pads)
        Sprite flameSprite = CreateExhaustFlameSprite(24, 48);
        exhaustFlameLeft = CreateExhaustFlame("ExhaustFlameLeft", flameSprite, new Vector3(-0.15f, -0.76f, 0f));
        exhaustFlameRight = CreateExhaustFlame("ExhaustFlameRight", flameSprite, new Vector3(0.15f, -0.76f, 0f));
    }

    SpriteRenderer CreateExhaustFlame(string objName, Sprite spr, Vector3 localPos)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(0.24f, 0.62f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.color = new Color(1f, 0.56f, 0.08f, 0f);
        sr.sortingOrder = 6;
        sr.enabled = false;
        return sr;
    }

    Sprite CreateExhaustFlameSprite(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int x = 0; x < w; x++)
        {
            float dx = Mathf.Abs((x / (float)(w - 1)) - 0.5f) * 2f; // 0 center -> 1 edge
            for (int y = 0; y < h; y++)
            {
                // y = h-1 is top (attached to tailpipe), y = 0 is bottom (flame tip pointing backward)
                float v = y / (float)(h - 1);
                float widthProfile = Mathf.Pow(v, 0.55f);
                float radial = dx / Mathf.Max(0.05f, widthProfile);
                if (radial > 1f)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    float core = Mathf.Clamp01(1f - radial);
                    float a = core * core * Mathf.Pow(v, 0.35f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
        }
        tex.Apply();
        runtimeAssets.Add(tex);
        Sprite spr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.92f), h);
        runtimeAssets.Add(spr);
        return spr;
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
        Color puffCol = usingHotSkidColor
            ? new Color(1.0f, 0.88f, 0.45f, 0.36f)
            : new Color(0.90f, 0.95f, 1.0f, 0.34f);

        var ep = new ParticleSystem.EmitParams
        {
            position = worldPos,
            velocity = new Vector3(baseVel.x + Random.Range(-0.9f, 0.9f), baseVel.y + Random.Range(-0.9f, 0.9f), 0f),
            startSize = Random.Range(0.28f, 0.46f),
            startLifetime = Random.Range(0.34f, 0.54f),
            startColor = puffCol,
            applyShapeToPosition = false
        };
        driftSmoke.Emit(ep, 1);
    }

    static Gradient BuildSkidGradient(Color c)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(c.a * 0.55f, 0.72f), new GradientAlphaKey(0f, 1f) }
        );
        return g;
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

        // Notify RaceManager on hard wall slams so the crowd can react with a boo!
        if (impact >= 7.0f && Time.unscaledTime - lastHardCrashTime > 1.6f)
        {
            lastHardCrashTime = Time.unscaledTime;
            HardCrashOccurred?.Invoke(impact);
        }
    }

    public void EmitWaterSplash()
    {
        if (railSparks == null) return;
        var emitParams = new ParticleSystem.EmitParams
        {
            position = transform.position,
            applyShapeToPosition = false
        };
        for (int i = 0; i < 20; i++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(2.5f, 7.5f);
            emitParams.velocity = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0f);
            emitParams.startLifetime = Random.Range(0.22f, 0.45f);
            emitParams.startSize = Random.Range(0.16f, 0.34f);
            emitParams.startColor = Color.Lerp(new Color(0.42f, 0.86f, 1f, 0.9f), Color.white, Random.Range(0f, 0.55f));
            railSparks.Emit(emitParams, 1);
        }
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.contactCount == 0 || rb == null) return;
        if (rb.linearVelocity.magnitude < 2.2f) return;
        if (Time.time - lastSparkEmitTime < 0.045f) return;

        ContactPoint2D contact = collision.GetContact(0);
        EmitRailSparks(contact.point, contact.normal, 4);
    }

    /// <summary>Emits a dramatic radial ember/magma or neon splash burst when falling off a rail-less track.</summary>
    public void EmitHazardSplash(Color burstColor)
    {
        if (railSparks == null) return;

        var emitParams = new ParticleSystem.EmitParams
        {
            position = transform.position,
            applyShapeToPosition = false
        };

        for (int i = 0; i < 36; i++)
        {
            float ang = (i / 36f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            float spd = Random.Range(3.0f, 11.5f);
            emitParams.velocity = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0f);
            emitParams.startLifetime = Random.Range(0.28f, 0.62f);
            emitParams.startSize = Random.Range(0.18f, 0.42f);
            emitParams.startColor = Color.Lerp(burstColor, Color.yellow, Random.Range(0f, 0.45f));
            railSparks.Emit(emitParams, 1);
        }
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
