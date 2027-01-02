using UnityEngine;

[RequireComponent(typeof(ArcadeCarController))]
public class ArcadeJuiceController : MonoBehaviour
{
    [Header("Race State")]
    public RaceManager raceManager; // Optional: if assigned, shake only runs when race is active
    public RaceAudio raceAudio;

    [Header("Drift Charge & Mini-Turbo")]
    public float driftChargeTimeForBoost = 0.78f;
    public float minDriftSpeed = 5.0f;
    public float minDriftSidewaysSpeed = 2.15f;
    public float boostImpulse = 7.6f;
    public float boostSustainForce = 16.0f; // Smooth, controllable Mini Racer turbo surge
    public float boostDuration = 0.46f;
    public float driftZoneChargeMultiplier = 1.45f;
    [HideInInspector] public float trackBoostScale = 1f;
    [HideInInspector] public float trackChargeRateScale = 1f;

    public event System.Action NiceDriftCompleted;

    [Header("Apex Focus (Optional Subtle Drift Slow-Motion)")]
    public bool enableDriftSlowMo = false;
    [Range(0.65f, 0.95f)] public float driftSlowMoScale = 0.84f;
    public float slowMoEntryDelay = 0.14f;
    public float slowMoInRate = 6.5f;
    public float slowMoOutRate = 10.5f;

    [Header("Boost Trail Colors")]
    public TrailRenderer boostTrail;
    public Color normalTrailColor = new Color(0f, 0.898f, 1f, 0.82f);  // Glowing cyan (#00E5FF)
    public Color turboTrailColor = new Color(0.961f, 0.769f, 0f, 1f); // Racing gold (#F5C400)

    [Header("Camera Shake")]
    public Transform cameraTransform;
    public float impactShakeMagnitude = 0.22f;
    public float impactShakeDuration = 0.12f;
    public float turboShakeMagnitude = 0.10f;
    public float turboShakeDuration = 0.09f;
    public float newBestShakeMagnitude = 0.14f;
    public float newBestShakeDuration = 0.22f;

    private ArcadeCarController car;
    private Rigidbody2D rb;

    private float driftCharge;
    private float sustainedDriftTime;
    private float boostTimer;
    private float shakeTimer;
    private float shakeStrength;
    private Vector3 appliedShakeOffset;
    private float baseFixedDeltaTime = 0.02f;
    private bool slowMoControllingTime;

    private Gradient normalGradient;
    private Gradient turboGradient;
    private Color lastNormalColor;

    private bool IsRaceActive =>
        (car != null && car.enabled) && (raceManager == null || (raceManager.IsRaceActive && !raceManager.IsPaused));

    public float DriftChargeNormalized =>
        driftChargeTimeForBoost > 0.01f ? Mathf.Clamp01(driftCharge / driftChargeTimeForBoost) : 0f;

    public bool IsBoostActive => boostTimer > 0f;

    public float DriftFocusNormalized =>
        enableDriftSlowMo && driftSlowMoScale < 0.99f
            ? Mathf.Clamp01((1f - Time.timeScale) / Mathf.Max(0.01f, 1f - driftSlowMoScale))
            : 0f;

    public float BoostRemainingNormalized =>
        boostDuration > 0.01f && boostTimer > 0f ? Mathf.Clamp01(boostTimer / boostDuration) : 0f;

    void Awake()
    {
        baseFixedDeltaTime = Time.fixedDeltaTime > 0.001f ? Time.fixedDeltaTime : 0.02f;
        car = GetComponent<ArcadeCarController>();
        rb = GetComponent<Rigidbody2D>();

        boostTrail = car.racingLineTrail;

        if (raceManager == null)
            raceManager = FindFirstObjectByType<RaceManager>();

        if (raceAudio == null)
            raceAudio = FindFirstObjectByType<RaceAudio>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        lastNormalColor = normalTrailColor;
        normalGradient = BuildFadeGradient(normalTrailColor);
        turboGradient = BuildFadeGradient(turboTrailColor);

        ApplyTrailGradient(normalGradient, emitting: false);
    }

    void Start()
    {
        if (boostTrail == null && car != null)
            boostTrail = car.racingLineTrail;
    }

    void OnDisable()
    {
        StopAllShakeAndEffects();
    }

    void OnDestroy()
    {
        RestoreTimeScaleImmediate();
    }

    void Update()
    {
        if (!IsRaceActive)
        {
            // Never clobber Time.timeScale = 0 during Pause or Ads; only restore if slow-mo owns it
            if (slowMoControllingTime)
                RestoreTimeScaleImmediate();
            StopAllShakeAndEffects(restoreTime: false);
            return;
        }

        // Rebuild normal gradient cleanly if Portal Edition switched car trail color at runtime
        if (normalTrailColor != lastNormalColor)
        {
            lastNormalColor = normalTrailColor;
            normalGradient = BuildFadeGradient(normalTrailColor);
        }

        // 1. Drift charge ONLY on real committed corner drifts (never small nudges or water-puddle hydroplaning!)
        bool isDrifting = car != null
            && !car.IsHydroplaning
            && car.IsSliding
            && car.CurrentSidewaysSpeed >= minDriftSidewaysSpeed
            && rb.linearVelocity.magnitude > minDriftSpeed;

        if (isDrifting)
        {
            float chargeRate = ((car != null && car.InDriftZone) ? driftZoneChargeMultiplier : 1f) * trackChargeRateScale;
            driftCharge = Mathf.Min(driftChargeTimeForBoost * 1.05f, driftCharge + Time.unscaledDeltaTime * chargeRate);
            sustainedDriftTime += Time.unscaledDeltaTime;
        }
        else
        {
            sustainedDriftTime = 0f;
            if (driftCharge >= driftChargeTimeForBoost)
            {
                TriggerMiniTurbo();
                driftCharge = 0f;
            }
            else if (driftCharge > 0f)
            {
                // Forgiving slow decay so tiny steering corrections mid-corner don't wipe your charge!
                driftCharge = Mathf.MoveTowards(driftCharge, 0f, Time.unscaledDeltaTime * 1.35f);
            }
        }

        // Warm amber tire-mark glow + sharper boost steering control while boosting!
        if (car != null)
        {
            car.SetHotTireMarks(driftCharge >= driftChargeTimeForBoost * 0.92f || boostTimer > 0f);
            car.SetBoostControlState(boostTimer > 0f);
        }

        // 2. Subtle Apex Focus slow-motion during sustained drifts (gives players crisp corner control!)
        UpdateDriftSlowMo(isDrifting);

        // 3. Active mini-turbo timer & trail color (keep normal cyan racing line alive when not boosting!)
        if (boostTimer > 0f)
        {
            boostTimer -= Time.unscaledDeltaTime;
            ApplyTrailGradient(turboGradient, emitting: true);
        }
        else
        {
            ApplyTrailGradient(normalGradient, emitting: car != null && car.showCenterRacingLine);
        }

        // 4. Shake countdown
        if (shakeTimer > 0f)
            shakeTimer -= Time.unscaledDeltaTime;
        else
            shakeStrength = 0f;
    }

    void UpdateDriftSlowMo(bool isDrifting)
    {
        // Never fight Pause or Portal Ad overlays (which set Time.timeScale == 0)
        if (!enableDriftSlowMo || Time.timeScale <= 0.05f)
            return;

        bool wantFocus = isDrifting && sustainedDriftTime >= slowMoEntryDelay && boostTimer <= 0f;
        float targetScale = wantFocus ? Mathf.Clamp(driftSlowMoScale, 0.65f, 0.96f) : 1f;
        float rate = wantFocus ? slowMoInRate : slowMoOutRate;

        float nextScale = Mathf.Lerp(Time.timeScale, targetScale, Time.unscaledDeltaTime * rate);
        if (!wantFocus && Mathf.Abs(1f - nextScale) < 0.008f)
        {
            nextScale = 1f;
            slowMoControllingTime = false;
        }
        else if (wantFocus || slowMoControllingTime)
        {
            slowMoControllingTime = true;
        }

        if (slowMoControllingTime || Mathf.Abs(Time.timeScale - nextScale) > 0.001f)
        {
            Time.timeScale = nextScale;
            Time.fixedDeltaTime = baseFixedDeltaTime * nextScale;
        }
    }

    public void RestoreTimeScaleImmediate()
    {
        if (slowMoControllingTime)
        {
            slowMoControllingTime = false;
            if (Time.timeScale > 0.05f)
                Time.timeScale = 1f;
            Time.fixedDeltaTime = baseFixedDeltaTime;
        }
    }

    /// <summary>Triggered by on-track Boost Pads for an instant punchy speed burst.</summary>
    public void TriggerTrackBoostPad(float impulse = 6.5f, float duration = 0.42f)
    {
        if (!IsRaceActive) return;

        boostTimer = Mathf.Max(boostTimer, duration);
        if (rb != null)
            rb.AddForce(transform.up * impulse, ForceMode2D.Impulse);

        if (car != null)
            car.TriggerExhaustBackfire(superBlue: true, duration: duration);

        RestoreTimeScaleImmediate();
        ApplyTrailGradient(turboGradient, emitting: true);

        shakeStrength = Mathf.Max(shakeStrength, turboShakeMagnitude * 0.85f);
        shakeTimer = Mathf.Max(shakeTimer, turboShakeDuration);

        if (raceAudio != null)
            raceAudio.PlayBoost();
    }

    void FixedUpdate()
    {
        if (IsRaceActive && boostTimer > 0f && rb != null)
            rb.AddForce(transform.up * (boostSustainForce * trackBoostScale), ForceMode2D.Force);
    }

    void LateUpdate()
    {
        RemoveShakeOffset();

        if (!IsRaceActive)
        {
            shakeTimer = 0f;
            shakeStrength = 0f;
            return;
        }

        if (cameraTransform != null && shakeTimer > 0f && shakeStrength > 0f)
        {
            appliedShakeOffset = (Vector3)(Random.insideUnitCircle * shakeStrength);
            cameraTransform.localPosition += appliedShakeOffset;
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsRaceActive) return;

        float impact = collision.relativeVelocity.magnitude;
        if (impact > 5.0f)
        {
            shakeStrength = Mathf.Clamp(impact * 0.024f, 0.05f, impactShakeMagnitude);
            shakeTimer = impactShakeDuration;
            driftCharge = Mathf.Max(0f, driftCharge - 0.22f);
        }
    }

    void TriggerMiniTurbo()
    {
        if (!IsRaceActive) return;

        boostTimer = boostDuration * Mathf.Clamp(trackBoostScale, 0.65f, 1.15f);
        if (rb != null)
            rb.AddForce(transform.up * (boostImpulse * trackBoostScale), ForceMode2D.Impulse);

        if (car != null)
            car.TriggerExhaustBackfire(superBlue: false, duration: boostTimer);

        RestoreTimeScaleImmediate();
        ApplyTrailGradient(turboGradient, emitting: true);

        shakeStrength = turboShakeMagnitude;
        shakeTimer = turboShakeDuration;

        if (raceAudio != null)
            raceAudio.PlayBoost();

        NiceDriftCompleted?.Invoke();
    }

    public void ResetJuice()
    {
        StopAllShakeAndEffects(restoreTime: true);
    }

    public void OnNewBestCelebration()
    {
        if (!IsRaceActive) return;

        shakeStrength = newBestShakeMagnitude;
        shakeTimer = newBestShakeDuration;
    }

    void StopAllShakeAndEffects(bool restoreTime = true)
    {
        driftCharge = 0f;
        sustainedDriftTime = 0f;
        boostTimer = 0f;
        shakeTimer = 0f;
        shakeStrength = 0f;

        if (restoreTime)
            RestoreTimeScaleImmediate();

        if (car != null)
        {
            car.SetHotTireMarks(false);
            car.SetBoostControlState(false);
        }

        RemoveShakeOffset();
        ApplyTrailGradient(normalGradient, emitting: false);
    }

    void RemoveShakeOffset()
    {
        if (cameraTransform != null && appliedShakeOffset != Vector3.zero)
        {
            cameraTransform.localPosition -= appliedShakeOffset;
            appliedShakeOffset = Vector3.zero;
        }
    }

    void ApplyTrailGradient(Gradient gradient, bool emitting)
    {
        if (boostTrail == null) return;
        if (gradient != null)
            boostTrail.colorGradient = gradient;
        boostTrail.emitting = emitting;
    }

    static Gradient BuildFadeGradient(Color color)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(color, 0f),
                new GradientColorKey(color, 1f)
            },
            new[]
            {
                new GradientAlphaKey(color.a, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        return g;
    }
}