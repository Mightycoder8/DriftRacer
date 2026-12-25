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
    public Font titleFont;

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

    private UIDocument uiDocument;
    private VisualElement root;
    private VisualElement screenRoot;
    private VisualElement designStage;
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
    private readonly List<VisualElement> speedSegments = new List<VisualElement>();
    private VisualElement pauseBackdrop;
    private VisualElement pauseCard;
    private VisualElement finishBackdrop;
    private VisualElement finishCard;
    private VisualElement blackWipe;
    private VisualElement soundIconEl;
    private VisualElement exitIconEl;

    private Image driftCar;
    private Image finishMedalImage;

    private Label titleLabel;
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

    private Button playButton;
    private Button soundButton;
    private Button exitButton;
    private Button pauseButton;
    private Button resumeButton;
    private Button pauseRetryButton;
    private Button pauseHomeButton;
    private Button retryButton;
    private Button nextButton;
    private Button homeButton;
    private Button stuckRestartButton;

    private bool isMuted;
    private bool isTransitioning;
    private bool eventsBound;
    private bool isHoldingRestartButton;
    private Coroutine transitionRoutine;
    private readonly List<SmokePuff> activeSmoke = new List<SmokePuff>();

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

        isMuted = AudioListener.volume <= 0.001f;
        RefreshSoundUI();
        ShowHome();
    }

    void OnDisable()
    {
        UnbindEvents();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        ClearFX();
        ResetWipe();
        isTransitioning = false;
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
        root.style.flexGrow = 1;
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
        pauseBackdrop = root.Q<VisualElement>("pause-backdrop");
        pauseCard = root.Q<VisualElement>("pause-card");
        finishBackdrop = root.Q<VisualElement>("finish-backdrop");
        finishCard = root.Q<VisualElement>("finish-card");
        blackWipe = root.Q<VisualElement>("black-wipe");

        BuildSpeedometerArcSegments();

        driftCar = root.Q<Image>("drift-car");
        finishMedalImage = root.Q<Image>("finish-medal-image");
        soundIconEl = root.Q<VisualElement>("sound-icon");
        exitIconEl = root.Q<VisualElement>("exit-icon");

        titleLabel = root.Q<Label>("title-label");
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

        playButton = root.Q<Button>("play-btn");
        soundButton = root.Q<Button>("sound-btn");
        exitButton = root.Q<Button>("exit-btn");
        pauseButton = root.Q<Button>("pause-btn");
        resumeButton = root.Q<Button>("resume-btn");
        pauseRetryButton = root.Q<Button>("pause-retry-btn");
        pauseHomeButton = root.Q<Button>("pause-home-btn");
        retryButton = root.Q<Button>("retry-btn");
        nextButton = root.Q<Button>("next-btn");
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

        if (titleFont != null)
        {
            var fontDef = FontDefinition.FromFont(titleFont);
            root.style.unityFontDefinition = fontDef;
            root.style.unityFont = titleFont;
            if (titleLabel != null)
                titleLabel.style.unityFontDefinition = fontDef;
        }
    }

    void BindEvents()
    {
        if (eventsBound) return;
        if (playButton != null) playButton.clicked += OnPlayClicked;
        if (soundButton != null) soundButton.clicked += OnSoundClicked;
        if (exitButton != null) exitButton.clicked += OnExitClicked;
        if (pauseButton != null) pauseButton.clicked += OnPauseClicked;
        if (resumeButton != null) resumeButton.clicked += OnResumeClicked;
        if (pauseRetryButton != null) pauseRetryButton.clicked += OnRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked += OnHomeClicked;
        if (retryButton != null) retryButton.clicked += OnRetryClicked;
        if (nextButton != null) nextButton.clicked += OnNextClicked;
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
        if (soundButton != null) soundButton.clicked -= OnSoundClicked;
        if (exitButton != null) exitButton.clicked -= OnExitClicked;
        if (pauseButton != null) pauseButton.clicked -= OnPauseClicked;
        if (resumeButton != null) resumeButton.clicked -= OnResumeClicked;
        if (pauseRetryButton != null) pauseRetryButton.clicked -= OnRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked -= OnHomeClicked;
        if (retryButton != null) retryButton.clicked -= OnRetryClicked;
        if (nextButton != null) nextButton.clicked -= OnNextClicked;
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
        ResetWipe();
        SetHomeButtonsEnabled(true);

        if (designStage != null) designStage.style.display = DisplayStyle.Flex;
        if (hudLayer != null) hudLayer.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;

        if (lampsRoot != null) lampsRoot.style.display = DisplayStyle.None;
        HideCountdown();
        HideSplitToast();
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
            raceManager.StopForHome();
    }

    public void ShowRaceHUD()
    {
        if (designStage != null) designStage.style.display = DisplayStyle.None;
        if (pauseBackdrop != null) pauseBackdrop.style.display = DisplayStyle.None;
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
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
            SetStuckPrompt(false, 0f);
            SetSpeedAndBoost(0f, 1f, 0f, false, false);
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

        if (driftBadgeLabel != null)
        {
            driftBadgeLabel.text = isBoosting ? "TURBO" : "DRIFT";
            driftBadgeLabel.EnableInClassList("drift-badge-turbo", isBoosting);
            driftBadgeLabel.EnableInClassList("drift-badge-sliding", !isBoosting && (isSliding || boostNormalized > 0.25f));
        }

        int total = speedSegments.Count;
        if (total == 0) return;

        float ratio = maxKph > 0.01f ? Mathf.Clamp01(kph / maxKph) : 0f;
        int litCount = Mathf.RoundToInt(ratio * total);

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

    public void HideSplitToast()
    {
        if (splitToast != null) splitToast.style.display = DisplayStyle.None;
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
        bool earnedGold)
    {
        SetRaceActiveHUD(false);
        ShowPause(false, string.Empty);

        if (finishTitleLabel != null)
        {
            finishTitleLabel.text = isNewBest ? "NEW BEST" : "FINISHED";
            finishTitleLabel.EnableInClassList("finish-title-best", isNewBest);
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
            finishPbLabel.text = $"VS PB: {vsPbText}";
            finishPbLabel.EnableInClassList("finish-pb-behind", !vsPbAhead);
        }

        if (finishTelemetryLabel != null)
            finishTelemetryLabel.text = $"DRIFT SCORE: {driftScore:N0} · TOP SPEED: {topSpeedKph} KPH";

        if (nextMedalGapLabel != null)
        {
            nextMedalGapLabel.text = nextMedalGapText;
            nextMedalGapLabel.EnableInClassList("next-medal-gap-gold", earnedGold);
        }

        if (retryLabel != null) retryLabel.text = "RETRY";
        if (nextLabel != null) nextLabel.text = "NEXT";

        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.Flex;
    }

    public void HideFinished()
    {
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
    }

    void SetDeltasVisible(bool visible)
    {
        DisplayStyle ds = visible ? DisplayStyle.Flex : DisplayStyle.None;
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
            float originX = centerLocal.x - rearWheelXOffset;
            float upperY = centerLocal.y - rearWheelYSpacing * 0.5f;
            float lowerY = centerLocal.y + rearWheelYSpacing * 0.5f;

            VisualElement trailTop = enableTrailsAndSmoke ? CreateSkidBar(originX, upperY) : null;
            VisualElement trailBot = enableTrailsAndSmoke ? CreateSkidBar(originX, lowerY) : null;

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

    VisualElement CreateSkidBar(float x, float y)
    {
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.style.position = Position.Absolute;
        bar.style.left = new Length(x, LengthUnit.Pixel);
        bar.style.top = new Length(y - trailThickness * 0.5f, LengthUnit.Pixel);
        bar.style.width = new Length(0f, LengthUnit.Pixel);
        bar.style.height = new Length(trailThickness, LengthUnit.Pixel);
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
}
