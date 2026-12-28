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
    public float driftFocusZoomPull = 0.75f;
    public float boostZoomKick = 0.95f;

    private Camera cam;
    private Transform cachedTarget;
    private Rigidbody2D targetRb;
    private ArcadeJuiceController targetJuice;
    private Vector3 velocity = Vector3.zero;

    private bool isPreviewMode;
    private Bounds lastPreviewBounds;
    private float lastPanelCoverage = 0.28f;
    private Vector3 previewPosition;
    private float previewOrthoSize = 24f;
    private int lastScreenW;
    private int lastScreenH;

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
        targetJuice = target != null ? target.GetComponent<ArcadeJuiceController>() : null;
    }

    /// <summary>Frames the entire generated track cleanly around the Compete panel
    /// (right side on landscape screens, top half on portrait phone screens).</summary>
    public void SetPreviewBounds(Bounds trackBounds, float panelCoverage = 0.28f)
    {
        if (cam == null) cam = GetComponent<Camera>();
        isPreviewMode = true;
        lastPreviewBounds = trackBounds;
        lastPanelCoverage = panelCoverage;
        RecomputePreviewFraming();
    }

    void RecomputePreviewFraming()
    {
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : (16f / 9f);

        if (aspect < 1.15f)
        {
            // Portrait phone: Compete card docks at bottom ~52%, frame track in top ~48%
            float bottomCoverage = 0.52f;
            float visibleHeightFrac = 1f - bottomCoverage;
            float halfH = (lastPreviewBounds.extents.y * 1.16f) / visibleHeightFrac;
            float halfW = (lastPreviewBounds.extents.x * 1.14f) / Mathf.Max(0.35f, aspect);
            previewOrthoSize = Mathf.Clamp(Mathf.Max(halfH, halfW), 18f, 110f);

            // Shift camera slightly DOWN so track appears centered in the TOP open area
            float worldShiftY = previewOrthoSize * (bottomCoverage * 0.85f);
            previewPosition = new Vector3(lastPreviewBounds.center.x, lastPreviewBounds.center.y - worldShiftY, -10f);
        }
        else
        {
            // Landscape: Compete card docks on left ~28%, frame track in right ~72%
            float halfH = lastPreviewBounds.extents.y * 1.12f;
            float visibleWidthFraction = Mathf.Clamp(1f - lastPanelCoverage, 0.45f, 1f);
            float halfW = (lastPreviewBounds.extents.x * 1.15f) / (aspect * visibleWidthFraction);

            previewOrthoSize = Mathf.Clamp(Mathf.Max(halfH, halfW), 16f, 88f);
            float worldShiftX = previewOrthoSize * aspect * (lastPanelCoverage * 0.52f);
            previewPosition = new Vector3(lastPreviewBounds.center.x - worldShiftX, lastPreviewBounds.center.y, -10f);
        }
    }

    public void ClearPreviewMode(bool snapToTarget = false)
    {
        isPreviewMode = false;
        velocity = Vector3.zero;
        if (snapToTarget && target != null)
        {
            transform.position = new Vector3(target.position.x, target.position.y, -10f);
            if (cam != null && cam.orthographic)
                cam.orthographicSize = GetResponsiveMinZoom();
        }
    }

    float GetAspectZoomMultiplier()
    {
        if (cam == null) return 1f;
        float aspect = cam.aspect;
        // On portrait/narrow screens, zoom out slightly so player still sees upcoming corners left & right
        if (aspect < 1.15f)
            return Mathf.Clamp(1.22f / Mathf.Max(0.45f, aspect), 1.0f, 1.85f);
        return 1f;
    }

    float GetResponsiveMinZoom() => minZoom * GetAspectZoomMultiplier();

    void LateUpdate()
    {
        if (isPreviewMode)
        {
            if (Screen.width != lastScreenW || Screen.height != lastScreenH)
                RecomputePreviewFraming();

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
            float mult = GetAspectZoomMultiplier();
            float speedRatio = Mathf.Clamp01(currentSpeed / Mathf.Max(0.01f, maxSpeedForZoom));
            float targetZoom = Mathf.Lerp(minZoom * mult, maxZoom * mult, speedRatio);
            if (targetJuice != null)
            {
                targetZoom -= targetJuice.DriftFocusNormalized * driftFocusZoomPull;
                if (targetJuice.IsBoostActive)
                    targetZoom += boostZoomKick;
            }
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, zoomSmoothSpeed * Time.unscaledDeltaTime);
        }
    }
}
