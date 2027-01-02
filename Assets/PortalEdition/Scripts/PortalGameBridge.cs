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

    [Header("Unique Car Sprites (Matches PortalEconomyManager.Cars order)")]
    public Sprite[] carSprites;

    [Header("Web Portal Rules")]
    public bool hideExitButtonOnWebGL = true;

    private bool initialized;
    private bool hidFinishBackdropForModal;
    private bool hidRewardDockForModal;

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
            portalUI.LevelSelected += HandleLevelSelected;
            portalUI.DailyTrackRequested += HandleDailyTrackRequested;
            portalUI.ResetSaveRequested += HandleResetSaveRequested;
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
            portalUI.LevelSelected -= HandleLevelSelected;
            portalUI.DailyTrackRequested -= HandleDailyTrackRequested;
            portalUI.ResetSaveRequested -= HandleResetSaveRequested;
            portalUI.ModalOpenStateChanged -= HandleModalOpenChanged;
        }
    }

    void Start()
    {
        if (portalUI != null)
            portalUI.Initialize(economy, adManager, surveyManager, raceAudio, trackGenerator);

        ApplyEquippedCarAndTheme();
        MarkBaseUIHasPortalOverlay();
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
            bool splashVisible = splash != null && splash.style.display == DisplayStyle.Flex;
            bool homeVisible = homeStage != null && homeStage.style.display != DisplayStyle.None && !splashVisible;
            portalUI.SetHomeBarVisible(homeVisible);
        }
    }

    void MarkBaseUIHasPortalOverlay()
    {
        if (baseUI == null) return;
        var baseDoc = baseUI.GetComponent<UIDocument>();
        var screenRoot = baseDoc != null && baseDoc.rootVisualElement != null
            ? baseDoc.rootVisualElement.Q<VisualElement>("screen-root")
            : null;
        if (screenRoot != null)
            screenRoot.AddToClassList("has-portal-overlay");
    }

    void HideDeadWebGLExitButtonIfNeeded()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!hideExitButtonOnWebGL || baseUI == null) return;
        var baseDoc = baseUI.GetComponent<UIDocument>();
        var rootEl = baseDoc != null ? baseDoc.rootVisualElement : null;
        if (rootEl == null) return;

        var exitBtn = rootEl.Q<Button>("exit-btn");
        if (exitBtn != null)
            exitBtn.style.display = DisplayStyle.None;

        var soundBtn = rootEl.Q<Button>("sound-btn");
        if (soundBtn != null)
            soundBtn.AddToClassList("sound-btn--full");
#endif
    }

    void HandleModalOpenChanged(bool anyModalOpen)
    {
        if (raceManager != null)
            raceManager.blockShortcuts = anyModalOpen;

        // Prevent Survey/Shop/Ad modals from ever stacking awkwardly on top of the FINISHED card or Reward Dock
        if (baseUI != null)
        {
            var baseDoc = baseUI.GetComponent<UIDocument>();
            var finishBackdrop = baseDoc != null && baseDoc.rootVisualElement != null
                ? baseDoc.rootVisualElement.Q<VisualElement>("finish-backdrop")
                : null;
            if (finishBackdrop != null)
            {
                if (anyModalOpen && finishBackdrop.style.display == DisplayStyle.Flex)
                {
                    finishBackdrop.style.visibility = Visibility.Hidden;
                    hidFinishBackdropForModal = true;
                }
                else if (!anyModalOpen && hidFinishBackdropForModal)
                {
                    finishBackdrop.style.visibility = Visibility.Visible;
                    hidFinishBackdropForModal = false;
                }
            }
        }

        if (portalUI != null)
        {
            var portalDoc = portalUI.GetComponent<UIDocument>();
            var dock = portalDoc != null && portalDoc.rootVisualElement != null
                ? portalDoc.rootVisualElement.Q<VisualElement>("finish-reward-dock")
                : null;
            if (dock != null)
            {
                if (anyModalOpen && dock.style.display == DisplayStyle.Flex)
                {
                    dock.style.visibility = Visibility.Hidden;
                    hidRewardDockForModal = true;
                }
                else if (!anyModalOpen && hidRewardDockForModal)
                {
                    dock.style.visibility = Visibility.Visible;
                    hidRewardDockForModal = false;
                }
            }
        }
    }

    void HandleResetSaveRequested()
    {
        GameSaveManager.ResetAllProgress();
        if (economy != null) economy.ReloadStateFromPrefs();
        if (trackGenerator != null) trackGenerator.GenerateNewLevel(0);
        ApplyEquippedCarAndTheme();
        if (baseUI != null) baseUI.ShowHome();
    }

    void HandleDailyTrackRequested()
    {
        if (portalUI != null)
        {
            portalUI.SetHomeBarVisible(false);
            portalUI.HideFinishRewardDock();
            portalUI.CloseAllModals();
        }
        if (baseUI != null)
            baseUI.ShowRaceHUD();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartDailyChallenge();
        }
    }

    void HandleLevelSelected(int levelIndex)
    {
        if (portalUI != null)
        {
            portalUI.SetHomeBarVisible(false);
            portalUI.HideFinishRewardDock();
            portalUI.CloseAllModals();
        }
        if (baseUI != null)
            baseUI.ShowRaceHUD();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartSpecificLevel(levelIndex);
        }
    }

    void HandleRaceStarted()
    {
        hidFinishBackdropForModal = false;
        hidRewardDockForModal = false;
        if (baseUI != null)
        {
            var baseDoc = baseUI.GetComponent<UIDocument>();
            var finishBackdrop = baseDoc != null && baseDoc.rootVisualElement != null
                ? baseDoc.rootVisualElement.Q<VisualElement>("finish-backdrop")
                : null;
            if (finishBackdrop != null) finishBackdrop.style.visibility = Visibility.Visible;
        }
        if (portalUI != null)
        {
            var portalDoc = portalUI.GetComponent<UIDocument>();
            var dock = portalDoc != null && portalDoc.rootVisualElement != null
                ? portalDoc.rootVisualElement.Q<VisualElement>("finish-reward-dock")
                : null;
            if (dock != null) dock.style.visibility = Visibility.Visible;
            portalUI.SetHomeBarVisible(false);
            portalUI.HideFinishRewardDock();
            portalUI.CloseAllModals();
        }
        if (adManager != null)
            adManager.NotifyGameplayStart();
    }

    void HandleReturnedHome()
    {
        hidFinishBackdropForModal = false;
        hidRewardDockForModal = false;
        if (portalUI != null)
        {
            portalUI.HideFinishRewardDock();
            portalUI.SetHomeBarVisible(true);
        }
        if (adManager != null)
            adManager.NotifyGameplayStop();

        // Auto-prompt the quick survey cleanly on Home after 2+ completed races (never covering the FINISHED card!)
        if (surveyManager != null && economy != null && portalUI != null
            && surveyManager.ShouldAutoPrompt(economy.TotalRacesPlayed))
        {
            portalUI.OpenSurveyModal();
        }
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
                summary.isTutorial,
                summary.isDailyTrack
            );
            portalUI.ShowFinishRewardDock(breakdown);
        }

        // Respectful mid-roll ad pacing between races (never on tutorial).
        // When a Sponsored Ad shows on finish, suppress the hidden celebration during the ad
        // and replay the full Finish audio + confetti + crowd cheers cleanly the moment the ad closes!
        if (!summary.isTutorial && adManager != null && adManager.ShouldTriggerMidrollAfterRace())
        {
            bool bigWin = summary.isNewBest || summary.earnedGold;
            if (raceAudio != null) raceAudio.StopSfxImmediate();
            if (baseUI != null) baseUI.SuppressFinishFXForAd();

            adManager.ShowMidrollAd(() =>
            {
                if (raceAudio != null)
                {
                    raceAudio.PlayFinish(bigWin);
                    raceAudio.PlayVictoryCrowdCheer(bigWin);
                }
                if (trackGenerator != null && trackGenerator.ActiveCrowd != null)
                    trackGenerator.ActiveCrowd.TriggerCheer(bigWin ? 2.2f : 1.5f);
                if (baseUI != null)
                    baseUI.ReplayFinishCelebrationFX();
            });
        }
    }

    public void ApplyEquippedCarAndTheme()
    {
        if (economy == null) return;

        // 1. Apply equipped car unique sprite & real arcade handling stats
        var carSpec = economy.GetSelectedCar();
        int carIndex = 0;
        for (int i = 0; i < economy.Cars.Length; i++)
        {
            if (economy.Cars[i].id == carSpec.id) { carIndex = i; break; }
        }
        Sprite uniqueCarSprite = (carSprites != null && carIndex >= 0 && carIndex < carSprites.Length)
            ? carSprites[carIndex]
            : null;

        if (carController != null)
        {
            carController.maxSpeed = carSpec.maxSpeed;
            carController.acceleration = carSpec.acceleration;
            carController.turnSpeed = carSpec.turnSpeed;
            carController.cornerDriftGrip = carSpec.cornerDriftGrip;
            carController.racingLineColor = carSpec.trailColor;

            var sr = carController.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                if (uniqueCarSprite != null)
                {
                    sr.sprite = uniqueCarSprite;
                    sr.color = Color.white;
                }
                else
                {
                    sr.color = carSpec.bodyTint;
                }
            }
        }

        if (raceManager != null && raceManager.ghostRunner != null && raceManager.ghostRunner.ghostVisual != null && uniqueCarSprite != null)
        {
            var gsr = raceManager.ghostRunner.ghostVisual.GetComponentInChildren<SpriteRenderer>(true);
            if (gsr != null) gsr.sprite = uniqueCarSprite;
        }

        if (arcadeJuice != null)
        {
            arcadeJuice.driftChargeTimeForBoost = carSpec.driftChargeTime;
            arcadeJuice.boostImpulse = carSpec.boostImpulse;
            arcadeJuice.normalTrailColor = carSpec.trailColor;
        }

        // Tint Home screen hero car to match equipped car livery
        if (baseUI != null)
        {
            var baseDoc = baseUI.GetComponent<UIDocument>();
            var homeCar = baseDoc != null && baseDoc.rootVisualElement != null
                ? baseDoc.rootVisualElement.Q<Image>("drift-car")
                : null;
            if (homeCar != null)
                homeCar.tintColor = carSpec.bodyTint;
        }

        // 2. Apply equipped circuit theme to Camera, TrackGenerator AND all UI (Base + Portal)!
        var theme = economy.GetSelectedTheme();
        bool isDefaultTheme = theme.id == "midnight";

        if (baseUI != null)
            baseUI.ApplyThemePalette(theme.previewSwatchA, theme.previewSwatchB, theme.backdropColor, isDefaultTheme);
        if (portalUI != null)
            portalUI.ApplyThemePalette(theme.previewSwatchA, theme.previewSwatchB, theme.backdropColor, isDefaultTheme);

        if (cameraFollow != null)
        {
            cameraFollow.backgroundColor = theme.backdropColor;
            var cam = cameraFollow.GetComponent<Camera>();
            if (cam != null) cam.backgroundColor = theme.backdropColor;
        }

        if (trackGenerator != null)
        {
            // Keep campaign biome variety on the default free theme; purchased themes override every track!
            trackGenerator.useLevelBiomePalette = isDefaultTheme;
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
