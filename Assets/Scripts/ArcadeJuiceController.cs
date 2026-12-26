using UnityEngine;

[RequireComponent(typeof(ArcadeCarController))]
public class ArcadeJuiceController : MonoBehaviour
{
    [Header("Race State")]
    public RaceManager raceManager; // Optional: if assigned, shake only runs when race is active
    public RaceAudio raceAudio;

    [Header("Drift Charge & Mini-Turbo")]
    public float driftChargeTimeForBoost = 0.85f;
    public float minDriftSpeed = 5f;
    public float boostImpulse = 9.5f;
    public float boostSustainForce = 20.9f; // Matches your original boostImpulse * 2.2f
    public float boostDuration = 0.45f;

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
    private float boostTimer;
    private float shakeTimer;
    private float shakeStrength;
    private Vector3 appliedShakeOffset;

    private Gradient normalGradient;
    private Gradient turboGradient;

    private bool IsRaceActive =>
        (car != null && car.enabled) && (raceManager == null || raceManager.IsRaceActive);

    public float DriftChargeNormalized =>
        driftChargeTimeForBoost > 0.01f ? Mathf.Clamp01(driftCharge / driftChargeTimeForBoost) : 0f;

    public bool IsBoostActive => boostTimer > 0f;

    public float BoostRemainingNormalized =>
        boostDuration > 0.01f && boostTimer > 0f ? Mathf.Clamp01(boostTimer / boostDuration) : 0f;

    void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        rb = GetComponent<Rigidbody2D>();

        boostTrail = car.racingLineTrail;

        if (raceManager == null)
            raceManager = FindFirstObjectByType<RaceManager>();

        if (raceAudio == null)
            raceAudio = FindFirstObjectByType<RaceAudio>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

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

    void Update()
    {
        if (!IsRaceActive)
        {
            StopAllShakeAndEffects();
            return;
        }

        // 1. Drift charge while sliding at speed
        float sidewaysSpeed = Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right));
        bool isDrifting = sidewaysSpeed > car.skidSlipThreshold && rb.linearVelocity.magnitude > minDriftSpeed;

        if (isDrifting)
        {
            driftCharge = Mathf.Min(driftChargeTimeForBoost * 1.05f, driftCharge + Time.deltaTime);
        }
        else
        {
            if (driftCharge >= driftChargeTimeForBoost)
            {
                TriggerMiniTurbo();
                driftCharge = 0f;
            }
            else if (driftCharge > 0f)
            {
                // Smooth decay instead of an abrupt 1-frame snap when exiting an incomplete drift
                driftCharge = Mathf.MoveTowards(driftCharge, 0f, Time.deltaTime * 2.2f);
            }
        }

        // 2. Active mini-turbo timer & trail color
        if (boostTimer > 0f)
        {
            boostTimer -= Time.deltaTime;
            ApplyTrailGradient(turboGradient, emitting: true);
        }
        else
        {
            ApplyTrailGradient(normalGradient, emitting: false);
        }

        // 3. Shake countdown
        if (shakeTimer > 0f)
            shakeTimer -= Time.deltaTime;
        else
            shakeStrength = 0f;
    }

    void FixedUpdate()
    {
        if (IsRaceActive && boostTimer > 0f && rb != null)
            rb.AddForce(transform.up * boostSustainForce, ForceMode2D.Force);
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
        if (impact > 4.5f)
        {
            shakeStrength = Mathf.Clamp(impact * 0.025f, 0.05f, impactShakeMagnitude);
            shakeTimer = impactShakeDuration;
            driftCharge = Mathf.Max(0f, driftCharge - 0.35f);
        }
    }

    void TriggerMiniTurbo()
    {
        if (!IsRaceActive) return;

        boostTimer = boostDuration;
        if (rb != null)
            rb.AddForce(transform.up * boostImpulse, ForceMode2D.Impulse);

        ApplyTrailGradient(turboGradient, emitting: true);

        shakeStrength = turboShakeMagnitude;
        shakeTimer = turboShakeDuration;

        if (raceAudio != null)
            raceAudio.PlayBoost();
    }

    public void ResetJuice()
    {
        StopAllShakeAndEffects();
    }

    public void OnNewBestCelebration()
    {
        if (!IsRaceActive) return;

        shakeStrength = newBestShakeMagnitude;
        shakeTimer = newBestShakeDuration;
    }

    void StopAllShakeAndEffects()
    {
        driftCharge = 0f;
        boostTimer = 0f;
        shakeTimer = 0f;
        shakeStrength = 0f;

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