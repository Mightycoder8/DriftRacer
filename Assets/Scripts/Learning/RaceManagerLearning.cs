using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class RaceManagerLearning : MonoBehaviour
{
    [Header("References")]
    public TrackGeneratorLearning trackGenerator;
    public ArcadeCarControllerLearning carController;

    [Header("Countdown Settings")]
    public float countdownStepTime = 0.7f; // Snappy arcade pace

    [Header("HUD UI")]
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI bestTimeText;
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI countdownText;

    [Header("Live Delta UI")]
    public TextMeshProUGUI paceDeltaText;
    public TextMeshProUGUI speedDeltaText;
    public float unitsToKph = 3.6f;

    [Header("Finish Screen UI")]
    public GameObject finishPanel;
    public TextMeshProUGUI finishResultText;

    private float elapsedTime;
    private float currentTrackBest = float.MaxValue;
    private bool raceActive;
    private int totalCheckpoints;
    private HashSet<GameObject> passedCheckpoints = new HashSet<GameObject>();

    void Start()
    {
        StartRace();
    }

    public void StartRace()
    {
        StopAllCoroutines();
        elapsedTime = 0f;
        raceActive = false;
        passedCheckpoints.Clear();

        if (finishPanel != null) finishPanel.SetActive(false);
        if (timerText != null) timerText.text = FormatTime(0f);
        if (paceDeltaText != null) paceDeltaText.text = string.Empty;
        if (speedDeltaText != null) speedDeltaText.text = string.Empty;

        if (carController != null)
        {
            carController.autoAccelerate = true;
            carController.enabled = false;
        }

        Rigidbody2D carRb = carController != null ? carController.GetComponent<Rigidbody2D>() : null;
        if (carRb != null)
        {
            carRb.linearVelocity = Vector2.zero; // Use rb.velocity on Unity 2022 or older
            carRb.angularVelocity = 0f;
        }

        totalCheckpoints = trackGenerator != null ? trackGenerator.LastCheckpointCount : 0;
        UpdateBestTimeUI();
        UpdateStatusUI();

        StartCoroutine(CountdownRoutine());
    }

    IEnumerator CountdownRoutine()
    {
        if (countdownText != null) countdownText.gameObject.SetActive(true);

        string[] steps = { "3", "2", "1" };
        foreach (string s in steps)
        {
            if (countdownText != null) countdownText.text = s;
            yield return new WaitForSeconds(countdownStepTime);
        }

        if (countdownText != null) countdownText.text = "GO!";
        raceActive = true;

        if (carController != null)
        {
            carController.autoAccelerate = true;
            carController.enabled = true;
        }

        yield return new WaitForSeconds(0.6f);
        if (countdownText != null) countdownText.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            RestartLevel();
            return;
        }

        if (!raceActive) return;

        elapsedTime += Time.deltaTime;
        if (timerText != null)
            timerText.text = FormatTime(elapsedTime);

        UpdateLiveDeltas();
    }

    void UpdateLiveDeltas()
    {
        if (trackGenerator == null) return;

        float targetLapTime = currentTrackBest < float.MaxValue
            ? currentTrackBest
            : trackGenerator.GoldTime;

        if (paceDeltaText != null)
        {
            float timeDiff = elapsedTime - targetLapTime;
            bool ahead = timeDiff <= 0f;
            paceDeltaText.color = ahead
                ? new Color(0.18f, 0.72f, 0.35f)
                : new Color(0.85f, 0.22f, 0.22f);
            paceDeltaText.text = ahead ? $"{timeDiff:0.000}s" : $"+{timeDiff:0.000}s";
        }

        if (speedDeltaText != null && carController != null)
        {
            Rigidbody2D carRb = carController.GetComponent<Rigidbody2D>();
            float currentSpeedKph = carRb != null
                ? carRb.linearVelocity.magnitude * unitsToKph
                : 0f;
            float targetSpeedKph = carController.maxSpeed * unitsToKph;
            float speedDiff = currentSpeedKph - targetSpeedKph;
            bool faster = speedDiff >= 0f;

            speedDeltaText.color = faster
                ? new Color(0.35f, 0.90f, 0.55f)
                : new Color(0.95f, 0.35f, 0.35f);
            speedDeltaText.text = faster ? $"+{speedDiff:0} KPH" : $"{speedDiff:0} KPH";
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!raceActive) return;

        if (other.CompareTag("Checkpoint"))
        {
            if (passedCheckpoints.Add(other.gameObject))
            {
                UpdateStatusUI();
            }
        }
        else if (other.CompareTag("Finish"))
        {
            if (totalCheckpoints > 0 && passedCheckpoints.Count >= totalCheckpoints)
            {
                FinishRace();
            }
        }
    }

    void FinishRace()
    {
        raceActive = false;
        StopCar();

        if (elapsedTime < currentTrackBest)
            currentTrackBest = elapsedTime;

        UpdateBestTimeUI();

        string medalText;
        if (elapsedTime <= trackGenerator.GoldTime)
            medalText = "<color=#FFD700>GOLD MEDAL!</color>";
        else if (elapsedTime <= trackGenerator.SilverTime)
            medalText = "<color=#C0C0C0>SILVER MEDAL!</color>";
        else if (elapsedTime <= trackGenerator.BronzeTime)
            medalText = "<color=#CD7F32>BRONZE MEDAL!</color>";
        else
            medalText = "<color=#FF6B6B>NO MEDAL</color>";

        int levelNum = trackGenerator.currentLevel + 1;

        if (finishPanel != null) finishPanel.SetActive(true);
        if (finishResultText != null)
        {
            finishResultText.text =
                $"<b>LEVEL {levelNum}: {trackGenerator.CurrentTrackName.ToUpper()}</b>\n" +
                $"{medalText}\n\n" +
                $"Your Time: <b>{FormatTime(elapsedTime)}</b>\n" +
                $"Best on Track: <b>{FormatTime(currentTrackBest)}</b>\n\n" +
                $"<size=80%>Gold: {FormatTime(trackGenerator.GoldTime)}  |  " +
                $"Silver: {FormatTime(trackGenerator.SilverTime)}  |  " +
                $"Bronze: {FormatTime(trackGenerator.BronzeTime)}</size>";
        }
    }

    void StopCar()
    {
        if (carController == null) return;

        carController.autoAccelerate = false;
        carController.enabled = false;

        Rigidbody2D carRb = carController.GetComponent<Rigidbody2D>();
        if (carRb != null)
        {
            carRb.linearVelocity = Vector2.zero; // Use rb.velocity on Unity 2022 or older
            carRb.angularVelocity = 0f;
        }
    }

    public void RestartLevel()
    {
        trackGenerator.RebuildCurrentLevel();
        StartRace();
    }

    public void NextLevel()
    {
        int nextLevel = trackGenerator.currentLevel + 1;
        currentTrackBest = float.MaxValue;
        trackGenerator.GenerateNewLevel(nextLevel);
        StartRace();
    }

    void UpdateBestTimeUI()
    {
        if (bestTimeText == null) return;
        bestTimeText.text = currentTrackBest < float.MaxValue
            ? $"BEST: {FormatTime(currentTrackBest)}"
            : $"GOLD: {FormatTime(trackGenerator.GoldTime)}";
    }

    void UpdateStatusUI()
    {
        if (statusText != null && trackGenerator != null)
            statusText.text = $"LV {trackGenerator.currentLevel + 1}: {trackGenerator.CurrentTrackName}  |  CP {passedCheckpoints.Count}/{totalCheckpoints}";
    }

    string FormatTime(float t) => $"{t:0.000}s";
}