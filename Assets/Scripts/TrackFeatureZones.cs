using UnityEngine;

/// <summary>
/// On-track glowing speed strip that gives an instant punchy boost when driven over.
/// Zero custom tag setup required — checks ArcadeJuiceController on entering collider.
/// </summary>
public class TrackBoostPad : MonoBehaviour
{
    public float boostImpulse = 6.5f;
    public float boostDuration = 0.42f;
    public float cooldown = 0.85f;

    private SpriteRenderer padRenderer;
    private Color baseColor = new Color(0f, 0.90f, 1f, 0.85f);
    private Color flashColor = new Color(1f, 0.96f, 0.65f, 1f);
    private float lastTriggerTime = -10f;
    private float flashTimer;

    public void Initialize(SpriteRenderer sr, Color color)
    {
        padRenderer = sr;
        baseColor = color;
        if (padRenderer != null) padRenderer.color = baseColor;
    }

    void Update()
    {
        if (padRenderer == null) return;

        if (flashTimer > 0f)
        {
            flashTimer -= Time.unscaledDeltaTime;
            padRenderer.color = Color.Lerp(baseColor, flashColor, Mathf.Clamp01(flashTimer / 0.25f));
        }
        else
        {
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 5.2f + transform.position.x * 0.25f);
            Color c = baseColor;
            c.a = baseColor.a * pulse;
            padRenderer.color = c;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.unscaledTime - lastTriggerTime < cooldown) return;

        var juice = other.GetComponentInParent<ArcadeJuiceController>();
        if (juice == null) return;

        lastTriggerTime = Time.unscaledTime;
        flashTimer = 0.25f;
        juice.TriggerTrackBoostPad(boostImpulse, boostDuration);
    }
}

/// <summary>
/// Glowing amber apex zone placed on key corners. Drifting inside charges Mini-Turbo 1.65x faster
/// and awards 1.5x Drift Score — visually guiding players to the best drift corners!
/// </summary>
public class TrackDriftZone : MonoBehaviour
{
    private SpriteRenderer zoneRenderer;
    private Color idleColor = new Color(0.961f, 0.769f, 0f, 0.34f);
    private Color activeColor = new Color(1.0f, 0.84f, 0.18f, 0.72f);
    private ArcadeCarController activeCar;

    public void Initialize(SpriteRenderer sr)
    {
        zoneRenderer = sr;
        if (zoneRenderer != null) zoneRenderer.color = idleColor;
    }

    void Update()
    {
        if (zoneRenderer == null) return;
        bool driftingInside = activeCar != null && activeCar.IsSliding;
        Color target = driftingInside ? activeColor : idleColor;
        if (!driftingInside)
        {
            float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 3.4f + transform.position.y * 0.2f);
            target.a *= pulse;
        }
        zoneRenderer.color = Color.Lerp(zoneRenderer.color, target, Time.unscaledDeltaTime * 9f);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var car = other.GetComponentInParent<ArcadeCarController>();
        if (car == null) return;
        activeCar = car;
        car.SetDriftZoneOverlap(true);
    }

    void OnTriggerExit2D(Collider2D other)
    {
        var car = other.GetComponentInParent<ArcadeCarController>();
        if (car == null) return;
        car.SetDriftZoneOverlap(false);
        if (activeCar == car) activeCar = null;
    }

    void OnDisable()
    {
        if (activeCar != null)
        {
            activeCar.SetDriftZoneOverlap(false);
            activeCar = null;
        }
    }
}

/// <summary>
/// Gently animates the molten lava or neon abyss backdrop surrounding rail-less hazard tracks.
/// </summary>
public class TrackHazardBackdropAnimator : MonoBehaviour
{
    private SpriteRenderer backdropRenderer;
    private Material tiledMaterial;
    private Color baseTint = Color.white;
    private Vector2 scrollSpeed = new Vector2(0.035f, 0.022f);
    private float pulseSpeed = 2.1f;

    public void Initialize(SpriteRenderer sr, Material mat, Color tint, Vector2 scroll, float pulse)
    {
        backdropRenderer = sr;
        tiledMaterial = mat;
        baseTint = tint;
        scrollSpeed = scroll;
        pulseSpeed = pulse;
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (tiledMaterial != null)
            tiledMaterial.mainTextureOffset = new Vector2((t * scrollSpeed.x) % 1f, (t * scrollSpeed.y) % 1f);

        if (backdropRenderer != null)
        {
            float glow = 0.90f + 0.10f * Mathf.Sin(t * pulseSpeed);
            backdropRenderer.color = new Color(baseTint.r * glow, baseTint.g * glow, baseTint.b * glow, baseTint.a);
        }
    }
}

/// <summary>
/// Rain-storm water puddle placed on wet tracks. Driving through splashes water and causes
/// a brief hydroplane skid so players either dodge puddles or smoothly counter-steer through them!
/// </summary>
public class TrackWaterPuddle : MonoBehaviour
{
    public float hydroplaneDuration = 0.55f;
    public float cooldown = 0.70f;

    private SpriteRenderer puddleRenderer;
    private Color baseColor = new Color(0.28f, 0.76f, 1.0f, 0.52f);
    private Color rippleColor = new Color(0.85f, 0.97f, 1.0f, 0.88f);
    private float lastHitTime = -10f;
    private float rippleTimer;

    public void Initialize(SpriteRenderer sr)
    {
        puddleRenderer = sr;
        if (puddleRenderer != null) puddleRenderer.color = baseColor;
    }

    void Update()
    {
        if (puddleRenderer == null) return;
        if (rippleTimer > 0f)
        {
            rippleTimer -= Time.unscaledDeltaTime;
            puddleRenderer.color = Color.Lerp(baseColor, rippleColor, Mathf.Clamp01(rippleTimer / 0.30f));
        }
        else
        {
            float shimmer = 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 3.8f + transform.position.x * 0.4f);
            Color c = baseColor;
            c.a = baseColor.a * shimmer;
            puddleRenderer.color = c;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.unscaledTime - lastHitTime < cooldown) return;
        var car = other.GetComponentInParent<ArcadeCarController>();
        if (car == null) return;

        lastHitTime = Time.unscaledTime;
        rippleTimer = 0.30f;
        car.TriggerWaterPuddleHydroplane(hydroplaneDuration);
    }
}

/// <summary>
/// Lightweight camera-following ambient weather particle controller for tracks:
/// Snow on Ice, floating volcanic Ash & Embers on Lava, slanted Rain streaks on RainStorm,
/// and rising glowing Cyber Sparks on NeonVoid. Parented under trackContainer for zero leaks.
/// </summary>
public class TrackWeatherFX : MonoBehaviour
{
    private Transform followCamera;

    void Start()
    {
        if (Camera.main != null) followCamera = Camera.main.transform;
    }

    void LateUpdate()
    {
        if (followCamera == null && Camera.main != null) followCamera = Camera.main.transform;
        if (followCamera != null)
            transform.position = new Vector3(followCamera.position.x, followCamera.position.y, 0f);
    }
}

/// <summary>
/// Neon Void exclusive hazard: pulsing purple EMP / Gravity anomaly placed off-center on the track.
/// Driving through briefly slows your overdrive speed and sparks magenta — dodge them on the cyber line!
/// </summary>
public class TrackVoidEmpZone : MonoBehaviour
{
    public float slowDuration = 0.65f;
    public float cooldown = 0.85f;

    private SpriteRenderer zoneRenderer;
    private Color baseColor = new Color(0.85f, 0.16f, 0.95f, 0.58f);
    private Color hitColor = new Color(1.0f, 0.45f, 0.98f, 0.95f);
    private float lastHitTime = -10f;
    private float flashTimer;

    public void Initialize(SpriteRenderer sr)
    {
        zoneRenderer = sr;
        if (zoneRenderer != null) zoneRenderer.color = baseColor;
    }

    void Update()
    {
        transform.Rotate(0f, 0f, Time.unscaledDeltaTime * 55f);
        if (zoneRenderer == null) return;

        if (flashTimer > 0f)
        {
            flashTimer -= Time.unscaledDeltaTime;
            zoneRenderer.color = Color.Lerp(baseColor, hitColor, Mathf.Clamp01(flashTimer / 0.25f));
        }
        else
        {
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 6.0f + transform.position.x * 0.35f);
            Color c = baseColor;
            c.a = baseColor.a * pulse;
            zoneRenderer.color = c;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.unscaledTime - lastHitTime < cooldown) return;
        var car = other.GetComponentInParent<ArcadeCarController>();
        if (car == null) return;

        lastHitTime = Time.unscaledTime;
        flashTimer = 0.25f;
        car.TriggerVoidEmpSlow(slowDuration);
    }
}



