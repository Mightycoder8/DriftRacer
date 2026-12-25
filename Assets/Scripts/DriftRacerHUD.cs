using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Pure UI Toolkit controller for DriftRacer.
/// Queries elements from DriftRacerHUD.uxml and exposes clean update methods for RaceManager.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class DriftRacerHUD : MonoBehaviour
{
    [Header("Style & Font")]
    public StyleSheet hudStyleSheet;
    public Font hudFont;

    [Header("Panel Settings")]
    [Tooltip("Keep off if you want to tune DriftRacerPanelSettings manually in the Inspector.")]
    public bool applyDefaultPanelSettings = true;

    public event Action PauseClicked;
    public event Action ResumeClicked;
    public event Action RetryClicked;
    public event Action NextTrackClicked;
    public event Action HomeClicked;

    private UIDocument uiDocument;
    private VisualElement root;

    // Top bar
    private Label lapLabel;
    private Label cpLabel;
    private Label timerLabel;
    private Label targetLabel;
    private Button pauseButton;

    // Start lights
    private VisualElement startLights;
    private readonly List<VisualElement> lamps = new List<VisualElement>();
    private Label goLabel;

    // Split toast
    private VisualElement splitToast;
    private Label splitTag;
    private Label splitDelta;

    // Speedometer
    private VisualElement speedRoot;
    private readonly List<VisualElement> speedSegments = new List<VisualElement>();
    private Label speedValue;

    // Pause overlay
    private VisualElement pauseOverlay;
    private Label pauseTrackLabel;
    private Button resumeButton;
    private Button pauseRestartButton;
    private Button pauseHomeButton;

    // Finish overlay
    private VisualElement finishOverlay;
    private Label finishTitle;
    private Label finishTime;
    private Label finishDelta;
    private Label finishTrack;
    private Label medalLabel;
    private VisualElement medalBronze;
    private VisualElement medalSilver;
    private VisualElement medalGold;
    private Label medalBronzeText;
    private Label medalSilverText;
    private Label medalGoldText;
    private Button retryButton;
    private Button nextButton;
    private Button finishHomeButton;

    private bool initialized;
    private bool buttonsBound;

    void Awake()
    {
        uiDocument = GetComponent<UIDocument>();
        EnsurePanelSettings();
        BindUI();
    }

    void OnEnable()
    {
        if (!initialized) BindUI();
    }

    void OnDisable()
    {
        UnbindButtons();
        initialized = false;
    }

    void OnDestroy()
    {
        UnbindButtons();
    }

    void EnsurePanelSettings()
    {
        if (!applyDefaultPanelSettings || uiDocument == null) return;
        if (uiDocument.panelSettings != null)
        {
            uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            uiDocument.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            uiDocument.panelSettings.match = 0.5f;
        }
    }

    void BindUI()
    {
        if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null) return;

        root = uiDocument.rootVisualElement;
        if (root == null) return;

        if (hudStyleSheet != null && !root.styleSheets.Contains(hudStyleSheet))
            root.styleSheets.Add(hudStyleSheet);

        // Guarantee full-screen layout even when UIDocument's TemplateContainer defaults to auto height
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

        if (hudFont != null)
        {
            var fontDef = FontDefinition.FromFont(hudFont);
            root.style.unityFontDefinition = fontDef;
            root.style.unityFont = hudFont;
        }

        UnbindButtons();

        lapLabel = root.Q<Label>("lap-label");
        cpLabel = root.Q<Label>("cp-label");
        timerLabel = root.Q<Label>("timer-label");
        targetLabel = root.Q<Label>("target-label");
        pauseButton = root.Q<Button>("pause-btn");

        startLights = root.Q<VisualElement>("start-lights");
        lamps.Clear();
        for (int i = 0; i < 3; i++)
        {
            var lamp = root.Q<VisualElement>($"lamp-{i}");
            if (lamp != null) lamps.Add(lamp);
        }
        goLabel = root.Q<Label>("go-label");

        splitToast = root.Q<VisualElement>("split-toast");
        splitTag = root.Q<Label>("split-tag");
        splitDelta = root.Q<Label>("split-delta");

        speedRoot = root.Q<VisualElement>("speedometer") ?? root.Q<VisualElement>("speed-root");
        speedSegments.Clear();
        root.Query<VisualElement>(className: "speed-seg").ToList(speedSegments);
        speedValue = root.Q<Label>("speed-value");

        pauseOverlay = root.Q<VisualElement>("pause-overlay");
        pauseTrackLabel = root.Q<Label>("pause-track-label");
        resumeButton = root.Q<Button>("resume-btn");
        pauseRestartButton = root.Q<Button>("pause-restart-btn");
        pauseHomeButton = root.Q<Button>("pause-home-btn");

        finishOverlay = root.Q<VisualElement>("finish-overlay");
        finishTitle = root.Q<Label>("finish-title");
        finishTime = root.Q<Label>("finish-time");
        finishDelta = root.Q<Label>("finish-delta");
        finishTrack = root.Q<Label>("finish-track");
        medalLabel = root.Q<Label>("medal-label");
        medalBronze = root.Q<VisualElement>("medal-bronze");
        medalSilver = root.Q<VisualElement>("medal-silver");
        medalGold = root.Q<VisualElement>("medal-gold");
        medalBronzeText = root.Q<Label>("medal-bronze-text");
        medalSilverText = root.Q<Label>("medal-silver-text");
        medalGoldText = root.Q<Label>("medal-gold-text");
        retryButton = root.Q<Button>("retry-btn");
        nextButton = root.Q<Button>("next-btn");
        finishHomeButton = root.Q<Button>("finish-home-btn") ?? root.Q<Button>("home-btn");

        BindButtons();

        ResetForNewRace(0f);
        initialized = true;
    }

    void BindButtons()
    {
        if (buttonsBound) return;
        if (pauseButton != null) pauseButton.clicked += HandlePauseClicked;
        if (resumeButton != null) resumeButton.clicked += HandleResumeClicked;
        if (pauseRestartButton != null) pauseRestartButton.clicked += HandleRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked += HandleHomeClicked;
        if (retryButton != null) retryButton.clicked += HandleRetryClicked;
        if (nextButton != null) nextButton.clicked += HandleNextClicked;
        if (finishHomeButton != null) finishHomeButton.clicked += HandleHomeClicked;
        buttonsBound = true;
    }

    void UnbindButtons()
    {
        if (!buttonsBound) return;
        if (pauseButton != null) pauseButton.clicked -= HandlePauseClicked;
        if (resumeButton != null) resumeButton.clicked -= HandleResumeClicked;
        if (pauseRestartButton != null) pauseRestartButton.clicked -= HandleRetryClicked;
        if (pauseHomeButton != null) pauseHomeButton.clicked -= HandleHomeClicked;
        if (retryButton != null) retryButton.clicked -= HandleRetryClicked;
        if (nextButton != null) nextButton.clicked -= HandleNextClicked;
        if (finishHomeButton != null) finishHomeButton.clicked -= HandleHomeClicked;
        buttonsBound = false;
    }

    void HandlePauseClicked() => PauseClicked?.Invoke();
    void HandleResumeClicked() => ResumeClicked?.Invoke();
    void HandleRetryClicked() => RetryClicked?.Invoke();
    void HandleNextClicked() => NextTrackClicked?.Invoke();
    void HandleHomeClicked() => HomeClicked?.Invoke();

    public void ResetForNewRace(float targetSeconds)
    {
        HideFinish();
        HideSplitToast();
        ShowPause(false, string.Empty);
        SetTimer(0f);
        SetTargetTime("GOLD", targetSeconds);
        SetSpeed(0f, 1f);
        SetPauseButtonVisible(true);
    }

    public void SetRaceActive(bool active)
    {
        if (!active)
        {
            HideSplitToast();
            SetSpeed(0f, 1f);
        }
        if (speedRoot != null)
            speedRoot.EnableInClassList("hidden", !active);
    }

    public void SetLapInfo(int levelNumber, int passedCheckpoints, int totalCheckpoints)
    {
        if (lapLabel != null) lapLabel.text = "1/1";
        if (cpLabel != null) cpLabel.text = $"LV {levelNumber} · CP {passedCheckpoints}/{totalCheckpoints}";
    }

    public void SetTimer(float seconds)
    {
        if (timerLabel != null) timerLabel.text = $"{seconds:0.000}";
    }

    public void SetTargetTime(string prefix, float seconds)
    {
        if (targetLabel != null) targetLabel.text = $"{prefix} {seconds:0.000}";
    }

    public void SetSpeed(float kph, float maxKph)
    {
        float clampedKph = Mathf.Max(0f, kph);
        if (speedValue != null)
            speedValue.text = Mathf.RoundToInt(clampedKph).ToString();

        int total = speedSegments.Count;
        if (total == 0) return;

        float ratio = maxKph > 0.01f ? Mathf.Clamp01(clampedKph / maxKph) : 0f;
        int litCount = clampedKph <= 0.01f ? 0 : Mathf.RoundToInt(ratio * total);

        for (int i = 0; i < total; i++)
        {
            var seg = speedSegments[i];
            bool lit = i < litCount;
            bool peak = lit && i >= total - 3;
            seg.EnableInClassList("speed-seg-active", lit && !peak);
            seg.EnableInClassList("speed-seg-peak", peak);
        }
    }

    public void ShowStartLights(int litCount, bool isGo)
    {
        if (startLights != null) startLights.RemoveFromClassList("hidden");

        for (int i = 0; i < lamps.Count; i++)
        {
            var lamp = lamps[i];
            lamp.EnableInClassList("lamp-red", !isGo && i < litCount);
            lamp.EnableInClassList("lamp-go", isGo);
        }

        if (goLabel != null)
            goLabel.text = isGo ? "GO" : string.Empty;
    }

    public void HideStartLights()
    {
        if (startLights != null) startLights.AddToClassList("hidden");
        foreach (var lamp in lamps)
        {
            lamp.RemoveFromClassList("lamp-red");
            lamp.RemoveFromClassList("lamp-go");
        }
        if (goLabel != null) goLabel.text = string.Empty;
    }

    public void ShowSplitToast(int splitNumber, float deltaSeconds)
    {
        if (splitToast == null) return;
        splitToast.RemoveFromClassList("hidden");

        if (splitTag != null)
            splitTag.text = $"SPLIT {splitNumber}";

        if (splitDelta != null)
        {
            bool ahead = deltaSeconds <= 0f;
            splitDelta.text = ahead ? $"{deltaSeconds:0.000}s" : $"+{deltaSeconds:0.000}s";
            splitDelta.EnableInClassList("split-ahead", ahead);
            splitDelta.EnableInClassList("split-behind", !ahead);
        }
    }

    public void HideSplitToast()
    {
        if (splitToast != null) splitToast.AddToClassList("hidden");
    }

    public void ShowPause(bool visible, string trackLabel)
    {
        if (pauseOverlay == null) return;
        pauseOverlay.EnableInClassList("hidden", !visible);
        if (pauseTrackLabel != null)
            pauseTrackLabel.text = (trackLabel ?? string.Empty).ToUpper();
    }

    public void ShowFinish(
        bool isNewBest,
        float finalTime,
        string vsPbText,
        bool vsPbAhead,
        string trackLabel,
        bool earnedBronze,
        bool earnedSilver,
        bool earnedGold)
    {
        SetRaceActive(false);
        HideStartLights();
        ShowPause(false, string.Empty);
        SetPauseButtonVisible(false);

        if (finishOverlay != null) finishOverlay.RemoveFromClassList("hidden");

        if (finishTitle != null)
        {
            finishTitle.text = isNewBest ? "NEW BEST" : "FINISHED";
            finishTitle.EnableInClassList("finish-title-best", isNewBest);
        }

        if (finishTime != null)
            finishTime.text = $"{finalTime:0.000}s";

        if (finishDelta != null)
        {
            finishDelta.text = vsPbText;
            finishDelta.EnableInClassList("accent-teal", vsPbAhead);
            finishDelta.EnableInClassList("accent-coral", !vsPbAhead);
        }

        if (finishTrack != null)
            finishTrack.text = (trackLabel ?? string.Empty).ToUpper();

        bool topGold = earnedGold;
        bool topSilver = !earnedGold && earnedSilver;
        bool topBronze = !earnedGold && !earnedSilver && earnedBronze;

        if (medalLabel != null)
        {
            medalLabel.text = topGold ? "GOLD" : topSilver ? "SILVER" : topBronze ? "BRONZE" : "NONE";
            medalLabel.EnableInClassList("medal-name-gold", topGold);
            medalLabel.EnableInClassList("medal-name-silver", topSilver);
            medalLabel.EnableInClassList("medal-name-bronze", topBronze);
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
    }

    public void HideFinish()
    {
        if (finishOverlay != null) finishOverlay.AddToClassList("hidden");
    }

    public void SetPauseButtonVisible(bool visible)
    {
        if (pauseButton != null)
            pauseButton.EnableInClassList("hidden", !visible);
    }
}