using System.Collections.Generic;
using UnityEngine;

public class GhostRunner : MonoBehaviour
{
    [System.Serializable]
    public struct Sample
    {
        public float elapsed;
        public Vector2 pos;
        public float angleZ;
    }

    public Transform playerCar;
    public Transform ghostVisual;
    public float sampleInterval = 0.05f;
    public Color ghostTint = new Color(0f, 0.898f, 1f, 0.42f); // Translucent cyan ghost (#00E5FF)
    [Range(0.1f, 0.8f)] public float ghostAlpha = 0.42f;

    private readonly List<Sample> currentRecording = new List<Sample>();
    private readonly List<Sample> bestGhost = new List<Sample>();
    private float runElapsed;
    private float sampleTimer;
    private int replayCursor;
    private bool recording;
    private bool replaying;

    public bool HasBestGhost => bestGhost.Count > 1;

    void Awake()
    {
        if (ghostVisual != null)
        {
            foreach (var sr in ghostVisual.GetComponentsInChildren<SpriteRenderer>())
            {
                Color c = ghostTint;
                c.a = ghostAlpha;
                sr.color = c;
                sr.sortingOrder = 4; // Always beneath player car (sort 5)
            }
            ghostVisual.gameObject.SetActive(false);
        }
    }

    public void BeginRun()
    {
        currentRecording.Clear();
        runElapsed = 0f;
        sampleTimer = 0f;
        replayCursor = 0;
        recording = true;
        replaying = HasBestGhost;

        if (ghostVisual != null)
            ghostVisual.gameObject.SetActive(replaying);

        RecordSample(0f);
    }

    /// <summary>Stops recording and hides the ghost immediately (e.g., on mid-race restart countdown).</summary>
    public void CancelRun()
    {
        currentRecording.Clear();
        recording = false;
        replaying = false;
        replayCursor = 0;
        if (ghostVisual != null)
            ghostVisual.gameObject.SetActive(false);
    }

    public void StopRun(bool saveAsBest, float finalTime, float prevBest)
    {
        recording = false;
        replaying = false;

        if (saveAsBest && finalTime < prevBest && currentRecording.Count > 1)
        {
            bestGhost.Clear();
            bestGhost.AddRange(currentRecording);
        }

        if (ghostVisual != null)
            ghostVisual.gameObject.SetActive(false);
    }

    public void ClearGhost()
    {
        currentRecording.Clear();
        bestGhost.Clear();
        recording = false;
        replaying = false;
        replayCursor = 0;
        if (ghostVisual != null)
            ghostVisual.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!recording || playerCar == null) return;

        runElapsed += Time.deltaTime;
        sampleTimer += Time.deltaTime;
        if (sampleTimer >= sampleInterval)
        {
            sampleTimer = 0f;
            RecordSample(runElapsed);
        }
    }

    void RecordSample(float elapsed)
    {
        if (playerCar == null) return;
        currentRecording.Add(new Sample
        {
            elapsed = elapsed,
            pos = playerCar.position,
            angleZ = playerCar.eulerAngles.z
        });
    }

    public void TickReplay(float elapsed)
    {
        if (!replaying || ghostVisual == null || !HasBestGhost) return;

        if (replayCursor > 0 && bestGhost[replayCursor].elapsed > elapsed)
            replayCursor = 0;

        while (replayCursor < bestGhost.Count - 2 && bestGhost[replayCursor + 1].elapsed < elapsed)
            replayCursor++;

        Sample a = bestGhost[replayCursor];
        Sample b = bestGhost[Mathf.Min(replayCursor + 1, bestGhost.Count - 1)];
        float span = Mathf.Max(0.0001f, b.elapsed - a.elapsed);
        float t = Mathf.Clamp01((elapsed - a.elapsed) / span);

        ghostVisual.position = Vector2.Lerp(a.pos, b.pos, t);
        ghostVisual.rotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(a.angleZ, b.angleZ, t));
    }
}
