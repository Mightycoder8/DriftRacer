using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class TrackGeneratorLearning : MonoBehaviour
{
    [Header("Track Loop Settings")]
    public int currentLevel = 0;
    public int controlPointCount = 8;
    public int curveSamplesPerSegment = 14;
    public float baseRadius = 38f;
    public float radiusVariance = 11f;
    public float roadWidth = 7.5f;

    [Header("Car & Checkpoints")]
    public ArcadeCarControllerLearning carController;
    public GameObject checkpointPrefab;
    public GameObject finishTriggerPrefab;
    public int checkpointCount = 4;

    [Header("Medal Targets (Seconds)")]
    public float goldTime = 16f;
    public float silverTime = 21f;
    public float bronzeTime = 27f;

    public string CurrentTrackName { get; private set; } = "Circuit";
    public int LastCheckpointCount { get; private set; }
    public float GoldTime => goldTime;
    public float SilverTime => silverTime;
    public float BronzeTime => bronzeTime;

    private LineRenderer lineRenderer;
    private readonly List<Vector2> controlPoints = new List<Vector2>();
    private readonly List<Vector2> sampledPoints = new List<Vector2>();
    private readonly List<GameObject> spawnedTrackObjects = new List<GameObject>();
    private int currentSeed;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.loop = true;
        lineRenderer.useWorldSpace = false;
        lineRenderer.widthMultiplier = roadWidth;

        currentSeed = 1000 + currentLevel * 79;
        BuildTrack(currentSeed);
    }

    public void GenerateNewLevel(int levelIndex)
    {
        currentLevel = Mathf.Max(0, levelIndex);
        currentSeed = Random.Range(1, int.MaxValue);
        BuildTrack(currentSeed);
    }

    public void RebuildCurrentLevel()
    {
        BuildTrack(currentSeed);
    }

    void BuildTrack(int seed)
    {
        ClearSpawnedTriggers();
        controlPoints.Clear();
        sampledPoints.Clear();

        CurrentTrackName = $"Sector {currentLevel + 1:00}";

        Random.State previousState = Random.state;
        Random.InitState(seed);

        int count = Mathf.Max(6, controlPointCount);
        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f;
            float r = baseRadius + Random.Range(-radiusVariance, radiusVariance);
            controlPoints.Add(new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r));
        }

        Random.state = previousState;

        SampleCatmullRomLoop(controlPoints, curveSamplesPerSegment, sampledPoints);

        lineRenderer.positionCount = sampledPoints.Count;
        for (int i = 0; i < sampledPoints.Count; i++)
        {
            lineRenderer.SetPosition(i, new Vector3(sampledPoints[i].x, sampledPoints[i].y, 0f));
        }

        SpawnCheckpointsAndFinish();
        PlaceCarAtStart();
    }

    void PlaceCarAtStart()
    {
        if (carController == null || sampledPoints.Count < 2) return;

        Vector2 startWorld = transform.TransformPoint(sampledPoints[0]);
        Vector2 nextWorld = transform.TransformPoint(sampledPoints[1]);
        Vector2 startDir = (nextWorld - startWorld).normalized;

        carController.PlaceOnTrack(startWorld, startDir);
    }

    void SpawnCheckpointsAndFinish()
    {
        LastCheckpointCount = 0;
        if (sampledPoints.Count < 4) return;

        if (finishTriggerPrefab != null)
        {
            Vector2 finishPos = transform.TransformPoint(sampledPoints[0]);
            GameObject finishObj = Instantiate(finishTriggerPrefab, finishPos, Quaternion.identity, transform);
            finishObj.tag = "Finish";
            spawnedTrackObjects.Add(finishObj);
        }

        if (checkpointPrefab == null || checkpointCount <= 0) return;

        int steps = Mathf.Min(checkpointCount, sampledPoints.Count - 1);
        for (int i = 1; i <= steps; i++)
        {
            int idx = Mathf.FloorToInt((i / (float)(steps + 1)) * sampledPoints.Count) % sampledPoints.Count;
            if (idx == 0) continue;

            Vector2 cpPos = transform.TransformPoint(sampledPoints[idx]);
            GameObject cpObj = Instantiate(checkpointPrefab, cpPos, Quaternion.identity, transform);
            cpObj.tag = "Checkpoint";
            spawnedTrackObjects.Add(cpObj);
            LastCheckpointCount++;
        }
    }

    void ClearSpawnedTriggers()
    {
        for (int i = spawnedTrackObjects.Count - 1; i >= 0; i--)
        {
            if (spawnedTrackObjects[i] != null)
                Destroy(spawnedTrackObjects[i]);
        }
        spawnedTrackObjects.Clear();
    }

    static void SampleCatmullRomLoop(List<Vector2> pts, int samplesPerSegment, List<Vector2> output)
    {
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

                Vector2 point = 0.5f * (
                    (2f * p1) +
                    (-p0 + p2) * t +
                    (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                    (-p0 + 3f * p1 - 3f * p2 + p3) * t3
                );
                output.Add(point);
            }
        }
    }
}