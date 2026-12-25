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
    private VisualElement speedDock;
    private VisualElement boostFill;
    private readonly List<VisualElement> speedSegments = new List<VisualElement>();
    private VisualElement pauseBackdrop;
    private VisualElement finishBackdrop;
    private VisualElement finishCard;
    private VisualElement blackWipe;
    private VisualElement soundIcon;

    private Image driftCar;
    private Label titleLabel;
    private Label soundLabel;
    private Label trackNameLabel;
    private Label statusLabel;
    private Label bestLabel;
    private Label timerLabel;
    private Label countdownLabel;
    private Label splitTagLabel;
    private Label splitDeltaLabel;
    private Label boostLabel;
    private Label speedValueLabel;
    private Label pauseTrackLabel;
    private Label finishTitleLabel;
    private Label finishTimeLabel;
    private Label finishMedalLabel;
    private Label nextMedalGapLabel;
    private Label finishPbLabel;
    private Label finishTrackLabel;
    private Label retryLabel;
    private Label nextLabel;

    private VisualElement medalBronze;
    private VisualElement medalSilver;
    private VisualElement medalGold;
    private Label medalBronzeText;
    private Label medalSilverText;
    private Label medalGoldText;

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

    private bool isMuted;
    private bool isTransitioning;
    private bool eventsBound;
    private Coroutine transitionRoutine;
    private readonly List<SmokePuff> activeSmoke = new List<SmokePuff>();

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
        speedDock = root.Q<VisualElement>("speed-dock");
        boostFill = root.Q<VisualElement>("boost-fill");
        pauseBackdrop = root.Q<VisualElement>("pause-backdrop");
        finishBackdrop = root.Q<VisualElement>("finish-backdrop");
        finishCard = root.Q<VisualElement>("finish-card");
        blackWipe = root.Q<VisualElement>("black-wipe");

        speedSegments.Clear();
        root.Query<VisualElement>(className: "speed-seg").ToList(speedSegments);

        driftCar = root.Q<Image>("drift-car");
        soundIcon = root.Q<VisualElement>("sound-icon");

        titleLabel = root.Q<Label>("title-label");
        soundLabel = root.Q<Label>("sound-label");
        trackNameLabel = root.Q<Label>("track-name-label");
        statusLabel = root.Q<Label>("status-label");
        bestLabel = root.Q<Label>("best-label");
        timerLabel = root.Q<Label>("timer-label");
        countdownLabel = root.Q<Label>("countdown-label");
        splitTagLabel = root.Q<Label>("split-tag-label");
        splitDeltaLabel = root.Q<Label>("split-delta-label");
        boostLabel = root.Q<Label>("boost-label");
        speedValueLabel = root.Q<Label>("speed-value-label");
        pauseTrackLabel = root.Q<Label>("pause-track-label");
        finishTitleLabel = root.Q<Label>("finish-title-label");
        finishTimeLabel = root.Q<Label>("finish-time-label");
        finishMedalLabel = root.Q<Label>("finish-medal-label");
        nextMedalGapLabel = root.Q<Label>("next-medal-gap-label");
        finishPbLabel = root.Q<Label>("finish-pb-label");
        finishTrackLabel = root.Q<Label>("finish-track-label");
        retryLabel = root.Q<Label>("retry-label");
        nextLabel = root.Q<Label>("next-label");

        medalBronze = root.Q<VisualElement>("medal-bronze");
        medalSilver = root.Q<VisualElement>("medal-silver");
        medalGold = root.Q<VisualElement>("medal-gold");
        medalBronzeText = root.Q<Label>("medal-bronze-text");
        medalSilverText = root.Q<Label>("medal-silver-text");
        medalGoldText = root.Q<Label>("medal-gold-text");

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
        eventsBound = false;
    }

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

        HideCountdown();
        HideSplitToast();
        SetSpeedBarVisible(false);
        SetSpeedAndBoost(0f, 1f, 0f, false);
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
                    : new Color(0.20f, 0.25f, 0.33f, 1f);
            }
        }

        if (countdownLabel != null)
        {
            countdownLabel.text = text;
            countdownLabel.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        HideSplitToast();
    }

    public void HideCountdown()
    {
        if (lampsRoot != null) lampsRoot.style.display = DisplayStyle.None;
        if (countdownLabel != null) countdownLabel.style.display = DisplayStyle.None;
    }

    public void SetRaceActiveHUD(bool active)
    {
        if (!active)
        {
            HideCountdown();
            HideSplitToast();
            SetSpeedAndBoost(0f, 1f, 0f, false);
        }

        SetSpeedBarVisible(active);
        SetPauseButtonVisible(active);
    }

    public void UpdateHUD(string trackTag, string status, string best, string timer)
    {
        if (trackNameLabel != null) trackNameLabel.text = trackTag.ToUpper();
        if (statusLabel != null) statusLabel.text = status;
        if (bestLabel != null) bestLabel.text = best;
        if (timerLabel != null) timerLabel.text = timer;
    }

    public void SetSpeedAndBoost(float kph, float maxKph, float boostNormalized, bool isBoosting)
    {
        if (speedValueLabel != null)
        {
            speedValueLabel.text = Mathf.RoundToInt(Mathf.Max(0f, kph)).ToString();
            speedValueLabel.EnableInClassList("speed-value-turbo", isBoosting);
        }

        if (boostFill != null)
        {
            boostFill.style.width = Length.Percent(Mathf.Clamp01(boostNormalized) * 100f);
            boostFill.EnableInClassList("boost-fill-turbo", isBoosting);
        }

        if (boostLabel != null)
        {
            boostLabel.text = isBoosting ? "TURBO!" : (boostNormalized >= 0.99f ? "BOOST READY" : "DRIFT BOOST");
            boostLabel.EnableInClassList("boost-label-active", isBoosting || boostNormalized >= 0.99f);
        }

        int total = speedSegments.Count;
        if (total == 0) return;

        float ratio = maxKph > 0.01f ? Mathf.Clamp01(kph / maxKph) : 0f;
        int litCount = Mathf.RoundToInt(ratio * total);

        for (int i = 0; i < total; i++)
        {
            var seg = speedSegments[i];
            bool lit = i < litCount;
            bool peak = lit && (isBoosting || i >= total - 3);
            seg.EnableInClassList("speed-seg-active", lit && !peak);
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
        bool earnedBronze,
        bool earnedSilver,
        bool earnedGold)
    {
        SetRaceActiveHUD(false);
        ShowPause(false, string.Empty);

        if (finishCard != null)
            finishCard.EnableInClassList("finish-card-best", isNewBest);

        if (finishTitleLabel != null)
        {
            finishTitleLabel.text = isNewBest ? "NEW BEST!" : "FINISHED";
            finishTitleLabel.EnableInClassList("finish-title-best", isNewBest);
        }

        if (finishTimeLabel != null) finishTimeLabel.text = finalTime;

        if (finishPbLabel != null)
        {
            finishPbLabel.text = vsPbText;
            finishPbLabel.EnableInClassList("val-ahead", vsPbAhead);
            finishPbLabel.EnableInClassList("val-behind", !vsPbAhead);
        }

        if (finishTrackLabel != null)
            finishTrackLabel.text = trackLabel.ToUpper();

        if (nextMedalGapLabel != null)
        {
            nextMedalGapLabel.text = nextMedalGapText;
            nextMedalGapLabel.EnableInClassList("next-medal-gap-gold", earnedGold);
        }

        bool topGold = earnedGold;
        bool topSilver = !earnedGold && earnedSilver;
        bool topBronze = !earnedGold && !earnedSilver && earnedBronze;

        if (finishMedalLabel != null)
        {
            finishMedalLabel.text = topGold ? "GOLD" : topSilver ? "SILVER" : topBronze ? "BRONZE" : "NO MEDAL";
            finishMedalLabel.EnableInClassList("medal-name-gold", topGold);
            finishMedalLabel.EnableInClassList("medal-name-silver", topSilver);
            finishMedalLabel.EnableInClassList("medal-name-bronze", topBronze);
        }

        if (medalBronze != null)
        {
            medalBronze.EnableInClassList("medal-bronze-earned", earnedBronze);
            medalBronze.EnableInClassList("medal-top-earned", topBronze);
        }
        if (medalBronzeText != null)
            medalBronzeText.EnableInClassList("medal-letter-earned", earnedBronze);

        if (medalSilver != null)
        {
            medalSilver.EnableInClassList("medal-silver-earned", earnedSilver);
            medalSilver.EnableInClassList("medal-top-earned", topSilver);
        }
        if (medalSilverText != null)
            medalSilverText.EnableInClassList("medal-letter-earned", earnedSilver);

        if (medalGold != null)
        {
            medalGold.EnableInClassList("medal-gold-earned", earnedGold);
            medalGold.EnableInClassList("medal-top-earned", topGold);
        }
        if (medalGoldText != null)
            medalGoldText.EnableInClassList("medal-letter-earned", earnedGold);

        // Reflect SPACE shortcut on the recommended next action
        if (retryLabel != null) retryLabel.text = earnedGold ? "RETRY (R)" : "RETRY (SPACE)";
        if (nextLabel != null) nextLabel.text = earnedGold ? "NEXT (SPACE)" : "NEXT";

        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.Flex;
    }

    public void HideFinished()
    {
        if (finishBackdrop != null) finishBackdrop.style.display = DisplayStyle.None;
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
        if (soundIcon != null)
        {
            Texture2D tex = isMuted ? soundMutedIcon : soundOnIcon;
            if (tex != null)
            {
                soundIcon.style.backgroundImage = new StyleBackground(tex);
                soundIcon.style.display = DisplayStyle.Flex;
            }
            else
            {
                soundIcon.style.display = isMuted ? DisplayStyle.None : DisplayStyle.Flex;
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
