using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Portal-ready Ad & Gameplay Lifecycle Manager for DriftRacer Portal Edition.
/// Handles mid-roll interstitial pacing, rewarded video ads (2x Coins / Free Shop Coins),
/// audio muting, timescale pausing, and portal gameplayStart/gameplayStop/happytime hooks.
/// Includes a built-in simulated ad preview so the full ad flow works in Editor & GitHub Pages
/// until you drop in CrazyGames / Poki / Yandex SDKs.
/// </summary>
public class PortalAdManager : MonoBehaviour
{
    public enum AdProvider
    {
        SimulatedPreview,
        CrazyGames,
        Poki,
        YandexGames
    }

    [Header("Portal Ad Settings")]
    [Tooltip("Disable during CrazyGames Basic Launch (monetization off); enable with official CrazyGames SDK for Full Launch.")]
    public bool adsEnabled = true;
    public AdProvider activeProvider = AdProvider.SimulatedPreview;
    public int racesPerMidrollAd = 3;
    public float minSecondsBetweenMidrolls = 75f;
    public float simulatedMidrollDuration = 2.5f;
    public float simulatedRewardedDuration = 3.5f;
    public int shopRewardedCoins = 150;

    public event Action<bool, string, string, float> SimulatedAdOverlayChanged;

    public bool IsAdPlaying { get; private set; }
    private int racesSinceLastAd;
    private float lastMidrollUnscaledTime = -999f;
    private float savedAudioVolume = 1f;
    private float savedTimeScale = 1f;

    public void NotifyGameplayStart()
    {
        // Hook for CrazySDK.Game.GameplayStart() / PokiSDK.Instance.gameplayStart()
        Debug.Log($"[PortalAdManager] GameplayStart ({activeProvider})");
    }

    public void NotifyGameplayStop()
    {
        // Hook for CrazySDK.Game.GameplayStop() / PokiSDK.Instance.gameplayStop()
        Debug.Log($"[PortalAdManager] GameplayStop ({activeProvider})");
    }

    public void NotifyHappyTime()
    {
        // Hook for CrazySDK.Game.HappyTime() on Gold Medal / New Best / Challenge Win
        Debug.Log($"[PortalAdManager] HappyTime ({activeProvider})");
    }

    /// <summary>Called after a non-tutorial race finishes. Shows a mid-roll only if pacing allows.</summary>
    public bool ShouldTriggerMidrollAfterRace()
    {
        if (!adsEnabled) return false;
        racesSinceLastAd++;
        bool enoughRaces = racesSinceLastAd >= Mathf.Max(1, racesPerMidrollAd);
        bool cooldownClear = (Time.unscaledTime - lastMidrollUnscaledTime) >= minSecondsBetweenMidrolls;
        return enoughRaces && cooldownClear && !IsAdPlaying;
    }

    public void ShowMidrollAd(Action onFinished = null)
    {
        if (!adsEnabled || IsAdPlaying)
        {
            onFinished?.Invoke();
            return;
        }

        racesSinceLastAd = 0;
        lastMidrollUnscaledTime = Time.unscaledTime;
        StartCoroutine(RunAdRoutine(isRewarded: false, "SPONSORED BREAK", "RESUMING RACE IN", simulatedMidrollDuration, _ => onFinished?.Invoke()));
    }

    public void ShowRewardedAd(string rewardLabel, Action<bool> onRewardResult)
    {
        if (!adsEnabled || IsAdPlaying)
        {
            onRewardResult?.Invoke(false);
            return;
        }

        StartCoroutine(RunAdRoutine(isRewarded: true, "REWARDED VIDEO", rewardLabel, simulatedRewardedDuration, onRewardResult));
    }

    IEnumerator RunAdRoutine(bool isRewarded, string heading, string subtitle, float simDuration, Action<bool> callback)
    {
        IsAdPlaying = true;
        NotifyGameplayStop();

        savedAudioVolume = AudioListener.volume;
        savedTimeScale = Time.timeScale;
        AudioListener.volume = 0f;
        Time.timeScale = 0f;

        // Note: When integrating CrazyGames / Poki / Yandex SDKs, dispatch to the native SDK here
        // and invoke the finish block inside the SDK's adFinished / adError callbacks.
        float remaining = Mathf.Max(1f, simDuration);
        while (remaining > 0f)
        {
            SimulatedAdOverlayChanged?.Invoke(true, heading, subtitle, remaining);
            remaining -= Time.unscaledDeltaTime;
            yield return null;
        }

        SimulatedAdOverlayChanged?.Invoke(false, string.Empty, string.Empty, 0f);

        AudioListener.volume = savedAudioVolume;
        Time.timeScale = savedTimeScale > 0.01f ? savedTimeScale : 1f;
        IsAdPlaying = false;

        // Reset midroll counter after watching a rewarded ad so players aren't double-ad'd
        if (isRewarded)
        {
            racesSinceLastAd = 0;
            lastMidrollUnscaledTime = Time.unscaledTime;
        }

        callback?.Invoke(true);
    }
}
