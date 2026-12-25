using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Backdrop")]
    public Color backgroundColor = new Color(0.043f, 0.067f, 0.118f, 1f); // Dark navy/slate (#0B111E)

    [Header("Follow & Look-Ahead")]
    public float smoothTime = 0.14f;
    public float lookAheadDistance = 2.8f;

    [Header("Dynamic Speed Zoom")]
    public float minZoom = 12f;
    public float maxZoom = 15f;
    public float maxSpeedForZoom = 16f;
    public float zoomSmoothSpeed = 3.2f;

    private Camera cam;
    private Transform cachedTarget;
    private Rigidbody2D targetRb;
    private Vector3 velocity = Vector3.zero;

    private bool isPreviewMode;
    private Vector3 previewPosition;
    private float previewOrthoSize = 24f;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = backgroundColor;
        if (cam.orthographic)
            cam.orthographicSize = minZoom;
    }

    void Start()
    {
        CacheTargetRb();
    }

    void CacheTargetRb()
    {
        cachedTarget = target;
        targetRb = target != null ? target.GetComponent<Rigidbody2D>() : null;
    }

    /// <summary>Frames the entire generated track cleanly on the right side of the viewport for Compete preview.</summary>
    public void SetPreviewBounds(Bounds trackBounds, float leftPanelCoverage = 0.28f)
    {
        if (cam == null) cam = GetComponent<Camera>();
        isPreviewMode = true;

        float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : (16f / 9f);
        float halfH = trackBounds.extents.y * 1.12f;
        float visibleWidthFraction = Mathf.Clamp(1f - leftPanelCoverage, 0.45f, 1f);
        float halfW = (trackBounds.extents.x * 1.15f) / (aspect * visibleWidthFraction);

        previewOrthoSize = Mathf.Clamp(Mathf.Max(halfH, halfW), 16f, 88f);
        // Shift camera slightly left so the track appears centered in the right open area
        float worldShiftX = previewOrthoSize * aspect * (leftPanelCoverage * 0.52f);
        previewPosition = new Vector3(trackBounds.center.x - worldShiftX, trackBounds.center.y, -10f);
    }

    public void ClearPreviewMode(bool snapToTarget = false)
    {
        isPreviewMode = false;
        velocity = Vector3.zero;
        if (snapToTarget && target != null)
        {
            transform.position = new Vector3(target.position.x, target.position.y, -10f);
            if (cam != null && cam.orthographic)
                cam.orthographicSize = minZoom;
        }
    }

    void LateUpdate()
    {
        if (isPreviewMode)
        {
            float dt = Time.unscaledDeltaTime;
            transform.position = Vector3.Lerp(transform.position, previewPosition, dt * 6f);
            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, previewOrthoSize, dt * 6f);
            return;
        }

        if (target == null) return;
        if (target != cachedTarget) CacheTargetRb();

        Vector3 lookAhead = Vector3.zero;
        float currentSpeed = 0f;

        if (targetRb != null)
        {
            currentSpeed = targetRb.linearVelocity.magnitude;
            if (currentSpeed > 0.5f)
            {
                float ratio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.01f, maxSpeedForZoom));
                lookAhead = (Vector3)targetRb.linearVelocity.normalized * (lookAheadDistance * ratio);
            }
        }

        Vector3 desiredPos = new Vector3(target.position.x, target.position.y, -10f) + lookAhead;
        transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref velocity, smoothTime);

        if (cam != null && cam.orthographic)
        {
            float speedRatio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.01f, maxSpeedForZoom));
            float targetZoom = Mathf.Lerp(minZoom, maxZoom, speedRatio);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, zoomSmoothSpeed * Time.deltaTime);
        }
    }
}
