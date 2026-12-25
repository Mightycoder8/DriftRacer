using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RaceManager : MonoBehaviour
{
    [Header("References")]
    public TrackGenerator trackGenerator;
    public ArcadeCarController carController;
    public CarTriggerRelay carTriggerRelay;
    public GhostRunner ghostRunner;
    public DriftRacerHUD hud;
    public DriftRacerGameUIController gameUI;
    public RaceAudio raceAudio;

    [Header("Countdown & HUD Feel")]
    public float countdownStepTime = 0.65f;
    public float goBannerTime = 0.55f;
    public float splitToastDuration = 1.4f;
    public float unitsToKph = 14f;
    public Color lampRedColor = new Color(0.95f, 0.25f, 0.25f, 1f);
    public Color lampGoColor = new Color(0.18f, 0.85f, 0.45f, 1f);

    [Header("Stuck / Blocked Recovery")]
    public float stuckSpeedThreshold = 0.6f;
    public float stuckDelaySeconds = 5f;
    public float holdToRestartDuration = 0.65f;

    private const string BestTimeKeyPrefix = "DriftRacer_BestTime_Lv";
    private const string BestMedalKeyPrefix = "DriftRacer_BestMedal_Lv";

    private float elapsedTime;
    private float currentTrackBest = float.MaxValue;
    private float splitToastTimer;
    private float latestPaceDelta;
    private bool hasPaceDelta;
    private float stuckTimer;
    private float holdRestartTimer;
    private float driftScore;
    private float topSpeedKph;
    private bool raceActive;
    private bool isPaused;
    private bool raceFinished;
    private bool lastRunEarnedGold;
    private int totalCheckpoints;

    public bool IsRaceActive => raceActive;

    private readonly HashSet<GameObject> passedCheckpoints = new HashSet<GameObject>();
    private float[] currentRunSplits;
    private float[] bestSplits;
    private ArcadeJuiceController arcadeJuice;

    void Awake()
    {
        if (carTriggerRelay == null && carController != null)
            carTriggerRelay = carController.GetComponent<CarTriggerRelay>();

        if (carController != null)
            arcadeJuice = carController.GetComponent<ArcadeJuiceController>();

        if (hud == null)
            hud = GetComponent<DriftRacerHUD>();

        if (gameUI == null)
            gameUI = FindFirstObjectByType<DriftRacerGameUIController>();

        if (raceAudio == null)
            raceAudio = GetComponent<RaceAudio>();

        // Keep car stopped/disabled on scene load until PLAY is clicked
        StopCarImmediate();
    }

    void OnEnable()
    {
        if (carTriggerRelay != null)
            carTriggerRelay.TriggerEntered += HandleCarTriggerEnter;

        if (hud != null)
        {
            hud.PauseClicked += TogglePause;
            hud.ResumeClicked += ResumeRace;
            hud.RetryClicked += RestartLevel;
            hud.NextTrackClicked += NextLevel;
        }
    }

    void OnDisable()
    {
        if (carTriggerRelay != null)
            carTriggerRelay.TriggerEntered -= HandleCarTriggerEnter;

        if (hud != null)
        {
            hud.PauseClicked -= TogglePause;
            hud.ResumeClicked -= ResumeRace;
            hud.RetryClicked -= RestartLevel;
            hud.NextTrackClicked -= NextLevel;
        }

        Time.timeScale = 1f;
    }

    void Start()
    {
        if (gameUI == null)
            StartRace();
        else
            StopCarImmediate();
    }

    void LoadTrackProgress()
    {
        if (trackGenerator == null)
        {
            currentTrackBest = float.MaxValue;
            return;
        }

        string key = $"{BestTimeKeyPrefix}{trackGenerator.currentLevel}";
        currentTrackBest = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key, float.MaxValue) : float.MaxValue;
    }

    void SaveTrackProgress(float bestTime, int medalTier)
    {
        if (trackGenerator == null) return;

        int level = trackGenerator.currentLevel;
        string timeKey = $"{BestTimeKeyPrefix}{level}";
        string medalKey = $"{BestMedalKeyPrefix}{level}";

        float savedBest = PlayerPrefs.HasKey(timeKey) ? PlayerPrefs.GetFloat(timeKey, float.MaxValue) : float.MaxValue;
        if (bestTime < savedBest)
            PlayerPrefs.SetFloat(timeKey, bestTime);

        int savedMedal = PlayerPrefs.GetInt(medalKey, 0);
        if (medalTier > savedMedal)
            PlayerPrefs.SetInt(medalKey, medalTier);

        PlayerPrefs.Save();
    }

    /// <summary>Stops race, audio, ghost, juice, and car cleanly when on or returning to Home.</summary>
    public void StopForHome()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;

        raceActive = false;
        isPaused = false;
        raceFinished = false;
        lastRunEarnedGold = false;
        elapsedTime = 0f;
        splitToastTimer = 0f;
        latestPaceDelta = 0f;
        hasPaceDelta = false;
        stuckTimer = 0f;
        holdRestartTimer = 0f;
        driftScore = 0f;
        topSpeedKph = 0f;
        passedCheckpoints.Clear();

        if (ghostRunner != null)
            ghostRunner.CancelRun();

        if (raceAudio != null)
            raceAudio.StopLoopsImmediate();

        if (arcadeJuice != null)
            arcadeJuice.ResetJuice();

        StopCarImmediate();
        enabled = false;
    }

    /// <summary>Called behind the black wipe when PLAY is clicked from Home.</summary>
    public void StartRaceFromHome()
    {
        if (trackGenerator != null)
            trackGenerator.RebuildCurrentLevel();
        LoadTrackProgress();
        StartRace();
    }

    public void StartRace()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;

        LoadTrackProgress();

        elapsedTime = 0f;
        splitToastTimer = 0f;
        latestPaceDelta = 0f;
        hasPaceDelta = false;
        stuckTimer = 0f;
        holdRestartTimer = 0f;
        driftScore = 0f;
        topSpeedKph = 0f;
        raceActive = false;
        isPaused = false;
        raceFinished = false;
        lastRunEarnedGold = false;
        passedCheckpoints.Clear();

        if (ghostRunner != null)
            ghostRunner.CancelRun();

        if (raceAudio != null)
            raceAudio.StopLoopsImmediate();

        if (arcadeJuice != null)
            arcadeJuice.ResetJuice();

        StopCarImmediate();
        if (carController != null)
            carController.autoAccelerate = true;

        totalCheckpoints = trackGenerator != null ? trackGenerator.LastCheckpointCount : 0;
        currentRunSplits = new float[Mathf.Max(0, totalCheckpoints)];

        if (hud != null)
        {
            hud.HideFinish();
            hud.HideSplitToast();
            hud.ShowPause(false, string.Empty);
            hud.SetPauseButtonVisible(false);
            hud.SetTimer(0f);
            hud.SetSpeed(0f, GetMaxDisplayKph());
        }

        if (gameUI != null)
        {
            gameUI.ShowRaceHUD();
            gameUI.SetRaceActiveHUD(false);
            gameUI.SetSpeedAndBoost(0f, GetMaxDisplayKph(), 0f, false, false);
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(0f));
        }

        UpdateTargetUI();
        UpdateStatusUI();

        StartCoroutine(CountdownRoutine());
    }

    IEnumerator CountdownRoutine()
    {
        string[] labels = { "3", "2", "1" };
        for (int i = 1; i <= 3; i++)
        {
            if (hud != null) hud.ShowStartLights(i, false);
            if (gameUI != null) gameUI.SetCountdown(labels[i - 1], i, lampRedColor);
            if (raceAudio != null) raceAudio.PlayCountdownBeep();
            yield return new WaitForSeconds(countdownStepTime);
        }

        if (hud != null)
        {
            hud.ShowStartLights(3, true);
            hud.SetPauseButtonVisible(true);
        }
        if (gameUI != null)
        {
            gameUI.SetCountdown("GO!", 3, lampGoColor);
            gameUI.SetRaceActiveHUD(true);
        }
        if (raceAudio != null) raceAudio.PlayGo();

        raceActive = true;
        if (ghostRunner != null) ghostRunner.BeginRun();

        if (carController != null)
        {
            carController.autoAccelerate = true;
            carController.enabled = true;
        }

        yield return new WaitForSeconds(goBannerTime);
        if (hud != null) hud.HideStartLights();
        if (gameUI != null) gameUI.HideCountdown();
    }

    void Update()
    {
        // Zero-friction instant restart anytime
        if (Input.GetKeyDown(KeyCode.R))
        {
            RestartLevel();
            return;
        }

        // Zero-friction Finish screen Space/Enter: advance if Gold earned, else instant retry
        if (raceFinished && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
        {
            if (lastRunEarnedGold) NextLevel();
            else RestartLevel();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) && raceActive && !raceFinished)
        {
            TogglePause();
            return;
        }

        if (!raceActive || isPaused) return;

        elapsedTime += Time.deltaTime;
        float speedKph = carController != null ? carController.CurrentSpeed * unitsToKph : 0f;
        if (speedKph > topSpeedKph) topSpeedKph = speedKph;
        if (carController != null && carController.IsSliding)
            driftScore += carController.CurrentSidewaysSpeed * Time.deltaTime * 185f;
        float maxKph = GetMaxDisplayKph();
        float boostFill = 0f;
        bool isBoosting = false;
        if (arcadeJuice != null)
        {
            isBoosting = arcadeJuice.IsBoostActive;
            boostFill = isBoosting ? arcadeJuice.BoostRemainingNormalized : arcadeJuice.DriftChargeNormalized;
        }

        if (hud != null)
        {
            hud.SetTimer(elapsedTime);
            hud.SetSpeed(speedKph, maxKph);
        }

        if (gameUI != null)
        {
            float targetKph = maxKph * 0.85f;
            float speedDelta = speedKph - targetKph;
            float paceDelta = hasPaceDelta ? latestPaceDelta : 0f;
            bool isSliding = carController != null && carController.IsSliding;
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(elapsedTime), paceDelta, speedDelta);
            gameUI.SetSpeedAndBoost(speedKph, maxKph, boostFill, isSliding, isBoosting);
        }

        UpdateStuckRecovery();

        if (ghostRunner != null)
            ghostRunner.TickReplay(elapsedTime);

        if (raceAudio != null && carController != null)
        {
            float speedRatio = carController.maxSpeed > 0.01f ? carController.CurrentSpeed / carController.maxSpeed : 0f;
            raceAudio.UpdateCarLoops(true, speedRatio, carController.IsSliding);
        }

        if (splitToastTimer > 0f)
        {
            splitToastTimer -= Time.deltaTime;
            if (splitToastTimer <= 0f)
            {
                if (hud != null) hud.HideSplitToast();
                if (gameUI != null) gameUI.HideSplitToast();
            }
        }
    }

    void UpdateStuckRecovery()
    {
        if (carController == null) return;

        if (carController.CurrentSpeed <= stuckSpeedThreshold)
        {
            stuckTimer += Time.deltaTime;
        }
        else
        {
            if (stuckTimer >= stuckDelaySeconds && gameUI != null)
                gameUI.SetStuckPrompt(false, 0f);
            stuckTimer = 0f;
            holdRestartTimer = 0f;
            return;
        }

        if (stuckTimer < stuckDelaySeconds) return;

        bool holding = Input.GetKey(KeyCode.Space) ||
                       (gameUI != null && gameUI.IsHoldingRestartButton);

        if (holding)
            holdRestartTimer += Time.deltaTime;
        else
            holdRestartTimer = Mathf.MoveTowards(holdRestartTimer, 0f, Time.deltaTime * 2f);

        float progress = holdToRestartDuration > 0.01f
            ? Mathf.Clamp01(holdRestartTimer / holdToRestartDuration)
            : 1f;

        if (gameUI != null)
            gameUI.SetStuckPrompt(true, progress);

        if (holdRestartTimer >= holdToRestartDuration)
        {
            stuckTimer = 0f;
            holdRestartTimer = 0f;
            if (gameUI != null) gameUI.SetStuckPrompt(false, 0f);
            RestartLevel();
        }
    }

    void HandleCarTriggerEnter(Collider2D other)
    {
        if (!raceActive || isPaused) return;

        if (other.CompareTag("Checkpoint"))
        {
            if (passedCheckpoints.Add(other.gameObject))
            {
                int splitIdx = passedCheckpoints.Count - 1;
                if (currentRunSplits != null && splitIdx >= 0 && splitIdx < currentRunSplits.Length)
                {
                    currentRunSplits[splitIdx] = elapsedTime;
                    float targetSplit = GetTargetSplitTime(splitIdx);
                    float delta = elapsedTime - targetSplit;
                    latestPaceDelta = delta;
                    hasPaceDelta = true;

                    if (hud != null) hud.ShowSplitToast(splitIdx + 1, delta);
                    if (gameUI != null) gameUI.ShowSplitToast(splitIdx + 1, delta);
                    splitToastTimer = splitToastDuration;

                    if (raceAudio != null)
                        raceAudio.PlaySplit(delta <= 0f);

                    var gateVisual = other.GetComponent<CheckpointGateVisual>();
                    if (gateVisual != null)
                        gateVisual.Flash(delta <= 0f);
                }
                UpdateStatusUI();
            }
        }
        else if (other.CompareTag("Finish"))
        {
            if (totalCheckpoints > 0 && passedCheckpoints.Count >= totalCheckpoints)
                FinishRace();
        }
    }

    float GetTargetSplitTime(int splitIndex)
    {
        if (bestSplits != null && splitIndex < bestSplits.Length && bestSplits[splitIndex] > 0f)
            return bestSplits[splitIndex];

        if (trackGenerator != null &&
            trackGenerator.CheckpointIdealTimes != null &&
            splitIndex >= 0 &&
            splitIndex < trackGenerator.CheckpointIdealTimes.Length &&
            trackGenerator.CheckpointIdealTimes[splitIndex] > 0f)
        {
            return trackGenerator.CheckpointIdealTimes[splitIndex];
        }

        if (trackGenerator != null && totalCheckpoints > 0)
            return trackGenerator.GoldTime * ((splitIndex + 1f) / (totalCheckpoints + 1f));

        return elapsedTime;
    }

    void FinishRace()
    {
        float previousBest = currentTrackBest;
        bool hadPreviousBest = previousBest < float.MaxValue;
        bool isNewBest = elapsedTime < previousBest;

        if (isNewBest && arcadeJuice != null)
            arcadeJuice.OnNewBestCelebration();

        raceActive = false;
        raceFinished = true;
        Time.timeScale = 1f;

        if (ghostRunner != null)
            ghostRunner.StopRun(isNewBest, elapsedTime, previousBest);

        if (raceAudio != null)
        {
            raceAudio.StopLoopsImmediate();
            raceAudio.PlayFinish(isNewBest);
        }

        if (isNewBest)
        {
            currentTrackBest = elapsedTime;
            if (currentRunSplits != null)
            {
                bestSplits = new float[currentRunSplits.Length];
                System.Array.Copy(currentRunSplits, bestSplits, currentRunSplits.Length);
            }
        }

        StopCarImmediate();

        bool earnedGold = trackGenerator != null && elapsedTime <= trackGenerator.GoldTime;
        bool earnedSilver = trackGenerator != null && elapsedTime <= trackGenerator.SilverTime;
        bool earnedBronze = trackGenerator != null && elapsedTime <= trackGenerator.BronzeTime;
        lastRunEarnedGold = earnedGold;

        int medalTier = earnedGold ? 3 : earnedSilver ? 2 : earnedBronze ? 1 : 0;
        SaveTrackProgress(currentTrackBest, medalTier);

        UpdateTargetUI();

        string vsPbText;
        bool vsPbAhead;
        if (!hadPreviousBest)
        {
            vsPbText = "NEW PB";
            vsPbAhead = true;
        }
        else if (isNewBest)
        {
            vsPbText = $"{(elapsedTime - previousBest):0.000}s";
            vsPbAhead = true;
        }
        else
        {
            vsPbText = $"+{(elapsedTime - previousBest):0.000}s";
            vsPbAhead = false;
        }

        string nextMedalGapText = BuildNextMedalGapText(earnedBronze, earnedSilver, earnedGold);
        string trackLabel = GetFormattedTrackLabel();

        if (hud != null)
        {
            hud.SetPauseButtonVisible(false);
            hud.SetSpeed(0f, GetMaxDisplayKph());
            hud.ShowFinish(
                isNewBest,
                elapsedTime,
                vsPbText,
                vsPbAhead,
                trackLabel,
                earnedBronze,
                earnedSilver,
                earnedGold
            );
        }

        if (gameUI != null)
        {
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(elapsedTime));
            gameUI.ShowFinished(
                isNewBest,
                FormatTime(elapsedTime),
                vsPbText,
                vsPbAhead,
                trackLabel,
                nextMedalGapText,
                Mathf.RoundToInt(driftScore),
                Mathf.RoundToInt(topSpeedKph),
                earnedBronze,
                earnedSilver,
                earnedGold
            );
        }
    }

    string BuildNextMedalGapText(bool earnedBronze, bool earnedSilver, bool earnedGold)
    {
        if (trackGenerator == null) return string.Empty;

        if (earnedGold)
        {
            float margin = trackGenerator.GoldTime - elapsedTime;
            return margin > 0.005f ? $"GOLD MASTERED (-{margin:0.00}s)" : "GOLD MASTERED!";
        }
        if (earnedSilver)
            return $"{(elapsedTime - trackGenerator.GoldTime):0.00}s TO GOLD";
        if (earnedBronze)
            return $"{(elapsedTime - trackGenerator.SilverTime):0.00}s TO SILVER";

        return $"{(elapsedTime - trackGenerator.BronzeTime):0.00}s TO BRONZE";
    }

    void StopCarImmediate()
    {
        if (carController != null)
        {
            carController.autoAccelerate = false;
            carController.enabled = false;
            carController.ClearTrails();
        }

        Rigidbody2D rb = carController != null ? carController.GetComponent<Rigidbody2D>() : null;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    public void TogglePause()
    {
        if (!raceActive || raceFinished) return;
        if (isPaused) ResumeRace();
        else PauseRace();
    }

    public void PauseRace()
    {
        if (!raceActive || raceFinished) return;
        isPaused = true;
        Time.timeScale = 0f;
        if (raceAudio != null)
        {
            raceAudio.PlayUiClick();
            raceAudio.UpdateCarLoops(false, 0f, false);
        }
        if (hud != null)
            hud.ShowPause(true, GetFormattedTrackLabel());
        if (gameUI != null)
            gameUI.ShowPause(true, GetFormattedTrackLabel());
    }

    public void ResumeRace()
    {
        isPaused = false;
        Time.timeScale = 1f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        if (hud != null)
            hud.ShowPause(false, string.Empty);
        if (gameUI != null)
            gameUI.ShowPause(false, string.Empty);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        if (trackGenerator != null)
            trackGenerator.RebuildCurrentLevel();
        StartRace();
    }

    public void NextLevel()
    {
        Time.timeScale = 1f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        bestSplits = null;
        if (ghostRunner != null) ghostRunner.ClearGhost();

        if (trackGenerator != null)
            trackGenerator.GenerateNewLevel(trackGenerator.currentLevel + 1);

        LoadTrackProgress();
        StartRace();
    }

    void UpdateTargetUI()
    {
        if (trackGenerator == null) return;
        if (hud != null)
        {
            if (currentTrackBest < float.MaxValue)
                hud.SetTargetTime("PB", currentTrackBest);
            else
                hud.SetTargetTime("GOLD", trackGenerator.GoldTime);
        }
        if (gameUI != null)
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(elapsedTime));
    }

    void UpdateStatusUI()
    {
        if (trackGenerator == null) return;
        if (hud != null)
            hud.SetLapInfo(trackGenerator.currentLevel + 1, passedCheckpoints.Count, totalCheckpoints);
        if (gameUI != null)
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(elapsedTime));
    }

    string GetTopLeftStatusString() => $"1/1  |  CP {passedCheckpoints.Count}/{totalCheckpoints}";

    float GetTargetLapTime()
    {
        if (currentTrackBest < float.MaxValue) return currentTrackBest;
        return trackGenerator != null ? trackGenerator.GoldTime : 16f;
    }

    string GetBestString()
    {
        if (currentTrackBest < float.MaxValue)
            return $"PB: {FormatTime(currentTrackBest)}";
        float gold = trackGenerator != null ? trackGenerator.GoldTime : 16f;
        return $"GOLD: {FormatTime(gold)}";
    }

    string GetFormattedTrackLabel()
    {
        if (trackGenerator == null) return "LEVEL 1: TRACK";
        return $"LEVEL {trackGenerator.currentLevel + 1}: {trackGenerator.CurrentTrackName}";
    }

    float GetMaxDisplayKph()
    {
        float maxSpeed = carController != null ? carController.maxSpeed : 16f;
        return maxSpeed * unitsToKph;
    }

    static string FormatTime(float seconds) => $"{seconds:0.000}s";
}
