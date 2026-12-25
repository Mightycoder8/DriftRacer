using System.Collections.Generic;
using UnityEngine;

public class TrackGenerator : MonoBehaviour
{
    [Header("Optional Start/Finish Sprite")]
    public Sprite startFinishSprite;

    [Header("Visual Style")]
    public float trackScale = 2.2f;
    public float trackWidth = 4.2f;
    public int smoothnessPerSegment = 14;
    public Color roadColor = new Color(0.17f, 0.21f, 0.29f, 1f);
    public Color curbPrimary = new Color(0.96f, 0.29f, 0.22f, 1f); // Crisp coral-red
    public Color curbSecondary = new Color(0.89f, 0.92f, 0.96f, 1f);
    public float curbWidth = 0.56f;
    public int curbDashLength = 3;

    [Header("Player & Level (0 = Level 1, Endless)")]
    public Transform playerCar;
    public int currentLevel = 0;

    [Header("Medal Target Tuning")]
    [Tooltip("Fraction of car maxSpeed used to estimate an achievable Gold lap time.")]
    [Range(0.55f, 0.95f)] public float goldSpeedFactor = 0.78f;
    public float fallbackAvgSpeed = 12f;

    public string CurrentTrackName { get; private set; }
    public int LastCheckpointCount { get; private set; }
    public float GoldTime { get; private set; }
    public float SilverTime { get; private set; }
    public float BronzeTime { get; private set; }
    public List<Vector3> CenterPoints { get; private set; }
    public float TotalLength { get; private set; }

    private struct SplineTrack
    {
        public string name;
        public Vector2[] points;
        public SplineTrack(string name, Vector2[] points)
        {
            this.name = name;
            this.points = points;
        }
    }

    private readonly SplineTrack[] starterTracks = new SplineTrack[]
    {
        new SplineTrack("Switchback Oval", new Vector2[] {
            new Vector2(-5f, -4f), new Vector2(-6f, 2f), new Vector2(-4f, 8f),
            new Vector2(0f, 10f),  new Vector2(4f, 8f),  new Vector2(6f, 2f),
            new Vector2(5f, -5f),  new Vector2(1f, -8f), new Vector2(-3f, -7f)
        }),
        new SplineTrack("Harbor Bend", new Vector2[] {
            new Vector2(-6f, -6f), new Vector2(-6f, 4f), new Vector2(-5f, 9f),
            new Vector2(-1f, 9f),  new Vector2(0f, 2f),  new Vector2(5f, 0f),
            new Vector2(8f, -4f),  new Vector2(6f, -7f), new Vector2(0f, -7f)
        }),
        new SplineTrack("Pinball Loop", new Vector2[] {
            new Vector2(-3f, 9f),  new Vector2(3f, 9f),  new Vector2(3f, 4f),
            new Vector2(7f, 1f),   new Vector2(7f, -7f), new Vector2(3f, -9f),
            new Vector2(-3f, -9f), new Vector2(-7f, -7f),new Vector2(-7f, 1f),
            new Vector2(-3f, 4f)
        }),
        new SplineTrack("Hairpin Run", new Vector2[] {
            new Vector2(-8f, 2f),  new Vector2(2f, 2f),  new Vector2(5f, 6f),
            new Vector2(9f, 5f),   new Vector2(10f, 0f), new Vector2(8f, -5f),
            new Vector2(4f, -6f),  new Vector2(2f, -2f), new Vector2(-8f, -2f),
            new Vector2(-10f, 0f)
        }),
        new SplineTrack("Ridge Sweep", new Vector2[] {
            new Vector2(-9f, 4f),  new Vector2(-3f, 5f), new Vector2(0f, 0f),
            new Vector2(4f, -1f),  new Vector2(7f, 5f),  new Vector2(11f, 4f),
            new Vector2(11f, -5f), new Vector2(5f, -7f), new Vector2(-2f, -5f),
            new Vector2(-9f, -6f)
        })
    };

    private readonly string[] endlessPrefixes = { "Apex", "Drift", "Coastal", "Canyon", "Night", "Horizon" };

    private Vector2[] currentControlPoints;
    private Transform trackContainer;

    // Cached runtime assets (freed cleanly in OnDestroy to prevent leaks)
    private PhysicsMaterial2D wallMaterial;
    private Material sharedLineMaterial;
    private Texture2D checkeredTex;
    private Sprite generatedFinishSprite;

    void Awake()
    {
        wallMaterial = new PhysicsMaterial2D("WallSlide")
        {
            friction = 0f,
            bounciness = 0.25f
        };

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
            sharedLineMaterial = new Material(spriteShader);

       GenerateNewLevel(currentLevel);
    }

    void OnDestroy()
    {
        if (wallMaterial != null) Destroy(wallMaterial);
        if (sharedLineMaterial != null) Destroy(sharedLineMaterial);
        if (generatedFinishSprite != null) Destroy(generatedFinishSprite);
        if (checkeredTex != null) Destroy(checkeredTex);
    }

    public int GenerateNewLevel(int levelIndex)
    {
        currentLevel = Mathf.Max(0, levelIndex);

        if (currentLevel < starterTracks.Length)
        {
            CurrentTrackName = starterTracks[currentLevel].name;
            currentControlPoints = starterTracks[currentLevel].points;
        }
        else
        {
            string prefix = endlessPrefixes[Random.Range(0, endlessPrefixes.Length)];
            CurrentTrackName = $"{prefix} #{currentLevel + 1}";
            currentControlPoints = GenerateEndlessCircuit(currentLevel);
        }

        return BuildSmoothTrack(currentControlPoints);
    }

    public int RebuildCurrentLevel()
    {
        if (currentControlPoints == null || currentControlPoints.Length == 0)
            return GenerateNewLevel(currentLevel);

        return BuildSmoothTrack(currentControlPoints);
    }

    Vector2[] GenerateEndlessCircuit(int level)
    {
        int extraDifficulty = level - starterTracks.Length;
        int pointCount = Mathf.Clamp(10 + extraDifficulty / 2, 10, 16);

        float baseRadius = Mathf.Clamp(9.0f + extraDifficulty * 0.25f, 9.0f, 12.5f);
        float maxWobble = Mathf.Clamp(2.0f + extraDifficulty * 0.18f, 2.0f, 3.6f);

        Vector2[] pts = new Vector2[pointCount];
        float angleStep = Mathf.PI * 2f / pointCount;

        for (int i = 0; i < pointCount; i++)
        {
            float angle = -i * angleStep;
            float r = Mathf.Max(6.5f, baseRadius + Random.Range(-maxWobble, maxWobble));
            pts[i] = new Vector2(Mathf.Cos(angle) * r * 1.25f, Mathf.Sin(angle) * r);
        }

        // Light smoothing pass to prevent razor-sharp V hairpins that self-intersect
        Vector2[] smoothed = new Vector2[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            Vector2 prev = pts[(i - 1 + pointCount) % pointCount];
            Vector2 curr = pts[i];
            Vector2 next = pts[(i + 1) % pointCount];
            smoothed[i] = curr * 0.6f + (prev + next) * 0.2f;
        }

        return smoothed;
    }

    int BuildSmoothTrack(Vector2[] controlPoints)
    {
        if (trackContainer != null) Destroy(trackContainer.gameObject);
        trackContainer = new GameObject($"Track_{currentLevel + 1}_{CurrentTrackName}").transform;

        List<Vector3> centerPoints = new List<Vector3>();
        int n = controlPoints.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = controlPoints[(i - 1 + n) % n] * trackScale;
            Vector2 p1 = controlPoints[i] * trackScale;
            Vector2 p2 = controlPoints[(i + 1) % n] * trackScale;
            Vector2 p3 = controlPoints[(i + 2) % n] * trackScale;

            for (int s = 0; s < smoothnessPerSegment; s++)
            {
                float t = s / (float)smoothnessPerSegment;
                centerPoints.Add(CatmullRom(p0, p1, p2, p3, t));
            }
        }

        float halfRoad = trackWidth * 0.5f;
        float curbOffset = halfRoad + curbWidth * 0.42f;
        float totalLength = 0f;

        List<Vector2> rawLeftWall = new List<Vector2>(centerPoints.Count);
        List<Vector2> rawRightWall = new List<Vector2>(centerPoints.Count);
        List<Vector2> rawLeftCurb = new List<Vector2>(centerPoints.Count);
        List<Vector2> rawRightCurb = new List<Vector2>(centerPoints.Count);

        for (int i = 0; i < centerPoints.Count; i++)
        {
            Vector3 curr = centerPoints[i];
            Vector3 next = centerPoints[(i + 1) % centerPoints.Count];
            totalLength += Vector3.Distance(curr, next);

            Vector2 tangent = ((Vector2)(next - curr)).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);

            rawLeftWall.Add((Vector2)curr + normal * halfRoad);
            rawRightWall.Add((Vector2)curr - normal * halfRoad);

            rawLeftCurb.Add((Vector2)curr + normal * curbOffset);
            rawRightCurb.Add((Vector2)curr - normal * curbOffset);
        }

        List<Vector2> leftWall = SanitizeWallPoints(rawLeftWall, centerPoints, halfRoad * 0.85f);
        List<Vector2> rightWall = SanitizeWallPoints(rawRightWall, centerPoints, halfRoad * 0.85f);

        List<Vector3> safeLeftCurb = ToVector3List(SanitizeWallPoints(rawLeftCurb, centerPoints, curbOffset * 0.85f));
        List<Vector3> safeRightCurb = ToVector3List(SanitizeWallPoints(rawRightCurb, centerPoints, curbOffset * 0.85f));

        CenterPoints = centerPoints;
        TotalLength = totalLength;

        CreateDashedCurbs("LeftCurbs", safeLeftCurb, curbWidth, 0);
        CreateDashedCurbs("RightCurbs", safeRightCurb, curbWidth, 0);
        CreateRibbon("TrackAsphalt", centerPoints, trackWidth, roadColor, 1);

        CreateSafeEdgeWalls("LeftWall", leftWall, centerPoints, halfRoad * 0.72f);
        CreateSafeEdgeWalls("RightWall", rightWall, centerPoints, halfRoad * 0.72f);

        // Start/Finish gate
        Vector3 startPos = centerPoints[0];
        Vector2 startDir = ((Vector2)(centerPoints[1] - centerPoints[0])).normalized;
        float startAngle = Mathf.Atan2(startDir.y, startDir.x) * Mathf.Rad2Deg - 90f;

        GameObject finishObj = new GameObject("StartFinish");
        finishObj.transform.SetParent(trackContainer);
        finishObj.transform.position = startPos;
        finishObj.transform.rotation = Quaternion.Euler(0f, 0f, startAngle);
        finishObj.tag = "Finish";

        var finishCol = finishObj.AddComponent<BoxCollider2D>();
        finishCol.isTrigger = true;
        finishCol.size = new Vector2(trackWidth, 0.8f);

        GameObject finishVisual = new GameObject("FinishVisual");
        finishVisual.transform.SetParent(finishObj.transform, false);
        var sr = finishVisual.AddComponent<SpriteRenderer>();
        sr.sprite = startFinishSprite != null ? startFinishSprite : GetOrCreateCheckeredSprite();
        sr.sortingOrder = 2;
        finishVisual.transform.localScale = new Vector3(
            trackWidth / sr.sprite.bounds.size.x,
            0.55f / sr.sprite.bounds.size.y,
            1f
        );

        PositionCar(startPos, startDir);

        // Checkpoints evenly spaced along the loop
        int checkpointTotal = 5;
        int step = Mathf.Max(1, centerPoints.Count / (checkpointTotal + 1));
        for (int c = 1; c <= checkpointTotal; c++)
        {
            int idx = Mathf.Min(c * step, centerPoints.Count - 1);
            Vector2 cpDir = ((Vector2)(centerPoints[(idx + 1) % centerPoints.Count] - centerPoints[idx])).normalized;
            float cpAngle = Mathf.Atan2(cpDir.y, cpDir.x) * Mathf.Rad2Deg - 90f;

            GameObject cp = new GameObject($"Checkpoint_{c}");
            cp.transform.SetParent(trackContainer);
            cp.transform.position = centerPoints[idx];
            cp.transform.rotation = Quaternion.Euler(0f, 0f, cpAngle);
            cp.tag = "Checkpoint";

            var col = cp.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(trackWidth * 1.15f, 1.2f);
        }

        // Calculate realistic medal targets based on car maxSpeed
        float avgSpeed = fallbackAvgSpeed;
        if (playerCar != null)
        {
            var arcade = playerCar.GetComponent<ArcadeCarController>();
            if (arcade != null && arcade.maxSpeed > 1f)
                avgSpeed = arcade.maxSpeed * goldSpeedFactor;
        }

        float baseTime = totalLength / Mathf.Max(1f, avgSpeed);
        GoldTime = Mathf.Round(baseTime * 100f) / 100f;
        SilverTime = Mathf.Round(baseTime * 1.22f * 100f) / 100f;
        BronzeTime = Mathf.Round(baseTime * 1.50f * 100f) / 100f;

        LastCheckpointCount = checkpointTotal;
        return checkpointTotal;
    }

    List<Vector2> SanitizeWallPoints(List<Vector2> wallPts, List<Vector3> centerPts, float minCenterClearance)
    {
        int count = wallPts.Count;
        List<Vector2> result = new List<Vector2>(count);
        float minSqr = minCenterClearance * minCenterClearance;
        int localWindow = Mathf.Max(1, smoothnessPerSegment);

        for (int i = 0; i < count; i++)
        {
            Vector2 pt = wallPts[i];
            Vector2 center = centerPts[i];

            bool folded = false;
            for (int j = 0; j < centerPts.Count; j++)
            {
                int distIdx = Mathf.Min(Mathf.Abs(i - j), count - Mathf.Abs(i - j));
                if (distIdx <= localWindow) continue;

                Vector2 c = centerPts[j];
                if ((pt - c).sqrMagnitude < minSqr)
                {
                    folded = true;
                    break;
                }
            }

            if (folded)
                pt = Vector2.Lerp(center, pt, 0.35f);

            result.Add(pt);
        }

        return result;
    }

    void CreateSafeEdgeWalls(string baseName, List<Vector2> points, List<Vector3> centerPts, float minMidpointClearance)
    {
        GameObject parent = new GameObject(baseName);
        parent.transform.SetParent(trackContainer);

        float minSqr = minMidpointClearance * minMidpointClearance;
        int localWindow = Mathf.Max(1, smoothnessPerSegment / 2);
        List<Vector2> currentChain = new List<Vector2>();
        int chainIndex = 0;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Count];
            Vector2 mid = (a + b) * 0.5f;

            bool crossesRoad = false;
            for (int j = 0; j < centerPts.Count; j++)
            {
                int distIdx = Mathf.Min(Mathf.Abs(i - j), points.Count - Mathf.Abs(i - j));
                if (distIdx <= localWindow) continue;

                if ((mid - (Vector2)centerPts[j]).sqrMagnitude < minSqr)
                {
                    crossesRoad = true;
                    break;
                }
            }

            if (crossesRoad)
            {
                FlushChain(parent.transform, baseName, ref chainIndex, currentChain);
                continue;
            }

            if (currentChain.Count == 0)
                currentChain.Add(a);
            currentChain.Add(b);
        }

        FlushChain(parent.transform, baseName, ref chainIndex, currentChain);
    }

    void FlushChain(Transform parent, string baseName, ref int index, List<Vector2> chain)
    {
        if (chain.Count >= 2)
        {
            GameObject seg = new GameObject($"{baseName}_{index++}");
            seg.transform.SetParent(parent);
            var edge = seg.AddComponent<EdgeCollider2D>();
            edge.points = chain.ToArray();
            edge.sharedMaterial = wallMaterial;
        }
        chain.Clear();
    }

    static List<Vector3> ToVector3List(List<Vector2> pts)
    {
        List<Vector3> outPts = new List<Vector3>(pts.Count);
        for (int i = 0; i < pts.Count; i++) outPts.Add(pts[i]);
        return outPts;
    }

    // Batches each contiguous same-color dash into a single LineRenderer
    void CreateDashedCurbs(string name, List<Vector3> pts, float width, int sortOrder)
    {
        GameObject parent = new GameObject(name);
        parent.transform.SetParent(trackContainer);

        int dash = Mathf.Max(1, curbDashLength);
        int count = pts.Count;
        int dashIndex = 0;

        for (int start = 0; start < count; start += dash)
        {
            int endExclusive = Mathf.Min(start + dash, count);
            int pointCount = (endExclusive - start) + 1;
            Vector3[] positions = new Vector3[pointCount];
            for (int k = 0; k < pointCount; k++)
                positions[k] = pts[(start + k) % count];

            Color col = (dashIndex % 2 == 0) ? curbPrimary : curbSecondary;
            dashIndex++;

            GameObject seg = new GameObject($"Dash_{dashIndex}");
            seg.transform.SetParent(parent.transform);

            var lr = seg.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = false;
            lr.positionCount = pointCount;
            lr.SetPositions(positions);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 2;
            lr.sortingOrder = sortOrder;
            lr.material = sharedLineMaterial;
            lr.startColor = col;
            lr.endColor = col;
        }
    }

    void CreateRibbon(string name, List<Vector3> pts, float width, Color color, int sortOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(trackContainer);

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
        lr.material = sharedLineMaterial;
        lr.startColor = color;
        lr.endColor = color;
    }

    public void PositionCar(Vector3 pos, Vector2 dir)
    {
        if (playerCar == null) return;

        var carSr = playerCar.GetComponentInChildren<SpriteRenderer>();
        if (carSr != null) carSr.sortingOrder = 5;

        var arcade = playerCar.GetComponent<ArcadeCarController>();
        if (arcade != null)
        {
            arcade.ResetForTrack(pos, dir);
            return;
        }

        playerCar.position = pos;
        float carAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        playerCar.rotation = Quaternion.Euler(0f, 0f, carAngle);

        Rigidbody2D rb = playerCar.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = pos;
            rb.rotation = carAngle;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    Sprite GetOrCreateCheckeredSprite()
    {
        if (generatedFinishSprite != null) return generatedFinishSprite;

        checkeredTex = new Texture2D(10, 2);
        checkeredTex.filterMode = FilterMode.Point;
        for (int x = 0; x < 10; x++)
            for (int y = 0; y < 2; y++)
                checkeredTex.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : new Color(0.08f, 0.10f, 0.14f, 1f));
        checkeredTex.Apply();
        generatedFinishSprite = Sprite.Create(checkeredTex, new Rect(0, 0, 10, 2), new Vector2(0.5f, 0.5f), 10f);
        return generatedFinishSprite;
    }

    Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }
}