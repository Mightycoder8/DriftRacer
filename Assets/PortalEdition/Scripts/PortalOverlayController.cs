using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// UI Toolkit controller for the DriftRacer Portal Edition commercial layer:
/// Top Coin/Shop/Daily/Survey bar, Garage (Cars + Themes), Daily Reward streak,
/// Post-Race Coin Payout + Watch Ad 2x Coins dock, Quick Survey modal, and Ad preview overlay.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class PortalOverlayController : MonoBehaviour
{
    [Header("Visual Assets")]
    public Texture2D carPreviewTexture;
    [Tooltip("Unique car sprites ordered to match Cars[] in PortalEconomyManager (APEX GT, FROST PULSE, SOLAR DRIFT, VENOM V8, PHANTOM X).")]
    public Sprite[] carSprites;

    public event Action CarOrThemeChanged;
    public event Action<int> LevelSelected;
    public event Action DailyTrackRequested;
    public event Action ResetSaveRequested;
    public event Action<bool> ModalOpenStateChanged;

    private UIDocument uiDoc;
    private VisualElement root;
    private VisualElement portalRoot;
    private VisualElement homeBar;
    private VisualElement finishRewardDock;
    private VisualElement shopBackdrop;
    private ScrollView shopScroll;
    private VisualElement shopItemsContainer;
    private VisualElement levelsBackdrop;
    private ScrollView levelsScroll;
    private VisualElement levelsItemsContainer;
    private VisualElement dailyBackdrop;
    private VisualElement dailyDaysRow;
    private VisualElement surveyBackdrop;
    private VisualElement adBackdrop;
    private VisualElement portalToast;

    private Label homeCoinLabel;
    private Label shopCoinLabel;
    private Label dailyTrackBtnLabel;
    private Label dailyBtnLabel;
    private Label surveyBtnLabel;
    private Label rewardEarnedLabel;
    private Label rewardBreakdownLabel;
    private Label doubleCoinsLabel;
    private Label dailyClaimLabel;
    private Label surveyRewardSub;
    private Label surveySubmitLabel;
    private Label adHeadingLabel;
    private Label adSubLabel;
    private Label adTimerLabel;
    private Label portalToastLabel;
    private Label resetSaveLabel;

    private TextField surveyCommentInput;

    private Button openDailyTrackBtn;
    private Button openLevelsBtn;
    private Button openGarageBtn;
    private Button openDailyBtn;
    private Button openSurveyBtn;
    private Button doubleCoinsAdBtn;
    private Button finishSurveyBtn;
    private Button shopFreeCoinsBtn;
    private Button shopCloseBtn;
    private Button levelsCloseBtn;
    private Button resetSaveBtn;
    private Button tabCarsBtn;
    private Button tabThemesBtn;
    private Button dailyCloseBtn;
    private Button dailyClaimBtn;
    private Button surveyCloseBtn;
    private Button surveySkipBtn;
    private Button surveySubmitBtn;

    private readonly Button[] starBtns = new Button[5];
    private readonly List<(Button btn, string tag)> surveyChips = new List<(Button, string)>();
    private readonly HashSet<string> selectedSurveyTags = new HashSet<string> { "Drifting & Boost" };

    private PortalEconomyManager economy;
    private PortalAdManager adManager;
    private PlayerSurveyManager surveyManager;
    private TrackGenerator trackGenerator;
    private RaceAudio raceAudio;

    private bool showingCarsTab = true;
    private int selectedRating = 5;
    private int lastRaceCoinsEarned;
    private bool lastRaceCoinsDoubled;
    private float toastTimer;
    private float resetConfirmTimer;
    private int lastScreenW;
    private int lastScreenH;
    private Rect lastSafeArea;
    private bool eventsBound;

    public bool IsAnyModalOpen =>
        (shopBackdrop != null && shopBackdrop.style.display == DisplayStyle.Flex) ||
        (levelsBackdrop != null && levelsBackdrop.style.display == DisplayStyle.Flex) ||
        (dailyBackdrop != null && dailyBackdrop.style.display == DisplayStyle.Flex) ||
        (surveyBackdrop != null && surveyBackdrop.style.display == DisplayStyle.Flex) ||
        (adBackdrop != null && adBackdrop.style.display == DisplayStyle.Flex);

    public void Initialize(
        PortalEconomyManager econ,
        PortalAdManager ads,
        PlayerSurveyManager survey,
        RaceAudio audio,
        TrackGenerator trackGen = null)
    {
        economy = econ;
        adManager = ads;
        surveyManager = survey;
        raceAudio = audio;
        trackGenerator = trackGen != null ? trackGen : FindFirstObjectByType<TrackGenerator>();

        if (economy != null)
        {
            economy.EconomyChanged -= RefreshAllDisplays;
            economy.EconomyChanged += RefreshAllDisplays;
        }

        if (adManager != null)
        {
            adManager.SimulatedAdOverlayChanged -= HandleSimulatedAdOverlay;
            adManager.SimulatedAdOverlayChanged += HandleSimulatedAdOverlay;
        }

        RefreshAllDisplays();
    }

    void OnEnable()
    {
        uiDoc = GetComponent<UIDocument>();
        root = uiDoc != null ? uiDoc.rootVisualElement : null;
        if (root == null) return;

        // Overlay 100% full-screen on top of the base UIDocument (never split the panel 50/50!)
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

        QueryElements();
        BindEvents();
        UpdateResponsiveClass(force: true);
        RefreshAllDisplays();
    }

    void OnDisable()
    {
        UnbindEvents();
        if (economy != null) economy.EconomyChanged -= RefreshAllDisplays;
        if (adManager != null) adManager.SimulatedAdOverlayChanged -= HandleSimulatedAdOverlay;
    }

    void Update()
    {
        if (Screen.width != lastScreenW || Screen.height != lastScreenH || Screen.safeArea != lastSafeArea)
            UpdateResponsiveClass(force: false);

        if (toastTimer > 0f)
        {
            toastTimer -= Time.unscaledDeltaTime;
            if (toastTimer <= 0f && portalToast != null)
                portalToast.style.display = DisplayStyle.None;
        }

        if (resetConfirmTimer > 0f)
        {
            resetConfirmTimer -= Time.unscaledDeltaTime;
            if (resetConfirmTimer <= 0f)
                ResetSaveConfirmVisual();
        }
    }

    void UpdateResponsiveClass(bool force)
    {
        Rect safe = Screen.safeArea;
        if (!force && Screen.width == lastScreenW && Screen.height == lastScreenH && safe == lastSafeArea) return;
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        lastSafeArea = safe;

        float screenW = Mathf.Max(1f, Screen.width);
        float screenH = Mathf.Max(1f, Screen.height);
        float aspect = screenW / screenH;
        bool isPortrait = aspect < 1.10f;
        bool isTallPortrait = isPortrait && aspect < 0.56f;
        bool isCompact = !isPortrait && aspect < 1.55f;
        bool isUltrawide = !isPortrait && aspect > 1.95f;

        if (portalRoot != null)
        {
            portalRoot.EnableInClassList("portal-portrait", isPortrait);
            portalRoot.EnableInClassList("portal-tall-portrait", isTallPortrait);
            portalRoot.EnableInClassList("portal-compact", isCompact);
            portalRoot.EnableInClassList("portal-ultrawide", isUltrawide);

            Vector2Int refRes = isPortrait ? new Vector2Int(1080, 1920) : new Vector2Int(1920, 1080);
            float matchVal = isPortrait ? 0.0f : (aspect >= 1.77f ? 1.0f : 0.0f);
            float panelScale = matchVal < 0.5f ? (refRes.x / screenW) : (refRes.y / screenH);

            portalRoot.style.paddingLeft = new Length(Mathf.Clamp(safe.xMin * panelScale, 0f, 160f), LengthUnit.Pixel);
            portalRoot.style.paddingRight = new Length(Mathf.Clamp((screenW - safe.xMax) * panelScale, 0f, 160f), LengthUnit.Pixel);
            portalRoot.style.paddingTop = new Length(Mathf.Clamp((screenH - safe.yMax) * panelScale, 0f, 140f), LengthUnit.Pixel);
            portalRoot.style.paddingBottom = new Length(Mathf.Clamp(safe.yMin * panelScale, 0f, 140f), LengthUnit.Pixel);
        }
    }

    void QueryElements()
    {
        portalRoot = root.Q<VisualElement>("portal-root");
        homeBar = root.Q<VisualElement>("portal-home-bar");
        finishRewardDock = root.Q<VisualElement>("finish-reward-dock");
        shopBackdrop = root.Q<VisualElement>("shop-backdrop");
        shopScroll = root.Q<ScrollView>("shop-list-scroll");
        shopItemsContainer = root.Q<VisualElement>("shop-items-container");
        levelsBackdrop = root.Q<VisualElement>("levels-backdrop");
        levelsScroll = root.Q<ScrollView>("levels-list-scroll");
        levelsItemsContainer = root.Q<VisualElement>("levels-items-container");
        ConfigureScrollView(shopScroll);
        ConfigureScrollView(levelsScroll);
        dailyBackdrop = root.Q<VisualElement>("daily-backdrop");
        dailyDaysRow = root.Q<VisualElement>("daily-days-row");
        surveyBackdrop = root.Q<VisualElement>("survey-backdrop");
        adBackdrop = root.Q<VisualElement>("ad-backdrop");
        portalToast = root.Q<VisualElement>("portal-toast");

        homeCoinLabel = root.Q<Label>("home-coin-label");
        shopCoinLabel = root.Q<Label>("shop-coin-label");
        dailyTrackBtnLabel = root.Q<Label>("daily-track-btn-label");
        dailyBtnLabel = root.Q<Label>("daily-btn-label");
        surveyBtnLabel = root.Q<Label>("survey-btn-label");
        rewardEarnedLabel = root.Q<Label>("reward-earned-label");
        rewardBreakdownLabel = root.Q<Label>("reward-breakdown-label");
        doubleCoinsLabel = root.Q<Label>("double-coins-label");
        dailyClaimLabel = root.Q<Label>("daily-claim-label");
        surveyRewardSub = root.Q<Label>("survey-reward-sub");
        surveySubmitLabel = root.Q<Label>("survey-submit-label");
        adHeadingLabel = root.Q<Label>("ad-heading-label");
        adSubLabel = root.Q<Label>("ad-sub-label");
        adTimerLabel = root.Q<Label>("ad-timer-label");
        portalToastLabel = root.Q<Label>("portal-toast-label");
        resetSaveLabel = root.Q<Label>("reset-save-label");

        surveyCommentInput = root.Q<TextField>("survey-comment-input");

        openDailyTrackBtn = root.Q<Button>("open-daily-track-btn");
        openLevelsBtn = root.Q<Button>("open-levels-btn");
        openGarageBtn = root.Q<Button>("open-garage-btn");
        openDailyBtn = root.Q<Button>("open-daily-btn");
        openSurveyBtn = root.Q<Button>("open-survey-btn");
        doubleCoinsAdBtn = root.Q<Button>("double-coins-ad-btn");
        finishSurveyBtn = root.Q<Button>("finish-survey-btn");
        shopFreeCoinsBtn = root.Q<Button>("shop-free-coins-btn");
        shopCloseBtn = root.Q<Button>("shop-close-btn");
        levelsCloseBtn = root.Q<Button>("levels-close-btn");
        resetSaveBtn = root.Q<Button>("reset-save-btn");
        tabCarsBtn = root.Q<Button>("tab-cars-btn");
        tabThemesBtn = root.Q<Button>("tab-themes-btn");
        dailyCloseBtn = root.Q<Button>("daily-close-btn");
        dailyClaimBtn = root.Q<Button>("daily-claim-btn");
        surveyCloseBtn = root.Q<Button>("survey-close-btn");
        surveySkipBtn = root.Q<Button>("survey-skip-btn");
        surveySubmitBtn = root.Q<Button>("survey-submit-btn");

        for (int i = 0; i < 5; i++)
            starBtns[i] = root.Q<Button>($"star-{i + 1}");

        surveyChips.Clear();
        RegisterChip("chip-drift", "Drifting & Boost");
        RegisterChip("chip-tracks", "Tracks & Visuals");
        RegisterChip("chip-compete", "Compete Ghosts");
        RegisterChip("chip-audio", "Music & Sound");
        RegisterChip("chip-controls", "Controls & Feel");
    }

    void ConfigureScrollView(ScrollView sv)
    {
        if (sv == null) return;
        sv.mode = ScrollViewMode.Vertical;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        sv.verticalScrollerVisibility = ScrollerVisibility.Auto;
        sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic;
        sv.mouseWheelScrollSize = 42f;
        sv.style.overflow = Overflow.Hidden;
        sv.style.flexGrow = 1;
        sv.style.flexShrink = 1;
        sv.style.minHeight = 0;
        if (sv.contentViewport != null)
        {
            sv.contentViewport.style.overflow = Overflow.Hidden;
            sv.contentViewport.style.flexGrow = 1;
            sv.contentViewport.style.flexShrink = 1;
            sv.contentViewport.style.minHeight = 0;
        }
    }

    void RegisterChip(string elementName, string tag)
    {
        var btn = root.Q<Button>(elementName);
        if (btn != null) surveyChips.Add((btn, tag));
    }

    void BindEvents()
    {
        if (eventsBound) return;
        if (openDailyTrackBtn != null) openDailyTrackBtn.clicked += OnDailyTrackClicked;
        if (openLevelsBtn != null) openLevelsBtn.clicked += OpenLevelsModal;
        if (openGarageBtn != null) openGarageBtn.clicked += OpenShop;
        if (openDailyBtn != null) openDailyBtn.clicked += OpenDailyModal;
        if (openSurveyBtn != null) openSurveyBtn.clicked += OpenSurveyModal;
        if (doubleCoinsAdBtn != null) doubleCoinsAdBtn.clicked += OnDoubleCoinsAdClicked;
        if (finishSurveyBtn != null) finishSurveyBtn.clicked += OpenSurveyModal;
        if (shopFreeCoinsBtn != null) shopFreeCoinsBtn.clicked += OnShopFreeCoinsAdClicked;
        if (shopCloseBtn != null) shopCloseBtn.clicked += CloseAllModals;
        if (levelsCloseBtn != null) levelsCloseBtn.clicked += CloseAllModals;
        if (resetSaveBtn != null) resetSaveBtn.clicked += OnResetSaveClicked;
        if (tabCarsBtn != null) tabCarsBtn.clicked += SelectCarsTab;
        if (tabThemesBtn != null) tabThemesBtn.clicked += SelectThemesTab;
        if (dailyCloseBtn != null) dailyCloseBtn.clicked += CloseAllModals;
        if (dailyClaimBtn != null) dailyClaimBtn.clicked += OnClaimDailyClicked;
        if (surveyCloseBtn != null) surveyCloseBtn.clicked += CloseAllModals;
        if (surveySkipBtn != null) surveySkipBtn.clicked += CloseAllModals;
        if (surveySubmitBtn != null) surveySubmitBtn.clicked += OnSubmitSurveyClicked;

        for (int i = 0; i < starBtns.Length; i++)
        {
            int rating = i + 1;
            if (starBtns[i] != null) starBtns[i].clicked += () => SelectStarRating(rating);
        }

        foreach (var entry in surveyChips)
        {
            var captured = entry;
            captured.btn.clicked += () => ToggleSurveyChip(captured.btn, captured.tag);
        }

        eventsBound = true;
    }

    void UnbindEvents()
    {
        if (!eventsBound) return;
        if (openDailyTrackBtn != null) openDailyTrackBtn.clicked -= OnDailyTrackClicked;
        if (openLevelsBtn != null) openLevelsBtn.clicked -= OpenLevelsModal;
        if (openGarageBtn != null) openGarageBtn.clicked -= OpenShop;
        if (openDailyBtn != null) openDailyBtn.clicked -= OpenDailyModal;
        if (openSurveyBtn != null) openSurveyBtn.clicked -= OpenSurveyModal;
        if (doubleCoinsAdBtn != null) doubleCoinsAdBtn.clicked -= OnDoubleCoinsAdClicked;
        if (finishSurveyBtn != null) finishSurveyBtn.clicked -= OpenSurveyModal;
        if (shopFreeCoinsBtn != null) shopFreeCoinsBtn.clicked -= OnShopFreeCoinsAdClicked;
        if (shopCloseBtn != null) shopCloseBtn.clicked -= CloseAllModals;
        if (levelsCloseBtn != null) levelsCloseBtn.clicked -= CloseAllModals;
        if (resetSaveBtn != null) resetSaveBtn.clicked -= OnResetSaveClicked;
        if (tabCarsBtn != null) tabCarsBtn.clicked -= SelectCarsTab;
        if (tabThemesBtn != null) tabThemesBtn.clicked -= SelectThemesTab;
        if (dailyCloseBtn != null) dailyCloseBtn.clicked -= CloseAllModals;
        if (dailyClaimBtn != null) dailyClaimBtn.clicked -= OnClaimDailyClicked;
        if (surveyCloseBtn != null) surveyCloseBtn.clicked -= CloseAllModals;
        if (surveySkipBtn != null) surveySkipBtn.clicked -= CloseAllModals;
        if (surveySubmitBtn != null) surveySubmitBtn.clicked -= OnSubmitSurveyClicked;
        eventsBound = false;
    }

    // --- Public Screen Visibility API ---
    public void SetHomeBarVisible(bool visible)
    {
        if (homeBar != null)
            homeBar.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public void ShowFinishRewardDock(PortalEconomyManager.RaceRewardBreakdown breakdown)
    {
        lastRaceCoinsEarned = breakdown.TotalCoins;
        lastRaceCoinsDoubled = false;

        if (rewardEarnedLabel != null)
            rewardEarnedLabel.text = $"+{breakdown.TotalCoins} COINS EARNED!";

        if (rewardBreakdownLabel != null)
        {
            var parts = new List<string>();
            if (breakdown.baseCoins > 0) parts.Add($"RACE +{breakdown.baseCoins}");
            if (breakdown.medalCoins > 0) parts.Add($"MEDAL +{breakdown.medalCoins}");
            if (breakdown.pbCoins > 0) parts.Add($"NEW PB +{breakdown.pbCoins}");
            if (breakdown.driftCoins > 0) parts.Add($"DRIFT +{breakdown.driftCoins}");
            if (!string.IsNullOrEmpty(breakdown.milestoneLabel)) parts.Add(breakdown.milestoneLabel);
            rewardBreakdownLabel.text = string.Join(" · ", parts);
        }

        bool showAds = adManager != null && adManager.adsEnabled;
        if (doubleCoinsAdBtn != null)
        {
            doubleCoinsAdBtn.style.display = showAds ? DisplayStyle.Flex : DisplayStyle.None;
            doubleCoinsAdBtn.SetEnabled(showAds);
            doubleCoinsAdBtn.EnableInClassList("reward-ad-btn--done", false);
        }
        if (doubleCoinsLabel != null)
            doubleCoinsLabel.text = $"WATCH AD → 2X (+{breakdown.TotalCoins})";

        if (finishSurveyBtn != null)
        {
            bool showRate = surveyManager != null && !surveyManager.HasSubmittedSurvey;
            finishSurveyBtn.style.display = showRate ? DisplayStyle.Flex : DisplayStyle.None;
        }

        if (finishRewardDock != null)
            finishRewardDock.style.display = DisplayStyle.Flex;
    }

    public void HideFinishRewardDock()
    {
        if (finishRewardDock != null)
            finishRewardDock.style.display = DisplayStyle.None;
    }

    void OnDailyTrackClicked()
    {
        PlayClick();
        CloseAllModals();
        DailyTrackRequested?.Invoke();
    }

    void OnResetSaveClicked()
    {
        PlayClick();
        if (resetConfirmTimer <= 0f)
        {
            resetConfirmTimer = 4.0f;
            if (resetSaveBtn != null) resetSaveBtn.EnableInClassList("reset-save-btn--confirm", true);
            if (resetSaveLabel != null) resetSaveLabel.text = "CLICK AGAIN TO CONFIRM RESET";
            return;
        }

        resetConfirmTimer = 0f;
        ResetSaveConfirmVisual();
        CloseAllModals();
        ResetSaveRequested?.Invoke();
        ShowToast("ALL SAVE DATA RESET TO LEVEL 1!");
    }

    void ResetSaveConfirmVisual()
    {
        if (resetSaveBtn != null) resetSaveBtn.EnableInClassList("reset-save-btn--confirm", false);
        if (resetSaveLabel != null) resetSaveLabel.text = "RESET SAVE DATA";
    }

    public void OpenLevelsModal()
    {
        PlayClick();
        CloseAllModals();
        resetConfirmTimer = 0f;
        ResetSaveConfirmVisual();
        if (levelsBackdrop != null) levelsBackdrop.style.display = DisplayStyle.Flex;
        RebuildLevelsList();
        if (levelsScroll != null) levelsScroll.scrollOffset = Vector2.zero;
        NotifyModalState();
    }

    public void OpenShop()
    {
        PlayClick();
        CloseAllModals();
        if (shopBackdrop != null) shopBackdrop.style.display = DisplayStyle.Flex;
        RebuildShopList();
        if (shopScroll != null) shopScroll.scrollOffset = Vector2.zero;
        NotifyModalState();
    }

    public void OpenDailyModal()
    {
        PlayClick();
        CloseAllModals();
        if (dailyBackdrop != null) dailyBackdrop.style.display = DisplayStyle.Flex;
        RebuildDailyCards();
        NotifyModalState();
    }

    public void OpenSurveyModal()
    {
        PlayClick();
        CloseAllModals();
        if (surveyManager != null)
            surveyManager.MarkPromptedThisSession();

        bool alreadyDone = surveyManager != null && surveyManager.HasSubmittedSurvey;
        if (surveyRewardSub != null)
            surveyRewardSub.text = alreadyDone
                ? "THANKS FOR HELPING IMPROVE DRIFTRACER!"
                : $"TELL US WHAT YOU LIKED · EARN +{surveyManager.surveyRewardCoins} BONUS COINS!";
        if (surveySubmitLabel != null)
            surveySubmitLabel.text = alreadyDone
                ? "SEND FEEDBACK"
                : $"SUBMIT & CLAIM +{surveyManager.surveyRewardCoins}";

        SelectStarRating(5);
        if (surveyCommentInput != null) surveyCommentInput.value = string.Empty;
        if (surveyBackdrop != null) surveyBackdrop.style.display = DisplayStyle.Flex;
        NotifyModalState();
    }

    public void CloseAllModals()
    {
        if (shopBackdrop != null) shopBackdrop.style.display = DisplayStyle.None;
        if (levelsBackdrop != null) levelsBackdrop.style.display = DisplayStyle.None;
        if (dailyBackdrop != null) dailyBackdrop.style.display = DisplayStyle.None;
        if (surveyBackdrop != null) surveyBackdrop.style.display = DisplayStyle.None;
        NotifyModalState();
    }

    public void ShowToast(string message, float duration = 2.2f)
    {
        if (portalToast == null || portalToastLabel == null) return;
        portalToastLabel.text = message;
        portalToast.style.display = DisplayStyle.Flex;
        toastTimer = duration;
    }

    void NotifyModalState() => ModalOpenStateChanged?.Invoke(IsAnyModalOpen);

    void PlayClick()
    {
        if (raceAudio != null) raceAudio.PlayUiClick();
    }

    void RefreshAllDisplays()
    {
        if (economy == null) return;

        string coinText = economy.Coins.ToString("N0");
        if (homeCoinLabel != null) homeCoinLabel.text = coinText;
        if (shopCoinLabel != null) shopCoinLabel.text = coinText;

        bool canDaily = economy.CanClaimDailyReward();
        if (openDailyBtn != null) openDailyBtn.EnableInClassList("portal-bar-btn--pulse", canDaily);
        if (dailyBtnLabel != null) dailyBtnLabel.text = canDaily ? "DAILY READY!" : "DAILY";

        bool dailyTrackDone = economy.IsDailyTrackCompletedToday();
        if (dailyTrackBtnLabel != null) dailyTrackBtnLabel.text = dailyTrackDone ? "DAILY TRACK ✓" : "DAILY TRACK · 2X";

        bool surveyDone = surveyManager != null && surveyManager.HasSubmittedSurvey;
        if (surveyBtnLabel != null) surveyBtnLabel.text = surveyDone ? "FEEDBACK" : "SURVEY +200";

        bool showAds = adManager != null && adManager.adsEnabled;
        if (shopFreeCoinsBtn != null)
            shopFreeCoinsBtn.style.display = showAds ? DisplayStyle.Flex : DisplayStyle.None;

        if (shopBackdrop != null && shopBackdrop.style.display == DisplayStyle.Flex)
            RebuildShopList();
        if (dailyBackdrop != null && dailyBackdrop.style.display == DisplayStyle.Flex)
            RebuildDailyCards();
    }

    // --- Shop Logic ---
    void SelectCarsTab()
    {
        PlayClick();
        showingCarsTab = true;
        RebuildShopList();
    }

    void SelectThemesTab()
    {
        PlayClick();
        showingCarsTab = false;
        RebuildShopList();
    }

    void RebuildShopList()
    {
        if (shopItemsContainer == null || economy == null) return;

        if (tabCarsBtn != null) tabCarsBtn.EnableInClassList("shop-tab--active", showingCarsTab);
        if (tabThemesBtn != null) tabThemesBtn.EnableInClassList("shop-tab--active", !showingCarsTab);

        shopItemsContainer.Clear();

        if (showingCarsTab)
        {
            for (int i = 0; i < economy.Cars.Length; i++)
                shopItemsContainer.Add(BuildCarCard(economy.Cars[i], i));
        }
        else
        {
            foreach (var theme in economy.Themes)
                shopItemsContainer.Add(BuildThemeCard(theme));
        }
    }

    void RebuildLevelsList()
    {
        if (levelsItemsContainer == null) return;
        if (trackGenerator == null) trackGenerator = FindFirstObjectByType<TrackGenerator>();
        levelsItemsContainer.Clear();
        if (trackGenerator == null) return;

        int highestUnlocked = GameSaveManager.HighestUnlockedLevel;
        int currentLevel = GameSaveManager.CurrentLevel;
        // Show at least all 8 handcrafted circuits (or up to HighestUnlocked + 2) so players can see upcoming Lava/Ice tracks!
        int totalToShow = Mathf.Max(trackGenerator.StarterTrackCount, highestUnlocked + 2);

        for (int i = 0; i < totalToShow; i++)
        {
            var info = trackGenerator.GetCampaignLevelInfo(i);
            bool unlocked = i <= highestUnlocked;
            bool isCurrent = i == currentLevel;

            string suffix = info.laps > 1 ? $"{i}_L{info.laps}" : $"{i}";
            float pb = GameSaveManager.LoadBestTime(suffix);
            int medal = GameSaveManager.LoadBestMedal(suffix);

            var card = new VisualElement();
            card.AddToClassList("shop-card");
            if (isCurrent) card.AddToClassList("shop-card--equipped");

            var title = new Label($"LV {i + 1} · {info.name.ToUpper()}");
            title.AddToClassList("shop-item-title");
            card.Add(title);

            var hazPill = new Label(TrackGenerator.GetHazardBadgeText(info.hazardMode));
            hazPill.AddToClassList("hazard-pill");
            if (info.hazardMode == TrackGenerator.TrackHazardMode.LavaAbyss) hazPill.AddToClassList("hazard-pill--lava");
            else if (info.hazardMode == TrackGenerator.TrackHazardMode.IceCircuit) hazPill.AddToClassList("hazard-pill--ice");
            else if (info.hazardMode == TrackGenerator.TrackHazardMode.NeonVoid) hazPill.AddToClassList("hazard-pill--void");
            else if (info.hazardMode == TrackGenerator.TrackHazardMode.RainStorm) hazPill.AddToClassList("hazard-pill--rain");
            card.Add(hazPill);

            var metaRow = new VisualElement();
            metaRow.AddToClassList("level-meta-row");
            string lapStr = info.laps > 1 ? $"{info.laps} LAPS · " : "";
            string pbStr = pb < float.MaxValue ? $"PB {pb:0.00}s" : "NO PB YET";
            var pbLbl = new Label($"{lapStr}{pbStr}");
            pbLbl.AddToClassList("level-pb-label");
            metaRow.Add(pbLbl);

            string medalStr = medal >= 3 ? "GOLD" : medal == 2 ? "SILVER" : medal == 1 ? "BRONZE" : "--";
            var medalLbl = new Label(medalStr);
            medalLbl.AddToClassList("level-medal-tag");
            if (medal >= 3) medalLbl.AddToClassList("level-medal-tag--gold");
            else if (medal == 2) medalLbl.AddToClassList("level-medal-tag--silver");
            else if (medal == 1) medalLbl.AddToClassList("level-medal-tag--bronze");
            metaRow.Add(medalLbl);
            card.Add(metaRow);

            var btn = new Button();
            btn.AddToClassList("shop-action-btn");
            if (!unlocked) btn.AddToClassList("shop-action-btn--locked");
            else if (!isCurrent) btn.AddToClassList("shop-action-btn--equip");

            var btnLbl = new Label(unlocked ? (isCurrent ? "CONTINUE RACE" : "RACE CIRCUIT") : $"BEAT LV {i} TO UNLOCK")
            {
                pickingMode = PickingMode.Ignore
            };
            btnLbl.AddToClassList("shop-action-label");
            btn.Add(btnLbl);

            int capturedLevel = i;
            btn.SetEnabled(unlocked);
            btn.clicked += () =>
            {
                PlayClick();
                CloseAllModals();
                LevelSelected?.Invoke(capturedLevel);
            };
            card.Add(btn);
            levelsItemsContainer.Add(card);
        }
    }

    VisualElement BuildCarCard(PortalEconomyManager.CarSpec car, int carIndex)
    {
        bool owned = economy.IsCarOwned(car.id);
        bool equipped = economy.SelectedCarId == car.id;
        bool affordable = economy.Coins >= car.price;

        var card = new VisualElement();
        card.AddToClassList("shop-card");
        if (equipped) card.AddToClassList("shop-card--equipped");

        var top = new VisualElement();
        top.AddToClassList("shop-card-top");

        var previewBox = new VisualElement();
        previewBox.AddToClassList("shop-preview-box");
        Sprite uniqueSpr = (carSprites != null && carIndex >= 0 && carIndex < carSprites.Length) ? carSprites[carIndex] : null;
        if (uniqueSpr != null)
        {
            var img = new Image { sprite = uniqueSpr, scaleMode = ScaleMode.ScaleToFit };
            img.AddToClassList("shop-car-preview");
            img.tintColor = Color.white; // Unique full-color sprite — no monochrome recolor needed!
            previewBox.Add(img);
        }
        else if (carPreviewTexture != null)
        {
            var img = new Image { image = carPreviewTexture, scaleMode = ScaleMode.ScaleToFit };
            img.AddToClassList("shop-car-preview");
            img.tintColor = car.bodyTint;
            previewBox.Add(img);
        }
        else
        {
            previewBox.style.backgroundColor = car.bodyTint;
        }
        top.Add(previewBox);

        var titles = new VisualElement();
        var nameLbl = new Label(car.displayName);
        nameLbl.AddToClassList("shop-item-title");
        var subLbl = new Label(car.archetype);
        subLbl.AddToClassList("shop-item-sub");
        titles.Add(nameLbl);
        titles.Add(subLbl);
        top.Add(titles);
        card.Add(top);

        card.Add(BuildStatRow("SPEED", car.statSpeed));
        card.Add(BuildStatRow("DRIFT", car.statDrift));
        card.Add(BuildStatRow("BOOST", car.statBoost));

        var btn = new Button();
        btn.AddToClassList("shop-action-btn");
        string labelText;
        if (equipped)
        {
            btn.AddToClassList("shop-action-btn--equipped");
            labelText = "EQUIPPED";
        }
        else if (owned)
        {
            btn.AddToClassList("shop-action-btn--equip");
            labelText = "EQUIP CAR";
        }
        else
        {
            if (!affordable) btn.AddToClassList("shop-action-btn--locked");
            labelText = $"BUY · {car.price} COINS";
        }

        var btnLbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
        btnLbl.AddToClassList("shop-action-label");
        btn.Add(btnLbl);

        string capturedId = car.id;
        string capturedName = car.displayName;
        btn.clicked += () =>
        {
            PlayClick();
            if (economy.TryBuyOrEquipCar(capturedId))
            {
                CarOrThemeChanged?.Invoke();
                ShowToast($"EQUIPPED {capturedName}!");
            }
            else
            {
                ShowToast("NEED MORE COINS — RACE OR WATCH AD!");
            }
        };

        card.Add(btn);
        return card;
    }

    VisualElement BuildThemeCard(PortalEconomyManager.ThemeSpec theme)
    {
        bool owned = economy.IsThemeOwned(theme.id);
        bool equipped = economy.SelectedThemeId == theme.id;
        bool affordable = economy.Coins >= theme.price;

        var card = new VisualElement();
        card.AddToClassList("shop-card");
        if (equipped) card.AddToClassList("shop-card--equipped");

        var top = new VisualElement();
        top.AddToClassList("shop-card-top");

        var previewBox = new VisualElement();
        previewBox.AddToClassList("shop-preview-box");
        var swatchRow = new VisualElement();
        swatchRow.AddToClassList("theme-swatch-row");
        var swA = new VisualElement();
        swA.AddToClassList("theme-swatch-half");
        swA.style.backgroundColor = theme.previewSwatchA;
        var swB = new VisualElement();
        swB.AddToClassList("theme-swatch-half");
        swB.style.backgroundColor = theme.previewSwatchB;
        swatchRow.Add(swA);
        swatchRow.Add(swB);
        previewBox.Add(swatchRow);
        top.Add(previewBox);

        var titles = new VisualElement();
        var nameLbl = new Label(theme.displayName);
        nameLbl.AddToClassList("shop-item-title");
        var subLbl = new Label(theme.tagline);
        subLbl.AddToClassList("shop-item-sub");
        titles.Add(nameLbl);
        titles.Add(subLbl);
        top.Add(titles);
        card.Add(top);

        var btn = new Button();
        btn.AddToClassList("shop-action-btn");
        string labelText;
        if (equipped)
        {
            btn.AddToClassList("shop-action-btn--equipped");
            labelText = "ACTIVE THEME";
        }
        else if (owned)
        {
            btn.AddToClassList("shop-action-btn--equip");
            labelText = "APPLY THEME";
        }
        else
        {
            if (!affordable) btn.AddToClassList("shop-action-btn--locked");
            labelText = $"BUY · {theme.price} COINS";
        }

        var btnLbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
        btnLbl.AddToClassList("shop-action-label");
        btn.Add(btnLbl);

        string capturedId = theme.id;
        string capturedName = theme.displayName;
        btn.clicked += () =>
        {
            PlayClick();
            if (economy.TryBuyOrEquipTheme(capturedId))
            {
                CarOrThemeChanged?.Invoke();
                ShowToast($"THEME APPLIED: {capturedName}!");
            }
            else
            {
                ShowToast("NEED MORE COINS — RACE OR WATCH AD!");
            }
        };

        card.Add(btn);
        return card;
    }

    VisualElement BuildStatRow(string label, int valueOutOf10)
    {
        var row = new VisualElement();
        row.AddToClassList("stat-row");
        var nameLbl = new Label(label);
        nameLbl.AddToClassList("stat-name");
        var track = new VisualElement();
        track.AddToClassList("stat-track");
        var fill = new VisualElement();
        fill.AddToClassList("stat-fill");
        fill.style.width = Length.Percent(Mathf.Clamp(valueOutOf10, 1, 10) * 10f);
        track.Add(fill);
        row.Add(nameLbl);
        row.Add(track);
        return row;
    }

    // --- Daily Reward Logic ---
    void RebuildDailyCards()
    {
        if (dailyDaysRow == null || economy == null) return;
        dailyDaysRow.Clear();

        bool canClaim = economy.CanClaimDailyReward();
        int todayIdx = economy.GetCurrentDailyStreakIndex();

        for (int i = 0; i < PortalEconomyManager.DailyRewardAmounts.Length; i++)
        {
            var card = new VisualElement();
            card.AddToClassList("daily-day-card");
            if (i == PortalEconomyManager.DailyRewardAmounts.Length - 1)
                card.AddToClassList("daily-day-card--last");

            if (canClaim && i == todayIdx)
                card.AddToClassList("daily-day-card--today");
            else if (i < todayIdx || (!canClaim && i == todayIdx))
                card.AddToClassList("daily-day-card--claimed");

            var dayLbl = new Label($"DAY {i + 1}");
            dayLbl.AddToClassList("daily-day-num");
            var amtLbl = new Label($"+{PortalEconomyManager.DailyRewardAmounts[i]}");
            amtLbl.AddToClassList("daily-day-amount");
            card.Add(dayLbl);
            card.Add(amtLbl);
            dailyDaysRow.Add(card);
        }

        if (dailyClaimBtn != null) dailyClaimBtn.SetEnabled(canClaim);
        if (dailyClaimLabel != null)
        {
            dailyClaimLabel.text = canClaim
                ? $"CLAIM +{PortalEconomyManager.DailyRewardAmounts[todayIdx]} COINS"
                : "CLAIMED TODAY · COME BACK TOMORROW";
        }
    }

    void OnClaimDailyClicked()
    {
        if (economy == null) return;
        PlayClick();
        int claimed = economy.ClaimDailyReward();
        if (claimed > 0)
        {
            ShowToast($"+{claimed} DAILY COINS CLAIMED!");
            RebuildDailyCards();
        }
    }

    // --- Rewarded Ads Logic ---
    void OnDoubleCoinsAdClicked()
    {
        if (lastRaceCoinsDoubled || adManager == null || economy == null || lastRaceCoinsEarned <= 0) return;
        PlayClick();

        int bonus = lastRaceCoinsEarned;
        adManager.ShowRewardedAd($"DOUBLING +{bonus} COINS", success =>
        {
            if (!success) return;
            lastRaceCoinsDoubled = true;
            economy.AddCoins(bonus);
            if (doubleCoinsAdBtn != null)
            {
                doubleCoinsAdBtn.SetEnabled(false);
                doubleCoinsAdBtn.EnableInClassList("reward-ad-btn--done", true);
            }
            if (doubleCoinsLabel != null) doubleCoinsLabel.text = $"DOUBLED! (+{bonus * 2})";
            if (rewardEarnedLabel != null) rewardEarnedLabel.text = $"+{bonus * 2} COINS TOTAL!";
            ShowToast($"2X REWARD CLAIMED! +{bonus} COINS");
        });
    }

    void OnShopFreeCoinsAdClicked()
    {
        if (adManager == null || economy == null) return;
        PlayClick();

        int reward = adManager.shopRewardedCoins;
        adManager.ShowRewardedAd($"EARNING +{reward} FREE COINS", success =>
        {
            if (!success) return;
            economy.AddCoins(reward);
            ShowToast($"+{reward} FREE COINS ADDED!");
        });
    }

    void HandleSimulatedAdOverlay(bool visible, string heading, string sub, float remainingSec)
    {
        if (adBackdrop == null) return;
        adBackdrop.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (visible)
        {
            if (adHeadingLabel != null) adHeadingLabel.text = heading;
            if (adSubLabel != null) adSubLabel.text = sub;
            if (adTimerLabel != null) adTimerLabel.text = $"{Mathf.CeilToInt(remainingSec)}s";
        }
        NotifyModalState();
    }

    // --- Survey Logic ---
    void SelectStarRating(int rating)
    {
        selectedRating = Mathf.Clamp(rating, 1, 5);
        for (int i = 0; i < starBtns.Length; i++)
        {
            if (starBtns[i] != null)
                starBtns[i].EnableInClassList("star-btn--active", (i + 1) <= selectedRating);
        }
    }

    void ToggleSurveyChip(Button btn, string tag)
    {
        PlayClick();
        if (selectedSurveyTags.Contains(tag))
            selectedSurveyTags.Remove(tag);
        else
            selectedSurveyTags.Add(tag);

        btn.EnableInClassList("survey-chip--active", selectedSurveyTags.Contains(tag));
    }

    void OnSubmitSurveyClicked()
    {
        if (surveyManager == null) return;
        PlayClick();

        string comment = surveyCommentInput != null ? surveyCommentInput.value : string.Empty;
        int reward = surveyManager.SubmitSurvey(selectedRating, new List<string>(selectedSurveyTags), comment, economy);

        CloseAllModals();
        if (finishSurveyBtn != null) finishSurveyBtn.style.display = DisplayStyle.None;
        RefreshAllDisplays();
        ShowToast(reward > 0 ? $"THANKS! +{reward} BONUS COINS!" : "FEEDBACK SENT — THANK YOU!");
    }

    /// <summary>Themes all Portal UI bars, coin pills, modals, and reward docks to match the equipped theme.</summary>
    public void ApplyThemePalette(Color accentPrimary, Color accentSecondary, Color surfaceBg, bool isDefaultTheme)
    {
        if (root == null) return;

        Color primary = isDefaultTheme ? new Color(0.961f, 0.769f, 0f, 1f) : accentPrimary;
        Color secondary = isDefaultTheme ? new Color(0f, 0.898f, 1f, 1f) : accentSecondary;
        Color modalBg = isDefaultTheme
            ? new Color(0.067f, 0.086f, 0.133f, 1f)
            : new Color(Mathf.Clamp01(surfaceBg.r * 1.15f), Mathf.Clamp01(surfaceBg.g * 1.15f), Mathf.Clamp01(surfaceBg.b * 1.15f), 0.98f);

        foreach (var modal in root.Query<VisualElement>(className: "portal-modal").ToList())
        {
            modal.style.backgroundColor = modalBg;
            SetBorderColor(modal, primary);
        }

        foreach (var title in root.Query<Label>(className: "portal-modal-title").ToList())
            title.style.color = primary;

        foreach (var pill in root.Query<VisualElement>(className: "coin-pill").ToList())
            SetBorderColor(pill, primary);

        foreach (var val in root.Query<Label>(className: "coin-value").ToList())
            val.style.color = primary;

        foreach (var dot in root.Query<VisualElement>(className: "coin-dot").ToList())
            dot.style.backgroundColor = primary;

        if (openGarageBtn != null)
        {
            openGarageBtn.style.backgroundColor = primary;
            SetBorderColor(openGarageBtn, primary);
        }
        if (openSurveyBtn != null)
        {
            SetBorderColor(openSurveyBtn, secondary);
            if (surveyBtnLabel != null) surveyBtnLabel.style.color = secondary;
        }
        if (openDailyTrackBtn != null)
        {
            SetBorderColor(openDailyTrackBtn, secondary);
            if (dailyTrackBtnLabel != null) dailyTrackBtnLabel.style.color = secondary;
        }

        var dockCard = root.Q<VisualElement>(className: "reward-dock-card");
        if (dockCard != null)
        {
            dockCard.style.backgroundColor = modalBg;
            SetBorderColor(dockCard, primary);
        }
        if (rewardEarnedLabel != null) rewardEarnedLabel.style.color = primary;
        if (doubleCoinsAdBtn != null) doubleCoinsAdBtn.style.backgroundColor = secondary;
    }

    static void SetBorderColor(VisualElement el, Color col)
    {
        if (el == null) return;
        el.style.borderTopColor = col;
        el.style.borderRightColor = col;
        el.style.borderBottomColor = col;
        el.style.borderLeftColor = col;
    }
}
