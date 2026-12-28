using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Connects DriftRacer Portal Edition's Economy, Ads, Survey, Car Selection, and Theme Shop
/// cleanly onto the existing DriftRacer gameplay scene without modifying original DriftRacer.unity.
/// </summary>
public class PortalGameBridge : MonoBehaviour
{
    [Header("Core Scene References")]
    public RaceManager raceManager;
    public TrackGenerator trackGenerator;
    public ArcadeCarController carController;
    public ArcadeJuiceController arcadeJuice;
    public CameraFollow2D cameraFollow;
    public DriftRacerGameUIController baseUI;
    public RaceAudio raceAudio;

    [Header("Portal Systems")]
    public PortalEconomyManager economy;
    public PortalAdManager adManager;
    public PlayerSurveyManager surveyManager;
    public PortalOverlayController portalUI;

    [Header("Web Portal Rules")]
    public bool hideExitButtonOnWebGL = true;

    private bool initialized;

    void Awake()
    {
        if (raceManager == null) raceManager = FindFirstObjectByType<RaceManager>();
        if (trackGenerator == null) trackGenerator = FindFirstObjectByType<TrackGenerator>();
        if (carController == null) carController = FindFirstObjectByType<ArcadeCarController>();
        if (arcadeJuice == null && carController != null) arcadeJuice = carController.GetComponent<ArcadeJuiceController>();
        if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
        if (baseUI == null) baseUI = FindFirstObjectByType<DriftRacerGameUIController>();
        if (raceAudio == null) raceAudio = FindFirstObjectByType<RaceAudio>();

        if (economy == null) economy = GetComponent<PortalEconomyManager>();
        if (adManager == null) adManager = GetComponent<PortalAdManager>();
        if (surveyManager == null) surveyManager = GetComponent<PlayerSurveyManager>();
        if (portalUI == null) portalUI = GetComponent<PortalOverlayController>();
    }

    void OnEnable()
    {
        if (raceManager != null)
        {
            raceManager.RaceStarted += HandleRaceStarted;
            raceManager.RaceCompleted += HandleRaceCompleted;
            raceManager.ReturnedHome += HandleReturnedHome;
        }
        if (portalUI != null)
        {
            portalUI.CarOrThemeChanged += ApplyEquippedCarAndTheme;
            portalUI.ModalOpenStateChanged += HandleModalOpenChanged;
        }
    }

    void OnDisable()
    {
        if (raceManager != null)
        {
            raceManager.RaceStarted -= HandleRaceStarted;
            raceManager.RaceCompleted -= HandleRaceCompleted;
            raceManager.ReturnedHome -= HandleReturnedHome;
        }
        if (portalUI != null)
        {
            portalUI.CarOrThemeChanged -= ApplyEquippedCarAndTheme;
            portalUI.ModalOpenStateChanged -= HandleModalOpenChanged;
        }
    }

    void Start()
    {
        if (portalUI != null)
            portalUI.Initialize(economy, adManager, surveyManager, raceAudio);

        ApplyEquippedCarAndTheme();
        HideDeadWebGLExitButtonIfNeeded();

        // Sync initial bar visibility (hidden if direct #c=... challenge launched immediately)
        bool onHome = raceManager == null || (!raceManager.IsRaceActive && !raceManager.HasActiveChallenge);
        if (portalUI != null)
            portalUI.SetHomeBarVisible(onHome);

        initialized = true;
    }

    void Update()
    {
        if (!initialized || portalUI == null || baseUI == null) return;

        // Automatically keep the Home Portal bar visible ONLY when Home screen is actually showing
        var baseDoc = baseUI.GetComponent<UIDocument>();
        var baseRoot = baseDoc != null ? baseDoc.rootVisualElement : null;
        if (baseRoot != null)
        {
            var homeStage = baseRoot.Q<VisualElement>("design-stage");
            var splash = baseRoot.Q<VisualElement>("splash-overlay");
            bool splashVisible = splash != null && splash.resolvedStyle.display != DisplayStyle.None;
            bool homeVisible = homeStage != null && homeStage.resolvedStyle.display != DisplayStyle.None && !splashVisible;
            portalUI.SetHomeBarVisible(homeVisible);
        }
    }

    void HideDeadWebGLExitButtonIfNeeded()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!hideExitButtonOnWebGL || baseUI == null) return;
        var baseDoc = baseUI.GetComponent<UIDocument>();
        var exitBtn = baseDoc != null && baseDoc.rootVisualElement != null
            ? baseDoc.rootVisualElement.Q<Button>("exit-btn")
            : null;
        if (exitBtn != null)
            exitBtn.style.display = DisplayStyle.None;
#endif
    }

    void HandleModalOpenChanged(bool anyModalOpen)
    {
        if (raceManager != null)
            raceManager.blockShortcuts = anyModalOpen;
    }

    void HandleRaceStarted()
    {
        if (portalUI != null)
        {
            portalUI.SetHomeBarVisible(false);
            portalUI.HideFinishRewardDock();
            portalUI.CloseAllModals();
        }
        if (adManager != null)
            adManager.NotifyGameplayStart();
    }

    void HandleReturnedHome()
    {
        if (portalUI != null)
        {
            portalUI.HideFinishRewardDock();
            portalUI.SetHomeBarVisible(true);
        }
        if (adManager != null)
            adManager.NotifyGameplayStop();
    }

    void HandleRaceCompleted(RaceManager.RaceFinishSummary summary)
    {
        if (adManager != null)
        {
            adManager.NotifyGameplayStop();
            if (summary.earnedGold || summary.isNewBest)
                adManager.NotifyHappyTime();
        }

        if (economy != null && portalUI != null)
        {
            var breakdown = economy.AwardRaceCoins(
                summary.earnedBronze,
                summary.earnedSilver,
                summary.earnedGold,
                summary.isNewBest,
                summary.driftScore,
                summary.isTutorial
            );
            portalUI.ShowFinishRewardDock(breakdown);
        }

        // Auto-prompt quick 5-second feedback survey once after 2 completed races
        if (!summary.isTutorial && surveyManager != null && economy != null && portalUI != null
            && surveyManager.ShouldAutoPrompt(economy.TotalRacesPlayed))
        {
            portalUI.OpenSurveyModal();
            return;
        }

        // Respectful mid-roll ad pacing between races (never on tutorial)
        if (!summary.isTutorial && adManager != null && adManager.ShouldTriggerMidrollAfterRace())
        {
            adManager.ShowMidrollAd();
        }
    }

    public void ApplyEquippedCarAndTheme()
    {
        if (economy == null) return;

        // 1. Apply equipped car livery & real arcade handling stats
        var carSpec = economy.GetSelectedCar();
        if (carController != null)
        {
            carController.maxSpeed = carSpec.maxSpeed;
            carController.acceleration = carSpec.acceleration;
            carController.turnSpeed = carSpec.turnSpeed;
            carController.cornerDriftGrip = carSpec.cornerDriftGrip;
            carController.racingLineColor = carSpec.trailColor;

            var sr = carController.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = carSpec.bodyTint;
        }

        if (arcadeJuice != null)
        {
            arcadeJuice.driftChargeTimeForBoost = carSpec.driftChargeTime;
            arcadeJuice.boostImpulse = carSpec.boostImpulse;
            arcadeJuice.normalTrailColor = carSpec.trailColor;
        }

        // Tint Home screen hero car to match equipped car too!
        if (baseUI != null)
        {
            var baseDoc = baseUI.GetComponent<UIDocument>();
            var homeCar = baseDoc != null && baseDoc.rootVisualElement != null
                ? baseDoc.rootVisualElement.Q<Image>("drift-car")
                : null;
            if (homeCar != null)
                homeCar.tintColor = carSpec.bodyTint;
        }

        // 2. Apply equipped circuit theme to Camera + TrackGenerator
        var theme = economy.GetSelectedTheme();
        if (cameraFollow != null)
        {
            cameraFollow.backgroundColor = theme.backdropColor;
            var cam = cameraFollow.GetComponent<Camera>();
            if (cam != null) cam.backgroundColor = theme.backdropColor;
        }

        if (trackGenerator != null)
        {
            trackGenerator.roadColor = theme.roadColor;
            trackGenerator.curbPrimary = theme.curbPrimary;
            trackGenerator.curbSecondary = theme.curbSecondary;
            trackGenerator.runoffColor = theme.runoffColor;
            trackGenerator.arenaGridColor = theme.gridColor;

            // Live-repaint track if not actively mid-race
            if (raceManager == null || !raceManager.IsRaceActive)
                trackGenerator.RebuildCurrentLevel();
        }
    }
}
