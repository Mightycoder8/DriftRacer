using System.Collections.Generic;
using UnityEngine;

public class TrackGenerator : MonoBehaviour
{
    [Header("Optional Start/Finish Sprite")]
    public Sprite startFinishSprite;

    [Header("Visual Style")]
    public float trackScale = 2.2f;
    public float trackWidth = 6.0f;
    public int smoothnessPerSegment = 14;
    public Color roadColor = new Color(0.137f, 0.157f, 0.200f, 1f);     // Dark charcoal asphalt (#232833)
    public Color curbPrimary = new Color(0.851f, 0.169f, 0.169f, 1f);   // Crisp racing red (#D92B2B)
    public Color curbSecondary = new Color(0.957f, 0.965f, 0.973f, 1f); // Crisp curb white (#F4F6F8)
    public float curbWidth = 0.56f;
    public int curbDashLength = 3;

    [Header("Trackside Atmosphere")]
    public bool spawnAtmosphereProps = true;
    public bool spawnCrowdAndGrandstands = true;
    public Color runoffColor = new Color(0.075f, 0.102f, 0.165f, 1f);
    public Color arenaGridColor = new Color(0.15f, 0.20f, 0.30f, 0.24f);

    [Header("Player & Level (0 = Level 1, Endless)")]
    public Transform playerCar;
    public int currentLevel = 0;

    [Header("Curvature-Aware Medal Calibration")]
    [Range(1.00f, 1.15f)] public float goldDifficultyMultiplier = 1.04f;
    [Range(1.05f, 1.30f)] public float silverMultiplier = 1.12f;
    [Range(1.12f, 1.50f)] public float bronzeMultiplier = 1.24f;
    [Range(0.4f, 4.0f)] public float cornerSlowdownWeight = 1.6f;
    public float fallbackMaxSpeed = 16f;
    public float fallbackAcceleration = 20f;

    public string CurrentTrackName { get; private set; }
    public bool IsCustomTrack { get; private set; }
    public bool IsTutorialTrack { get; private set; }
    public int CurrentTrackSeed { get; private set; }
    public int CustomCheckpointOverride { get; private set; } = -1;
    public int TargetLaps { get; private set; } = 1;
    public int LastCheckpointCount { get; private set; }
    public float IdealLapTime { get; private set; }
    public float GoldTime { get; private set; }
    public float SilverTime { get; private set; }
    public float BronzeTime { get; private set; }
    public float[] CheckpointIdealTimes { get; private set; }
    public List<GhostRunner.Sample> GoldGhostSamples { get; private set; }
    public CrowdAnimator ActiveCrowd { get; private set; }
    public List<Vector3> CenterPoints { get; private set; }
    public Bounds TrackBounds { get; private set; }
    public float TotalLength { get; private set; }

    public static int GetLapsForLevel(int levelIndex)
    {
        int humanLevel = Mathf.Max(1, levelIndex + 1);
        if (humanLevel % 10 == 0) return 3; // Every 10th level: 3-Lap Grand Prix
        if (humanLevel % 5 == 0) return 2;  // Every 5th level: 2-Lap Sprint
        return 1;
    }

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

    private readonly Vector2[] tutorialControlPoints = new Vector2[]
    {
        // Long bottom straight
        new Vector2(-10f, -5.2f),
        new Vector2(  0f, -5.2f),
        new Vector2( 10f, -5.2f),
        // Wide 180-degree right hairpin (ideal for holding a full drift-boost charge)
        new Vector2( 15.2f, -3.2f),
        new Vector2( 16.4f,  0.0f),
        new Vector2( 15.2f,  3.2f),
        // Long top return straight (burst out with Mini-Turbo!)
        new Vector2( 10f,  5.2f),
        new Vector2(  0f,  5.2f),
        new Vector2(-10f,  5.2f),
        // Wide 180-degree left hairpin back to the start straight
        new Vector2(-15.2f,  3.2f),
        new Vector2(-16.4f,  0.0f),
        new Vector2(-15.2f, -3.2f)
    };

    private readonly string[] endlessPrefixes = { "Apex", "Drift", "Coastal", "Canyon", "Night", "Horizon" };

    private Vector2[] currentControlPoints;
    private Transform trackContainer;

    // Cached runtime assets (freed cleanly in OnDestroy)
    private PhysicsMaterial2D wallMaterial;
    private Material sharedLineMaterial;
    private readonly List<Object> runtimeAssets = new List<Object>();
    private Sprite generatedFinishSprite;
    private Sprite solidSquareSprite;
    private Sprite tireSprite;
    private Sprite chevronSprite;
    private Sprite glowSprite;
    private Sprite gridBoxSprite;
    private Sprite spectatorSprite;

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
        for (int i = 0; i < runtimeAssets.Count; i++)
        {
            if (runtimeAssets[i] != null) Destroy(runtimeAssets[i]);
        }
        runtimeAssets.Clear();
    }

    public int GenerateNewLevel(int levelIndex)
    {
        currentLevel = Mathf.Max(0, levelIndex);
        IsCustomTrack = false;
        IsTutorialTrack = false;
        CurrentTrackSeed = 0;
        CustomCheckpointOverride = -1;
        TargetLaps = GetLapsForLevel(currentLevel);

        if (currentLevel < starterTracks.Length)
        {
            CurrentTrackName = starterTracks[currentLevel].name;
            currentControlPoints = starterTracks[currentLevel].points;
        }
        else
        {
            int seed = 10000 + currentLevel * 7919;
            var rng = new System.Random(seed);
            string prefix = endlessPrefixes[rng.Next(endlessPrefixes.Length)];
            CurrentTrackName = $"{prefix} #{currentLevel + 1}";
            CurrentTrackSeed = seed;
            currentControlPoints = GenerateDeterministicCircuit(seed, currentLevel - starterTracks.Length);
        }

        return BuildSmoothTrack(currentControlPoints);
    }

    /// <summary>Generates a 100% deterministic shareable circuit for Compete mode & Challenge links.
    /// Higher checkpoint counts produce longer, wider, more complex endurance circuits.</summary>
    public int GenerateCustomTrack(int seed, int laps, int checkpoints)
    {
        IsCustomTrack = true;
        IsTutorialTrack = false;
        CurrentTrackSeed = seed;
        TargetLaps = Mathf.Clamp(laps, 1, 5);
        CustomCheckpointOverride = Mathf.Clamp(checkpoints, 1, 20);

        var rng = new System.Random(seed);
        string prefix = endlessPrefixes[rng.Next(endlessPrefixes.Length)];
        int displayCode = Mathf.Abs(seed % 900) + 100;
        CurrentTrackName = $"{prefix} #{displayCode}";
        currentControlPoints = GenerateDeterministicCircuit(seed, rng.Next(0, 6), CustomCheckpointOverride);

        return BuildSmoothTrack(currentControlPoints);
    }

    /// <summary>Builds a wide, forgiving sweeping circuit designed for new players learning to drift & boost.</summary>
    public int GenerateTutorialTrack()
    {
        IsCustomTrack = false;
        IsTutorialTrack = true;
        CurrentTrackSeed = 0;
        TargetLaps = 1;
        CustomCheckpointOverride = 3;
        CurrentTrackName = "Drift School";
        currentControlPoints = tutorialControlPoints;

        float savedWidth = trackWidth;
        trackWidth = Mathf.Max(savedWidth, 7.4f);
        int cps = BuildSmoothTrack(currentControlPoints);
        trackWidth = savedWidth;
        return cps;
    }

    public int RebuildCurrentLevel()
    {
        if (IsTutorialTrack)
            return GenerateTutorialTrack();

        if (IsCustomTrack)
            return GenerateCustomTrack(CurrentTrackSeed, TargetLaps, CustomCheckpointOverride > 0 ? CustomCheckpointOverride : 5);

        if (currentControlPoints == null || currentControlPoints.Length == 0)
            return GenerateNewLevel(currentLevel);

        return BuildSmoothTrack(currentControlPoints);
    }

    Vector2[] GenerateDeterministicCircuit(int seed, int difficultyTier, int checkpointCount = 5)
    {
        var rng = new System.Random(seed ^ 0x5A3C91);
        int extra = Mathf.Clamp(difficultyTier, 0, 8);
        int cps = Mathf.Clamp(checkpointCount, 1, 20);

        // Scale circuit size, radius, and corner count smoothly with checkpoint count
        float cpNorm = Mathf.Clamp01((cps - 3f) / 17f); // 0 at 3 CPs -> 1 at 20 CPs
        int cpExtraPoints = Mathf.RoundToInt(Mathf.Lerp(-1f, 11f, cpNorm));
        int pointCount = Mathf.Clamp(10 + rng.Next(0, 3) + extra / 4 + cpExtraPoints, 8, 24);

        float sizeScale = Mathf.Lerp(0.84f, 2.05f, cpNorm);
        float baseRadius = (9.2f + (float)rng.NextDouble() * 1.8f) * sizeScale;
        float maxWobble = (2.1f + (float)rng.NextDouble() * 1.2f) * Mathf.Lerp(0.85f, 2.25f, cpNorm);
        float aspectX = 1.14f + (float)rng.NextDouble() * 0.28f;

        // Add subtle multi-lobe harmonic waves on larger circuits so big tracks stay twisty & fun
        float lobeAmp = baseRadius * Mathf.Lerp(0.06f, 0.22f, cpNorm);
        int lobeFreq = rng.Next(2, 5);
        float lobePhase = (float)(rng.NextDouble() * Mathf.PI * 2.0);

        Vector2[] pts = new Vector2[pointCount];
        float angleStep = Mathf.PI * 2f / pointCount;
        float phaseOffset = (float)(rng.NextDouble() * Mathf.PI * 2.0);
        float minSafeRadius = Mathf.Max(6.2f, baseRadius * 0.50f);

        for (int i = 0; i < pointCount; i++)
        {
            float angle = phaseOffset - i * angleStep;
            float wobble = (float)(rng.NextDouble() * 2.0 - 1.0) * maxWobble;
            float lobe = Mathf.Sin(i * angleStep * lobeFreq + lobePhase) * lobeAmp;
            float r = Mathf.Max(minSafeRadius, baseRadius + wobble + lobe);
            pts[i] = new Vector2(Mathf.Cos(angle) * r * aspectX, Mathf.Sin(angle) * r);
        }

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
        if (trackContainer != null)
        {
            trackContainer.gameObject.SetActive(false);
            Destroy(trackContainer.gameObject);
        }
        ActiveCrowd = null;
        if (!IsCustomTrack && !IsTutorialTrack)
            TargetLaps = GetLapsForLevel(currentLevel);
        trackContainer = new GameObject($"Track_{(IsTutorialTrack ? "Tutorial" : IsCustomTrack ? CurrentTrackSeed.ToString() : (currentLevel + 1).ToString())}_{CurrentTrackName}").transform;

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

        // Smooth sharp kinks so inner offsets never fold/pinch
        centerPoints = SmoothCenterLoop(centerPoints, 8);
        // Place Start/Finish on the straightest section so the checkered line connects cleanly
        centerPoints = RotateToStraightestStart(centerPoints);

        float halfRoad = trackWidth * 0.5f;
        float wallRadius = 0.14f;
        float wallOffset = halfRoad + wallRadius;
        float curbOffset = halfRoad + curbWidth * 0.42f;
        float totalLength = 0f;

        int ptCount = centerPoints.Count;
        List<Vector2> tangents = new List<Vector2>(ptCount);
        List<Vector2> normals = new List<Vector2>(ptCount);
        List<Vector2> leftWall = new List<Vector2>(ptCount + 1);
        List<Vector2> rightWall = new List<Vector2>(ptCount + 1);
        List<Vector2> leftCurb = new List<Vector2>(ptCount);
        List<Vector2> rightCurb = new List<Vector2>(ptCount);

        for (int i = 0; i < ptCount; i++)
        {
            Vector3 prev = centerPoints[(i - 1 + ptCount) % ptCount];
            Vector3 curr = centerPoints[i];
            Vector3 next = centerPoints[(i + 1) % ptCount];
            totalLength += Vector3.Distance(curr, next);

            Vector2 tangent = ((Vector2)(next - prev)).normalized;
            if (tangent.sqrMagnitude < 0.0001f)
                tangent = ((Vector2)(next - curr)).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);

            tangents.Add(tangent);
            normals.Add(normal);
            leftWall.Add((Vector2)curr + normal * wallOffset);
            rightWall.Add((Vector2)curr - normal * wallOffset);
            leftCurb.Add((Vector2)curr + normal * curbOffset);
            rightCurb.Add((Vector2)curr - normal * curbOffset);
        }

        leftWall = UntangleOffsetLoop(leftWall, tangents);
        rightWall = UntangleOffsetLoop(rightWall, tangents);
        leftCurb = UntangleOffsetLoop(leftCurb, tangents);
        rightCurb = UntangleOffsetLoop(rightCurb, tangents);

        // Close collider loops completely (zero gaps!)
        leftWall.Add(leftWall[0]);
        rightWall.Add(rightWall[0]);

        CenterPoints = centerPoints;
        TotalLength = totalLength;

        Bounds b = new Bounds(centerPoints[0], Vector3.zero);
        for (int i = 1; i < ptCount; i++) b.Encapsulate(centerPoints[i]);
        b.Expand(new Vector3(trackWidth * 2.2f + 6f, trackWidth * 2.2f + 6f, 0f));
        TrackBounds = b;

        if (spawnAtmosphereProps)
        {
            CreateArenaGrid(centerPoints);
            CreateRibbon("TrackRunoff", centerPoints, trackWidth + curbWidth * 2f + 2.4f, runoffColor, -2);
        }

        CreateDashedCurbs("LeftCurbs", ToVector3List(leftCurb), curbWidth, 0);
        CreateDashedCurbs("RightCurbs", ToVector3List(rightCurb), curbWidth, 0);
        CreateRibbon("TrackAsphalt", centerPoints, trackWidth, roadColor, 1);

        CreateSolidEdgeWall("LeftWall", leftWall, wallRadius);
        CreateSolidEdgeWall("RightWall", rightWall, wallRadius);

        // Start/Finish gate (aligned cleanly across the straightest segment)
        Vector3 startPos = centerPoints[0];
        Vector2 startDir = ((Vector2)(centerPoints[1] - centerPoints[ptCount - 1])).normalized;
        float startAngle = Mathf.Atan2(startDir.y, startDir.x) * Mathf.Rad2Deg - 90f;

        GameObject finishObj = new GameObject("StartFinish");
        finishObj.transform.SetParent(trackContainer);
        finishObj.transform.position = startPos;
        finishObj.transform.rotation = Quaternion.Euler(0f, 0f, startAngle);
        finishObj.tag = "Finish";

        var finishCol = finishObj.AddComponent<BoxCollider2D>();
        finishCol.isTrigger = true;
        finishCol.size = new Vector2(trackWidth + 0.4f, 0.85f);

        GameObject finishVisual = new GameObject("FinishVisual");
        finishVisual.transform.SetParent(finishObj.transform, false);
        var sr = finishVisual.AddComponent<SpriteRenderer>();
        sr.sprite = startFinishSprite != null ? startFinishSprite : GetOrCreateCheckeredSprite();
        sr.sortingOrder = 2;
        float finishSpan = trackWidth + 0.12f;
        finishVisual.transform.localScale = new Vector3(
            finishSpan / sr.sprite.bounds.size.x,
            0.58f / sr.sprite.bounds.size.y,
            1f
        );

        if (spawnAtmosphereProps)
        {
            CreateStartGantryAndGrid(startPos, startDir, startAngle, halfRoad);
            SpawnTracksideAtmosphere(centerPoints, tangents, normals, halfRoad);
        }

        PositionCar(startPos, startDir);

        // Checkpoints evenly spaced along the loop with subtle floor timing strip + side pylons
        int checkpointTotal = CustomCheckpointOverride > 0 ? CustomCheckpointOverride : 5;
        int step = Mathf.Max(1, ptCount / (checkpointTotal + 1));
        int[] checkpointIndices = new int[checkpointTotal];

        for (int c = 1; c <= checkpointTotal; c++)
        {
            int idx = Mathf.Min(c * step, ptCount - 1);
            checkpointIndices[c - 1] = idx;
            Vector2 cpDir = ((Vector2)(centerPoints[(idx + 1) % ptCount] - centerPoints[(idx - 1 + ptCount) % ptCount])).normalized;
            float cpAngle = Mathf.Atan2(cpDir.y, cpDir.x) * Mathf.Rad2Deg - 90f;

            GameObject cp = new GameObject($"Checkpoint_{c}");
            cp.transform.SetParent(trackContainer);
            cp.transform.position = centerPoints[idx];
            cp.transform.rotation = Quaternion.Euler(0f, 0f, cpAngle);
            cp.tag = "Checkpoint";

            var col = cp.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(trackWidth * 1.1f, 1.2f);

            if (spawnAtmosphereProps)
                AttachCheckpointVisual(cp.transform, halfRoad);
        }

        // Part 1: Curvature-aware realistic medal calibration (+ Multi-Lap & Gold Pace Ghost)
        CalibrateMedalTimes(centerPoints, checkpointIndices);

        LastCheckpointCount = checkpointTotal;
        return checkpointTotal;
    }

    // =========================================================================
    // PART 1: CURVATURE-AWARE MEDAL TIME CALIBRATION
    // =========================================================================
    void CalibrateMedalTimes(List<Vector3> pts, int[] checkpointIndices)
    {
        int m = pts.Count;
        int laps = Mathf.Max(1, TargetLaps);
        GoldGhostSamples = new List<GhostRunner.Sample>();

        if (m < 4)
        {
            IdealLapTime = 10f * laps;
            GoldTime = 10.4f * laps;
            SilverTime = 11.65f * laps;
            BronzeTime = 12.90f * laps;
            CheckpointIdealTimes = new float[checkpointIndices.Length * laps];
            return;
        }

        float maxSpeed = fallbackMaxSpeed;
        float accel = fallbackAcceleration;
        float linearDamping = 0.2f;

        if (playerCar != null)
        {
            var arcade = playerCar.GetComponent<ArcadeCarController>();
            if (arcade != null)
            {
                if (arcade.maxSpeed > 1f) maxSpeed = arcade.maxSpeed;
                if (arcade.acceleration > 1f) accel = arcade.acceleration;
            }
            var rb = playerCar.GetComponent<Rigidbody2D>();
            if (rb != null)
                linearDamping = Mathf.Max(0f, rb.linearDamping);
        }

        float[] segLengths = new float[m];
        float[] targetSpeeds = new float[m];

        for (int i = 0; i < m; i++)
        {
            Vector2 a = pts[(i - 1 + m) % m];
            Vector2 b = pts[i];
            Vector2 c = pts[(i + 1) % m];

            Vector2 v1 = b - a;
            Vector2 v2 = c - b;
            float l1 = Mathf.Max(0.01f, v1.magnitude);
            float l2 = Mathf.Max(0.01f, v2.magnitude);
            segLengths[i] = l2;

            float dot = Mathf.Clamp(Vector2.Dot(v1 / l1, v2 / l2), -1f, 1f);
            float turnRad = Mathf.Acos(dot);
            float curvature = turnRad / Mathf.Max(0.05f, 0.5f * (l1 + l2));

            float cornerSpeed = maxSpeed / (1f + curvature * cornerSlowdownWeight);
            targetSpeeds[i] = Mathf.Clamp(cornerSpeed, maxSpeed * 0.52f, maxSpeed * 1.03f);
        }

        const float brakingDecel = 24f;

        // Lap 1: Forward standing-start acceleration pass (v[0] = 0) + backward braking lookahead
        float[] simSpeedsLap1 = new float[m];
        simSpeedsLap1[0] = 0f;
        for (int i = 1; i < m; i++)
        {
            float effAccel = Mathf.Max(4f, accel - linearDamping * simSpeedsLap1[i - 1]);
            float reachable = Mathf.Sqrt(simSpeedsLap1[i - 1] * simSpeedsLap1[i - 1] + 2f * effAccel * segLengths[i - 1]);
            simSpeedsLap1[i] = Mathf.Min(targetSpeeds[i], reachable);
        }
        for (int i = m - 2; i >= 1; i--)
        {
            float entryCap = Mathf.Sqrt(simSpeedsLap1[i + 1] * simSpeedsLap1[i + 1] + 2f * brakingDecel * segLengths[i]);
            simSpeedsLap1[i] = Mathf.Min(simSpeedsLap1[i], entryCap);
        }

        float[] lap1CumTime = new float[m + 1];
        lap1CumTime[0] = 0f;
        for (int i = 0; i < m; i++)
        {
            float nextV = i + 1 < m ? simSpeedsLap1[i + 1] : simSpeedsLap1[m - 1];
            float vAvg = Mathf.Max(2.5f, 0.5f * (simSpeedsLap1[i] + nextV));
            lap1CumTime[i + 1] = lap1CumTime[i] + (segLengths[i] / vAvg);
        }

        // Flying lap (Laps 2..N): circular steady-state acceleration & braking across the start/finish straight
        float[] simSpeedsFlying = new float[m];
        for (int i = 0; i < m; i++) simSpeedsFlying[i] = targetSpeeds[i];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < m; i++)
            {
                int prev = (i - 1 + m) % m;
                float effAccel = Mathf.Max(4f, accel - linearDamping * simSpeedsFlying[prev]);
                float reachable = Mathf.Sqrt(simSpeedsFlying[prev] * simSpeedsFlying[prev] + 2f * effAccel * segLengths[prev]);
                simSpeedsFlying[i] = Mathf.Min(simSpeedsFlying[i], reachable);
            }
            for (int i = m - 1; i >= 0; i--)
            {
                int next = (i + 1) % m;
                float entryCap = Mathf.Sqrt(simSpeedsFlying[next] * simSpeedsFlying[next] + 2f * brakingDecel * segLengths[i]);
                simSpeedsFlying[i] = Mathf.Min(simSpeedsFlying[i], entryCap);
            }
        }

        float[] flyingCumTime = new float[m + 1];
        flyingCumTime[0] = 0f;
        for (int i = 0; i < m; i++)
        {
            float nextV = simSpeedsFlying[(i + 1) % m];
            float vAvg = Mathf.Max(2.5f, 0.5f * (simSpeedsFlying[i] + nextV));
            flyingCumTime[i + 1] = flyingCumTime[i] + (segLengths[i] / vAvg);
        }

        float lap1Ideal = lap1CumTime[m];
        float flyingIdeal = flyingCumTime[m];
        IdealLapTime = lap1Ideal + flyingIdeal * (laps - 1);

        GoldTime = Mathf.Round(IdealLapTime * goldDifficultyMultiplier * 100f) / 100f;
        SilverTime = Mathf.Round(GoldTime * silverMultiplier * 100f) / 100f;
        BronzeTime = Mathf.Round(GoldTime * bronzeMultiplier * 100f) / 100f;

        // Per-checkpoint Gold target splits across every lap
        int cpPerLap = checkpointIndices.Length;
        CheckpointIdealTimes = new float[cpPerLap * laps];
        for (int lap = 0; lap < laps; lap++)
        {
            float lapStartOffset = lap == 0 ? 0f : (lap1Ideal + flyingIdeal * (lap - 1));
            float[] cum = lap == 0 ? lap1CumTime : flyingCumTime;
            for (int c = 0; c < cpPerLap; c++)
            {
                int idx = Mathf.Clamp(checkpointIndices[c], 0, m);
                CheckpointIdealTimes[lap * cpPerLap + c] = (lapStartOffset + cum[idx]) * goldDifficultyMultiplier;
            }
        }

        // Build simulated Gold Pace Ghost trajectory matching GoldTime across all laps
        float ghostScale = IdealLapTime > 0.01f ? (GoldTime / IdealLapTime) : goldDifficultyMultiplier;
        for (int lap = 0; lap < laps; lap++)
        {
            float lapStartOffset = lap == 0 ? 0f : (lap1Ideal + flyingIdeal * (lap - 1));
            float[] cum = lap == 0 ? lap1CumTime : flyingCumTime;
            int startIdx = lap == 0 ? 0 : 1;
            for (int i = startIdx; i < m; i++)
            {
                Vector2 dir = ((Vector2)(pts[(i + 1) % m] - pts[(i - 1 + m) % m])).normalized;
                float angleZ = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                GoldGhostSamples.Add(new GhostRunner.Sample
                {
                    elapsed = (lapStartOffset + cum[i]) * ghostScale,
                    pos = pts[i],
                    angleZ = angleZ
                });
            }
        }
        // Final sample crossing the finish line right at GoldTime
        Vector2 finDir = ((Vector2)(pts[1] - pts[m - 1])).normalized;
        GoldGhostSamples.Add(new GhostRunner.Sample
        {
            elapsed = GoldTime,
            pos = pts[0],
            angleZ = Mathf.Atan2(finDir.y, finDir.x) * Mathf.Rad2Deg - 90f
        });

        Debug.Log(
            $"[TrackGenerator] LV {currentLevel + 1} '{CurrentTrackName}' ({laps} Lap{(laps > 1 ? "s" : "")}) | " +
            $"Length: {TotalLength:0.1}u | Ideal: {IdealLapTime:0.00}s | " +
            $"Gold: {GoldTime:0.00}s | Silver: {SilverTime:0.00}s | Bronze: {BronzeTime:0.00}s | " +
            $"GoldGhostPts: {GoldGhostSamples.Count}"
        );
    }

    // =========================================================================
    // PART 2: TRACKSIDE & ON-TRACK ATMOSPHERE
    // =========================================================================
    void CreateArenaGrid(List<Vector3> pts)
    {
        if (pts.Count == 0) return;

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < pts.Count; i++)
        {
            if (pts[i].x < minX) minX = pts[i].x;
            if (pts[i].x > maxX) maxX = pts[i].x;
            if (pts[i].y < minY) minY = pts[i].y;
            if (pts[i].y > maxY) maxY = pts[i].y;
        }

        float margin = trackWidth * 2.5f + 10f;
        float spacing = 6f;
        minX = Mathf.Floor((minX - margin) / spacing) * spacing;
        maxX = Mathf.Ceil((maxX + margin) / spacing) * spacing;
        minY = Mathf.Floor((minY - margin) / spacing) * spacing;
        maxY = Mathf.Ceil((maxY + margin) / spacing) * spacing;

        GameObject gridParent = new GameObject("ArenaGrid");
        gridParent.transform.SetParent(trackContainer);

        for (float x = minX; x <= maxX; x += spacing)
            CreateGridLine(gridParent.transform, new Vector3(x, minY, 0f), new Vector3(x, maxY, 0f));
        for (float y = minY; y <= maxY; y += spacing)
            CreateGridLine(gridParent.transform, new Vector3(minX, y, 0f), new Vector3(maxX, y, 0f));
    }

    void CreateGridLine(Transform parent, Vector3 a, Vector3 b)
    {
        GameObject line = new GameObject("G");
        line.transform.SetParent(parent);
        var lr = line.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPositions(new[] { a, b });
        lr.startWidth = 0.08f;
        lr.endWidth = 0.08f;
        lr.sortingOrder = -3;
        lr.material = sharedLineMaterial;
        lr.startColor = arenaGridColor;
        lr.endColor = arenaGridColor;
    }

    void CreateStartGantryAndGrid(Vector3 startPos, Vector2 startDir, float startAngle, float halfRoad)
    {
        GameObject gantry = new GameObject("StartGantry");
        gantry.transform.SetParent(trackContainer);
        gantry.transform.position = startPos;
        gantry.transform.rotation = Quaternion.Euler(0f, 0f, startAngle);

        Sprite sq = GetOrCreateSolidSquareSprite();

        // Painted starting grid box behind the start line
        GameObject gridBox = new GameObject("GridBox");
        gridBox.transform.SetParent(gantry.transform, false);
        gridBox.transform.localPosition = new Vector3(0f, -1.25f, 0f);
        var gsr = gridBox.AddComponent<SpriteRenderer>();
        gsr.sprite = GetOrCreateGridBoxSprite();
        gsr.color = new Color(0.96f, 0.77f, 0f, 0.55f);
        gsr.sortingOrder = 2;
        gridBox.transform.localScale = new Vector3(1.55f, 1.9f, 1f);

        // Overhead gantry beam + yellow racing accent stripe
        float span = trackWidth + curbWidth * 2f + 1.4f;
        CreateSpriteChild(gantry.transform, "GantryBeam", sq, new Vector3(0f, 0.35f, 0f),
            new Vector3(span, 0.44f, 1f), new Color(0.08f, 0.10f, 0.14f, 0.96f), 7);
        CreateSpriteChild(gantry.transform, "GantryStripe", sq, new Vector3(0f, 0.35f, 0f),
            new Vector3(span * 0.94f, 0.10f, 1f), new Color(0.961f, 0.769f, 0f, 0.95f), 8);

        // Flanking gantry support posts & warm stadium floodlight pools
        float postX = halfRoad + curbWidth + 0.55f;
        CreateSpriteChild(gantry.transform, "PostLeft", sq, new Vector3(-postX, 0.35f, 0f),
            new Vector3(0.45f, 0.95f, 1f), new Color(0.14f, 0.17f, 0.23f, 1f), 7);
        CreateSpriteChild(gantry.transform, "PostRight", sq, new Vector3(postX, 0.35f, 0f),
            new Vector3(0.45f, 0.95f, 1f), new Color(0.14f, 0.17f, 0.23f, 1f), 7);

        // Soft stadium glow pools illuminating the start straight
        Sprite glow = GetOrCreateGlowSprite();
        CreateSpriteChild(gantry.transform, "StartGlowLeft", glow, new Vector3(-postX * 0.55f, 0.2f, 0f),
            new Vector3(7.5f, 7.5f, 1f), new Color(0.98f, 0.92f, 0.76f, 0.11f), 2);
        CreateSpriteChild(gantry.transform, "StartGlowRight", glow, new Vector3(postX * 0.55f, 0.2f, 0f),
            new Vector3(7.5f, 7.5f, 1f), new Color(0.98f, 0.92f, 0.76f, 0.11f), 2);
    }

    void AttachCheckpointVisual(Transform cpTransform, float halfRoad)
    {
        Sprite sq = GetOrCreateSolidSquareSprite();

        var stripSr = CreateSpriteChild(cpTransform, "TimingStrip", sq, Vector3.zero,
            new Vector3(trackWidth + 0.06f, 0.22f, 1f), new Color(0.75f, 0.85f, 1f, 0.16f), 2);

        float pylonX = halfRoad + curbWidth + 0.42f;
        var leftPylon = CreateSpriteChild(cpTransform, "PylonLeft", sq, new Vector3(-pylonX, 0f, 0f),
            new Vector3(0.28f, 0.55f, 1f), new Color(0.85f, 0.90f, 0.96f, 0.72f), 6);
        var rightPylon = CreateSpriteChild(cpTransform, "PylonRight", sq, new Vector3(pylonX, 0f, 0f),
            new Vector3(0.28f, 0.55f, 1f), new Color(0.85f, 0.90f, 0.96f, 0.72f), 6);

        var gateVis = cpTransform.gameObject.AddComponent<CheckpointGateVisual>();
        gateVis.Initialize(new[] { stripSr, leftPylon, rightPylon });
    }

    void SpawnTracksideAtmosphere(List<Vector3> pts, List<Vector2> tangents, List<Vector2> normals, float halfRoad)
    {
        GameObject propsRoot = new GameObject("TracksideProps");
        propsRoot.transform.SetParent(trackContainer);

        int count = pts.Count;
        float minPropClearance = halfRoad + curbWidth + 0.70f;
        float tireOffset = halfRoad + curbWidth + 0.95f;
        float chevronOffset = halfRoad + curbWidth + 1.55f;
        float lightOffset = halfRoad + curbWidth + 2.15f;

        Sprite tireSpr = GetOrCreateTireSprite();
        Sprite chevSpr = GetOrCreateChevronSprite();
        Sprite glowSpr = GetOrCreateGlowSprite();
        Sprite sqSpr = GetOrCreateSolidSquareSprite();

        int lastChevronIdx = -999;
        int lastLightIdx = -999;
        int lastTireIdx = -999;

        for (int i = 4; i < count - 4; i++)
        {
            Vector2 prevDir = tangents[(i - 2 + count) % count];
            Vector2 nextDir = tangents[(i + 2) % count];
            float signedTurn = prevDir.x * nextDir.y - prevDir.y * nextDir.x; // >0 = left turn, <0 = right turn
            float absTurn = Mathf.Abs(signedTurn);

            // Outer side of the turn is opposite the turn center
            // normal = (-ty, tx) points LEFT; if turning LEFT (signedTurn > 0), outer side is RIGHT (-normal)
            float outerSign = signedTurn > 0f ? -1f : 1f;
            Vector2 outerNormal = normals[i] * outerSign;

            // 1. Tire barrier stacks along outer high-curvature corners
            if (absTurn > 0.22f && i - lastTireIdx >= 2)
            {
                Vector2 tirePos = (Vector2)pts[i] + outerNormal * tireOffset;
                if (IsSafePropPosition(tirePos, pts, minPropClearance))
                {
                    lastTireIdx = i;
                    GameObject tire = new GameObject($"Tire_{i}");
                    tire.transform.SetParent(propsRoot.transform);
                    tire.transform.position = new Vector3(tirePos.x, tirePos.y, 0f);
                    var tsr = tire.AddComponent<SpriteRenderer>();
                    tsr.sprite = tireSpr;
                    tsr.sortingOrder = 3;
                    tire.transform.localScale = new Vector3(0.78f, 0.78f, 1f);
                }
            }

            // 2. Corner warning chevrons on sharp bends pointing into the turn
            if (absTurn > 0.36f && i - lastChevronIdx >= 9)
            {
                Vector2 chevPos = (Vector2)pts[i] + outerNormal * chevronOffset;
                if (IsSafePropPosition(chevPos, pts, minPropClearance + 0.35f))
                {
                    lastChevronIdx = i;
                    float ang = Mathf.Atan2(tangents[i].y, tangents[i].x) * Mathf.Rad2Deg;
                    GameObject chev = new GameObject($"Chevron_{i}");
                    chev.transform.SetParent(propsRoot.transform);
                    chev.transform.position = new Vector3(chevPos.x, chevPos.y, 0f);
                    chev.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                    var csr = chev.AddComponent<SpriteRenderer>();
                    csr.sprite = chevSpr;
                    csr.sortingOrder = 4;
                    chev.transform.localScale = new Vector3(1.65f, 0.52f, 1f);
                }
            }

            // 3. Stadium floodlight towers & soft night glow pools at spaced intervals
            if (i - lastLightIdx >= 18)
            {
                Vector2 lightPos = (Vector2)pts[i] + outerNormal * lightOffset;
                if (IsSafePropPosition(lightPos, pts, minPropClearance + 0.6f))
                {
                    lastLightIdx = i;
                    GameObject tower = new GameObject($"Floodlight_{i}");
                    tower.transform.SetParent(propsRoot.transform);
                    tower.transform.position = new Vector3(lightPos.x, lightPos.y, 0f);

                    // Light pole base + fixture
                    CreateSpriteChild(tower.transform, "Pole", sqSpr, Vector3.zero,
                        new Vector3(0.36f, 0.36f, 1f), new Color(0.18f, 0.22f, 0.30f, 1f), 7);
                    CreateSpriteChild(tower.transform, "LampHead", sqSpr, Vector3.zero,
                        new Vector3(0.20f, 0.20f, 1f), new Color(1f, 0.95f, 0.78f, 1f), 8);

                    // Soft stadium glow cast slightly toward the track
                    Vector2 glowOffset = -outerNormal * 1.9f;
                    CreateSpriteChild(tower.transform, "GlowPool", glowSpr, new Vector3(glowOffset.x, glowOffset.y, 0f),
                        new Vector3(8.5f, 8.5f, 1f), new Color(0.76f, 0.88f, 1f, 0.085f), 2);
                }
            }
        }

        if (spawnCrowdAndGrandstands)
            SpawnCrowdAndGrandstands(pts, tangents, normals, halfRoad);
    }

    void SpawnCrowdAndGrandstands(List<Vector3> pts, List<Vector2> tangents, List<Vector2> normals, float halfRoad)
    {
        int count = pts.Count;
        if (count < 16) return;

        GameObject crowdRoot = new GameObject("CrowdAndStands");
        crowdRoot.transform.SetParent(trackContainer);
        ActiveCrowd = crowdRoot.AddComponent<CrowdAnimator>();

        Sprite sqSpr = GetOrCreateSolidSquareSprite();
        Sprite specSpr = GetOrCreateSpectatorSprite();
        Sprite glowSpr = GetOrCreateGlowSprite();

        Color[] fanPalette =
        {
            new Color(0.961f, 0.769f, 0.000f, 1f), // Racing Yellow
            new Color(0.000f, 0.898f, 1.000f, 1f), // Electric Cyan
            new Color(0.937f, 0.267f, 0.267f, 1f), // Racing Red
            new Color(0.945f, 0.961f, 0.976f, 1f), // Crisp White
            new Color(1.000f, 0.478f, 0.102f, 1f), // Team Orange
            new Color(0.133f, 0.773f, 0.369f, 1f)  // Podium Green
        };

        var rng = new System.Random(1009 + currentLevel * 97);
        float standOffset = halfRoad + curbWidth + 2.75f;
        float standMinClear = halfRoad + curbWidth + 1.45f;

        // 1. Main Start/Finish Straight Grandstands (try both left & right sides)
        TrySpawnGrandstand(
            crowdRoot.transform, ActiveCrowd, pts,
            pts[0], tangents[0], normals[0],
            standOffset, standMinClear, 7.2f, 3, 12,
            sqSpr, specSpr, glowSpr, fanPalette, rng
        );
        TrySpawnGrandstand(
            crowdRoot.transform, ActiveCrowd, pts,
            pts[0], tangents[0], -normals[0],
            standOffset, standMinClear, 7.2f, 3, 12,
            sqSpr, specSpr, glowSpr, fanPalette, rng
        );

        // 2. Corner Grandstands & Standing Watchers around outer bends
        int standCount = 0;
        int lastStandIdx = 0;
        int lastWatcherIdx = -999;

        for (int i = 12; i < count - 10; i += 2)
        {
            Vector2 prevDir = tangents[(i - 2 + count) % count];
            Vector2 nextDir = tangents[(i + 2) % count];
            float signedTurn = prevDir.x * nextDir.y - prevDir.y * nextDir.x;
            float absTurn = Mathf.Abs(signedTurn);
            float outerSign = signedTurn > 0f ? -1f : 1f;
            Vector2 outerNormal = normals[i] * outerSign;

            // Place up to 4 full corner grandstands along scenic bends
            if (standCount < 4 && i - lastStandIdx >= count / 5 && absTurn > 0.14f)
            {
                if (TrySpawnGrandstand(
                    crowdRoot.transform, ActiveCrowd, pts,
                    pts[i], tangents[i], outerNormal,
                    standOffset + 0.35f, standMinClear, 5.8f, 2, 10,
                    sqSpr, specSpr, glowSpr, fanPalette, rng))
                {
                    standCount++;
                    lastStandIdx = i;
                    lastWatcherIdx = i;
                    continue;
                }
            }

            // Place smaller standing fan clusters behind outer curves
            if (absTurn > 0.22f && i - lastWatcherIdx >= 7)
            {
                Vector2 clusterCenter = (Vector2)pts[i] + outerNormal * (halfRoad + curbWidth + 2.05f);
                if (IsSafePropPosition(clusterCenter, pts, halfRoad + curbWidth + 1.35f))
                {
                    lastWatcherIdx = i;
                    float faceAngle = Mathf.Atan2(-outerNormal.y, -outerNormal.x) * Mathf.Rad2Deg - 90f;
                    GameObject cluster = new GameObject($"Watchers_{i}");
                    cluster.transform.SetParent(crowdRoot.transform);
                    cluster.transform.position = new Vector3(clusterCenter.x, clusterCenter.y, 0f);
                    cluster.transform.rotation = Quaternion.Euler(0f, 0f, faceAngle);

                    int fanCount = rng.Next(4, 7);
                    for (int f = 0; f < fanCount; f++)
                    {
                        float lx = (f - (fanCount - 1) * 0.5f) * 0.56f + (float)(rng.NextDouble() * 0.14 - 0.07);
                        float ly = (float)(rng.NextDouble() * 0.45 - 0.22);
                        Color shirt = fanPalette[rng.Next(fanPalette.Length)];
                        var sr = CreateSpriteChild(cluster.transform, $"Fan_{f}", specSpr,
                            new Vector3(lx, ly, 0f), new Vector3(0.46f, 0.46f, 1f), shirt, 5);
                        ActiveCrowd.RegisterSpectator(sr.transform, (float)(rng.NextDouble() * Mathf.PI * 2.0), 0.06f);
                    }
                }
            }
        }
    }

    bool TrySpawnGrandstand(
        Transform parent,
        CrowdAnimator animator,
        List<Vector3> centerPts,
        Vector3 anchorCenter,
        Vector2 tangent,
        Vector2 outwardNormal,
        float offsetDist,
        float minClearance,
        float standLength,
        int rows,
        int seatsPerRow,
        Sprite sqSpr,
        Sprite specSpr,
        Sprite glowSpr,
        Color[] fanPalette,
        System.Random rng)
    {
        float standDepth = 0.72f + rows * 0.58f;
        Vector2 baseCenter = (Vector2)anchorCenter + outwardNormal * offsetDist;

        // Check center + left/right corners + back corners so stand never touches any track segment
        Vector2 halfLenVec = tangent * (standLength * 0.52f);
        Vector2 halfDepVec = outwardNormal * (standDepth * 0.5f);
        Vector2[] testPts =
        {
            baseCenter,
            baseCenter + halfLenVec - halfDepVec,
            baseCenter - halfLenVec - halfDepVec,
            baseCenter + halfLenVec + halfDepVec,
            baseCenter - halfLenVec + halfDepVec
        };
        for (int t = 0; t < testPts.Length; t++)
        {
            if (!IsSafePropPosition(testPts[t], centerPts, minClearance))
                return false;
        }

        // Local +Y faces TOWARD the track (-outwardNormal); Local +X runs along the stand
        float rotZ = Mathf.Atan2(-outwardNormal.y, -outwardNormal.x) * Mathf.Rad2Deg - 90f;

        GameObject stand = new GameObject($"Grandstand_{parent.childCount}");
        stand.transform.SetParent(parent);
        stand.transform.position = new Vector3(baseCenter.x, baseCenter.y, 0f);
        stand.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);

        // Bleacher deck base + stepped tiers + front racing yellow safety rail
        CreateSpriteChild(stand.transform, "Deck", sqSpr, Vector3.zero,
            new Vector3(standLength + 0.35f, standDepth + 0.25f, 1f), new Color(0.08f, 0.10f, 0.15f, 0.96f), 2);
        CreateSpriteChild(stand.transform, "FrontRail", sqSpr, new Vector3(0f, standDepth * 0.5f - 0.08f, 0f),
            new Vector3(standLength + 0.25f, 0.14f, 1f), new Color(0.961f, 0.769f, 0f, 0.92f), 6);

        float seatSpacingX = (standLength - 0.65f) / Mathf.Max(1, seatsPerRow - 1);
        float rowSpacingY = (standDepth - 0.55f) / Mathf.Max(1, rows);

        for (int r = 0; r < rows; r++)
        {
            float ry = (standDepth * 0.5f - 0.48f) - r * rowSpacingY;
            Color benchCol = (r % 2 == 0)
                ? new Color(0.14f, 0.17f, 0.24f, 1f)
                : new Color(0.17f, 0.21f, 0.29f, 1f);
            CreateSpriteChild(stand.transform, $"Tier_{r}", sqSpr, new Vector3(0f, ry, 0f),
                new Vector3(standLength - 0.15f, rowSpacingY * 0.78f, 1f), benchCol, 3);

            for (int s = 0; s < seatsPerRow; s++)
            {
                if (rng.NextDouble() < 0.12) continue; // Natural slight gaps in crowd
                float sx = -((seatsPerRow - 1) * 0.5f) * seatSpacingX + s * seatSpacingX;
                sx += (float)(rng.NextDouble() * 0.08 - 0.04);
                Color shirt = fanPalette[rng.Next(fanPalette.Length)];

                var specSr = CreateSpriteChild(stand.transform, $"Spec_{r}_{s}", specSpr,
                    new Vector3(sx, ry, 0f), new Vector3(0.46f, 0.46f, 1f), shirt, 5);
                animator.RegisterSpectator(specSr.transform, (float)(rng.NextDouble() * Mathf.PI * 2.0), 0.065f);
            }
        }

        // Add 2 tiny stadium camera flashes per grandstand
        for (int f = 0; f < 2; f++)
        {
            float fx = (float)(rng.NextDouble() * (standLength - 1.2f) - (standLength - 1.2f) * 0.5f);
            float fy = (float)(rng.NextDouble() * (standDepth - 0.8f) - (standDepth - 0.8f) * 0.5f);
            var flashSr = CreateSpriteChild(stand.transform, $"Flash_{f}", glowSpr,
                new Vector3(fx, fy, 0f), new Vector3(1.15f, 1.15f, 1f), new Color(1f, 0.98f, 0.92f, 0f), 8);
            animator.RegisterCameraFlash(flashSr);
        }

        return true;
    }

    bool IsSafePropPosition(Vector2 candidate, List<Vector3> centerPts, float minClearance)
    {
        float minSqr = minClearance * minClearance;
        for (int i = 0; i < centerPts.Count; i++)
        {
            Vector2 c = centerPts[i];
            if ((candidate - c).sqrMagnitude < minSqr)
                return false;
        }
        return true;
    }

    SpriteRenderer CreateSpriteChild(
        Transform parent,
        string objName,
        Sprite sprite,
        Vector3 localPos,
        Vector3 localScale,
        Color color,
        int sortOrder)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortOrder;
        return sr;
    }

    // =========================================================================
    // TRACK GEOMETRY & COLLIDERS
    // =========================================================================
    List<Vector3> SmoothCenterLoop(List<Vector3> pts, int iterations)
    {
        int n = pts.Count;
        if (n < 4) return pts;

        List<Vector3> curr = new List<Vector3>(pts);
        List<Vector3> next = new List<Vector3>(n);

        for (int iter = 0; iter < iterations; iter++)
        {
            next.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector3 a = curr[(i - 1 + n) % n];
                Vector3 b = curr[i];
                Vector3 c = curr[(i + 1) % n];
                next.Add(b * 0.5f + (a + c) * 0.25f);
            }
            var tmp = curr;
            curr = next;
            next = tmp;
        }

        return curr;
    }

    List<Vector3> RotateToStraightestStart(List<Vector3> pts)
    {
        int n = pts.Count;
        if (n < 12) return pts;

        int window = Mathf.Min(4, n / 6);
        int bestIdx = 0;
        float bestStraightness = -1f;

        for (int i = 0; i < n; i++)
        {
            float minDot = 1f;
            for (int offset = -window; offset <= window; offset++)
            {
                int idx = (i + offset + n) % n;
                Vector2 dPrev = ((Vector2)(pts[idx] - pts[(idx - 1 + n) % n])).normalized;
                Vector2 dNext = ((Vector2)(pts[(idx + 1) % n] - pts[idx])).normalized;
                float dot = Vector2.Dot(dPrev, dNext);
                if (dot < minDot) minDot = dot;
            }

            if (minDot > bestStraightness)
            {
                bestStraightness = minDot;
                bestIdx = i;
            }
        }

        if (bestIdx == 0) return pts;

        List<Vector3> rotated = new List<Vector3>(n);
        for (int i = 0; i < n; i++)
            rotated.Add(pts[(bestIdx + i) % n]);
        return rotated;
    }

    List<Vector2> UntangleOffsetLoop(List<Vector2> offsetPts, List<Vector2> tangents)
    {
        int n = offsetPts.Count;
        if (n < 4) return offsetPts;

        List<Vector2> pts = new List<Vector2>(offsetPts);

        for (int pass = 0; pass < 6; pass++)
        {
            bool anyFold = false;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector2 seg = pts[next] - pts[i];
                if (Vector2.Dot(seg, tangents[i]) < 0f)
                {
                    Vector2 mid = (pts[i] + pts[next]) * 0.5f;
                    pts[i] = mid;
                    pts[next] = mid;
                    anyFold = true;
                }
            }
            if (!anyFold) break;
        }

        List<Vector2> smoothed = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = pts[(i - 1 + n) % n];
            Vector2 curr = pts[i];
            Vector2 next = pts[(i + 1) % n];
            smoothed.Add(curr * 0.6f + (prev + next) * 0.2f);
        }

        return smoothed;
    }

    void CreateSolidEdgeWall(string wallName, List<Vector2> closedPoints, float edgeRadius)
    {
        List<Vector2> cleanPoints = RemovePinchedLoops(closedPoints);
        GameObject wall = new GameObject(wallName);
        wall.transform.SetParent(trackContainer);
        var edge = wall.AddComponent<EdgeCollider2D>();
        edge.points = cleanPoints.ToArray();
        edge.edgeRadius = edgeRadius;
        edge.sharedMaterial = wallMaterial;
    }

    static List<Vector2> RemovePinchedLoops(List<Vector2> closedPoints)
    {
        if (closedPoints == null || closedPoints.Count < 5)
            return closedPoints;

        // Work on open ring (last point duplicates first)
        List<Vector2> ring = new List<Vector2>(closedPoints.Count);
        int openCount = closedPoints.Count;
        if (Vector2.Distance(closedPoints[0], closedPoints[openCount - 1]) < 0.01f)
            openCount--;

        for (int i = 0; i < openCount; i++)
        {
            if (ring.Count == 0 || Vector2.Distance(ring[ring.Count - 1], closedPoints[i]) > 0.02f)
                ring.Add(closedPoints[i]);
        }

        for (int iter = 0; iter < 16 && ring.Count >= 6; iter++)
        {
            bool found = false;
            int n = ring.Count;
            int maxSpan = Mathf.Min(24, n / 3);

            for (int i = 0; i < n && !found; i++)
            {
                Vector2 a = ring[i];
                Vector2 b = ring[(i + 1) % n];

                for (int span = 2; span <= maxSpan; span++)
                {
                    int j = (i + span) % n;
                    Vector2 c = ring[j];
                    Vector2 d = ring[(j + 1) % n];

                    if (TrySegmentIntersect2D(a, b, c, d, out Vector2 hit))
                    {
                        // Rebuild ring replacing vertices (i+1 .. j) with the single miter vertex `hit`
                        List<Vector2> nextRing = new List<Vector2>(n - span + 1);
                        int k = (j + 1) % n;
                        int keepCount = n - span;
                        for (int step = 0; step < keepCount; step++)
                        {
                            Vector2 p = ring[(k + step) % n];
                            if (nextRing.Count == 0 || Vector2.Distance(nextRing[nextRing.Count - 1], p) > 0.02f)
                                nextRing.Add(p);
                        }
                        if (nextRing.Count == 0 || Vector2.Distance(nextRing[nextRing.Count - 1], hit) > 0.02f)
                            nextRing.Add(hit);

                        ring = nextRing;
                        found = true;
                        break;
                    }
                }
            }

            if (!found) break;
        }

        if (ring.Count >= 3)
            ring.Add(ring[0]);
        return ring;
    }

    static bool TrySegmentIntersect2D(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 hit)
    {
        hit = Vector2.zero;
        Vector2 r = b - a;
        Vector2 s = d - c;
        float denom = r.x * s.y - r.y * s.x;
        if (Mathf.Abs(denom) < 1e-6f) return false;
        Vector2 qp = c - a;
        float t = (qp.x * s.y - qp.y * s.x) / denom;
        float u = (qp.x * r.y - qp.y * r.x) / denom;
        if (t > 0.0001f && t < 0.9999f && u > 0.0001f && u < 0.9999f)
        {
            hit = a + t * r;
            return true;
        }
        return false;
    }

    static List<Vector3> ToVector3List(List<Vector2> pts)
    {
        List<Vector3> outPts = new List<Vector3>(pts.Count);
        for (int i = 0; i < pts.Count; i++) outPts.Add(pts[i]);
        return outPts;
    }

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
            lr.numCornerVertices = 4;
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

    // =========================================================================
    // PROCEDURAL CACHED SPRITES (ZERO LEAKS)
    // =========================================================================
    Sprite RegisterSprite(Texture2D tex, float ppu)
    {
        runtimeAssets.Add(tex);
        Sprite spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
        runtimeAssets.Add(spr);
        return spr;
    }

    Sprite GetOrCreateCheckeredSprite()
    {
        if (generatedFinishSprite != null) return generatedFinishSprite;
        Texture2D tex = new Texture2D(10, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int x = 0; x < 10; x++)
            for (int y = 0; y < 2; y++)
                tex.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : new Color(0.08f, 0.10f, 0.14f, 1f));
        tex.Apply();
        generatedFinishSprite = RegisterSprite(tex, 10f);
        return generatedFinishSprite;
    }

    Sprite GetOrCreateSolidSquareSprite()
    {
        if (solidSquareSprite != null) return solidSquareSprite;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        solidSquareSprite = RegisterSprite(tex, 2f);
        return solidSquareSprite;
    }

    Sprite GetOrCreateTireSprite()
    {
        if (tireSprite != null) return tireSprite;
        const int sz = 32;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float half = (sz - 1) * 0.5f;
        for (int x = 0; x < sz; x++)
        {
            for (int y = 0; y < sz; y++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                Color c = Color.clear;
                if (d <= 0.96f)
                {
                    if (d > 0.52f) c = new Color(0.11f, 0.13f, 0.17f, 0.96f);       // Dark rubber tire
                    else if (d > 0.36f) c = new Color(0.24f, 0.27f, 0.33f, 0.95f);  // Rim ring
                    else c = new Color(0.06f, 0.08f, 0.11f, 0.90f);                 // Hollow center
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        tireSprite = RegisterSprite(tex, sz);
        return tireSprite;
    }

    Sprite GetOrCreateChevronSprite()
    {
        if (chevronSprite != null) return chevronSprite;
        const int w = 64, h = 24;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color yellow = new Color(0.961f, 0.769f, 0f, 1f);
        Color dark = new Color(0.07f, 0.08f, 0.11f, 1f);
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                {
                    tex.SetPixel(x, y, dark);
                    continue;
                }
                int dy = Mathf.Abs(y - h / 2);
                int stripe = ((x - dy) / 10) % 2;
                tex.SetPixel(x, y, stripe == 0 ? yellow : dark);
            }
        }
        tex.Apply();
        chevronSprite = RegisterSprite(tex, w);
        return chevronSprite;
    }

    Sprite GetOrCreateGlowSprite()
    {
        if (glowSprite != null) return glowSprite;
        const int sz = 64;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float half = (sz - 1) * 0.5f;
        for (int x = 0; x < sz; x++)
        {
            for (int y = 0; y < sz; y++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half);
                float a = Mathf.Pow(1f - d, 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        glowSprite = RegisterSprite(tex, sz);
        return glowSprite;
    }

    Sprite GetOrCreateGridBoxSprite()
    {
        if (gridBoxSprite != null) return gridBoxSprite;
        const int w = 32, h = 40;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                bool topLine = y >= h - 4;
                bool sideLines = (x < 3 || x >= w - 3) && y >= h - 18;
                tex.SetPixel(x, y, (topLine || sideLines) ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        gridBoxSprite = RegisterSprite(tex, w);
        return gridBoxSprite;
    }

    Sprite GetOrCreateSpectatorSprite()
    {
        if (spectatorSprite != null) return spectatorSprite;
        const int sz = 24;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float cx = (sz - 1) * 0.5f;
        float cy = (sz - 1) * 0.5f;
        for (int x = 0; x < sz; x++)
        {
            for (int y = 0; y < sz; y++)
            {
                // Top-down shoulders oval (tinted by SpriteRenderer color) + dark/bright head dot in center
                float sx = (x - cx) / 10.0f;
                float sy = (y - (cy - 1.0f)) / 6.2f;
                float shoulderDist = sx * sx + sy * sy;

                float hx = (x - cx) / 4.4f;
                float hy = (y - (cy + 1.4f)) / 4.4f;
                float headDist = hx * hx + hy * hy;

                Color c = Color.clear;
                if (headDist <= 1.0f)
                {
                    // Warm lit helmet/head center so spectator pops crisply on dark bleachers
                    float shade = Mathf.Lerp(1.0f, 0.72f, headDist);
                    c = new Color(shade, shade * 0.96f, shade * 0.90f, 1f);
                }
                else if (shoulderDist <= 1.0f)
                {
                    float edge = shoulderDist > 0.72f ? 0.65f : 0.94f;
                    c = new Color(edge, edge, edge, 0.98f);
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        spectatorSprite = RegisterSprite(tex, sz);
        return spectatorSprite;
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
