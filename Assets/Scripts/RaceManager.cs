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

    [Header("Portal Distribution (CrazyGames / Poki Compliance)")]
    [Tooltip("When enabled, Compete SHARE copies a self-contained DRIFT:... challenge code with zero external URLs.")]
    public bool shareChallengeCodeOnly = false;

    private const string BestTimeKeyPrefix = "DriftRacer_BestTime_Lv";
    private const string BestMedalKeyPrefix = "DriftRacer_BestMedal_Lv";
    private const string TutorialDoneKey = "DriftRacer_TutorialCompleted";

    private float elapsedTime;
    private float currentTrackBest = float.MaxValue;
    private float splitToastTimer;
    private float latestPaceDelta;
    private bool hasPaceDelta;
    private float stuckTimer;
    private float holdRestartTimer;
    private float driftScore;
    private int driftCombo;
    private float driftComboTimer;
    private float topSpeedKph;
    private bool raceActive;
    private bool isPaused;
    private bool raceFinished;
    private bool hazardWipeoutInProgress;
    private bool lastRunEarnedGold;
    private bool wasBoostingLastFrame;
    private bool hasActiveChallenge;
    private bool isTutorialActive;
    private int tutorialStep;
    private float tutorialSteerAccum;
    private float challengeTargetTime;
    private int totalCheckpoints;
    private int currentLap = 1;
    private int totalLaps = 1;

    public struct RaceFinishSummary
    {
        public float finalTime;
        public bool earnedBronze;
        public bool earnedSilver;
        public bool earnedGold;
        public bool isNewBest;
        public int driftScore;
        public int topSpeedKph;
        public bool isTutorial;
        public bool isCompete;
        public bool isDailyTrack;
    }

    public bool blockShortcuts;
    public event System.Action RaceStarted;
    public event System.Action ReturnedHome;
    public event System.Action<RaceFinishSummary> RaceCompleted;

    public bool IsRaceActive => raceActive;
    public bool IsPaused => isPaused;
    public bool HasActiveChallenge => hasActiveChallenge;
    public bool IsTutorialActive => isTutorialActive;
    public bool IsTutorialCompleted => GameSaveManager.TutorialCompleted;
    public float ChallengeTargetTime => challengeTargetTime;
    public float LastFinishedTime => elapsedTime;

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

        if (carController != null)
            carController.HardCrashOccurred += HandleHardCrash;

        if (arcadeJuice != null)
            arcadeJuice.NiceDriftCompleted += HandleNiceDrift;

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

        if (carController != null)
            carController.HardCrashOccurred -= HandleHardCrash;

        if (arcadeJuice != null)
            arcadeJuice.NiceDriftCompleted -= HandleNiceDrift;

        if (hud != null)
        {
            hud.PauseClicked -= TogglePause;
            hud.ResumeClicked -= ResumeRace;
            hud.RetryClicked -= RestartLevel;
            hud.NextTrackClicked -= NextLevel;
        }

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    void Start()
    {
        // Note: Shared #c=... launch links are checked by DriftRacerGameUIController.Start()
        // because RaceManager starts disabled while on Home. Keep standalone fallback here.
        if (gameUI == null)
        {
            string launchHash = ChallengeCodec.GetLaunchUrlHash();
            if (!string.IsNullOrEmpty(launchHash) && LoadChallengeFromLink(launchHash, out _))
            {
                StartPreviewedCompeteRace();
                return;
            }
            StartRace();
        }
        else if (!hasActiveChallenge)
        {
            StopCarImmediate();
            if (raceAudio != null)
                raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Home);
        }
    }

    string GetProgressKeySuffix()
    {
        if (trackGenerator == null) return "0";
        int laps = Mathf.Max(1, trackGenerator.TargetLaps);
        string suffix;
        if (trackGenerator.IsDailyTrack)
            suffix = $"D{trackGenerator.CurrentTrackSeed}_L{laps}";
        else if (trackGenerator.IsCustomTrack)
            suffix = $"C{trackGenerator.CurrentTrackSeed}_L{laps}_P{trackGenerator.LastCheckpointCount}";
        else
            suffix = laps > 1 ? $"{trackGenerator.currentLevel}_L{laps}" : $"{trackGenerator.currentLevel}";
        return suffix;
    }

    void LoadTrackProgress()
    {
        if (trackGenerator == null)
        {
            currentTrackBest = float.MaxValue;
            bestSplits = null;
            return;
        }

        string suffix = GetProgressKeySuffix();
        currentTrackBest = GameSaveManager.LoadBestTime(suffix);
        bestSplits = GameSaveManager.LoadBestSplits(suffix);

        if (ghostRunner != null && !isTutorialActive)
            ghostRunner.SetBestGhost(GameSaveManager.LoadBestGhost(suffix));
    }

    void SaveTrackProgress(float bestTime, int medalTier, bool saveGhost)
    {
        if (trackGenerator == null) return;

        string suffix = GetProgressKeySuffix();
        GameSaveManager.SaveTrackResult(suffix, bestTime, medalTier, bestSplits);

        if (saveGhost && ghostRunner != null)
            GameSaveManager.SaveBestGhost(suffix, ghostRunner.GetLastFinishedRecordingCopy());
    }

    /// <summary>Stops race, audio, ghost, juice, and car cleanly when on or returning to Home.</summary>
    public void StopForHome()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        raceActive = false;
        isPaused = false;
        raceFinished = false;
        hazardWipeoutInProgress = false;
        lastRunEarnedGold = false;
        isTutorialActive = false;
        tutorialStep = 0;
        tutorialSteerAccum = 0f;
        elapsedTime = 0f;
        if (gameUI != null)
            gameUI.HideTutorialPrompt();
        splitToastTimer = 0f;
        latestPaceDelta = 0f;
        hasPaceDelta = false;
        stuckTimer = 0f;
        holdRestartTimer = 0f;
        driftScore = 0f;
        driftCombo = 0;
        driftComboTimer = 0f;
        topSpeedKph = 0f;
        passedCheckpoints.Clear();

        if (ghostRunner != null)
            ghostRunner.CancelRun();

        if (raceAudio != null)
        {
            raceAudio.StopLoopsImmediate();
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Home);
        }

        if (arcadeJuice != null)
            arcadeJuice.ResetJuice();

        StopCarImmediate();
        enabled = false;
        ReturnedHome?.Invoke();
    }

    /// <summary>Called behind the black wipe when PLAY is clicked from Home.
    /// Automatically guides brand-new players through the Tutorial Level once.</summary>
    public void StartRaceFromHome()
    {
        ClearPreviewCamera(true);
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        if (ghostRunner != null)
            ghostRunner.ClearChallengeGhost();

        if (!IsTutorialCompleted)
        {
            StartTutorial();
            return;
        }

        isTutorialActive = false;
        if (trackGenerator != null)
        {
            int savedLevel = GameSaveManager.CurrentLevel;
            if (trackGenerator.IsCustomTrack || trackGenerator.IsDailyTrack || trackGenerator.IsTutorialTrack || trackGenerator.currentLevel != savedLevel)
                trackGenerator.GenerateNewLevel(savedLevel);
            else
                trackGenerator.RebuildCurrentLevel();
        }

        LoadTrackProgress();
        StartRace();
    }

    /// <summary>Launches directly into today's global Daily Challenge circuit (2x Coin Bounty).</summary>
    public void StartDailyChallenge()
    {
        ClearPreviewCamera(true);
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        isTutorialActive = false;
        bestSplits = null;
        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.ClearChallengeGhost();
        }
        if (trackGenerator != null)
            trackGenerator.GenerateDailyChallengeTrack();

        LoadTrackProgress();
        StartRace();
    }

    /// <summary>Launches directly into any chosen campaign level (used by Level Select).</summary>
    public void StartSpecificLevel(int levelIndex)
    {
        ClearPreviewCamera(true);
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        isTutorialActive = false;
        bestSplits = null;
        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.ClearChallengeGhost();
        }
        if (trackGenerator != null)
            trackGenerator.GenerateNewLevel(Mathf.Max(0, levelIndex));

        LoadTrackProgress();
        StartRace();
    }

    /// <summary>Starts the guided interactive Drift School tutorial level.</summary>
    public void StartTutorial()
    {
        ClearPreviewCamera(true);
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        isTutorialActive = true;
        tutorialStep = 0;
        tutorialSteerAccum = 0f;

        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.ClearChallengeGhost();
        }

        if (trackGenerator != null)
            trackGenerator.GenerateTutorialTrack();

        LoadTrackProgress();
        StartRace();
    }


    /// <summary>Skips the tutorial, marks it complete, and jumps straight to Level 1.</summary>
    public void SkipTutorial()
    {
        GameSaveManager.TutorialCompleted = true;

        isTutorialActive = false;
        tutorialStep = 0;
        if (gameUI != null)
            gameUI.HideTutorialPrompt();

        if (raceAudio != null)
            raceAudio.PlayUiClick();

        if (trackGenerator != null)
            trackGenerator.GenerateNewLevel(GameSaveManager.CurrentLevel);

        LoadTrackProgress();
        StartRace();
    }


    /// <summary>Generates a deterministic Compete circuit and frames the full track for live preview.</summary>
    public void PreviewCustomTrack(int seed, int laps, int checkpoints)
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        raceActive = false;
        raceFinished = false;
        isPaused = false;
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        isTutorialActive = false;
        bestSplits = null;

        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.ClearChallengeGhost();
        }

        StopCarImmediate();

        if (trackGenerator != null)
        {
            trackGenerator.GenerateCustomTrack(seed, laps, checkpoints);
            FramePreviewCamera();
        }
    }

    /// <summary>Starts racing the currently previewed Compete or Challenge track immediately.</summary>
    public void StartPreviewedCompeteRace()
    {
        ClearPreviewCamera(true);
        LoadTrackProgress();
        StartRace();
    }


    /// <summary>Exits Compete preview and restores normal campaign track & car camera.</summary>
    public void ExitCompetePreview()
    {
        ClearPreviewCamera(true);
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        if (ghostRunner != null)
            ghostRunner.ClearChallengeGhost();

        if (trackGenerator != null && (trackGenerator.IsCustomTrack || trackGenerator.IsDailyTrack || trackGenerator.IsTutorialTrack))
            trackGenerator.GenerateNewLevel(trackGenerator.currentLevel);
    }

    /// <summary>Decodes a friend's shared #c=... link, rebuilds the exact track, and loads their ghost.
    /// When frameForPreview is false, snaps camera straight to car for immediate race launch.</summary>
    public bool LoadChallengeFromLink(string urlOrCode, out string summary, bool frameForPreview = true)
    {
        summary = string.Empty;
        if (!ChallengeCodec.TryDecode(urlOrCode, out var data))
            return false;

        StopAllCoroutines();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        raceActive = false;
        raceFinished = false;
        isPaused = false;
        isTutorialActive = false;
        bestSplits = null;

        if (gameUI != null)
            gameUI.HideTutorialPrompt();

        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.SetChallengeGhost(data.ghostSamples);
        }

        hasActiveChallenge = true;
        challengeTargetTime = data.targetTime;

        if (trackGenerator != null)
        {
            if (data.isCustomTrack)
                trackGenerator.GenerateCustomTrack(data.seedOrLevel, data.laps, data.checkpoints);
            else
                trackGenerator.GenerateNewLevel(data.seedOrLevel);

            if (frameForPreview)
                FramePreviewCamera();
            else
                ClearPreviewCamera(true);
        }

        summary = $"BEAT {FormatTime(data.targetTime)} ({data.laps} LAP{(data.laps > 1 ? "S" : "")}, {data.checkpoints} CPs)";
        return true;
    }

    /// <summary>Encodes the current track + just-completed car ghost into a shareable challenge URL.</summary>
    public string BuildShareChallengeUrl()
    {
        if (trackGenerator == null) return ChallengeCodec.DefaultWebBaseUrl;

        var ghostSamples = ghostRunner != null
            ? ghostRunner.GetLastFinishedRecordingCopy()
            : new List<GhostRunner.Sample>();

        var payload = new ChallengeCodec.ChallengeData
        {
            isCustomTrack = trackGenerator.IsCustomTrack,
            seedOrLevel = trackGenerator.IsCustomTrack ? trackGenerator.CurrentTrackSeed : trackGenerator.currentLevel,
            laps = Mathf.Max(1, totalLaps),
            checkpoints = Mathf.Max(1, totalCheckpoints),
            targetTime = elapsedTime,
            ghostSamples = ghostSamples
        };

        return shareChallengeCodeOnly
            ? ChallengeCodec.BuildShareCode(payload)
            : ChallengeCodec.BuildShareUrl(payload);
    }

    void FramePreviewCamera()
    {
        if (trackGenerator == null) return;
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        if (camFollow != null)
            camFollow.SetPreviewBounds(trackGenerator.TrackBounds, 0.28f);
    }

    void ClearPreviewCamera(bool snap)
    {
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        if (camFollow != null)
            camFollow.ClearPreviewMode(snap);
    }

    public void StartRace()
    {
        StopAllCoroutines();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        LoadTrackProgress();

        elapsedTime = 0f;
        splitToastTimer = 0f;
        latestPaceDelta = 0f;
        hasPaceDelta = false;
        stuckTimer = 0f;
        holdRestartTimer = 0f;
        driftScore = 0f;
        driftCombo = 0;
        driftComboTimer = 0f;
        topSpeedKph = 0f;
        raceActive = false;
        isPaused = false;
        raceFinished = false;
        hazardWipeoutInProgress = false;
        lastRunEarnedGold = false;
        wasBoostingLastFrame = false;
        passedCheckpoints.Clear();

        totalLaps = trackGenerator != null ? Mathf.Max(1, trackGenerator.TargetLaps) : 1;
        currentLap = 1;

        if (ghostRunner != null)
        {
            ghostRunner.CancelRun();
            if (trackGenerator != null && trackGenerator.GoldGhostSamples != null)
                ghostRunner.SetGoldPaceGhost(trackGenerator.GoldGhostSamples);
            if (!isTutorialActive)
                ghostRunner.PreviewOnStartGrid(ShouldPreferPbGhost());
        }

        if (raceAudio != null)
        {
            raceAudio.StopLoopsImmediate();
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Countdown);
        }

        if (arcadeJuice != null)
            arcadeJuice.ResetJuice();

        StopCarImmediate();
        if (carController != null)
            carController.autoAccelerate = true;

        totalCheckpoints = trackGenerator != null ? trackGenerator.LastCheckpointCount : 0;
        currentRunSplits = new float[Mathf.Max(0, totalCheckpoints * totalLaps)];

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
            gameUI.HideHazardBanner();
            gameUI.SetSpeedAndBoost(0f, GetMaxDisplayKph(), 0f, false, false);
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(0f));
            if (isTutorialActive)
            {
                tutorialStep = 0;
                tutorialSteerAccum = 0f;
                RefreshTutorialPromptUI();
            }
            else
            {
                gameUI.HideTutorialPrompt();
                if (trackGenerator != null && trackGenerator.CurrentHazardMode != TrackGenerator.TrackHazardMode.GuardRails)
                {
                    var mode = trackGenerator.CurrentHazardMode;
                    string msg;
                    int styleIdx;
                    if (mode == TrackGenerator.TrackHazardMode.LavaAbyss)
                    {
                        msg = "LAVA CIRCUIT · NO GUARD RAILS — DON'T DRIFT OFF!";
                        styleIdx = 0;
                    }
                    else if (mode == TrackGenerator.TrackHazardMode.IceCircuit)
                    {
                        msg = "ICE CIRCUIT · SLIPPERY GLACIER — LONG DRIFTS!";
                        styleIdx = 1;
                    }
                    else if (mode == TrackGenerator.TrackHazardMode.RainStorm)
                    {
                        msg = "RAIN STORM · WATCH OUT FOR WATER PUDDLES!";
                        styleIdx = 1;
                    }
                    else
                    {
                        msg = "CYBER OVERDRIVE · +16% HYPER SPEED — DODGE PURPLE EMP ZONES!";
                        styleIdx = 2;
                    }
                    gameUI.ShowHazardBanner(msg, styleIdx);
                }
            }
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
        if (raceAudio != null)
        {
            raceAudio.PlayGo();
            raceAudio.PlayCrowdCheer(0.55f);
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Racing, 0.25f, false, false, currentLap >= totalLaps && totalLaps > 1);
        }

        if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerCheer(0.85f);

        raceActive = true;
        RaceStarted?.Invoke();
        if (ghostRunner != null && !isTutorialActive)
        {
            // Chase Gold Pace Ghost until the player records a valid full-race PB faster than Gold!
            ghostRunner.BeginRun(ShouldPreferPbGhost());
        }

        if (carController != null)
        {
            carController.autoAccelerate = true;
            carController.enabled = true;
        }

        yield return new WaitForSeconds(goBannerTime);
        if (hud != null) hud.HideStartLights();
        if (gameUI != null)
        {
            gameUI.HideCountdown();
            gameUI.HideHazardBanner();
        }
    }

    void Update()
    {
        // Unlock WebGL Web Audio cleanly on the first keypress, click, or touch
        if (raceAudio != null && (Input.anyKeyDown || Input.touchCount > 0 || Input.GetMouseButtonDown(0)))
            raceAudio.EnsureMusicStarted();

        // Zero-friction instant restart anytime
        if (blockShortcuts) return;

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
        if (carController != null && carController.IsSliding && !carController.IsHydroplaning)
        {
            float zoneMult = carController.InDriftZone ? 1.5f : 1f;
            float comboMult = Mathf.Max(1, driftCombo);
            driftScore += carController.CurrentSidewaysSpeed * Time.deltaTime * 185f * zoneMult * (1f + (comboMult - 1f) * 0.25f);
        }

        if (driftComboTimer > 0f)
        {
            driftComboTimer -= Time.deltaTime;
            if (driftComboTimer <= 0f && driftCombo > 0)
            {
                driftCombo = 0;
                if (gameUI != null) gameUI.SetDriftCombo(0);
            }
        }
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

        if (isTutorialActive)
            UpdateTutorialGuidance(boostFill, isBoosting);

        // Rail-less Hazard Check (Lava Abyss & Neon Void): drifting off the asphalt triggers instant burn/wipeout + restart!
        if (!hazardWipeoutInProgress && trackGenerator != null && !trackGenerator.HasGuardRails && carController != null)
        {
            float distFromCenter = trackGenerator.GetDistanceFromCenterline(carController.transform.position);
            float fallThreshold = trackGenerator.ActiveHalfRoadWidth + 0.62f;
            if (distFromCenter > fallThreshold)
            {
                StartCoroutine(HazardWipeoutAndRestartRoutine());
                return;
            }
        }

        UpdateStuckRecovery();

        if (ghostRunner != null)
        {
            ghostRunner.TickReplay(elapsedTime);
            if (gameUI != null && carController != null && ghostRunner.IsGhostActive)
            {
                Vector3 carPos = carController.transform.position;
                Vector3 ghostPos = ghostRunner.GhostWorldPosition;
                float distMeters = Vector3.Distance(carPos, ghostPos) * 2.2f;
                // Determine ahead/behind by comparing progress along track centerline
                bool ghostAhead = IsGhostAheadOfPlayer(carPos, ghostPos);
                gameUI.UpdateGhostIndicator(true, ghostRunner.ActiveGhostTag, distMeters, ghostAhead, ghostPos, ghostRunner.ActiveGhostColor);
            }
            else if (gameUI != null)
            {
                gameUI.HideGhostIndicators();
            }
        }

        if (isBoosting && !wasBoostingLastFrame && trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerCheer(0.65f);
        wasBoostingLastFrame = isBoosting;

        if (raceAudio != null && carController != null)
        {
            float speedRatio = carController.maxSpeed > 0.01f ? carController.CurrentSpeed / carController.maxSpeed : 0f;
            bool isFinalLap = totalLaps > 1 && currentLap >= totalLaps;
            raceAudio.UpdateCarLoops(true, speedRatio, carController.IsSliding);
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Racing, speedRatio, carController.IsSliding, isBoosting, isFinalLap);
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

    void UpdateTutorialGuidance(float boostFill, bool isBoosting)
    {
        if (tutorialStep == 0)
        {
            float steer = Mathf.Abs(Input.GetAxisRaw("Horizontal"));
            bool touching = Input.touchCount > 0;
            if (steer > 0.1f || touching)
                tutorialSteerAccum += Time.deltaTime;

            if (tutorialSteerAccum >= 0.45f)
            {
                tutorialStep = 1;
                if (raceAudio != null) raceAudio.PlaySplit(true);
                RefreshTutorialPromptUI();
            }
        }
        else if (tutorialStep == 1)
        {
            if (boostFill >= 0.65f || isBoosting)
            {
                tutorialStep = 2;
                if (raceAudio != null) raceAudio.PlaySplit(true);
                RefreshTutorialPromptUI();
            }
        }
    }

    void RefreshTutorialPromptUI()
    {
        if (gameUI == null || !isTutorialActive) return;

        switch (tutorialStep)
        {
            case 0:
                gameUI.ShowTutorialPrompt(
                    "TUTORIAL 1/3 · STEERING",
                    "AUTO-GAS IS ON — HOLD A / D (OR ARROWS / TAP SIDES) TO STEER"
                );
                break;
            case 1:
                gameUI.ShowTutorialPrompt(
                    "TUTORIAL 2/3 · SMOOTH DRIFT",
                    "HOLD A TURN (OR SPACE/SHIFT) IN YELLOW ZONES — SLOW-MO HELPS YOU NAIL THE APEX!"
                );
                break;
            default:
                gameUI.ShowTutorialPrompt(
                    "TUTORIAL 3/3 · TURBO & FINISH",
                    "STRAIGHTEN OUT AT 100% FOR TURBO! CLEAR ALL 3 CHECKPOINTS & FINISH"
                );
                break;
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

    IEnumerator HazardWipeoutAndRestartRoutine()
    {
        hazardWipeoutInProgress = true;
        raceActive = false;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;

        bool isLava = trackGenerator != null && trackGenerator.CurrentHazardMode == TrackGenerator.TrackHazardMode.LavaAbyss;
        Color splashCol = isLava ? new Color(1.0f, 0.35f, 0.04f, 1f) : new Color(1.0f, 0.22f, 0.62f, 1f);

        if (carController != null)
            carController.EmitHazardSplash(splashCol);

        StopCarImmediate();

        if (arcadeJuice != null)
            arcadeJuice.ResetJuice();

        if (ghostRunner != null)
            ghostRunner.CancelRun();

        if (raceAudio != null)
        {
            raceAudio.StopLoopsImmediate();
            raceAudio.PlayWallBump(1.25f);
            raceAudio.PlayCrowdBoo(0.95f);
        }

        if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerBoo(1.25f);

        if (gameUI != null)
        {
            string msg = isLava ? "FELL IN LAVA! RESTARTING..." : "FELL OFF TRACK! RESTARTING...";
            gameUI.ShowHazardBanner(msg, isLava ? 0 : 2);
        }

        yield return new WaitForSecondsRealtime(0.85f);

        hazardWipeoutInProgress = false;
        RestartLevel();
    }

    void HandleNiceDrift()
    {
        if (!raceActive || isPaused) return;

        driftCombo = Mathf.Clamp(driftCombo + 1, 1, 4);
        driftComboTimer = 5.5f;
        int bonus = 250 * driftCombo;
        driftScore += bonus;

        if (gameUI != null)
        {
            gameUI.SetDriftCombo(driftCombo);
            string tag = driftCombo >= 4 ? "DRIFT GOD!" : (driftCombo == 3 ? "SUPER DRIFT!" : (driftCombo == 2 ? "CLEAN DRIFT!" : "NICE DRIFT!"));
            string multSuffix = driftCombo > 1 ? $" ×{driftCombo}" : "";
            gameUI.ShowDriftPopup($"+{bonus} {tag}{multSuffix}");
        }

        if (raceAudio != null)
            raceAudio.PlayCrowdCheer(Mathf.Min(1f, 0.58f + driftCombo * 0.10f));
        if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerCheer(0.85f + driftCombo * 0.22f);
    }

    void HandleHardCrash(float impact)
    {
        if (!raceActive || isPaused) return;

        if (driftCombo >= 2 && gameUI != null)
            gameUI.ShowDriftPopup("COMBO LOST!", isLost: true);
        driftCombo = 0;
        driftComboTimer = 0f;
        if (gameUI != null) gameUI.SetDriftCombo(0);

        if (raceAudio != null)
            raceAudio.PlayCrowdBoo(0.85f);
        if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerBoo(1.0f);
    }

    bool ShouldPreferPbGhost()
    {
        if (ghostRunner == null || trackGenerator == null) return false;
        // Require a valid full-race PB ghost duration so a short/stale ghost never replaces a 2-lap Gold Ghost
        float minValidDur = Mathf.Max(2f, trackGenerator.GoldTime * 0.45f);
        return ghostRunner.HasBestGhost
            && currentTrackBest <= trackGenerator.GoldTime
            && ghostRunner.BestGhostDuration >= minValidDur;
    }

    bool IsGhostAheadOfPlayer(Vector3 carPos, Vector3 ghostPos)
    {
        if (trackGenerator == null || trackGenerator.CenterPoints == null || trackGenerator.CenterPoints.Count < 4)
            return true;

        var pts = trackGenerator.CenterPoints;
        int n = pts.Count;
        int carIdx = FindNearestCenterIndex(pts, carPos);

        // Multi-lap accurate progress comparison (fixes Lap 1 vs Lap 2 wrap-around!)
        if (totalLaps > 1 && ghostRunner != null)
        {
            float playerLapFrac = (float)carIdx / n;
            float playerTotalNorm = ((currentLap - 1) + playerLapFrac) / totalLaps;
            return ghostRunner.ActiveReplayProgressNormalized >= playerTotalNorm;
        }

        int ghostIdx = FindNearestCenterIndex(pts, ghostPos);
        int diff = (ghostIdx - carIdx + n) % n;
        return diff > 0 && diff < n / 2;
    }

    static int FindNearestCenterIndex(List<Vector3> pts, Vector3 pos)
    {
        int best = 0;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < pts.Count; i++)
        {
            float d = (pts[i] - pos).sqrMagnitude;
            if (d < bestSqr) { bestSqr = d; best = i; }
        }
        return best;
    }

    void HandleCarTriggerEnter(Collider2D other)
    {
        if (!raceActive || isPaused) return;

        if (other.CompareTag("Checkpoint"))
        {
            if (passedCheckpoints.Add(other.gameObject))
            {
                int splitIdx = (currentLap - 1) * totalCheckpoints + (passedCheckpoints.Count - 1);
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

                    if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
                        trackGenerator.ActiveCrowd.TriggerCheer(delta <= 0f ? 0.85f : 0.40f);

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
            {
                if (currentLap < totalLaps)
                {
                    currentLap++;
                    passedCheckpoints.Clear();

                    bool isFinalLap = currentLap >= totalLaps;
                    if (gameUI != null)
                    {
                        gameUI.ShowLapBanner(currentLap, totalLaps);
                        splitToastTimer = splitToastDuration * 1.2f;
                    }
                    if (raceAudio != null)
                    {
                        raceAudio.PlayLapComplete(isFinalLap);
                        raceAudio.PlayCrowdCheer(isFinalLap ? 0.90f : 0.65f);
                    }
                    if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
                        trackGenerator.ActiveCrowd.TriggerCheer(isFinalLap ? 1.45f : 1.05f);

                    UpdateStatusUI();
                }
                else
                {
                    FinishRace();
                }
            }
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
        Time.fixedDeltaTime = 0.02f;

        if (ghostRunner != null)
            ghostRunner.StopRun(isNewBest, elapsedTime, previousBest);

        bool beatGoldGhost = trackGenerator != null && elapsedTime <= trackGenerator.GoldTime;
        bool beatRivalGhost = hasActiveChallenge && challengeTargetTime > 0.01f && elapsedTime <= challengeTargetTime;
        bool beatGhost = isNewBest || beatGoldGhost || beatRivalGhost;

        if (raceAudio != null)
        {
            raceAudio.StopLoopsImmediate();
            raceAudio.PlayFinish(beatGhost);
            raceAudio.PlayVictoryCrowdCheer(beatGhost);
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Finished);
        }

        if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
            trackGenerator.ActiveCrowd.TriggerCheer(beatGhost ? 2.2f : 1.5f);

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
        SaveTrackProgress(currentTrackBest, medalTier, isNewBest && !isTutorialActive);

        if (!isTutorialActive && trackGenerator != null && !trackGenerator.IsCustomTrack && !trackGenerator.IsDailyTrack)
            GameSaveManager.HighestUnlockedLevel = trackGenerator.currentLevel + 1;

        UpdateTargetUI();

        string vsPbText;
        bool vsPbAhead;
        if (hasActiveChallenge && challengeTargetTime > 0.01f)
        {
            float diff = elapsedTime - challengeTargetTime;
            vsPbAhead = diff <= 0f;
            vsPbText = vsPbAhead
                ? $"▲ BEAT RIVAL BY {Mathf.Abs(diff):0.000}s!"
                : $"▼ +{diff:0.000}s BEHIND RIVAL ({FormatTime(challengeTargetTime)})";
        }
        else if (!hadPreviousBest)
        {
            vsPbText = "★ FIRST PERSONAL BEST SET!";
            vsPbAhead = true;
        }
        else if (isNewBest)
        {
            vsPbText = $"▲ NEW PERSONAL BEST!  -{Mathf.Abs(elapsedTime - previousBest):0.000}s FASTER";
            vsPbAhead = true;
        }
        else
        {
            vsPbText = $"▼ +{(elapsedTime - previousBest):0.000}s SLOWER THAN PB ({FormatTime(previousBest)})";
            vsPbAhead = false;
        }

        if (isTutorialActive)
        {
            GameSaveManager.TutorialCompleted = true;
            if (gameUI != null)
                gameUI.HideTutorialPrompt();
        }

        string nextMedalGapText = isTutorialActive
            ? "DRIFT SCHOOL COMPLETE · YOU'RE READY TO RACE!"
            : hasActiveChallenge && challengeTargetTime > 0.01f
            ? (elapsedTime <= challengeTargetTime ? "CHALLENGE BEATEN! SHARE YOUR REMATCH!" : $"BEAT {FormatTime(challengeTargetTime)} TO WIN CHALLENGE")
            : BuildNextMedalGapText(earnedBronze, earnedSilver, earnedGold);
        string trackLabel = GetFormattedTrackLabel();
        bool celebrateTitle = isTutorialActive
            || ((hasActiveChallenge && challengeTargetTime > 0.01f) ? (elapsedTime <= challengeTargetTime) : isNewBest);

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
            bool isCompeteRun = hasActiveChallenge || (trackGenerator != null && trackGenerator.IsCustomTrack);
            gameUI.UpdateHUD(GetTopLeftStatusString(), GetBestString(), FormatTime(elapsedTime));
            gameUI.ShowFinished(
                celebrateTitle,
                FormatTime(elapsedTime),
                vsPbText,
                vsPbAhead,
                trackLabel,
                nextMedalGapText,
                Mathf.RoundToInt(driftScore),
                Mathf.RoundToInt(topSpeedKph),
                earnedBronze,
                earnedSilver,
                earnedGold,
                isCompeteRun
            );
        }

        RaceCompleted?.Invoke(new RaceFinishSummary
        {
            finalTime = elapsedTime,
            earnedBronze = earnedBronze,
            earnedSilver = earnedSilver,
            earnedGold = earnedGold,
            isNewBest = isNewBest,
            driftScore = Mathf.RoundToInt(driftScore),
            topSpeedKph = Mathf.RoundToInt(topSpeedKph),
            isTutorial = isTutorialActive,
            isCompete = hasActiveChallenge || (trackGenerator != null && trackGenerator.IsCustomTrack),
            isDailyTrack = trackGenerator != null && trackGenerator.IsDailyTrack
        });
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
            raceAudio.UpdateRaceMusic(RaceAudio.MusicState.Paused);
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
        Time.fixedDeltaTime = 0.02f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        if (hud != null)
            hud.ShowPause(false, string.Empty);
        if (gameUI != null)
            gameUI.ShowPause(false, string.Empty);
    }

    public void RestartLevel()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        if (trackGenerator != null)
            trackGenerator.RebuildCurrentLevel();
        StartRace();
    }

    public void NextLevel()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        if (raceAudio != null) raceAudio.PlayUiClick();
        bestSplits = null;
        hasActiveChallenge = false;
        challengeTargetTime = 0f;
        if (ghostRunner != null)
        {
            ghostRunner.ClearGhost();
            ghostRunner.ClearChallengeGhost();
        }

        if (trackGenerator != null)
        {
            if (isTutorialActive)
            {
                isTutorialActive = false;
                trackGenerator.GenerateNewLevel(GameSaveManager.CurrentLevel);
            }
            else if (trackGenerator.IsDailyTrack)
            {
                trackGenerator.GenerateNewLevel(GameSaveManager.CurrentLevel);
            }
            else if (trackGenerator.IsCustomTrack)
            {
                int nextSeed = UnityEngine.Random.Range(100000, 999999);
                int cps = trackGenerator.CustomCheckpointOverride > 0 ? trackGenerator.CustomCheckpointOverride : 5;
                trackGenerator.GenerateCustomTrack(nextSeed, trackGenerator.TargetLaps, cps);
            }
            else
            {
                trackGenerator.GenerateNewLevel(trackGenerator.currentLevel + 1);
            }
        }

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

    string GetTopLeftStatusString()
    {
        if (isTutorialActive)
            return $"TUTORIAL  |  CP {passedCheckpoints.Count}/{totalCheckpoints}";
        return $"{currentLap}/{totalLaps}  |  CP {passedCheckpoints.Count}/{totalCheckpoints}";
    }

    float GetTargetLapTime()
    {
        if (currentTrackBest < float.MaxValue) return currentTrackBest;
        return trackGenerator != null ? trackGenerator.GoldTime : 16f;
    }

    string GetBestString()
    {
        if (hasActiveChallenge && challengeTargetTime > 0.01f)
            return $"RIVAL: {FormatTime(challengeTargetTime)}";
        if (currentTrackBest < float.MaxValue)
            return $"PB: {FormatTime(currentTrackBest)}";
        float gold = trackGenerator != null ? trackGenerator.GoldTime : 16f;
        return $"GOLD: {FormatTime(gold)}";
    }

    string GetFormattedTrackLabel()
    {
        if (trackGenerator == null) return "LEVEL 1: TRACK";
        if (trackGenerator.IsTutorialTrack)
            return "TUTORIAL: DRIFT SCHOOL";
        string lapSuffix = totalLaps > 1 ? $" · {totalLaps} LAPS" : string.Empty;
        if (trackGenerator.IsDailyTrack)
            return $"{trackGenerator.CurrentTrackName}{lapSuffix}";
        if (trackGenerator.IsCustomTrack)
            return $"CUSTOM: {trackGenerator.CurrentTrackName}{lapSuffix}";
        return $"LEVEL {trackGenerator.currentLevel + 1}: {trackGenerator.CurrentTrackName}{lapSuffix}";
    }

    float GetMaxDisplayKph()
    {
        float maxSpeed = carController != null ? carController.maxSpeed : 16f;
        return maxSpeed * unitsToKph;
    }

    static string FormatTime(float seconds) => $"{seconds:0.000}s";
}
