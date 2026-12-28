using System;
using UnityEngine;

/// <summary>
/// Full commercial progression & economy manager for DriftRacer Portal Edition:
/// Coins, 5 unlockable cars with distinct arcade handling, 4 unlockable circuit themes,
/// 5-day Daily Reward streak, and milestone achievements — all persisted in PlayerPrefs.
/// </summary>
public class PortalEconomyManager : MonoBehaviour
{
    [Serializable]
    public struct CarSpec
    {
        public string id;
        public string displayName;
        public string archetype;
        public int price;
        public Color bodyTint;
        public Color trailColor;
        public float maxSpeed;
        public float acceleration;
        public float turnSpeed;
        public float cornerDriftGrip;
        public float driftChargeTime;
        public float boostImpulse;
        public int statSpeed;  // 1..10 display bar
        public int statDrift;  // 1..10 display bar
        public int statBoost;  // 1..10 display bar
    }

    [Serializable]
    public struct ThemeSpec
    {
        public string id;
        public string displayName;
        public string tagline;
        public int price;
        public Color backdropColor;
        public Color roadColor;
        public Color curbPrimary;
        public Color curbSecondary;
        public Color runoffColor;
        public Color gridColor;
        public Color previewSwatchA;
        public Color previewSwatchB;
    }

    [Serializable]
    public struct RaceRewardBreakdown
    {
        public int baseCoins;
        public int medalCoins;
        public int pbCoins;
        public int driftCoins;
        public int milestoneCoins;
        public string milestoneLabel;
        public int TotalCoins => baseCoins + medalCoins + pbCoins + driftCoins + milestoneCoins;
    }

    private const string KeyCoins = "KXR_Portal_Coins";
    private const string KeySelectedCar = "KXR_Portal_SelectedCar";
    private const string KeySelectedTheme = "KXR_Portal_SelectedTheme";
    private const string KeyCarOwnedPrefix = "KXR_Portal_CarOwned_";
    private const string KeyThemeOwnedPrefix = "KXR_Portal_ThemeOwned_";
    private const string KeyDailyLastDate = "KXR_Portal_DailyLastDate";
    private const string KeyDailyStreak = "KXR_Portal_DailyStreak";
    private const string KeyTotalRaces = "KXR_Portal_TotalRaces";
    private const string KeyTotalGolds = "KXR_Portal_TotalGolds";
    private const string KeyMilestonePrefix = "KXR_Portal_Mile_";

    public static readonly int[] DailyRewardAmounts = { 100, 150, 250, 400, 600 };

    public CarSpec[] Cars { get; private set; }
    public ThemeSpec[] Themes { get; private set; }

    public int Coins { get; private set; }
    public string SelectedCarId { get; private set; }
    public string SelectedThemeId { get; private set; }
    public int TotalRacesPlayed { get; private set; }
    public int TotalGoldsEarned { get; private set; }

    public event Action EconomyChanged;

    void Awake()
    {
        BuildCatalogs();
        LoadState();
    }

    void BuildCatalogs()
    {
        Cars = new[]
        {
            new CarSpec
            {
                id = "apex_gt",
                displayName = "APEX GT",
                archetype = "BALANCED RACER",
                price = 0,
                bodyTint = Color.white, // Uses native sunset-orange & yellow HD sprite
                trailColor = new Color(0f, 0.898f, 1f, 0.85f),
                maxSpeed = 16.0f,
                acceleration = 22.0f,
                turnSpeed = 200f,
                cornerDriftGrip = 0.88f,
                driftChargeTime = 0.85f,
                boostImpulse = 9.5f,
                statSpeed = 7, statDrift = 7, statBoost = 7
            },
            new CarSpec
            {
                id = "frost_pulse",
                displayName = "FROST PULSE",
                archetype = "GRIP SPECIALIST",
                price = 250,
                bodyTint = new Color(0.55f, 0.92f, 1.0f, 1f),
                trailColor = new Color(0.35f, 0.96f, 1f, 0.88f),
                maxSpeed = 16.3f,
                acceleration = 24.5f,
                turnSpeed = 212f,
                cornerDriftGrip = 0.84f,
                driftChargeTime = 0.82f,
                boostImpulse = 9.8f,
                statSpeed = 8, statDrift = 8, statBoost = 7
            },
            new CarSpec
            {
                id = "solar_drift",
                displayName = "SOLAR DRIFT",
                archetype = "FAST TURBO CHARGE",
                price = 500,
                bodyTint = new Color(1.0f, 0.92f, 0.35f, 1f),
                trailColor = new Color(0.961f, 0.769f, 0f, 0.90f),
                maxSpeed = 16.2f,
                acceleration = 23.0f,
                turnSpeed = 218f,
                cornerDriftGrip = 0.91f,
                driftChargeTime = 0.66f,
                boostImpulse = 10.6f,
                statSpeed = 7, statDrift = 10, statBoost = 9
            },
            new CarSpec
            {
                id = "venom_v8",
                displayName = "VENOM V8",
                archetype = "TOP SPEED BEAST",
                price = 850,
                bodyTint = new Color(0.42f, 1.0f, 0.62f, 1f),
                trailColor = new Color(0.133f, 0.92f, 0.45f, 0.88f),
                maxSpeed = 17.2f,
                acceleration = 24.0f,
                turnSpeed = 205f,
                cornerDriftGrip = 0.87f,
                driftChargeTime = 0.78f,
                boostImpulse = 11.2f,
                statSpeed = 10, statDrift = 8, statBoost = 9
            },
            new CarSpec
            {
                id = "phantom_x",
                displayName = "PHANTOM X",
                archetype = "PRO HYPER DRIFT",
                price = 1400,
                bodyTint = new Color(1.0f, 0.48f, 0.86f, 1f),
                trailColor = new Color(1.0f, 0.22f, 0.58f, 0.92f),
                maxSpeed = 17.5f,
                acceleration = 25.5f,
                turnSpeed = 222f,
                cornerDriftGrip = 0.90f,
                driftChargeTime = 0.62f,
                boostImpulse = 11.8f,
                statSpeed = 10, statDrift = 10, statBoost = 10
            }
        };

        Themes = new[]
        {
            new ThemeSpec
            {
                id = "midnight",
                displayName = "MIDNIGHT CIRCUIT",
                tagline = "CLASSIC NIGHT GP",
                price = 0,
                backdropColor = new Color(0.043f, 0.067f, 0.118f, 1f),
                roadColor = new Color(0.137f, 0.157f, 0.200f, 1f),
                curbPrimary = new Color(0.851f, 0.169f, 0.169f, 1f),
                curbSecondary = new Color(0.957f, 0.965f, 0.973f, 1f),
                runoffColor = new Color(0.075f, 0.102f, 0.165f, 1f),
                gridColor = new Color(0.15f, 0.20f, 0.30f, 0.24f),
                previewSwatchA = new Color(0.043f, 0.067f, 0.118f, 1f),
                previewSwatchB = new Color(0.851f, 0.169f, 0.169f, 1f)
            },
            new ThemeSpec
            {
                id = "neon_tokyo",
                displayName = "NEON TOKYO",
                tagline = "CYBER SYNTHWAVE NIGHT",
                price = 350,
                backdropColor = new Color(0.039f, 0.024f, 0.110f, 1f),
                roadColor = new Color(0.102f, 0.090f, 0.180f, 1f),
                curbPrimary = new Color(1.0f, 0.18f, 0.58f, 1f),
                curbSecondary = new Color(0.0f, 0.898f, 1.0f, 1f),
                runoffColor = new Color(0.068f, 0.045f, 0.160f, 1f),
                gridColor = new Color(0.65f, 0.18f, 0.85f, 0.28f),
                previewSwatchA = new Color(1.0f, 0.18f, 0.58f, 1f),
                previewSwatchB = new Color(0.0f, 0.898f, 1.0f, 1f)
            },
            new ThemeSpec
            {
                id = "desert_sunset",
                displayName = "DESERT SUNSET",
                tagline = "CANYON GOLDEN HOUR",
                price = 600,
                backdropColor = new Color(0.165f, 0.078f, 0.090f, 1f),
                roadColor = new Color(0.196f, 0.153f, 0.165f, 1f),
                curbPrimary = new Color(0.961f, 0.769f, 0.0f, 1f),
                curbSecondary = new Color(0.918f, 0.345f, 0.047f, 1f),
                runoffColor = new Color(0.245f, 0.125f, 0.110f, 1f),
                gridColor = new Color(0.96f, 0.62f, 0.25f, 0.20f),
                previewSwatchA = new Color(0.918f, 0.345f, 0.047f, 1f),
                previewSwatchB = new Color(0.961f, 0.769f, 0.0f, 1f)
            },
            new ThemeSpec
            {
                id = "arctic_glacier",
                displayName = "ARCTIC GLACIER",
                tagline = "FROSTED ALPINE TRACK",
                price = 900,
                backdropColor = new Color(0.031f, 0.114f, 0.169f, 1f),
                roadColor = new Color(0.125f, 0.204f, 0.267f, 1f),
                curbPrimary = new Color(0.220f, 0.741f, 0.973f, 1f),
                curbSecondary = new Color(0.969f, 0.984f, 1.0f, 1f),
                runoffColor = new Color(0.065f, 0.168f, 0.235f, 1f),
                gridColor = new Color(0.45f, 0.85f, 1.0f, 0.24f),
                previewSwatchA = new Color(0.220f, 0.741f, 0.973f, 1f),
                previewSwatchB = new Color(0.969f, 0.984f, 1.0f, 1f)
            }
        };
    }

    void LoadState()
    {
        Coins = PlayerPrefs.GetInt(KeyCoins, 100); // Starter welcome bonus
        SelectedCarId = PlayerPrefs.GetString(KeySelectedCar, Cars[0].id);
        SelectedThemeId = PlayerPrefs.GetString(KeySelectedTheme, Themes[0].id);
        TotalRacesPlayed = PlayerPrefs.GetInt(KeyTotalRaces, 0);
        TotalGoldsEarned = PlayerPrefs.GetInt(KeyTotalGolds, 0);

        if (!IsCarOwned(SelectedCarId)) SelectedCarId = Cars[0].id;
        if (!IsThemeOwned(SelectedThemeId)) SelectedThemeId = Themes[0].id;
    }

    public bool IsCarOwned(string carId)
    {
        if (carId == Cars[0].id) return true;
        return PlayerPrefs.GetInt(KeyCarOwnedPrefix + carId, 0) == 1;
    }

    public bool IsThemeOwned(string themeId)
    {
        if (themeId == Themes[0].id) return true;
        return PlayerPrefs.GetInt(KeyThemeOwnedPrefix + themeId, 0) == 1;
    }

    public CarSpec GetSelectedCar()
    {
        for (int i = 0; i < Cars.Length; i++)
            if (Cars[i].id == SelectedCarId) return Cars[i];
        return Cars[0];
    }

    public ThemeSpec GetSelectedTheme()
    {
        for (int i = 0; i < Themes.Length; i++)
            if (Themes[i].id == SelectedThemeId) return Themes[i];
        return Themes[0];
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;
        Coins += amount;
        PlayerPrefs.SetInt(KeyCoins, Coins);
        PlayerPrefs.Save();
        EconomyChanged?.Invoke();
    }

    public bool TryBuyOrEquipCar(string carId)
    {
        int idx = -1;
        for (int i = 0; i < Cars.Length; i++)
            if (Cars[i].id == carId) { idx = i; break; }
        if (idx < 0) return false;

        if (!IsCarOwned(carId))
        {
            int price = Cars[idx].price;
            if (Coins < price) return false;
            Coins -= price;
            PlayerPrefs.SetInt(KeyCoins, Coins);
            PlayerPrefs.SetInt(KeyCarOwnedPrefix + carId, 1);
        }

        SelectedCarId = carId;
        PlayerPrefs.SetString(KeySelectedCar, SelectedCarId);
        PlayerPrefs.Save();
        EconomyChanged?.Invoke();
        return true;
    }

    public bool TryBuyOrEquipTheme(string themeId)
    {
        int idx = -1;
        for (int i = 0; i < Themes.Length; i++)
            if (Themes[i].id == themeId) { idx = i; break; }
        if (idx < 0) return false;

        if (!IsThemeOwned(themeId))
        {
            int price = Themes[idx].price;
            if (Coins < price) return false;
            Coins -= price;
            PlayerPrefs.SetInt(KeyCoins, Coins);
            PlayerPrefs.SetInt(KeyThemeOwnedPrefix + themeId, 1);
        }

        SelectedThemeId = themeId;
        PlayerPrefs.SetString(KeySelectedTheme, SelectedThemeId);
        PlayerPrefs.Save();
        EconomyChanged?.Invoke();
        return true;
    }

    public RaceRewardBreakdown AwardRaceCoins(bool earnedBronze, bool earnedSilver, bool earnedGold, bool isNewBest, int driftScore, bool isTutorial)
    {
        TotalRacesPlayed++;
        PlayerPrefs.SetInt(KeyTotalRaces, TotalRacesPlayed);

        if (earnedGold && !isTutorial)
        {
            TotalGoldsEarned++;
            PlayerPrefs.SetInt(KeyTotalGolds, TotalGoldsEarned);
        }

        var breakdown = new RaceRewardBreakdown
        {
            baseCoins = isTutorial ? 75 : 30,
            medalCoins = isTutorial ? 0 : (earnedGold ? 120 : earnedSilver ? 60 : earnedBronze ? 25 : 0),
            pbCoins = (!isTutorial && isNewBest) ? 50 : 0,
            driftCoins = Mathf.Clamp(driftScore / 140, 0, 80),
            milestoneCoins = 0,
            milestoneLabel = string.Empty
        };

        // Check one-time milestone achievements
        if (earnedGold && !isTutorial && TryClaimMilestone("first_gold"))
        {
            breakdown.milestoneCoins += 150;
            breakdown.milestoneLabel = "MILESTONE: FIRST GOLD (+150)";
        }
        else if (TotalRacesPlayed >= 5 && TryClaimMilestone("five_races"))
        {
            breakdown.milestoneCoins += 120;
            breakdown.milestoneLabel = "MILESTONE: 5 RACES (+120)";
        }
        else if (driftScore >= 4000 && TryClaimMilestone("drift_king"))
        {
            breakdown.milestoneCoins += 150;
            breakdown.milestoneLabel = "MILESTONE: DRIFT KING (+150)";
        }

        AddCoins(breakdown.TotalCoins);
        return breakdown;
    }

    bool TryClaimMilestone(string id)
    {
        string key = KeyMilestonePrefix + id;
        if (PlayerPrefs.GetInt(key, 0) == 1) return false;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        return true;
    }

    // --- Daily Login Streak Reward ---
    public bool CanClaimDailyReward()
    {
        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        return PlayerPrefs.GetString(KeyDailyLastDate, string.Empty) != today;
    }

    public int GetCurrentDailyStreakIndex()
    {
        int streak = PlayerPrefs.GetInt(KeyDailyStreak, 0);
        return Mathf.Clamp(streak % DailyRewardAmounts.Length, 0, DailyRewardAmounts.Length - 1);
    }

    public int ClaimDailyReward()
    {
        if (!CanClaimDailyReward()) return 0;

        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        string yesterday = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        string lastDate = PlayerPrefs.GetString(KeyDailyLastDate, string.Empty);

        int streak = PlayerPrefs.GetInt(KeyDailyStreak, 0);
        if (lastDate != yesterday && !string.IsNullOrEmpty(lastDate))
            streak = 0;

        int dayIndex = streak % DailyRewardAmounts.Length;
        int reward = DailyRewardAmounts[dayIndex];

        PlayerPrefs.SetString(KeyDailyLastDate, today);
        PlayerPrefs.SetInt(KeyDailyStreak, streak + 1);
        PlayerPrefs.Save();

        AddCoins(reward);
        return reward;
    }
}
