using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class DriftRacerGameUIController : MonoBehaviour
{
    [Header("Visual Assets")]
    public Texture2D backgroundTexture;
    public Texture2D driftCarTexture;
    public Texture2D soundOnIcon;
    public Texture2D soundMutedIcon;
    public Texture2D exitIcon;
    public Texture2D startLightsHousingTexture;
    public Texture2D speedoArcFrameTexture;
    public Texture2D finishCardFrameTexture;
    public Texture2D medalGoldTexture;
    public Texture2D medalSilverTexture;
    public Texture2D medalBronzeTexture;
    public Texture2D studioSplashLogo;
    public Font titleFont;
    public Font displayItalicFont;

    [Header("Studio Splash Screen")]
    public bool playStudioSplash = true;
    public float splashFadeIn = 0.40f;
    public float splashHold = 1.30f;
    public float splashFadeOut = 0.45f;

    [Header("Play Transition")]
    public bool playLaunchAnimation = true;
    public float carDriveOutDuration = 0.65f;
    [Range(1f, 4f)] public float carAccelPower = 2.0f;
    public float offscreenRightPadding = 120f;
    public float blackWipeInDuration = 0.45f;
    public float blackHoldDuration = 0.25f;
    public float blackWipeOutDuration = 0.35f;

    [Header("Skid Trails & Smoke FX")]
    public bool enableTrailsAndSmoke = true;
    public float rearWheelYSpacing = 28f;
    public float rearWheelXOffset = 22f;
    public float trailThickness = 10f;
    public Color trailColor = new Color(0.08f, 0.08f, 0.09f, 0.55f);
    public float smokeSpawnInterval = 0.03f;
    public float smokeLifetime = 0.4f;
    public float smokeStartSize = 24f;
    public float smokeEndSize = 85f;
    public Color smokeColor = new Color(0.92f, 0.92f, 0.94f, 0.65f);

    [Header("Game Hooks")]
    public RaceManager raceManager;

    public event Action PlayRequested;
    public event Action RetryRequested;
    public event Action NextRequested;
    public event Action HomeRequested;

    private sealed class SmokePuff
    {
        public VisualElement el;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public float age;
        public float lifetime;
        public float startSize;
        public float endSize;
    }

    private sealed class FinishParticle
    {
        public VisualElement el;
        public float x;
        public float y;
        public float vx;
        public float vy;
        public float gravity;
        public float drag;
        public float flutterFreq;
        public float flutterAmp;
        public float phase;
        public float rot;
        public float rotSpeed;
        public float age;
        public float lifetime;
        public float baseOpacity;
    }

    private UIDocument uiDocument;
    private VisualElement root;
    private VisualElement screenRoot;
    private VisualElement designStage;
    private VisualElement competeLayer;
    private VisualElement homeChallengeBanner;
    private VisualElement bgLayer;
    private VisualElement fxLayer;
    private VisualElement hudLayer;
    private VisualElement lampsRoot;
    private readonly VisualElement[] lamps = new VisualElement[3];
    private VisualElement splitToast;
    private VisualElement stuckPrompt;
    private VisualElement stuckHoldFill;
    private VisualElement speedDock;
    private VisualElement speedBarPanel;
    private VisualElement speedBarsContainer;
    private VisualElement driftMeterBox;
    private VisualElement driftMeterFill;
    private readonly List<VisualElement> speedSegments = new List<VisualElement>();
    private VisualElement pauseBackdrop;
    private VisualElement pauseCard;
    private VisualElement finishBackdrop;
    private VisualElement finishCard;
    private VisualElement finishFxLayer;
    private VisualElement finishPbPill;
    private VisualElement shareLinkRow;
    private VisualElement tutorialBanner;
    private VisualElement hazardBanner;
    private VisualElement touchSteerHint;
    private VisualElement speedLinesLayer;
    private VisualElement ghostEdgeArrow;
    private VisualElement splashOverlay;
    private VisualElement blackWipe;
    private VisualElement soundIconEl;
    private VisualElement exitIconEl;

    private Image driftCar;
    private Image finishMedalImage;
    private Image splashLogoImage;

    private Label titleLabel;
    private Label playLabel;
    private Label hazardBannerLabel;
    private Label ghostGapPill;
    private Label ghostArrowIcon;
    private Label ghostArrowLabel;
    private Label driftComboBadge;
    private Label driftPopupLabel;
    private Label tutorialStepLabel;
    private Label tutorialHintLabel;
    private Label homeChallengeLabel;
    private Label competeTrackNameLabel;
    private Label competeTrackMetaLabel;
    private Label competeJoinKickerLabel;
    private Label competeJoinStatusLabel;
    private Label copyLinkLabel;
    private Label shareLabel;
    private Label soundLabel;
    private Label statusLabel;
    private Label paceDeltaLabel;
    private Label speedDeltaLabel;
    private Label bestLabel;
    private Label timerLabel;
    private Label countdownLabel;
    private Label splitTagLabel;
    private Label splitDeltaLabel;
    private Label speedValueLabel;
    private Label driftBadgeLabel;
    private Label pauseTrackLabel;
    private Label finishTitleLabel;
    private Label finishSubtitleLabel;
    private Label finishTimeLabel;
    private Label finishMedalLabel;
    private Label finishPbLabel;
    private Label finishTelemetryLabel;
    private Label nextMedalGapLabel;
    private Label retryLabel;
    private Label nextLabel;

    private TextField competeJoinInput;
    private TextField shareLinkField;
    private IntegerField cpCountInput;

    private Button playButton;
    private Button competeButton;
    private Button homeTutorialButton;
    private Button tutorialSkipButton;
    private Button soundButton;
    private Button exitButton;
    private Button lapOpt1Btn;
    private Button lapOpt2Btn;
    private Button lapOpt3Btn;
    private Button cpDecBtn;
    private Button cpIncBtn;
    private Button competeGenerateBtn;
    private Button competeJoinBtn;
    private Button competeBackBtn;
    private Button competePlayBtn;
    private Button pauseButton;
    private Button resumeButton;
    private Button pauseRetryButton;
    private Button pauseHomeButton;
    private Button retryButton;
    private Button nextButton;
    private Button shareButton;
    private Button copyLinkButton;
    private Button homeButton;
    private Button stuckRestartButton;

    private bool isMuted;
    private bool isTransitioning;
    private bool eventsBound;
    private bool isHoldingRestartButton;
    private int selectedCompeteLaps = 1;
    private int selectedCompeteCheckpoints = 5;
    private int currentCompeteSeed;
    private string latestShareUrl = string.Empty;
    private Coroutine transitionRoutine;
    private Coroutine splashRoutine;
    private bool skipSplashRequested;
    private bool pendingDirectChallengeLaunch;
    private int lastLayoutWidth;
    private int lastLayoutHeight;
    private Rect lastSafeArea;
    private bool isTutorialBannerActive;
    private float touchHintTimer;
    private float driftPopupTimer;
    private float speedLineTargetOpacity;
    private readonly List<VisualElement> speedLineStreaks = new List<VisualElement>();
    private static bool hasShownSplashThisSession;
    private readonly List<SmokePuff> activeSmoke = new List<SmokePuff>();
    private readonly List<FinishParticle> activeFinishParticles = new List<FinishParticle>();
    private float finishSecondWaveTimer = -1f;
    private bool finishSecondWaveBigWin;
    private float finishCardPopTimer;
    private bool lastFinishBigWin;
    private bool lastFinishHasAnyMedal;

    public bool IsHoldingRestartButton => isHoldingRestartButton;

    void OnEnable()
    {
        uiDocument = GetComponent<UIDocument>();
        EnsurePanelSettings();

        root = uiDocument != null ? uiDocument.rootVisualElement : null;
        if (root == null) return;

        EnsureFullScreenVisibility();
        QueryElements();
        ApplyAssets();
        BindEvents();

        isMuted = GameSaveManager.AudioMuted;
        AudioListener.volume = isMuted ? 0f : 1f;
        RefreshSoundUI();
        UpdateResponsiveLayout(force: true);
        ShowHome();
    }

    void Start()
    {
        // Runs after ALL Awake() calls (TrackGenerator, RaceManager, GhostRunner, Car),
        // and always executes even though ShowHome() disables RaceManager.
        string launchHash = ChallengeCodec.GetLaunchUrlHash();
        bool loadedSharedLink = !string.IsNullOrEmpty(launchHash)
            && raceManager != null
            && raceManager.LoadChallengeFromLink(launchHash, out _, frameForPreview: false);

        if (loadedSharedLink)
        {
            pendingDirectChallengeLaunch = true;
            ShowRaceHUD();
        }
        else
        {
            pendingDirectChallengeLaunch = false;
        }

        if (playStudioSplash && !hasShownSplashThisSession && studioSplashLogo != null && splashOverlay != null)
        {
            hasShownSplashThisSession = true;
            splashRoutine = StartCoroutine(PlayStudioSplashRoutine());
        }
        else if (pendingDirectChallengeLaunch)
        {
            LaunchPendingDirectChallenge();
        }
    }

    void OnDisable()
    {
        UnbindEvents();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (splashRoutine != null)
        {
            StopCoroutine(splashRoutine);
            splashRoutine = null;
        }

        ClearFX();
        ClearFinishFX();
        ResetWipe();
        isTransitioning = false;
    }

    void Update()
    {
        if (Screen.width != lastLayoutWidth || Screen.height != lastLayoutHeight || Screen.safeArea != lastSafeArea)
            UpdateResponsiveLayout(force: false);

        if (splashRoutine != null && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)))
            skipSplashRequested = true;

        UpdateFinishCelebrationFX(Time.unscaledDeltaTime);

        // Auto-fade mobile touch steering hint once player steers or after timeout
        if (touchHintTimer > 0f && touchSteerHint != null)
        {
            touchHintTimer -= Time.unscaledDeltaTime;
            bool playerSteered = Input.touchCount > 0 || Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f;
            if (playerSteered) touchHintTimer = Mathf.Min(touchHintTimer, 0.35f);
            if (touchHintTimer <= 0f)
                touchSteerHint.style.display = DisplayStyle.None;
        }

        // Smoothly fade floating drift popup
        if (driftPopupTimer > 0f && driftPopupLabel != null)
        {
            driftPopupTimer -= Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(driftPopupTimer / 1.15f);
            driftPopupLabel.style.opacity = Mathf.Clamp01(u * 2.2f);
            driftPopupLabel.style.translate = new Translate(0f, new Length(-(1f - u) * 26f, LengthUnit.Pixel), 0f);
            if (driftPopupTimer <= 0f)
                driftPopupLabel.style.display = DisplayStyle.None;
        }

        // Smoothly pulse anime radial speed lines at Turbo / Top Speed
        if (speedLinesLayer != null)
        {
            float curr = speedLinesLayer.resolvedStyle.opacity;
            float flicker = speedLineTargetOpacity > 0.05f ? (0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 38f)) : 1f;
            float next = Mathf.Lerp(curr, speedLineTargetOpacity * flicker, Time.unscaledDeltaTime * 10f);
            speedLinesLayer.style.opacity = next < 0.01f ? 0f : next;
        }
    }

    void UpdateResponsiveLayout(bool force)
    {
        Rect safe = Screen.safeArea;
        if (!force && Screen.width == lastLayoutWidth && Screen.height == lastLayoutHeight && safe == lastSafeArea)
            return;

        lastLayoutWidth = Screen.width;
        lastLayoutHeight = Screen.height;
        lastSafeArea = safe;

        float screenW = Mathf.Max(1f, Screen.width);
        float screenH = Mathf.Max(1f, Screen.height);
        float aspect = screenW / screenH;
        bool isPortrait = aspect < 1.10f;
        bool isTallPortrait = isPortrait && aspect < 0.56f;
        bool isCompact = !isPortrait && aspect < 1.55f;
        bool isUltrawide = !isPortrait && aspect > 1.95f;

        Vector2Int refRes = isPortrait ? new Vector2Int(1080, 1920) : new Vector2Int(1920, 1080);
        float matchVal = isPortrait ? 0.0f : (aspect >= 1.77f ? 1.0f : 0.0f);

        if (uiDocument != null && uiDocument.panelSettings != null)
        {
            uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            uiDocument.panelSettings.referenceResolution = refRes;
            uiDocument.panelSettings.match = matchVal;
        }

        if (screenRoot != null)
        {
            screenRoot.EnableInClassList("layout-portrait", isPortrait);
            screenRoot.EnableInClassList("layout-tall-portrait", isTallPortrait);
            screenRoot.EnableInClassList("layout-compact", isCompact);
            screenRoot.EnableInClassList("layout-ultrawide", isUltrawide);
        }

        // Convert physical Screen.safeArea insets into logical panel coordinates (protects against phone notches & home bars)
        float panelScale = matchVal < 0.5f ? (refRes.x / screenW) : (refRes.y / screenH);
        float insetLeft = Mathf.Clamp(safe.xMin * panelScale, 0f, 160f);
        float insetRight = Mathf.Clamp((screenW - safe.xMax) * panelScale, 0f, 160f);
        float insetBottom = Mathf.Clamp(safe.yMin * panelScale, 0f, 140f);
        float insetTop = Mathf.Clamp((screenH - safe.yMax) * panelScale, 0f, 140f);

        if (hudLayer != null)
        {
            hudLayer.style.paddingLeft = new Length(insetLeft, LengthUnit.Pixel);
            hudLayer.style.paddingRight = new Length(insetRight, LengthUnit.Pixel);
            hudLayer.style.paddingTop = new Length(insetTop, LengthUnit.Pixel);
            hudLayer.style.paddingBottom = new Length(insetBottom, LengthUnit.Pixel);
        }

        // On portrait or narrow 4:3 screens hide the 16:9 stretched background plate if portrait so yellow stays crisp
        if (bgLayer != null)
        {
            if (isPortrait)
                bgLayer.style.backgroundImage = StyleKeyword.None;
            else if (backgroundTexture != null)
                bgLayer.style.backgroundImage = new StyleBackground(backgroundTexture);
        }
    }

    void LaunchPendingDirectChallenge()
    {
        pendingDirectChallengeLaunch = false;
        ShowRaceHUD();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartPreviewedCompeteRace();
        }
    }

    void EnsurePanelSettings()
    {
        if (uiDocument == null || uiDocument.panelSettings == null) return;
        uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        uiDocument.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
        uiDocument.panelSettings.match = 0.5f;
    }

    void EnsureFullScreenVisibility()
    {
        // Use Position.Absolute full-stretch so multiple UIDocuments sharing one PanelSettings
        // overlay 100% full-screen instead of splitting the viewport 50/50 vertically!
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = 0;
        root.style.bottom = 0;
        root.style.width = Length.Percent(100);
        root.style.height = Length.Percent(100);
        root.pickingMode = PickingMode.Ignore;

        foreach (var child in root.Children())
        {
            child.style.flexGrow = 1;
            child.style.width = Length.Percent(100);
            child.style.height = Length.Percent(100);
        }
    }

    void QueryElements()
    {
        screenRoot = root.Q<VisualElement>("screen-root");
        designStage = root.Q<VisualElement>("design-stage");
        competeLayer = root.Q<VisualElement>("compete-layer");
        homeChallengeBanner = root.Q<VisualElement>("home-challenge-banner");
        bgLayer = root.Q<VisualElement>("bg-layer");
        fxLayer = root.Q<VisualElement>("fx-layer");
        hudLayer = root.Q<VisualElement>("hud-layer");
        lampsRoot = root.Q<VisualElement>("lamps-root");
        lamps[0] = root.Q<VisualElement>("lamp-0");
        lamps[1] = root.Q<VisualElement>("lamp-1");
        lamps[2] = root.Q<VisualElement>("lamp-2");
        splitToast = root.Q<VisualElement>("split-toast");
        stuckPrompt = root.Q<VisualElement>("stuck-prompt");
        stuckHoldFill = root.Q<VisualElement>("stuck-hold-fill");
        speedDock = root.Q<VisualElement>("speed-dock");
        speedBarPanel = root.Q<VisualElement>("speed-bar-panel");
        speedBarsContainer = root.Q<VisualElement>("speed-bars");
        driftMeterBox = root.Q<VisualElement>("drift-meter-box");
        driftMeterFill = root.Q<VisualElement>("drift-meter-fill");
        pauseBackdrop = root.Q<VisualElement>("pause-backdrop");
        pauseCard = root.Q<VisualElement>("pause-card");
        finishBackdrop = root.Q<VisualElement>("finish-backdrop");
        finishCard = root.Q<VisualElement>("finish-card");
        finishFxLayer = root.Q<VisualElement>("finish-fx-layer");
        finishPbPill = root.Q<VisualElement>("finish-pb-pill");
        shareLinkRow = root.Q<VisualElement>("share-link-row");
        tutorialBanner = root.Q<VisualElement>("tutorial-banner");
        hazardBanner = root.Q<VisualElement>("hazard-banner");
        touchSteerHint = root.Q<VisualElement>("touch-steer-hint");
        speedLinesLayer = root.Q<VisualElement>("speed-lines-layer");
        ghostEdgeArrow = root.Q<VisualElement>("ghost-edge-arrow");
        splashOverlay = root.Q<VisualElement>("splash-overlay");
        blackWipe = root.Q<VisualElement>("black-wipe");

        BuildSpeedometerArcSegments();
        BuildRadialSpeedLines();

        driftCar = root.Q<Image>("drift-car");
        finishMedalImage = root.Q<Image>("finish-medal-image");
        splashLogoImage = root.Q<Image>("splash-logo-image");
        soundIconEl = root.Q<VisualElement>("sound-icon");
        exitIconEl = root.Q<VisualElement>("exit-icon");

        titleLabel = root.Q<Label>("title-label");
        playLabel = root.Q<Label>("play-label");
        hazardBannerLabel = root.Q<Label>("hazard-banner-label");
        ghostGapPill = root.Q<Label>("ghost-gap-pill");
        ghostArrowIcon = root.Q<Label>("ghost-arrow-icon");
        ghostArrowLabel = root.Q<Label>("ghost-arrow-label");
        driftComboBadge = root.Q<Label>("drift-combo-badge");
        driftPopupLabel = root.Q<Label>("drift-popup-label");
        tutorialStepLabel = root.Q<Label>("tutorial-step-label");
        tutorialHintLabel = root.Q<Label>("tutorial-hint-label");
        homeChallengeLabel = root.Q<Label>("home-challenge-label");
        competeTrackNameLabel = root.Q<Label>("compete-track-name");
        competeTrackMetaLabel = root.Q<Label>("compete-track-meta");
        competeJoinKickerLabel = root.Q<Label>("compete-join-kicker");
        competeJoinStatusLabel = root.Q<Label>("compete-join-status");
        copyLinkLabel = root.Q<Label>("copy-link-label");
        shareLabel = root.Q<Label>("share-label");
        soundLabel = root.Q<Label>("sound-label");
        statusLabel = root.Q<Label>("status-label");
        paceDeltaLabel = root.Q<Label>("pace-delta-label");
        speedDeltaLabel = root.Q<Label>("speed-delta-label");
        bestLabel = root.Q<Label>("best-label");
        timerLabel = root.Q<Label>("timer-label");
        countdownLabel = root.Q<Label>("countdown-label");
        splitTagLabel = root.Q<Label>("split-tag-label");
        splitDeltaLabel = root.Q<Label>("split-delta-label");
        speedValueLabel = root.Q<Label>("speed-value-label");
        driftBadgeLabel = root.Q<Label>("drift-badge-label");
        pauseTrackLabel = root.Q<Label>("pause-track-label");
        finishTitleLabel = root.Q<Label>("finish-title-label");
        finishSubtitleLabel = root.Q<Label>("finish-subtitle-label");
        finishTimeLabel = root.Q<Label>("finish-time-label");
        finishMedalLabel = root.Q<Label>("finish-medal-label");
        finishPbLabel = root.Q<Label>("finish-pb-label");
        finishTelemetryLabel = root.Q<Label>("finish-telemetry-label");
        nextMedalGapLabel = root.Q<Label>("next-medal-gap-label");
        retryLabel = root.Q<Label>("retry-label");
        nextLabel = root.Q<Label>("next-label");

        competeJoinInput = root.Q<TextField>("compete-join-input");
        shareLinkField = root.Q<TextField>("share-link-field");
        cpCountInput = root.Q<IntegerField>("cp-count-input");

        playButton = root.Q<Button>("play-btn");
        competeButton = root.Q<Button>("compete-btn");
        homeTutorialButton = root.Q<Button>("home-tutorial-btn");
        tutorialSkipButton = root.Q<Button>("tutorial-skip-btn");
        soundButton = root.Q<Button>("sound-btn");
        exitButton = root.Q<Button>("exit-btn");
        lapOpt1Btn = root.Q<Button>("lap-opt-1");
        lapOpt2Btn = root.Q<Button>("lap-opt-2");
        lapOpt3Btn = root.Q<Button>("lap-opt-3");
        cpDecBtn = root.Q<Button>("cp-dec-btn");
        cpIncBtn = root.Q<Button>("cp-inc-btn");
        competeGenerateBtn = root.Q<Button>("compete-generate-btn");
        competeJoinBtn = root.Q<Button>("compete-join-btn");
        competeBackBtn = root.Q<Button>("compete-back-btn");
        competePlayBtn = root.Q<Button>("compete-play-btn");
        pauseButton = root.Q<Button>("pause-btn");
        resumeButton = root.Q<Button>("resume-btn");
        pauseRetryButton = root.Q<Button>("pause-retry-btn");
        pauseHomeButton = root.Q<Button>("pause-home-btn");
        retryButton = root.Q<Button>("retry-btn");
        nextButton = root.Q<Button>("next-btn");
        shareButton = root.Q<Button>("share-btn");
        copyLinkButton = root.Q<Button>("copy-link-btn");
        homeButton = root.Q<Button>("home-btn");
        stuckRestartButton = root.Q<Button>("stuck-restart-btn");

        if (screenRoot != null)
        {
            screenRoot.style.flexGrow = 1;
            screenRoot.style.width = Length.Percent(100);
            screenRoot.style.height = Length.Percent(100);
        }
    }

    void ApplyAssets()
    {
        if (bgLayer != null && backgroundTexture != null)
            bgLayer.style.backgroundImage = new StyleBackground(backgroundTexture);

        if (driftCar != null && driftCarTexture != null)
        {
            driftCar.image = driftCarTexture;
            driftCar.scaleMode = ScaleMode.ScaleToFit;
        }

        if (exitIconEl != null)
        {
            if (exitIcon != null)
            {
                exitIconEl.style.backgroundImage = new StyleBackground(exitIcon);
                exitIconEl.style.display = DisplayStyle.Flex;
            }
            else
            {
                exitIconEl.style.display = DisplayStyle.None;
            }
        }

        if (lampsRoot != null && startLightsHousingTexture != null)
            lampsRoot.style.backgroundImage = new StyleBackground(startLightsHousingTexture);

        if (speedBarPanel != null && speedoArcFrameTexture != null)
            speedBarPanel.style.backgroundImage = new StyleBackground(speedoArcFrameTexture);

        if (finishCardFrameTexture != null)
        {
            var frameBg = new StyleBackground(finishCardFrameTexture);
            if (finishCard != null) finishCard.style.backgroundImage = frameBg;
            if (pauseCard != null) pauseCard.style.backgroundImage = frameBg;
        }

        if (finishMedalImage != null)
            finishMedalImage.scaleMode = ScaleMode.ScaleToFit;

        if (splashLogoImage != null && studioSplashLogo != null)
        {
            splashLogoImage.image = studioSplashLogo;
            splashLogoImage.scaleMode = ScaleMode.ScaleToFit;
        }

        if (titleFont != null)
        {
            var fontDef = FontDefinition.FromFont(titleFont);
            root.style.unityFontDefinition = fontDef;
            root.style.unityFont = titleFont;
        }

        if (displayItalicFont != null)
        {
            var italicDef = FontDefinition.FromFont(displayItalicFont);
            if (titleLabel != null) titleLabel.style.unityFontDefinition = italicDef;
            if (finishTitleLabel != null) finishTitleLabel.style.unityFontDefinition = italicDef;
            if (countdownLabel != null) countdownLabel.style.unityFontDefinition = italicDef;
        }
    }

    void BindEvents()
    {
        if (eventsBound) return;
        if (playButton != null) playButton.clicked += OnPlayClicked;
        if (competeButton != null) competeButton.clicked += OnCompeteClicked;
        if (homeTutorialButton != null) homeTutorialButton.clicked += OnHomeTutorialClicked;
        if (tutorialSkipButton != null) tutorialSkipButton.clicked += OnTutorialSkipClicked;
        if (splashOverlay != null) splashOverlay.RegisterCallback<PointerDownEvent>(OnSplashPointerDown);
        if (soundButton != null) soundButton.clicked += OnSoundClicked;
        if (exitButton != null) exitButton.clicked += OnExitClicked;
        if (lapOpt1Btn != null) lapOpt1Btn.clicked += OnLapOpt1;
        if (lapOpt2Btn != null) lapOpt2Btn.clicked += OnLapOpt2;
        if (lapOpt3Btn != null) lapOpt3Btn.clicked += OnLapOpt3;
        if (cpDecBtn != null) cpDecBtn.clicked += OnCpDecClicked;
        if (cpIncBtn != null) cpIncBtn.clicked += OnCpIncClicked;
        if (cpCountInput != null) cpCountInput.RegisterValueChangedCallback(OnCpInputChanged);
        if (competeGenerateBtn != null) competeGenerateBtn.clicked += OnCompeteGenerateClicked;
        if (competeJoinBtn != null) competeJoinBtn.clicked += OnCompeteJoinClicked;
        if (competeBackBtn != null) competeBackBtn.clicked += OnCompeteBackClicked;
        if (competePlayBtn != null) competePlayBtn.clicked += OnCompetePlayClicked;
        if (pauseButton != null) pauseButton.clicked += OnPauseClicked;
        if (resumeButton != null) resumeButton.clicked += OnResumeClicked;
        if (pauseRetryButton != null) pauseRetryButton.clicked += OnRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked += OnHomeClicked;
        if (retryButton != null) retryButton.clicked += OnRetryClicked;
        if (nextButton != null) nextButton.clicked += OnNextClicked;
        if (shareButton != null) shareButton.clicked += OnShareClicked;
        if (copyLinkButton != null) copyLinkButton.clicked += OnCopyLinkClicked;
        if (homeButton != null) homeButton.clicked += OnHomeClicked;
        if (stuckRestartButton != null)
        {
            stuckRestartButton.RegisterCallback<PointerDownEvent>(OnStuckPointerDown, TrickleDown.TrickleDown);
            stuckRestartButton.RegisterCallback<PointerUpEvent>(OnStuckPointerUp, TrickleDown.TrickleDown);
            stuckRestartButton.RegisterCallback<PointerLeaveEvent>(OnStuckPointerLeave);
        }
        eventsBound = true;
    }

    void UnbindEvents()
    {
        if (!eventsBound) return;
        if (playButton != null) playButton.clicked -= OnPlayClicked;
        if (competeButton != null) competeButton.clicked -= OnCompeteClicked;
        if (homeTutorialButton != null) homeTutorialButton.clicked -= OnHomeTutorialClicked;
        if (tutorialSkipButton != null) tutorialSkipButton.clicked -= OnTutorialSkipClicked;
        if (splashOverlay != null) splashOverlay.UnregisterCallback<PointerDownEvent>(OnSplashPointerDown);
        if (soundButton != null) soundButton.clicked -= OnSoundClicked;
        if (exitButton != null) exitButton.clicked -= OnExitClicked;
        if (lapOpt1Btn != null) lapOpt1Btn.clicked -= OnLapOpt1;
        if (lapOpt2Btn != null) lapOpt2Btn.clicked -= OnLapOpt2;
        if (lapOpt3Btn != null) lapOpt3Btn.clicked -= OnLapOpt3;
        if (cpDecBtn != null) cpDecBtn.clicked -= OnCpDecClicked;
        if (cpIncBtn != null) cpIncBtn.clicked -= OnCpIncClicked;
        if (cpCountInput != null) cpCountInput.UnregisterValueChangedCallback(OnCpInputChanged);
        if (competeGenerateBtn != null) competeGenerateBtn.clicked -= OnCompeteGenerateClicked;
        if (competeJoinBtn != null) competeJoinBtn.clicked -= OnCompeteJoinClicked;
        if (competeBackBtn != null) competeBackBtn.clicked -= OnCompeteBackClicked;
        if (competePlayBtn != null) competePlayBtn.clicked -= OnCompetePlayClicked;
        if (pauseButton != null) pauseButton.clicked -= OnPauseClicked;
        if (resumeButton != null) resumeButton.clicked -= OnResumeClicked;
        if (pauseRetryButton != null) pauseRetryButton.clicked -= OnRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked -= OnHomeClicked;
        if (retryButton != null) retryButton.clicked -= OnRetryClicked;
        if (nextButton != null) nextButton.clicked -= OnNextClicked;
        if (shareButton != null) shareButton.clicked -= OnShareClicked;
        if (copyLinkButton != null) copyLinkButton.clicked -= OnCopyLinkClicked;
        if (homeButton != null) homeButton.clicked -= OnHomeClicked;
        if (stuckRestartButton != null)
        {
            stuckRestartButton.UnregisterCallback<PointerDownEvent>(OnStuckPointerDown, TrickleDown.TrickleDown);
            stuckRestartButton.UnregisterCallback<PointerUpEvent>(OnStuckPointerUp, TrickleDown.TrickleDown);
            stuckRestartButton.UnregisterCallback<PointerLeaveEvent>(OnStuckPointerLeave);
        }
        isHoldingRestartButton = false;
        eventsBound = false;
    }

    void OnStuckPointerDown(PointerDownEvent evt) => isHoldingRestartButton = true;
    void OnStuckPointerUp(PointerUpEvent evt) => isHoldingRestartButton = false;
    void OnStuckPointerLeave(PointerLeaveEvent evt) => isHoldingRestartButton = false;

    // --- Screen State API ---
    public void ShowHome()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }
        isTransitioning = false;

        ClearFX();
        ClearFinishFX();
        ResetWipe();
        SetHomeButtonsEnabled(true);

        if (designStage != null) designStage.style.display = DisplayStyle.Flex;
        if (competeLayer != null) competeLayer.style.display = DisplayStyle.None;
        if (hudLayer != null) hudLayer.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
        if (shareLinkRow != null) shareLinkRow.style.display = DisplayStyle.None;

        if (lampsRoot != null) lampsRoot.style.display = DisplayStyle.None;
        HideCountdown();
        HideSplitToast();
        HideTutorialPrompt();
        HideHazardBanner();
        HideTouchSteerHint();
        HideGhostIndicators();
        SetDriftCombo(0);
        SetSpeedLinesIntensity(0f);
        SetStuckPrompt(false, 0f);
        SetDeltasVisible(false);
        SetSpeedBarVisible(false);
        SetSpeedAndBoost(0f, 1f, 0f, false, false);
        SetPauseButtonVisible(false);

        if (driftCar != null)
        {
            driftCar.pickingMode = PickingMode.Position;
            driftCar.style.translate = new Translate(
                new Length(0f, LengthUnit.Pixel),
                new Length(0f, LengthUnit.Pixel),
                0f);
            driftCar.style.visibility = Visibility.Visible;
        }

        if (raceManager != null)
        {
            raceManager.ExitCompetePreview();
            raceManager.StopForHome();
        }

        RefreshPlayButtonProgressLabel();
    }

    void RefreshPlayButtonProgressLabel()
    {
        if (playLabel == null) return;
        int savedLevel = GameSaveManager.CurrentLevel;
        playLabel.text = (savedLevel > 0 && GameSaveManager.TutorialCompleted)
            ? $"PLAY · LV {savedLevel + 1}"
            : "PLAY";
    }

    public void SetHomeChallengeBanner(bool visible, string text)
    {
        if (homeChallengeBanner != null)
            homeChallengeBanner.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (homeChallengeLabel != null && !string.IsNullOrEmpty(text))
            homeChallengeLabel.text = text;
    }

    public void ShowCompeteSetup()
    {
        if (designStage != null) designStage.style.display = DisplayStyle.None;
        if (hudLayer != null) hudLayer.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
        if (competeLayer != null) competeLayer.style.display = DisplayStyle.Flex;

        if (competeJoinKickerLabel != null)
        {
            bool codeOnly = raceManager != null && raceManager.shareChallengeCodeOnly;
            competeJoinKickerLabel.text = codeOnly
                ? "OR PASTE A FRIEND'S CHALLENGE CODE (DRIFT:...)"
                : "OR PASTE A FRIEND'S CHALLENGE LINK";
        }
        if (competeJoinStatusLabel != null)
        {
            competeJoinStatusLabel.text = string.Empty;
            competeJoinStatusLabel.EnableInClassList("compete-join-status-err", false);
        }
        if (competeJoinInput != null)
            competeJoinInput.value = string.Empty;

        RefreshCompeteOptionButtons();
        if (currentCompeteSeed == 0)
            currentCompeteSeed = UnityEngine.Random.Range(100000, 999999);
        RegenerateCompetePreview();
    }

    /// <summary>Opens Compete directly when launched from a shared #c=... friend challenge link.</summary>
    public void ShowCompeteChallengeLoaded(string summary)
    {
        if (designStage != null) designStage.style.display = DisplayStyle.None;
        if (hudLayer != null) hudLayer.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
        if (competeLayer != null) competeLayer.style.display = DisplayStyle.Flex;

        if (raceManager != null && raceManager.trackGenerator != null)
        {
            selectedCompeteLaps = raceManager.trackGenerator.TargetLaps;
            selectedCompeteCheckpoints = raceManager.trackGenerator.LastCheckpointCount;
            RefreshCompeteOptionButtons();
            UpdateCompetePreviewLabels();
        }

        if (competeJoinStatusLabel != null)
        {
            competeJoinStatusLabel.text = $"CHALLENGE LOADED! {summary} — HIT PLAY";
            competeJoinStatusLabel.EnableInClassList("compete-join-status-err", false);
        }
    }

    public void ShowRaceHUD()
    {
        if (designStage != null) designStage.style.display = DisplayStyle.None;
        if (competeLayer != null) competeLayer.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
        ClearFinishFX();
        if (hudLayer != null) hudLayer.style.display = DisplayStyle.Flex;
    }

    public void SetCountdown(string text, int litLamps, Color activeLampColor)
    {
        ShowRaceHUD();

        if (lampsRoot != null) lampsRoot.style.display = DisplayStyle.Flex;
        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] != null)
            {
                lamps[i].style.backgroundColor = i < litLamps
                    ? activeLampColor
                    : new Color(0.17f, 0.20f, 0.26f, 1f);
            }
        }

        if (countdownLabel != null)
        {
            countdownLabel.text = text;
            countdownLabel.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        SetDeltasVisible(false);
        HideSplitToast();
        SetStuckPrompt(false, 0f);
    }

    public void HideCountdown()
    {
        if (countdownLabel != null) countdownLabel.style.display = DisplayStyle.None;
        // Keep the top gantry housing visible during the race with dimmed lenses (matching reference HUD)
        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] != null)
                lamps[i].style.backgroundColor = new Color(0.14f, 0.17f, 0.23f, 0.92f);
        }
    }

    public void SetRaceActiveHUD(bool active)
    {
        if (!active)
        {
            if (lampsRoot != null) lampsRoot.style.display = DisplayStyle.None;
            if (countdownLabel != null) countdownLabel.style.display = DisplayStyle.None;
            HideSplitToast();
            HideTouchSteerHint();
            HideGhostIndicators();
            SetDriftCombo(0);
            SetSpeedLinesIntensity(0f);
            SetStuckPrompt(false, 0f);
            SetSpeedAndBoost(0f, 1f, 0f, false, false);
        }
        else if (Input.touchSupported || Application.isMobilePlatform || Screen.width < Screen.height)
        {
            ShowTouchSteerHint(4.0f);
        }

        SetDeltasVisible(active);
        SetSpeedBarVisible(active);
        SetPauseButtonVisible(active);
    }

    public void UpdateHUD(string status, string best, string timer, float? paceDelta = null, float? speedDelta = null)
    {
        if (statusLabel != null) statusLabel.text = status;
        if (bestLabel != null) bestLabel.text = best;
        if (timerLabel != null) timerLabel.text = timer;

        if (paceDelta.HasValue && paceDeltaLabel != null)
        {
            float d = paceDelta.Value;
            bool ahead = d <= 0f;
            paceDeltaLabel.text = ahead ? $"{d:0.000}s" : $"+{d:0.000}s";
            paceDeltaLabel.EnableInClassList("delta-ahead", ahead);
            paceDeltaLabel.EnableInClassList("delta-behind", !ahead);
        }

        if (speedDelta.HasValue && speedDeltaLabel != null)
        {
            float s = speedDelta.Value;
            bool fast = s >= 0f;
            speedDeltaLabel.text = fast ? $"+{s:0} KPH" : $"{s:0} KPH";
            speedDeltaLabel.EnableInClassList("delta-speed-fast", fast);
            speedDeltaLabel.EnableInClassList("delta-speed-slow", !fast);
        }
    }

    void BuildSpeedometerArcSegments()
    {
        speedSegments.Clear();
        if (speedBarsContainer == null) return;
        speedBarsContainer.Clear();

        // Exact circle geometry matching SpeedoArcFrame.png (760x180, cx=380, cy=890, R=800, halfDeg=21.5)
        const int segCount = 28;
        const float cx = 380f;
        const float cy = 890f;
        const float radius = 800f;
        const float halfDeg = 20.6f;

        for (int i = 0; i < segCount; i++)
        {
            float frac = (i + 0.5f) / segCount;
            float deg = -halfDeg + frac * (halfDeg * 2f);
            float rad = (-90f + deg) * Mathf.Deg2Rad;
            float px = cx + Mathf.Cos(rad) * radius;
            float py = cy + Mathf.Sin(rad) * radius;

            var seg = new VisualElement { pickingMode = PickingMode.Ignore };
            seg.AddToClassList("speed-arc-seg");
            seg.style.left = new Length(px - 8f, LengthUnit.Pixel);
            seg.style.top = new Length(py - 11f, LengthUnit.Pixel);
            seg.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));
            speedBarsContainer.Add(seg);
            speedSegments.Add(seg);
        }
    }

    public void SetSpeedAndBoost(float kph, float maxKph, float boostNormalized, bool isSliding, bool isBoosting)
    {
        if (speedValueLabel != null)
        {
            speedValueLabel.text = Mathf.RoundToInt(Mathf.Max(0f, kph)).ToString();
            speedValueLabel.EnableInClassList("speed-value-turbo", isBoosting);
        }

        float clampedBoost = Mathf.Clamp01(boostNormalized);
        bool isReady = !isBoosting && clampedBoost >= 0.99f;
        bool isCharging = !isBoosting && !isReady && (isSliding || clampedBoost > 0.02f);

        if (driftBadgeLabel != null)
            driftBadgeLabel.text = isBoosting ? "TURBO!" : (isReady ? "READY!" : "DRIFT");

        if (driftMeterBox != null)
        {
            driftMeterBox.EnableInClassList("drift-meter-box--turbo", isBoosting);
            driftMeterBox.EnableInClassList("drift-meter-box--ready", isReady);
            driftMeterBox.EnableInClassList("drift-meter-box--charging", isCharging);
        }

        if (driftMeterFill != null)
        {
            driftMeterFill.style.width = Length.Percent(clampedBoost * 100f);
            driftMeterFill.EnableInClassList("drift-meter-fill--turbo", isBoosting);
            driftMeterFill.EnableInClassList("drift-meter-fill--ready", isReady);
        }

        int total = speedSegments.Count;
        if (total == 0) return;

        float ratio = maxKph > 0.01f ? Mathf.Clamp01(kph / maxKph) : 0f;
        int litCount = Mathf.RoundToInt(ratio * total);

        // Drive anime radial speed lines at Turbo or > 92% top speed
        float lineTarget = isBoosting ? 0.56f : (ratio > 0.92f ? Mathf.InverseLerp(0.92f, 1.0f, ratio) * 0.28f : 0f);
        SetSpeedLinesIntensity(lineTarget);

        // Highlight the top 3 lit segments yellow (or cyan during TURBO) just like the reference arc
        int yellowStart = Mathf.Max(0, litCount - 3);
        for (int i = 0; i < total; i++)
        {
            var seg = speedSegments[i];
            bool lit = i < litCount;
            bool peak = lit && isBoosting;
            bool high = lit && !peak && (i >= yellowStart && litCount >= 6);
            seg.EnableInClassList("speed-seg-active", lit && !high && !peak);
            seg.EnableInClassList("speed-seg-high", high);
            seg.EnableInClassList("speed-seg-peak", peak);
        }
    }

    public void ShowSplitToast(int splitNumber, float deltaSeconds)
    {
        if (splitToast == null) return;
        splitToast.style.display = DisplayStyle.Flex;

        if (splitTagLabel != null)
            splitTagLabel.text = $"SPLIT {splitNumber}";

        if (splitDeltaLabel != null)
        {
            bool ahead = deltaSeconds <= 0f;
            splitDeltaLabel.text = ahead ? $"{deltaSeconds:0.000}s" : $"+{deltaSeconds:0.000}s";
            splitDeltaLabel.EnableInClassList("split-ahead", ahead);
            splitDeltaLabel.EnableInClassList("split-behind", !ahead);
        }
    }

    public void ShowLapBanner(int currentLap, int totalLaps)
    {
        if (splitToast == null) return;
        splitToast.style.display = DisplayStyle.Flex;

        bool isFinalLap = currentLap >= totalLaps;
        if (splitTagLabel != null)
            splitTagLabel.text = isFinalLap ? "LAST LAP" : "NEXT LAP";

        if (splitDeltaLabel != null)
        {
            splitDeltaLabel.text = isFinalLap ? "FINAL LAP!" : $"LAP {currentLap} / {totalLaps}";
            splitDeltaLabel.EnableInClassList("split-ahead", true);
            splitDeltaLabel.EnableInClassList("split-behind", false);
        }
    }

    public void HideSplitToast()
    {
        if (splitToast != null) splitToast.style.display = DisplayStyle.None;
    }

    public void ShowTutorialPrompt(string stepTitle, string hintText)
    {
        isTutorialBannerActive = true;
        if (tutorialBanner != null) tutorialBanner.style.display = DisplayStyle.Flex;
        if (tutorialStepLabel != null) tutorialStepLabel.text = stepTitle;
        if (tutorialHintLabel != null) tutorialHintLabel.text = hintText;
        SetDeltasVisible(false);
    }

    public void HideTutorialPrompt()
    {
        isTutorialBannerActive = false;
        if (tutorialBanner != null) tutorialBanner.style.display = DisplayStyle.None;
    }

    /// <summary>Shows a bold top banner for Lava / Ice / Void hazard warnings or Lava wipeout restart.</summary>
    /// <param name="styleIndex">0 = Lava orange, 1 = Ice cyan, 2 = Neon Void magenta</param>
    public void ShowHazardBanner(string message, int styleIndex)
    {
        if (hazardBanner == null || hazardBannerLabel == null) return;
        hazardBannerLabel.text = message;
        hazardBanner.EnableInClassList("hazard-banner--ice", styleIndex == 1);
        hazardBanner.EnableInClassList("hazard-banner--void", styleIndex == 2);
        hazardBanner.style.display = DisplayStyle.Flex;
    }

    public void HideHazardBanner()
    {
        if (hazardBanner != null) hazardBanner.style.display = DisplayStyle.None;
    }

    public void ShowTouchSteerHint(float durationSeconds = 4.0f)
    {
        if (touchSteerHint == null) return;
        touchSteerHint.style.display = DisplayStyle.Flex;
        touchHintTimer = durationSeconds;
    }

    public void HideTouchSteerHint()
    {
        touchHintTimer = 0f;
        if (touchSteerHint != null) touchSteerHint.style.display = DisplayStyle.None;
    }

    void BuildRadialSpeedLines()
    {
        speedLineStreaks.Clear();
        if (speedLinesLayer == null) return;
        speedLinesLayer.Clear();

        const int count = 18;
        for (int i = 0; i < count; i++)
        {
            float angleDeg = (i / (float)count) * 360f + (i % 2 == 0 ? 4f : -4f);
            float rad = angleDeg * Mathf.Deg2Rad;
            // Place around screen perimeter (radius 44%..48% from center) pointing radially outward
            float px = 50f + Mathf.Cos(rad) * 46f;
            float py = 50f + Mathf.Sin(rad) * 45f;
            float len = (i % 3 == 0) ? 165f : 115f;

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("speed-line-streak");
            if (i % 2 == 0) line.AddToClassList("speed-line-streak--cyan");
            line.style.width = new Length(len, LengthUnit.Pixel);
            line.style.left = Length.Percent(px);
            line.style.top = Length.Percent(py);
            line.style.marginLeft = new Length(-len * 0.5f, LengthUnit.Pixel);
            line.style.rotate = new Rotate(new Angle(angleDeg, AngleUnit.Degree));
            speedLinesLayer.Add(line);
            speedLineStreaks.Add(line);
        }
    }

    public void SetSpeedLinesIntensity(float intensity)
    {
        speedLineTargetOpacity = Mathf.Clamp01(intensity);
    }

    public void SetDriftCombo(int combo)
    {
        if (driftComboBadge == null) return;
        if (combo <= 1)
        {
            driftComboBadge.style.display = DisplayStyle.None;
            return;
        }
        driftComboBadge.text = $"DRIFT COMBO ×{combo}";
        driftComboBadge.EnableInClassList("drift-combo-badge--max", combo >= 4);
        driftComboBadge.style.display = DisplayStyle.Flex;
    }

    public void ShowDriftPopup(string message, bool isLost = false)
    {
        if (driftPopupLabel == null) return;
        driftPopupLabel.text = message;
        driftPopupLabel.EnableInClassList("drift-popup-label--lost", isLost);
        driftPopupLabel.style.opacity = 1f;
        driftPopupLabel.style.translate = new Translate(0f, 0f, 0f);
        driftPopupLabel.style.display = DisplayStyle.Flex;
        driftPopupTimer = 1.15f;
    }

    public void HideGhostIndicators()
    {
        if (ghostGapPill != null) ghostGapPill.style.display = DisplayStyle.None;
        if (ghostEdgeArrow != null) ghostEdgeArrow.style.display = DisplayStyle.None;
    }

    public void UpdateGhostIndicator(bool visible, string ghostTag, float meters, bool ghostAhead, Vector3 ghostWorldPos, Color ghostColor)
    {
        if (!visible)
        {
            HideGhostIndicators();
            return;
        }

        int m = Mathf.RoundToInt(Mathf.Max(0f, meters));
        if (ghostGapPill != null)
        {
            ghostGapPill.text = ghostAhead ? $"{ghostTag} · {m}m AHEAD" : $"{ghostTag} · {m}m BEHIND";
            ghostGapPill.EnableInClassList("ghost-gap-pill--behind", !ghostAhead);
            ghostGapPill.style.display = DisplayStyle.Flex;
        }

        if (ghostEdgeArrow == null || Camera.main == null) return;

        Vector3 vp = Camera.main.WorldToViewportPoint(ghostWorldPos);
        bool offScreen = vp.z < 0f || vp.x < 0.04f || vp.x > 0.96f || vp.y < 0.06f || vp.y > 0.94f;
        if (!offScreen)
        {
            ghostEdgeArrow.style.display = DisplayStyle.None;
            return;
        }

        // Clamp arrow cleanly to inner viewport border (UI Toolkit Y is inverted relative to Unity Viewport Y)
        Vector2 dirFromCenter = new Vector2(vp.x - 0.5f, (1f - vp.y) - 0.5f);
        if (vp.z < 0f) dirFromCenter = -dirFromCenter;
        if (dirFromCenter.sqrMagnitude < 0.0001f) dirFromCenter = Vector2.up;
        dirFromCenter.Normalize();

        float edgeX = Mathf.Clamp(50f + dirFromCenter.x * 43f, 7f, 93f);
        float edgeY = Mathf.Clamp(50f + dirFromCenter.y * 41f, 10f, 88f);
        float angleDeg = Mathf.Atan2(dirFromCenter.y, dirFromCenter.x) * Mathf.Rad2Deg + 90f;

        ghostEdgeArrow.style.left = Length.Percent(edgeX);
        ghostEdgeArrow.style.top = Length.Percent(edgeY);
        ghostEdgeArrow.style.display = DisplayStyle.Flex;

        Color solidCol = new Color(ghostColor.r, ghostColor.g, ghostColor.b, 1f);
        if (ghostArrowIcon != null)
        {
            ghostArrowIcon.style.color = solidCol;
            ghostArrowIcon.style.rotate = new Rotate(new Angle(angleDeg, AngleUnit.Degree));
        }
        if (ghostArrowLabel != null)
        {
            ghostArrowLabel.text = $"{ghostTag} {m}m";
            SetBorderColor(ghostArrowLabel, solidCol);
        }
    }

    /// <summary>Applies the equipped Portal Theme palette across Home, HUD, Compete, and Finish UI.</summary>
    public void ApplyThemePalette(Color accentPrimary, Color accentSecondary, Color surfaceBg, bool isDefaultTheme)
    {
        if (root == null) return;

        Color primary = isDefaultTheme ? new Color(0.961f, 0.769f, 0f, 1f) : accentPrimary;
        Color secondary = isDefaultTheme ? new Color(0f, 0.898f, 1f, 1f) : accentSecondary;
        Color pillBg = isDefaultTheme
            ? new Color(0.067f, 0.086f, 0.125f, 0.90f)
            : new Color(surfaceBg.r * 0.85f, surfaceBg.g * 0.85f, surfaceBg.b * 0.85f, 0.92f);

        // Home accents
        if (playLabel != null) playLabel.style.color = primary;
        if (playButton != null) SetBorderColor(playButton, isDefaultTheme ? new Color(1f, 1f, 1f, 0.14f) : primary);
        if (competeButton != null) SetBorderColor(competeButton, secondary);
        var competeLbl = root.Q<Label>("compete-label");
        if (competeLbl != null) competeLbl.style.color = secondary;
        if (homeTutorialButton != null) SetBorderColor(homeTutorialButton, primary);
        var tutLbl = homeTutorialButton != null ? homeTutorialButton.Q<Label>() : null;
        if (tutLbl != null) tutLbl.style.color = primary;
        if (bgLayer != null)
            bgLayer.style.unityBackgroundImageTintColor = isDefaultTheme ? Color.white : Color.Lerp(Color.white, primary, 0.24f);

        // HUD pills, timer target & pause button
        foreach (var pill in root.Query<VisualElement>(className: "hud-pill").ToList())
        {
            pill.style.backgroundColor = pillBg;
            SetBorderColor(pill, new Color(primary.r, primary.g, primary.b, 0.50f));
        }
        if (bestLabel != null) bestLabel.style.color = primary;
        if (pauseButton != null)
        {
            pauseButton.style.color = primary;
            pauseButton.style.backgroundColor = pillBg;
            SetBorderColor(pauseButton, new Color(primary.r, primary.g, primary.b, 0.55f));
        }

        // Compete & Finish cards
        var competeCard = root.Q<VisualElement>("compete-card");
        if (competeCard != null)
        {
            competeCard.style.backgroundColor = new Color(pillBg.r, pillBg.g, pillBg.b, 0.95f);
            SetBorderColor(competeCard, primary);
        }
        if (nextButton != null) nextButton.style.backgroundColor = primary;
        if (finishTitleLabel != null) finishTitleLabel.style.color = primary;
        if (countdownLabel != null) countdownLabel.style.color = primary;
    }

    static void SetBorderColor(VisualElement el, Color col)
    {
        if (el == null) return;
        el.style.borderTopColor = col;
        el.style.borderRightColor = col;
        el.style.borderBottomColor = col;
        el.style.borderLeftColor = col;
    }

    public void SetStuckPrompt(bool visible, float holdProgress)
    {
        if (stuckPrompt != null)
            stuckPrompt.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        if (!visible)
            isHoldingRestartButton = false;

        if (stuckHoldFill != null)
            stuckHoldFill.style.width = Length.Percent(Mathf.Clamp01(holdProgress) * 100f);
    }

    public void ShowPause(bool visible, string trackLabel)
    {
        if (pauseBackdrop == null) return;
        pauseBackdrop.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (pauseTrackLabel != null && !string.IsNullOrEmpty(trackLabel))
            pauseTrackLabel.text = trackLabel.ToUpper();
    }

    public void ShowFinished(
        bool isNewBest,
        string finalTime,
        string vsPbText,
        bool vsPbAhead,
        string trackLabel,
        string nextMedalGapText,
        int driftScore,
        int topSpeedKph,
        bool earnedBronze,
        bool earnedSilver,
        bool earnedGold,
        bool isCustomTrack = false)
    {
        SetRaceActiveHUD(false);
        ShowPause(false, string.Empty);

        // Reset Share drawer on fresh finish
        latestShareUrl = string.Empty;
        if (shareLinkRow != null) shareLinkRow.style.display = DisplayStyle.None;
        if (copyLinkButton != null) copyLinkButton.EnableInClassList("copy-link-btn--copied", false);
        if (copyLinkLabel != null) copyLinkLabel.text = "COPY";

        bool isTutorialFinish = raceManager != null && raceManager.IsTutorialActive;
        bool isChallengeWin = raceManager != null && raceManager.HasActiveChallenge && isNewBest;
        if (finishTitleLabel != null)
        {
            finishTitleLabel.text = isTutorialFinish ? "TUTORIAL DONE!" : (isChallengeWin ? "CHALLENGE WON!" : (isNewBest ? "NEW BEST" : "FINISHED"));
            finishTitleLabel.EnableInClassList("finish-title-best", isNewBest || isTutorialFinish);
        }

        if (finishSubtitleLabel != null)
            finishSubtitleLabel.text = $"RACE COMPLETE · {trackLabel.ToUpper()}";

        if (finishTimeLabel != null)
            finishTimeLabel.text = finalTime;

        Texture2D medalTex = earnedGold ? medalGoldTexture : earnedSilver ? medalSilverTexture : earnedBronze ? medalBronzeTexture : null;
        if (finishMedalImage != null)
        {
            finishMedalImage.image = medalTex;
            finishMedalImage.style.display = medalTex != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        if (finishMedalLabel != null)
        {
            finishMedalLabel.text = earnedGold ? "GOLD MEDAL" : earnedSilver ? "SILVER MEDAL" : earnedBronze ? "BRONZE MEDAL" : "NO MEDAL";
            finishMedalLabel.EnableInClassList("finish-medal-silver", !earnedGold && earnedSilver);
            finishMedalLabel.EnableInClassList("finish-medal-bronze", !earnedGold && !earnedSilver && earnedBronze);
            finishMedalLabel.EnableInClassList("finish-medal-none", !earnedGold && !earnedSilver && !earnedBronze);
        }

        if (finishPbLabel != null)
        {
            finishPbLabel.text = vsPbText;
            finishPbLabel.EnableInClassList("finish-pb-behind", !vsPbAhead);
        }
        if (finishPbPill != null)
            finishPbPill.EnableInClassList("finish-pb-pill--behind", !vsPbAhead);

        if (finishTelemetryLabel != null)
            finishTelemetryLabel.text = $"DRIFT SCORE: {driftScore:N0} · TOP SPEED: {topSpeedKph} KPH";

        if (nextMedalGapLabel != null)
        {
            nextMedalGapLabel.text = nextMedalGapText;
            nextMedalGapLabel.EnableInClassList("next-medal-gap-gold", earnedGold || isChallengeWin);
        }

        if (retryLabel != null) retryLabel.text = "RETRY";
        if (nextLabel != null) nextLabel.text = isTutorialFinish ? "START LV 1" : (isCustomTrack ? "NEW TRACK" : "NEXT");
        if (shareLabel != null)
            shareLabel.text = (raceManager != null && raceManager.shareChallengeCodeOnly) ? "SHARE CODE" : "SHARE";
        if (shareButton != null)
            shareButton.style.display = isCustomTrack ? DisplayStyle.Flex : DisplayStyle.None;

        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.Flex;

        // Launch celebratory confetti cannons, gold sparks & entrance pop on Finish!
        bool bigWin = isNewBest || earnedGold || isChallengeWin || isTutorialFinish;
        bool hasAnyMedal = earnedGold || earnedSilver || earnedBronze;
        lastFinishBigWin = bigWin;
        lastFinishHasAnyMedal = hasAnyMedal;
        TriggerFinishCelebrationFX(bigWin, hasAnyMedal);
    }

    /// <summary>Clears any unseen Finish particles while a Sponsored Ad covers the Finish panel.</summary>
    public void SuppressFinishFXForAd()
    {
        ClearFinishFX();
    }

    /// <summary>Replays the full Finish panel confetti & card pop celebration right after a Sponsored Ad closes.</summary>
    public void ReplayFinishCelebrationFX()
    {
        if (finishBackdrop != null && finishBackdrop.style.display == DisplayStyle.Flex)
            TriggerFinishCelebrationFX(lastFinishBigWin, lastFinishHasAnyMedal);
    }

    public void HideFinished()
    {
        ClearFinishFX();
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
    }

    void SetDeltasVisible(bool visible)
    {
        bool show = visible && !isTutorialBannerActive;
        DisplayStyle ds = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (paceDeltaLabel != null) paceDeltaLabel.style.display = ds;
        if (speedDeltaLabel != null) speedDeltaLabel.style.display = ds;
    }

    void SetSpeedBarVisible(bool visible)
    {
        if (speedDock != null) speedDock.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void SetPauseButtonVisible(bool visible)
    {
        if (pauseButton != null) pauseButton.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // --- Button Handlers (single-trigger routing, no duplicates) ---
    void OnPlayClicked()
    {
        if (isTransitioning) return;
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        if (transitionRoutine != null) StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(PlayAndStartRaceRoutine());
    }

    IEnumerator PlayAndStartRaceRoutine()
    {
        isTransitioning = true;
        SetHomeButtonsEnabled(false);
        ClearFX();

        if (playLaunchAnimation && driftCar != null && fxLayer != null && root != null)
        {
            driftCar.pickingMode = PickingMode.Ignore;
            float startLeft = driftCar.worldBound.xMin;
            float screenRight = root.worldBound.xMax;
            float travelX = Mathf.Max(0f, (screenRight - startLeft) + offscreenRightPadding);

            Vector2 centerLocal = fxLayer.WorldToLocal(driftCar.worldBound.center);

            // Compute exact ScaleToFit car image size so skid marks align pixel-accurately with top & bottom rear tires!
            float boxW = driftCar.worldBound.width;
            float boxH = driftCar.worldBound.height;
            float fittedW = boxW;
            float fittedH = boxH;
            if (driftCarTexture != null && driftCarTexture.height > 0 && boxH > 1f)
            {
                float imgAspect = driftCarTexture.width / (float)driftCarTexture.height;
                float boxAspect = boxW / boxH;
                if (boxAspect > imgAspect)
                    fittedW = boxH * imgAspect;
                else
                    fittedH = boxW / imgAspect;
            }

            float originX = centerLocal.x - fittedW * 0.25f;
            float wheelHalfGap = fittedH * 0.34f;
            float upperY = centerLocal.y - wheelHalfGap;
            float lowerY = centerLocal.y + wheelHalfGap;
            float dynamicThickness = Mathf.Clamp(fittedH * 0.085f, 8f, 22f);

            VisualElement trailTop = enableTrailsAndSmoke ? CreateSkidBar(originX, upperY, dynamicThickness) : null;
            VisualElement trailBot = enableTrailsAndSmoke ? CreateSkidBar(originX, lowerY, dynamicThickness) : null;

            float smokeTimer = 0f;
            float elapsed = 0f;
            while (elapsed < carDriveOutDuration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, carDriveOutDuration));
                float offsetX = Mathf.Pow(t, carAccelPower) * travelX;

                driftCar.style.translate = new Translate(
                    new Length(offsetX, LengthUnit.Pixel),
                    new Length(0f, LengthUnit.Pixel),
                    0f);

                if (enableTrailsAndSmoke)
                {
                    if (trailTop != null) trailTop.style.width = new Length(offsetX, LengthUnit.Pixel);
                    if (trailBot != null) trailBot.style.width = new Length(offsetX, LengthUnit.Pixel);

                    smokeTimer += dt;
                    if (smokeTimer >= smokeSpawnInterval)
                    {
                        smokeTimer = 0f;
                        SpawnSmokePuff(originX + offsetX, upperY);
                        SpawnSmokePuff(originX + offsetX, lowerY);
                    }
                    UpdateSmoke(dt);
                }
                yield return null;
            }
            driftCar.style.visibility = Visibility.Hidden;
        }

        if (blackWipe != null)
        {
            blackWipe.style.display = DisplayStyle.Flex;
            blackWipe.style.left = Length.Percent(0f);
            blackWipe.style.width = Length.Percent(0f);

            float elapsed = 0f;
            while (elapsed < blackWipeInDuration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.05f, blackWipeInDuration)));
                blackWipe.style.width = Length.Percent(eased * 100f);
                UpdateSmoke(dt);
                yield return null;
            }
            blackWipe.style.width = Length.Percent(100f);
        }
        ClearFX();

        if (designStage != null) designStage.style.display = DisplayStyle.None;
        ShowRaceHUD();

        PlayRequested?.Invoke();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartRaceFromHome();
        }

        if (blackHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(blackHoldDuration);

        if (blackWipe != null)
        {
            float elapsed = 0f;
            while (elapsed < blackWipeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.05f, blackWipeOutDuration)));
                blackWipe.style.left = Length.Percent(eased * 100f);
                blackWipe.style.width = Length.Percent((1f - eased) * 100f);
                yield return null;
            }
            ResetWipe();
        }

        isTransitioning = false;
        transitionRoutine = null;
    }

    void OnSplashPointerDown(PointerDownEvent evt) => skipSplashRequested = true;

    IEnumerator PlayStudioSplashRoutine()
    {
        skipSplashRequested = false;
        splashOverlay.style.display = DisplayStyle.Flex;
        splashOverlay.style.opacity = 1f;
        if (splashLogoImage != null)
        {
            splashLogoImage.style.opacity = 0f;
            splashLogoImage.style.scale = new Scale(new Vector2(0.92f, 0.92f));
        }

        float t = 0f;
        while (t < splashFadeIn && !skipSplashRequested)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, splashFadeIn));
            float eased = Mathf.SmoothStep(0f, 1f, u);
            if (splashLogoImage != null)
            {
                splashLogoImage.style.opacity = eased;
                float sc = Mathf.Lerp(0.92f, 1.00f, eased);
                splashLogoImage.style.scale = new Scale(new Vector2(sc, sc));
            }
            yield return null;
        }

        t = 0f;
        while (t < splashHold && !skipSplashRequested)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, splashHold));
            if (splashLogoImage != null)
            {
                splashLogoImage.style.opacity = 1f;
                float sc = Mathf.Lerp(1.00f, 1.04f, u);
                splashLogoImage.style.scale = new Scale(new Vector2(sc, sc));
            }
            yield return null;
        }

        t = 0f;
        float outDur = skipSplashRequested ? 0.16f : splashFadeOut;
        while (t < outDur)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, outDur));
            splashOverlay.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, u);
            yield return null;
        }

        splashOverlay.style.display = DisplayStyle.None;
        splashOverlay.style.opacity = 1f;
        splashRoutine = null;

        if (pendingDirectChallengeLaunch)
            LaunchPendingDirectChallenge();
    }

    void OnHomeTutorialClicked()
    {
        if (isTransitioning) return;
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        ShowRaceHUD();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartTutorial();
        }
    }

    void OnTutorialSkipClicked()
    {
        if (raceManager != null)
            raceManager.SkipTutorial();
    }

    void OnCompeteClicked()
    {
        if (isTransitioning) return;
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        ShowCompeteSetup();
    }

    void OnLapOpt1() => SetCompeteLaps(1);
    void OnLapOpt2() => SetCompeteLaps(2);
    void OnLapOpt3() => SetCompeteLaps(3);

    void SetCompeteLaps(int laps)
    {
        selectedCompeteLaps = laps;
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();
        RefreshCompeteOptionButtons();
        RegenerateCompetePreview();
    }

    void OnCpDecClicked() => SetCompeteCheckpoints(selectedCompeteCheckpoints - 1);
    void OnCpIncClicked() => SetCompeteCheckpoints(selectedCompeteCheckpoints + 1);

    void OnCpInputChanged(ChangeEvent<int> evt)
    {
        int clamped = Mathf.Clamp(evt.newValue, 1, 20);
        if (clamped != evt.newValue && cpCountInput != null)
            cpCountInput.SetValueWithoutNotify(clamped);
        if (clamped == selectedCompeteCheckpoints) return;

        selectedCompeteCheckpoints = clamped;
        RegenerateCompetePreview();
    }

    void SetCompeteCheckpoints(int checkpoints)
    {
        selectedCompeteCheckpoints = Mathf.Clamp(checkpoints, 1, 20);
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();
        RefreshCompeteOptionButtons();
        RegenerateCompetePreview();
    }

    void RefreshCompeteOptionButtons()
    {
        if (lapOpt1Btn != null) lapOpt1Btn.EnableInClassList("choice-btn--active", selectedCompeteLaps == 1);
        if (lapOpt2Btn != null) lapOpt2Btn.EnableInClassList("choice-btn--active", selectedCompeteLaps == 2);
        if (lapOpt3Btn != null) lapOpt3Btn.EnableInClassList("choice-btn--active", selectedCompeteLaps == 3);

        if (cpCountInput != null) cpCountInput.SetValueWithoutNotify(selectedCompeteCheckpoints);
    }

    void OnCompeteGenerateClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        currentCompeteSeed = UnityEngine.Random.Range(100000, 999999);
        if (competeJoinStatusLabel != null)
            competeJoinStatusLabel.text = string.Empty;
        RegenerateCompetePreview();
    }

    void RegenerateCompetePreview()
    {
        if (raceManager == null) return;
        raceManager.PreviewCustomTrack(currentCompeteSeed, selectedCompeteLaps, selectedCompeteCheckpoints);
        UpdateCompetePreviewLabels();
    }

    void UpdateCompetePreviewLabels()
    {
        var tg = raceManager != null ? raceManager.trackGenerator : null;
        if (tg == null) return;

        if (competeTrackNameLabel != null)
            competeTrackNameLabel.text = tg.CurrentTrackName.ToUpper();

        if (competeTrackMetaLabel != null)
        {
            string lapWord = tg.TargetLaps > 1 ? "LAPS" : "LAP";
            competeTrackMetaLabel.text = $"{tg.TargetLaps} {lapWord} · {tg.LastCheckpointCount} CHECKPOINTS · GOLD {tg.GoldTime:0.00}s";
        }
    }

    void OnCompeteJoinClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        string input = competeJoinInput != null ? competeJoinInput.value : string.Empty;
        if (raceManager != null && raceManager.LoadChallengeFromLink(input, out string summary))
        {
            if (raceManager.trackGenerator != null)
            {
                selectedCompeteLaps = raceManager.trackGenerator.TargetLaps;
                selectedCompeteCheckpoints = raceManager.trackGenerator.LastCheckpointCount;
                RefreshCompeteOptionButtons();
                UpdateCompetePreviewLabels();
            }
            if (competeJoinStatusLabel != null)
            {
                competeJoinStatusLabel.text = $"LOADED! {summary} — HIT PLAY";
                competeJoinStatusLabel.EnableInClassList("compete-join-status-err", false);
            }
        }
        else if (competeJoinStatusLabel != null)
        {
            competeJoinStatusLabel.text = "INVALID CHALLENGE LINK OR CODE";
            competeJoinStatusLabel.EnableInClassList("compete-join-status-err", true);
        }
    }

    void OnCompeteBackClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();
        ShowHome();
    }

    void OnCompetePlayClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        ShowRaceHUD();
        if (raceManager != null)
        {
            raceManager.enabled = true;
            raceManager.StartPreviewedCompeteRace();
        }
    }

    void OnShareClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        if (raceManager == null) return;
        latestShareUrl = raceManager.BuildShareChallengeUrl();

        if (shareLinkField != null)
            shareLinkField.value = latestShareUrl;
        if (shareLinkRow != null)
            shareLinkRow.style.display = DisplayStyle.Flex;

        bool copied = ChallengeCodec.CopyToClipboard(latestShareUrl);
        if (copyLinkButton != null) copyLinkButton.EnableInClassList("copy-link-btn--copied", copied);
        if (copyLinkLabel != null) copyLinkLabel.text = copied ? "COPIED!" : "COPY";
    }

    void OnCopyLinkClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();

        if (string.IsNullOrEmpty(latestShareUrl) && raceManager != null)
            latestShareUrl = raceManager.BuildShareChallengeUrl();

        bool copied = ChallengeCodec.CopyToClipboard(latestShareUrl);
        if (copyLinkButton != null) copyLinkButton.EnableInClassList("copy-link-btn--copied", copied);
        if (copyLinkLabel != null) copyLinkLabel.text = copied ? "COPIED!" : "COPY";
    }

    void OnPauseClicked()
    {
        if (raceManager != null) raceManager.TogglePause();
    }

    void OnResumeClicked()
    {
        if (raceManager != null) raceManager.ResumeRace();
    }

    void OnRetryClicked()
    {
        HideFinished();
        ShowPause(false, string.Empty);
        if (raceManager != null) raceManager.RestartLevel();
        else RetryRequested?.Invoke();
    }

    void OnNextClicked()
    {
        HideFinished();
        if (raceManager != null) raceManager.NextLevel();
        else NextRequested?.Invoke();
    }

    void OnHomeClicked()
    {
        if (raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();
        HomeRequested?.Invoke();
        ShowHome();
    }

    void OnSoundClicked()
    {
        isMuted = !isMuted;
        AudioListener.volume = isMuted ? 0f : 1f;
        GameSaveManager.AudioMuted = isMuted;
        RefreshSoundUI();
        if (!isMuted && raceManager != null && raceManager.raceAudio != null)
            raceManager.raceAudio.PlayUiClick();
    }

    void OnExitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void RefreshSoundUI()
    {
        if (soundLabel != null) soundLabel.text = isMuted ? "MUTED" : "SOUND";
        if (soundButton != null) soundButton.EnableInClassList("is-muted", isMuted);
        if (soundIconEl != null)
        {
            Texture2D tex = isMuted ? soundMutedIcon : soundOnIcon;
            if (tex != null)
            {
                soundIconEl.style.backgroundImage = new StyleBackground(tex);
                soundIconEl.style.display = DisplayStyle.Flex;
            }
            else
            {
                soundIconEl.style.display = isMuted ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }
    }

    void SetHomeButtonsEnabled(bool enabled)
    {
        if (playButton != null) playButton.SetEnabled(enabled);
        if (competeButton != null) competeButton.SetEnabled(enabled);
        if (homeTutorialButton != null) homeTutorialButton.SetEnabled(enabled);
        if (soundButton != null) soundButton.SetEnabled(enabled);
        if (exitButton != null) exitButton.SetEnabled(enabled);
    }

    void ResetWipe()
    {
        if (blackWipe == null) return;
        blackWipe.style.left = Length.Percent(0f);
        blackWipe.style.width = Length.Percent(0f);
        blackWipe.style.display = DisplayStyle.None;
    }

    VisualElement CreateSkidBar(float x, float y, float customThickness = -1f)
    {
        float thick = customThickness > 0f ? customThickness : trailThickness;
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.style.position = Position.Absolute;
        bar.style.left = new Length(x, LengthUnit.Pixel);
        bar.style.top = new Length(y - thick * 0.5f, LengthUnit.Pixel);
        bar.style.width = new Length(0f, LengthUnit.Pixel);
        bar.style.height = new Length(thick, LengthUnit.Pixel);
        bar.style.backgroundColor = trailColor;
        fxLayer.Add(bar);
        return bar;
    }

    void SpawnSmokePuff(float x, float y)
    {
        var el = new VisualElement { pickingMode = PickingMode.Ignore };
        float size = smokeStartSize * UnityEngine.Random.Range(0.8f, 1.25f);
        el.style.position = Position.Absolute;
        el.style.width = new Length(size, LengthUnit.Pixel);
        el.style.height = new Length(size, LengthUnit.Pixel);
        el.style.left = new Length(x - size * 0.5f, LengthUnit.Pixel);
        el.style.top = new Length(y - size * 0.5f, LengthUnit.Pixel);
        el.style.backgroundColor = smokeColor;
        el.style.borderTopLeftRadius = new Length(999f, LengthUnit.Pixel);
        el.style.borderTopRightRadius = new Length(999f, LengthUnit.Pixel);
        el.style.borderBottomLeftRadius = new Length(999f, LengthUnit.Pixel);
        el.style.borderBottomRightRadius = new Length(999f, LengthUnit.Pixel);
        fxLayer.Add(el);

        activeSmoke.Add(new SmokePuff
        {
            el = el,
            x = x,
            y = y,
            vx = UnityEngine.Random.Range(-110f, -45f),
            vy = UnityEngine.Random.Range(-45f, 45f),
            age = 0f,
            lifetime = smokeLifetime * UnityEngine.Random.Range(0.8f, 1.2f),
            startSize = size,
            endSize = smokeEndSize * UnityEngine.Random.Range(0.85f, 1.2f)
        });
    }

    void UpdateSmoke(float dt)
    {
        for (int i = activeSmoke.Count - 1; i >= 0; i--)
        {
            var p = activeSmoke[i];
            p.age += dt;
            float t = Mathf.Clamp01(p.age / p.lifetime);
            p.x += p.vx * dt;
            p.y += p.vy * dt;
            float size = Mathf.Lerp(p.startSize, p.endSize, Mathf.Sqrt(t));
            p.el.style.width = new Length(size, LengthUnit.Pixel);
            p.el.style.height = new Length(size, LengthUnit.Pixel);
            p.el.style.left = new Length(p.x - size * 0.5f, LengthUnit.Pixel);
            p.el.style.top = new Length(p.y - size * 0.5f, LengthUnit.Pixel);
            p.el.style.opacity = smokeColor.a * (1f - t);

            if (p.age >= p.lifetime)
            {
                p.el.RemoveFromHierarchy();
                activeSmoke.RemoveAt(i);
            }
        }
    }

    void ClearFX()
    {
        activeSmoke.Clear();
        if (fxLayer != null) fxLayer.Clear();
    }

    // =========================================================================
    // FINISH PANEL WINNING CONFETTI, GOLD SPARKS & POP ANIMATION
    // =========================================================================
    void TriggerFinishCelebrationFX(bool bigWin, bool hasAnyMedal)
    {
        ClearFinishFX();
        finishCardPopTimer = 0.28f;
        if (finishCard != null)
            finishCard.style.scale = new Scale(new Vector2(0.88f, 0.88f));

        if (finishFxLayer == null) return;

        int wave1Count = bigWin ? 54 : (hasAnyMedal ? 38 : 26);
        SpawnFinishParticleWave(wave1Count, bigWin, fromSides: true);

        if (bigWin || hasAnyMedal)
        {
            finishSecondWaveTimer = 0.36f;
            finishSecondWaveBigWin = bigWin;
        }
    }

    void SpawnFinishParticleWave(int count, bool bigWin, bool fromSides)
    {
        if (finishFxLayer == null) return;

        float w = finishFxLayer.worldBound.width;
        float h = finishFxLayer.worldBound.height;
        if (w < 100f || h < 100f)
        {
            bool portrait = Screen.width < Screen.height;
            w = portrait ? 1080f : 1920f;
            h = portrait ? 1920f : 1080f;
        }

        Color[] goldPalette =
        {
            new Color(0.961f, 0.769f, 0.000f, 1f), // Racing Gold
            new Color(1.000f, 0.890f, 0.320f, 1f), // Bright Champagne Gold
            new Color(0.000f, 0.898f, 1.000f, 1f), // Electric Cyan
            new Color(1.000f, 1.000f, 1.000f, 1f), // Crisp White
            new Color(0.133f, 0.860f, 0.420f, 1f), // Podium Green
            new Color(1.000f, 0.300f, 0.580f, 1f)  // Victory Magenta
        };

        Color[] standardPalette =
        {
            new Color(0.961f, 0.769f, 0.000f, 1f),
            new Color(0.000f, 0.898f, 1.000f, 1f),
            new Color(0.945f, 0.961f, 0.976f, 1f),
            new Color(1.000f, 0.520f, 0.140f, 1f)
        };

        Color[] palette = bigWin ? goldPalette : standardPalette;

        for (int i = 0; i < count; i++)
        {
            bool isSpark = (i % 4 == 0);
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList(isSpark ? "finish-spark-dot" : "finish-confetti-piece");

            float pw = isSpark ? UnityEngine.Random.Range(7f, 13f) : UnityEngine.Random.Range(10f, 20f);
            float ph = isSpark ? pw : UnityEngine.Random.Range(6f, 11f);
            el.style.width = new Length(pw, LengthUnit.Pixel);
            el.style.height = new Length(ph, LengthUnit.Pixel);

            Color col = palette[UnityEngine.Random.Range(0, palette.Length)];
            el.style.backgroundColor = col;

            float sx, sy, vx, vy;
            if (fromSides && i < (count * 2) / 3)
            {
                // Dual left & right victory confetti cannons blasting inward & upward
                bool leftCannon = (i % 2 == 0);
                sx = leftCannon ? w * UnityEngine.Random.Range(0.02f, 0.14f) : w * UnityEngine.Random.Range(0.86f, 0.98f);
                sy = h * UnityEngine.Random.Range(0.58f, 0.88f);
                float inward = leftCannon ? 1f : -1f;
                vx = inward * UnityEngine.Random.Range(320f, 760f);
                vy = -UnityEngine.Random.Range(640f, 1180f);
            }
            else if (!fromSides)
            {
                // Second wave: celebratory starburst radiating from behind the medal/top of card
                sx = w * 0.5f + UnityEngine.Random.Range(-140f, 140f);
                sy = h * 0.34f + UnityEngine.Random.Range(-45f, 45f);
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(240f, 680f);
                vx = Mathf.Cos(ang) * spd;
                vy = Mathf.Sin(ang) * spd - 260f;
            }
            else
            {
                // Top-screen celebratory confetti shower
                sx = UnityEngine.Random.Range(w * 0.08f, w * 0.92f);
                sy = -UnityEngine.Random.Range(10f, 80f);
                vx = UnityEngine.Random.Range(-120f, 120f);
                vy = UnityEngine.Random.Range(140f, 360f);
            }

            el.style.left = new Length(sx, LengthUnit.Pixel);
            el.style.top = new Length(sy, LengthUnit.Pixel);
            finishFxLayer.Add(el);

            activeFinishParticles.Add(new FinishParticle
            {
                el = el,
                x = sx,
                y = sy,
                vx = vx,
                vy = vy,
                gravity = isSpark ? 540f : 720f,
                drag = isSpark ? 1.8f : 1.15f,
                flutterFreq = UnityEngine.Random.Range(4.5f, 9.5f),
                flutterAmp = isSpark ? 18f : UnityEngine.Random.Range(55f, 125f),
                phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                rot = UnityEngine.Random.Range(0f, 360f),
                rotSpeed = UnityEngine.Random.Range(-460f, 460f),
                age = 0f,
                lifetime = UnityEngine.Random.Range(2.1f, 3.4f),
                baseOpacity = isSpark ? 0.96f : 0.92f
            });
        }
    }

    void UpdateFinishCelebrationFX(float dt)
    {
        if (dt <= 0f) return;

        // Crisp elastic pop-in for the Finish card & medal
        if (finishCardPopTimer > 0f && finishCard != null)
        {
            finishCardPopTimer = Mathf.Max(0f, finishCardPopTimer - dt);
            float t = 1f - (finishCardPopTimer / 0.28f);
            float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.045f * (1f - t);
            float s = Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, t)) * overshoot;
            finishCard.style.scale = new Scale(new Vector2(s, s));
            if (finishCardPopTimer <= 0f)
                finishCard.style.scale = new Scale(Vector2.one);
        }

        if (finishSecondWaveTimer > 0f)
        {
            finishSecondWaveTimer -= dt;
            if (finishSecondWaveTimer <= 0f)
            {
                finishSecondWaveTimer = -1f;
                SpawnFinishParticleWave(finishSecondWaveBigWin ? 32 : 20, finishSecondWaveBigWin, fromSides: false);
            }
        }

        if (activeFinishParticles.Count == 0) return;

        for (int i = activeFinishParticles.Count - 1; i >= 0; i--)
        {
            var p = activeFinishParticles[i];
            p.age += dt;
            if (p.age >= p.lifetime)
            {
                p.el.RemoveFromHierarchy();
                activeFinishParticles.RemoveAt(i);
                continue;
            }

            float damp = Mathf.Exp(-p.drag * dt);
            p.vx *= damp;
            p.vy = p.vy * damp + p.gravity * dt;
            float flutter = Mathf.Sin(p.age * p.flutterFreq + p.phase) * p.flutterAmp;
            p.x += (p.vx + flutter) * dt;
            p.y += p.vy * dt;
            p.rot += p.rotSpeed * dt;

            float lifeFrac = p.age / p.lifetime;
            float fade = lifeFrac > 0.68f ? Mathf.Clamp01(1f - (lifeFrac - 0.68f) / 0.32f) : 1f;

            p.el.style.left = new Length(p.x, LengthUnit.Pixel);
            p.el.style.top = new Length(p.y, LengthUnit.Pixel);
            p.el.style.rotate = new Rotate(new Angle(p.rot, AngleUnit.Degree));
            p.el.style.opacity = p.baseOpacity * fade;
        }
    }

    void ClearFinishFX()
    {
        finishSecondWaveTimer = -1f;
        finishCardPopTimer = 0f;
        if (finishCard != null)
            finishCard.style.scale = new Scale(Vector2.one);
        activeFinishParticles.Clear();
        if (finishFxLayer != null) finishFxLayer.Clear();
    }
}
