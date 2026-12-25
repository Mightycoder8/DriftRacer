using UnityEngine;

public class ArcadeCarControllerLearning : MonoBehaviour
{
    [Header("MiniRacer Controls")]
    public bool autoAccelerate = true;
    public float acceleration = 22f;
    public float maxSpeed = 21f;

    [Header("Smooth Steering & Drift")]
    public float turnSpeed = 200f;
    public float steerSmoothness = 9f;
    [Range(0f, 1f)] public float straightGrip = 0.10f;
    [Range(0f, 1f)] public float cornerDriftGrip = 0.90f;

    [Header("Tire Skid Trails (Auto-created if empty)")]
    public TrailRenderer[] skidTrails;
    public float rearWheelSpacing = 0.24f;
    public float rearWheelOffset = -0.35f;
    public float skidSlipThreshold = 2.0f;

    [Header("Optional Smoke")]
    public ParticleSystem driftSmoke;

    private Rigidbody2D rb;
    private float moveInput;
    private float currentSteer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (skidTrails == null || skidTrails.Length == 0)
        {
            skidTrails = new TrailRenderer[]
            {
                CreateTireTrail("SkidLeft",  new Vector3(-rearWheelSpacing, rearWheelOffset, 0f)),
                CreateTireTrail("SkidRight", new Vector3( rearWheelSpacing, rearWheelOffset, 0f))
            };
        }
    }

    public void PlaceOnTrack(Vector2 startPosition, Vector2 forwardDirection)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();

        rb.position = startPosition;
        transform.position = startPosition;

        if (forwardDirection.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(forwardDirection.y, forwardDirection.x) * Mathf.Rad2Deg - 90f;
            rb.rotation = angle;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        currentSteer = 0f;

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
    }

    void OnDisable()
    {
        if (skidTrails != null)
        {
            foreach (var trail in skidTrails)
                if (trail != null) trail.emitting = false;
        }
        if (driftSmoke != null && driftSmoke.isPlaying) driftSmoke.Stop();
        currentSteer = 0f;
    }

    void Update()
    {
        float targetSteer = Input.GetAxisRaw("Horizontal");
        // if (targetSteer == 0f && Input.GetMouseButton(0))
        // {
        //     targetSteer = Input.mousePosition.x < Screen.width * 0.5f ? -1f : 1f;
        // }

        currentSteer = Mathf.MoveTowards(currentSteer, targetSteer, steerSmoothness * Time.deltaTime);
        moveInput = autoAccelerate ? 1f : Input.GetAxisRaw("Vertical");

        float sidewaysSpeed = Mathf.Abs(Vector2.Dot(rb.linearVelocity, transform.right));
        bool isSliding = sidewaysSpeed > skidSlipThreshold && rb.linearVelocity.magnitude > 4f;

        foreach (var trail in skidTrails)
        {
            if (trail != null) trail.emitting = isSliding;
        }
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
        bool canAccelerateBackward = moveInput < 0f && forwardSpeed > -maxSpeed;
        if (canAccelerateBackward || canAccelerateForward)
        {
            rb.AddForce(transform.up * moveInput * acceleration, ForceMode2D.Force);
        }

        Vector2 forwardVel = transform.up * Vector2.Dot(rb.linearVelocity, transform.up);
        Vector2 rightVel = transform.right * Vector2.Dot(rb.linearVelocity, transform.right);
        float grip = Mathf.Lerp(straightGrip, cornerDriftGrip, Mathf.Abs(currentSteer));
        rb.linearVelocity = forwardVel + rightVel * grip;

        float speedFactor = Mathf.Clamp01(rb.linearVelocity.magnitude / 2.5f);
        float rotation = -currentSteer * turnSpeed * speedFactor * Time.fixedDeltaTime;
        rb.MoveRotation(rb.rotation + rotation);
    }

    TrailRenderer CreateTireTrail(string trailName, Vector3 localOffset)
    {
        GameObject go = new GameObject(trailName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localOffset;

        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 1.4f;
        tr.startWidth = 0.14f;
        tr.endWidth = 0.08f;
        tr.minVertexDistance = 0.08f;
        tr.sortingOrder = 4;
        tr.emitting = false;
        tr.material = new Material(Shader.Find("Sprites/Default"));

        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.black, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        tr.colorGradient = g;

        return tr;
    }
}