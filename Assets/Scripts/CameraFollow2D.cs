using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Backdrop")]
    public Color backgroundColor = new Color(0.043f, 0.067f, 0.125f, 1f); // Deep midnight navy (#0B1120)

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

    void LateUpdate()
    {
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
