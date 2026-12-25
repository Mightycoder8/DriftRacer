using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraRig2D : MonoBehaviour
{
    public enum CameraAngleMode
    {
        FollowNorthUp,
        HeadUpRotate,
        LookAheadApex,
        DynamicZoom,
        TrackOverview
    }

    [Header("Targets")]
    public Transform target;
    public TrackGenerator trackGenerator; // Optional: for TrackOverview framing

    [Header("Angle & Smoothing")]
    public CameraAngleMode mode = CameraAngleMode.FollowNorthUp;
    public float positionSmoothTime = 0.14f;
    public float rotationSmoothSpeed = 8f;
    public float lookAheadDistance = 3.2f;

    [Header("Orthographic Sizes")]
    public float followOrthoSize = 17f;
    public float maxSpeedOrthoSize = 20.5f;
    public float overviewOrthoSize = 36f;
    public float maxSpeed = 21f;
    public float zoomSmoothSpeed = 4f;

    [Header("Overview Center")]
    public Vector2 overviewCenter = Vector2.zero;

    private Camera cam;
    private Rigidbody2D targetRb;
    private Vector3 posVelocity;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
    }

    void Start()
    {
        if (target != null)
            targetRb = target.GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.C))
            CycleMode();
    }

    public void CycleMode()
    {
        int next = ((int)mode + 1) % System.Enum.GetValues(typeof(CameraAngleMode)).Length;
        mode = (CameraAngleMode)next;
    }

    public void SetMode(CameraAngleMode newMode) => mode = newMode;

    void LateUpdate()
    {
        if (target == null && mode != CameraAngleMode.TrackOverview) return;
        if (target != null && targetRb == null)
            targetRb = target.GetComponent<Rigidbody2D>();

        float speed = targetRb != null ? targetRb.linearVelocity.magnitude : 0f;
        float speedRatio = Mathf.Clamp01(speed / Mathf.Max(0.01f, maxSpeed));

        Vector3 desiredPos = transform.position;
        float desiredAngleZ = 0f;
        float desiredSize = followOrthoSize;

        switch (mode)
        {
            case CameraAngleMode.FollowNorthUp:
                desiredPos = new Vector3(target.position.x, target.position.y, -10f);
                desiredAngleZ = 0f;
                desiredSize = followOrthoSize;
                break;

            case CameraAngleMode.HeadUpRotate:
                desiredPos = new Vector3(target.position.x, target.position.y, -10f);
                desiredAngleZ = -target.eulerAngles.z; // Keeps car nose pointing up
                desiredSize = followOrthoSize;
                break;

            case CameraAngleMode.LookAheadApex:
                Vector2 dir = GetLookAheadDirection(speed);
                Vector3 lead = (Vector3)(dir * lookAheadDistance * speedRatio);
                desiredPos = new Vector3(target.position.x, target.position.y, -10f) + lead;
                desiredAngleZ = 0f;
                desiredSize = Mathf.Lerp(followOrthoSize, maxSpeedOrthoSize, speedRatio * 0.6f);
                break;

            case CameraAngleMode.DynamicZoom:
                Vector2 velDir = GetLookAheadDirection(speed);
                desiredPos = new Vector3(target.position.x, target.position.y, -10f) + (Vector3)(velDir * 1.5f * speedRatio);
                desiredAngleZ = 0f;
                desiredSize = Mathf.Lerp(followOrthoSize, maxSpeedOrthoSize, speedRatio);
                break;

            case CameraAngleMode.TrackOverview:
                Vector2 center = ComputeTrackCenter();
                desiredPos = new Vector3(center.x, center.y, -10f);
                desiredAngleZ = 0f;
                desiredSize = overviewOrthoSize;
                break;
        }

        transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref posVelocity, positionSmoothTime);

        float currentZ = transform.eulerAngles.z;
        float nextZ = Mathf.LerpAngle(currentZ, desiredAngleZ, 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime));
        transform.rotation = Quaternion.Euler(0f, 0f, nextZ);

        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, desiredSize, 1f - Mathf.Exp(-zoomSmoothSpeed * Time.deltaTime));
    }

    Vector2 GetLookAheadDirection(float speed)
    {
        if (targetRb != null && speed > 0.75f)
            return targetRb.linearVelocity.normalized;
        return target != null ? (Vector2)target.up : Vector2.up;
    }

    Vector2 ComputeTrackCenter()
    {
        if (trackGenerator != null && trackGenerator.CenterPoints != null && trackGenerator.CenterPoints.Count > 0)
        {
            List<Vector3> pts = trackGenerator.CenterPoints;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < pts.Count; i++)
                sum += (Vector2)pts[i];
            return sum / pts.Count;
        }
        return overviewCenter;
    }
}