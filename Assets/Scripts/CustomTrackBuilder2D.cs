using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(LineRenderer))]
public class CustomTrackBuilder2D : MonoBehaviour
{
    public enum LoopHandlingMode
    {
        BlockIntersections,  // Reject clicks that cross existing segments
        WarnOnly,            // Flag overlap in StatusMessage, still allow building
        AutoTrimOnIntersect  // Revert to last non-intersecting point
    }

    [Header("Core References")]
    public Camera targetCamera;
    public TrackGenerator trackGenerator;
    public RaceManager raceManager;
    public ArcadeCarController carController;

    [Header("Drawing Rules")]
    public bool isDrawingMode = false;
    public int minControlPoints = 4;
    public int maxControlPoints = 32;
    public float minPointSpacing = 4.5f;
    public float closeLoopSnapDistance = 4.5f;
    public bool requireClosedLoop = true;
    public LoopHandlingMode loopHandling = LoopHandlingMode.BlockIntersections;

    [Header("Click-and-Drag Pan & Zoom (Draw Mode)")]
    public bool allowPanAndZoom = true;
    public float dragThresholdPixels = 8f;
    public float panSpeedMultiplier = 1f;
    public float minOrthoSize = 10f;
    public float maxOrthoSize = 110f;
    public float zoomStep = 5f;
    public float initialDrawOrthoSize = 38f;

    [Header("Spline & Colliders")]
    public int smoothnessPerSegment = 14;
    public float trackWidth = 4.4f;
    public float curbWidth = 0.65f;
    public int curbDashLength = 3;
    public Color roadColor = new Color(0.20f, 0.25f, 0.35f, 1f);
    public Color curbPrimary = new Color(0.84f, 0.18f, 0.22f, 1f);
    public Color curbSecondary = new Color(0.92f, 0.94f, 0.97f, 1f);

    [Header("Preview Visuals")]
    public Color previewLineColor = new Color(0.96f, 0.77f, 0.0f, 0.9f);
    public Color invalidPreviewColor = new Color(1f, 0.25f, 0.25f, 0.95f);
    public Color nodeColor = new Color(1f, 1f, 1f, 0.95f);
    public float nodeRadius = 0.55f;

    public string StatusMessage { get; private set; } = "";
    public bool HasSelfIntersection { get; private set; }
    public int PointCount => drawnPoints.Count;
    public bool CanBuildTrack =>
        drawnPoints.Count >= minControlPoints &&
        (loopHandling != LoopHandlingMode.BlockIntersections || !HasSelfIntersection);

    private readonly List<Vector2> drawnPoints = new List<Vector2>();
    private readonly List<GameObject> nodeMarkers = new List<GameObject>();
    private LineRenderer previewLine;
    private GameObject builtTrackContainer;
    private PhysicsMaterial2D wallMaterial;
    private Material sharedMat;
    private Sprite circleSprite;

    // Pan & drag state
    private bool isPointerDown;
    private bool isDraggingPan;
    private Vector3 pointerDownScreenPos;
    private Vector3 lastPanWorldPos;

    // Camera rig pause/restore state
    private Behaviour pausedCameraRig;
    private bool prevCameraRigEnabled;

    void Awake()
    {
        if (targetCamera == null) targetCamera = Camera.main;

        previewLine = GetComponent<LineRenderer>();
        previewLine.useWorldSpace = true;
        previewLine.loop = false;
        previewLine.startWidth = 0.35f;
        previewLine.endWidth = 0.35f;
        previewLine.sortingOrder = 20;

        Shader s = Shader.Find("Sprites/Default");
        if (s != null) sharedMat = new Material(s);
        previewLine.material = sharedMat;
        previewLine.startColor = previewLineColor;
        previewLine.endColor = previewLineColor;

        wallMaterial = new PhysicsMaterial2D("CustomWallSlide")
        {
            friction = 0f,
            bounciness = 0.2f
        };

        circleSprite = CreateCircleSprite();
    }

    void OnDestroy()
    {
        RestoreCameraRig();
        if (wallMaterial != null) Destroy(wallMaterial);
        if (sharedMat != null) Destroy(sharedMat);
        if (circleSprite != null) Destroy(circleSprite.texture);
    }

    void Update()
    {
        if (!isDrawingMode) return;

        HandlePanAndZoom();
        HandlePointInput();

        if (Input.GetMouseButtonDown(1))
            UndoLastPoint();

        if (Input.GetKeyDown(KeyCode.Return) && CanBuildTrack)
            BuildAndPlayCustomTrack();

        EvaluateLoopIntersection();
        UpdatePreviewLine();
    }

    void HandlePanAndZoom()
    {
        if (!allowPanAndZoom || targetCamera == null) return;

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f && targetCamera.orthographic)
        {
            targetCamera.orthographicSize = Mathf.Clamp(
                targetCamera.orthographicSize - scroll * zoomStep,
                minOrthoSize,
                maxOrthoSize
            );
        }

        // Middle-click drag pans anytime in draw mode
        if (Input.GetMouseButtonDown(2))
        {
            isDraggingPan = true;
            lastPanWorldPos = ScreenToWorld2D(Input.mousePosition);
        }
        else if (Input.GetMouseButtonUp(2))
        {
            isDraggingPan = false;
        }

        if (Input.GetMouseButton(2) && isDraggingPan)
        {
            PanCameraToCurrentPointer();
        }
    }

    void HandlePointInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            isPointerDown = true;
            isDraggingPan = false;
            pointerDownScreenPos = Input.mousePosition;
            lastPanWorldPos = ScreenToWorld2D(Input.mousePosition);
        }

        if (Input.GetMouseButton(0) && isPointerDown && allowPanAndZoom && targetCamera != null)
        {
            if (Vector3.Distance(Input.mousePosition, pointerDownScreenPos) >= dragThresholdPixels)
                isDraggingPan = true;

            if (isDraggingPan)
                PanCameraToCurrentPointer();
        }

        if (Input.GetMouseButtonUp(0) && isPointerDown)
        {
            bool wasPan = isDraggingPan;
            isPointerDown = false;
            isDraggingPan = false;

            if (wasPan) return;

            Vector2 worldPt = ScreenToWorld2D(Input.mousePosition);

            // Snap-close loop near starting node
            if (drawnPoints.Count >= minControlPoints &&
                Vector2.Distance(worldPt, drawnPoints[0]) <= closeLoopSnapDistance)
            {
                if (CanBuildTrack)
                    BuildAndPlayCustomTrack();
                else
                    StatusMessage = "Fix overlapping track segments before closing.";
                return;
            }

            if (drawnPoints.Count >= maxControlPoints)
            {
                StatusMessage = $"Max {maxControlPoints} points reached.";
                return;
            }

            if (drawnPoints.Count > 0 &&
                Vector2.Distance(worldPt, drawnPoints[drawnPoints.Count - 1]) < minPointSpacing)
            {
                StatusMessage = "Points too close—drag to pan or click further apart.";
                return;
            }

            if (WouldIntersectExisting(worldPt))
            {
                if (loopHandling == LoopHandlingMode.BlockIntersections)
                {
                    StatusMessage = "Tracks cannot cross each other. Pan or click elsewhere.";
                    return;
                }
                if (loopHandling == LoopHandlingMode.AutoTrimOnIntersect)
                {
                    UndoLastPoint();
                    StatusMessage = "Trimmed overlapping point.";
                    return;
                }
            }

            AddPoint(worldPt);
            StatusMessage = "";
        }
    }

    void PanCameraToCurrentPointer()
    {
        if (targetCamera == null) return;
        Vector3 currWorld = ScreenToWorld2D(Input.mousePosition);
        Vector3 delta = (lastPanWorldPos - currWorld) * panSpeedMultiplier;
        targetCamera.transform.position += new Vector3(delta.x, delta.y, 0f);
        lastPanWorldPos = ScreenToWorld2D(Input.mousePosition);
    }

    public void EnterDrawingMode()
    {
        isDrawingMode = true;
        HasSelfIntersection = false;
        StatusMessage = "Click points • Drag to pan • Scroll to zoom • Right-click Undo";
        ClearDrawnPoints();

        PauseCameraRigForDrawing();

        if (raceManager != null)
        {
            raceManager.StopAllCoroutines();
            raceManager.enabled = false;
        }

        if (carController != null)
        {
            carController.enabled = false;
            carController.ClearTrails();
        }

        if (trackGenerator != null)
            trackGenerator.gameObject.SetActive(false);

        if (builtTrackContainer != null)
            Destroy(builtTrackContainer);
    }

    void PauseCameraRigForDrawing()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;

        RestoreCameraRig();

        Behaviour rig = targetCamera.GetComponent<CameraRig2D>();
        if (rig == null) rig = targetCamera.GetComponent<CameraFollow2D>();
        if (rig == null) rig = FindFirstObjectByType<CameraRig2D>();
        if (rig == null) rig = FindFirstObjectByType<CameraFollow2D>();

        if (rig != null)
        {
            pausedCameraRig = rig;
            prevCameraRigEnabled = rig.enabled;
            rig.enabled = false;
        }

        targetCamera.transform.rotation = Quaternion.identity;
        if (targetCamera.orthographic)
        {
            targetCamera.orthographicSize = Mathf.Clamp(
                Mathf.Max(targetCamera.orthographicSize, initialDrawOrthoSize),
                minOrthoSize,
                maxOrthoSize
            );
        }
    }

    void RestoreCameraRig()
    {
        if (pausedCameraRig != null)
        {
            pausedCameraRig.enabled = prevCameraRigEnabled;
            pausedCameraRig = null;
        }
    }

    public void ClearDrawnPoints()
    {
        drawnPoints.Clear();
        for (int i = 0; i < nodeMarkers.Count; i++)
            if (nodeMarkers[i] != null) Destroy(nodeMarkers[i]);
        nodeMarkers.Clear();
        HasSelfIntersection = false;
        UpdatePreviewLine();
    }

    public void UndoLastPoint()
    {
        if (drawnPoints.Count == 0) return;
        int last = drawnPoints.Count - 1;
        drawnPoints.RemoveAt(last);
        if (nodeMarkers.Count > last)
        {
            if (nodeMarkers[last] != null) Destroy(nodeMarkers[last]);
            nodeMarkers.RemoveAt(last);
        }
        EvaluateLoopIntersection();
        UpdatePreviewLine();
    }

    public void BuildAndPlayCustomTrack()
    {
        if (!CanBuildTrack) return;

        isDrawingMode = false;
        previewLine.positionCount = 0;
        HideMarkers();
        RestoreCameraRig();

        List<Vector3> centerPts = SampleClosedCatmullRom(drawnPoints, smoothnessPerSegment);
        RebuildPlayableTrackObjects(centerPts);
        PlaceCarAtStart(centerPts);

        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartRace();
        }
    }

    void AddPoint(Vector2 pt)
    {
        drawnPoints.Add(pt);

        GameObject marker = new GameObject($"Point_{drawnPoints.Count}");
        marker.transform.SetParent(transform, true);
        marker.transform.position = new Vector3(pt.x, pt.y, -0.5f);

        var sr = marker.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = drawnPoints.Count == 1 ? new Color(0.2f, 1f, 0.45f, 1f) : nodeColor;
        sr.sortingOrder = 25;
        marker.transform.localScale = Vector3.one * nodeRadius;
        nodeMarkers.Add(marker);
    }

    void HideMarkers()
    {
        for (int i = 0; i < nodeMarkers.Count; i++)
            if (nodeMarkers[i] != null) nodeMarkers[i].SetActive(false);
    }

    bool WouldIntersectExisting(Vector2 candidate)
    {
        if (drawnPoints.Count < 3) return false;
        Vector2 a = drawnPoints[drawnPoints.Count - 1];
        Vector2 b = candidate;

        for (int i = 0; i < drawnPoints.Count - 2; i++)
        {
            if (SegmentsIntersect(a, b, drawnPoints[i], drawnPoints[i + 1]))
                return true;
        }
        return false;
    }

    void EvaluateLoopIntersection()
    {
        HasSelfIntersection = false;
        if (drawnPoints.Count < 4) return;

        for (int i = 0; i < drawnPoints.Count - 1; i++)
        {
            for (int j = i + 2; j < drawnPoints.Count - 1; j++)
            {
                if (i == 0 && j == drawnPoints.Count - 2) continue;
                if (SegmentsIntersect(drawnPoints[i], drawnPoints[i + 1], drawnPoints[j], drawnPoints[j + 1]))
                {
                    HasSelfIntersection = true;
                    StatusMessage = "Overlap detected! Undo last point or drag out.";
                    return;
                }
            }
        }

        if (requireClosedLoop && drawnPoints.Count >= minControlPoints)
        {
            Vector2 closeA = drawnPoints[drawnPoints.Count - 1];
            Vector2 closeB = drawnPoints[0];
            for (int i = 1; i < drawnPoints.Count - 2; i++)
            {
                if (SegmentsIntersect(closeA, closeB, drawnPoints[i], drawnPoints[i + 1]))
                {
                    HasSelfIntersection = true;
                    StatusMessage = "Closing loop crosses track—add a point to route around.";
                    return;
                }
            }
        }
    }

    static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
    {
        float d1 = Direction(q1, q2, p1);
        float d2 = Direction(q1, q2, p2);
        float d3 = Direction(p1, p2, q1);
        float d4 = Direction(p1, p2, q2);

        return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
               ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
    }

    static float Direction(Vector2 a, Vector2 b, Vector2 c)
        => (c.x - a.x) * (b.y - a.y) - (b.x - a.x) * (c.y - a.y);

    void UpdatePreviewLine()
    {
        if (previewLine == null) return;

        Color lineCol = HasSelfIntersection ? invalidPreviewColor : previewLineColor;
        previewLine.startColor = lineCol;
        previewLine.endColor = lineCol;

        if (drawnPoints.Count < 2)
        {
            previewLine.positionCount = 0;
            return;
        }

        if (drawnPoints.Count >= minControlPoints && requireClosedLoop)
        {
            List<Vector3> loop = SampleClosedCatmullRom(drawnPoints, Mathf.Max(6, smoothnessPerSegment / 2));
            previewLine.loop = true;
            previewLine.positionCount = loop.Count;
            previewLine.SetPositions(loop.ToArray());
        }
        else
        {
            previewLine.loop = false;
            previewLine.positionCount = drawnPoints.Count;
            for (int i = 0; i < drawnPoints.Count; i++)
                previewLine.SetPosition(i, new Vector3(drawnPoints[i].x, drawnPoints[i].y, 0f));
        }
    }

    Vector2 ScreenToWorld2D(Vector3 screenPos)
    {
        float dist = Mathf.Abs(targetCamera.transform.position.z);
        Vector3 wp = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, dist));
        return new Vector2(wp.x, wp.y);
    }

    void RebuildPlayableTrackObjects(List<Vector3> centerPts)
    {
        if (builtTrackContainer != null) Destroy(builtTrackContainer);
        builtTrackContainer = new GameObject("CustomTrack_Runtime");

        int n = centerPts.Count;
        Vector2[] normals = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = centerPts[(i - 1 + n) % n];
            Vector2 curr = centerPts[i];
            Vector2 next = centerPts[(i + 1) % n];

            Vector2 t1 = (curr - prev).normalized;
            Vector2 t2 = (next - curr).normalized;
            Vector2 n1 = new Vector2(-t1.y, t1.x);
            Vector2 n2 = new Vector2(-t2.y, t2.x);

            Vector2 avg = n1 + n2;
            normals[i] = avg.sqrMagnitude > 0.0001f ? avg.normalized : n2;
        }

        float halfRoad = trackWidth * 0.5f;
        float curbOffset = halfRoad + curbWidth * 0.42f;

        List<Vector2> leftWall = new List<Vector2>(n);
        List<Vector2> rightWall = new List<Vector2>(n);
        List<Vector3> leftCurb = new List<Vector3>(n);
        List<Vector3> rightCurb = new List<Vector3>(n);

        for (int i = 0; i < n; i++)
        {
            Vector2 c = centerPts[i];
            Vector2 norm = normals[i];

            leftWall.Add(c + norm * halfRoad);
            rightWall.Add(c - norm * halfRoad);
            leftCurb.Add((Vector3)(c + norm * curbOffset));
            rightCurb.Add((Vector3)(c - norm * curbOffset));
        }

        CreateRibbon("CustomAsphalt", centerPts, trackWidth, roadColor, 1);
        CreateDashedCurb("CustomLeftCurb", leftCurb, curbWidth, 0);
        CreateDashedCurb("CustomRightCurb", rightCurb, curbWidth, 0);

        CreateSafeEdgeChains("CustomLeftWall", leftWall, centerPts, halfRoad * 0.96f);
        CreateSafeEdgeChains("CustomRightWall", rightWall, centerPts, halfRoad * 0.96f);

        // Start/Finish trigger
        Vector2 startDir = ((Vector2)(centerPts[1] - centerPts[0])).normalized;
        float angle = Mathf.Atan2(startDir.y, startDir.x) * Mathf.Rad2Deg - 90f;

        GameObject finish = new GameObject("StartFinish");
        finish.transform.SetParent(builtTrackContainer.transform);
        finish.transform.position = centerPts[0];
        finish.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        finish.tag = "Finish";
        var fCol = finish.AddComponent<BoxCollider2D>();
        fCol.isTrigger = true;
        fCol.size = new Vector2(trackWidth, 0.9f);

        // Checkpoints
        int cpCount = 4;
        int step = Mathf.Max(1, n / (cpCount + 1));
        for (int c = 1; c <= cpCount; c++)
        {
            int idx = (c * step) % n;
            Vector2 dir = ((Vector2)(centerPts[(idx + 1) % n] - centerPts[idx])).normalized;
            float cpAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;

            GameObject cp = new GameObject($"Checkpoint_{c}");
            cp.transform.SetParent(builtTrackContainer.transform);
            cp.transform.position = centerPts[idx];
            cp.transform.rotation = Quaternion.Euler(0f, 0f, cpAngle);
            cp.tag = "Checkpoint";
            var col = cp.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(trackWidth * 1.1f, 1.2f);
        }
    }

    void CreateSafeEdgeChains(string baseName, List<Vector2> wallPts, List<Vector3> centerPts, float minRoadClearance)
    {
        GameObject parent = new GameObject(baseName);
        parent.transform.SetParent(builtTrackContainer.transform);

        float minSqr = minRoadClearance * minRoadClearance;
        int localWindow = Mathf.Max(2, smoothnessPerSegment);
        List<Vector2> chain = new List<Vector2>();
        int chainIdx = 0;
        int n = wallPts.Count;

        for (int i = 0; i < n; i++)
        {
            Vector2 pt = wallPts[i];

            bool insideRoad = false;
            for (int j = 0; j < centerPts.Count; j++)
            {
                int dist = Mathf.Min(Mathf.Abs(i - j), n - Mathf.Abs(i - j));
                if (dist <= localWindow) continue;

                if ((pt - (Vector2)centerPts[j]).sqrMagnitude < minSqr)
                {
                    insideRoad = true;
                    break;
                }
            }

            if (insideRoad)
            {
                FlushWallChain(parent.transform, baseName, ref chainIdx, chain);
                continue;
            }

            if (chain.Count > 0 && SegmentTooCloseToCenter(chain[chain.Count - 1], pt, centerPts, minRoadClearance * 0.85f))
            {
                FlushWallChain(parent.transform, baseName, ref chainIdx, chain);
                chain.Add(pt);
                continue;
            }

            chain.Add(pt);
        }

        FlushWallChain(parent.transform, baseName, ref chainIdx, chain);
    }

    static bool SegmentTooCloseToCenter(Vector2 a, Vector2 b, List<Vector3> centerPts, float minDist)
    {
        Vector2 ab = b - a;
        float lenSqr = ab.sqrMagnitude;
        if (lenSqr < 0.0001f) return false;

        float minSqr = minDist * minDist;
        for (int i = 0; i < centerPts.Count; i += 2)
        {
            Vector2 c = centerPts[i];
            float t = Mathf.Clamp01(Vector2.Dot(c - a, ab) / lenSqr);
            Vector2 closest = a + ab * t;
            if ((c - closest).sqrMagnitude < minSqr)
                return true;
        }
        return false;
    }

    void FlushWallChain(Transform parent, string baseName, ref int idx, List<Vector2> chain)
    {
        if (chain.Count >= 2)
        {
            GameObject seg = new GameObject($"{baseName}_{idx++}");
            seg.transform.SetParent(parent);
            var edge = seg.AddComponent<EdgeCollider2D>();
            edge.points = chain.ToArray();
            edge.sharedMaterial = wallMaterial;
        }
        chain.Clear();
    }

    void PlaceCarAtStart(List<Vector3> centerPts)
    {
        if (carController == null || centerPts.Count < 2) return;
        Vector2 startDir = ((Vector2)(centerPts[1] - centerPts[0])).normalized;
        carController.ResetForTrack(centerPts[0], startDir);
    }

    void CreateRibbon(string objName, List<Vector3> pts, float width, Color col, int sortOrder)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(builtTrackContainer.transform);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = pts.Count;
        lr.SetPositions(pts.ToArray());
        lr.startWidth = width;
        lr.endWidth = width;
        lr.numCapVertices = 8;
        lr.numCornerVertices = 8;
        lr.sortingOrder = sortOrder;
        lr.material = sharedMat;
        lr.startColor = col;
        lr.endColor = col;
    }

    void CreateDashedCurb(string objName, List<Vector3> pts, float width, int sortOrder)
    {
        GameObject parent = new GameObject(objName);
        parent.transform.SetParent(builtTrackContainer.transform);
        int dash = Mathf.Max(1, curbDashLength);
        int dashIdx = 0;

        for (int start = 0; start < pts.Count; start += dash)
        {
            int end = Mathf.Min(start + dash, pts.Count);
            int len = (end - start) + 1;
            Vector3[] segPts = new Vector3[len];
            for (int k = 0; k < len; k++)
                segPts[k] = pts[(start + k) % pts.Count];

            Color col = (dashIdx++ % 2 == 0) ? curbPrimary : curbSecondary;
            GameObject seg = new GameObject($"Dash_{dashIdx}");
            seg.transform.SetParent(parent.transform);
            var lr = seg.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = len;
            lr.SetPositions(segPts);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sortingOrder = sortOrder;
            lr.material = sharedMat;
            lr.startColor = col;
            lr.endColor = col;
        }
    }

    static List<Vector3> SampleClosedCatmullRom(List<Vector2> pts, int samplesPerSegment)
    {
        List<Vector3> outPts = new List<Vector3>();
        int n = pts.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = pts[(i - 1 + n) % n];
            Vector2 p1 = pts[i];
            Vector2 p2 = pts[(i + 1) % n];
            Vector2 p3 = pts[(i + 2) % n];

            for (int s = 0; s < samplesPerSegment; s++)
            {
                float t = s / (float)samplesPerSegment;
                float t2 = t * t;
                float t3 = t2 * t;
                Vector2 p = 0.5f * (
                    (2f * p1) +
                    (-p0 + p2) * t +
                    (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                    (-p0 + 3f * p1 - 3f * p2 + p3) * t3
                );
                outPts.Add(new Vector3(p.x, p.y, 0f));
            }
        }
        return outPts;
    }

    static Sprite CreateCircleSprite()
    {
        Texture2D tex = new Texture2D(16, 16);
        Vector2 center = new Vector2(7.5f, 7.5f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                tex.SetPixel(x, y, Vector2.Distance(new Vector2(x, y), center) <= 7f ? Color.white : Color.clear);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }
}