using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Unified persistent save system for DriftRacer (Desktop, Mobile & WebGL via PlayerPrefs/IndexedDB).
/// Automatically persists campaign level, highest unlocked level, per-level PB times, checkpoint splits,
/// PB ghost replays, medals, tutorial status, and audio mute preference across sessions.
/// </summary>
public static class GameSaveManager
{
    private const string KeyCurrentLevel = "DriftRacer_CurrentLevel";
    private const string KeyHighestLevel = "DriftRacer_HighestLevel";
    private const string KeyTutorialDone = "DriftRacer_TutorialCompleted";
    private const string KeyAudioMuted = "DriftRacer_AudioMuted";
    private const string KeyBestTimePrefix = "DriftRacer_BestTime_Lv";
    private const string KeyBestMedalPrefix = "DriftRacer_BestMedal_Lv";
    private const string KeyBestSplitsPrefix = "DriftRacer_BestSplits_Lv";
    private const string KeyBestGhostPrefix = "DriftRacer_BestGhost_Lv";

    public static int CurrentLevel
    {
        get => Mathf.Max(0, PlayerPrefs.GetInt(KeyCurrentLevel, 0));
        set
        {
            int clamped = Mathf.Max(0, value);
            PlayerPrefs.SetInt(KeyCurrentLevel, clamped);
            if (clamped > HighestUnlockedLevel)
                PlayerPrefs.SetInt(KeyHighestLevel, clamped);
            PlayerPrefs.Save();
        }
    }

    public static int HighestUnlockedLevel
    {
        get => Mathf.Max(CurrentLevel, PlayerPrefs.GetInt(KeyHighestLevel, 0));
        set
        {
            int clamped = Mathf.Max(0, value);
            if (clamped > PlayerPrefs.GetInt(KeyHighestLevel, 0))
            {
                PlayerPrefs.SetInt(KeyHighestLevel, clamped);
                PlayerPrefs.Save();
            }
        }
    }

    public static bool TutorialCompleted
    {
        get => PlayerPrefs.GetInt(KeyTutorialDone, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyTutorialDone, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool AudioMuted
    {
        get => PlayerPrefs.GetInt(KeyAudioMuted, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyAudioMuted, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static float LoadBestTime(string trackSuffix)
    {
        string key = KeyBestTimePrefix + trackSuffix;
        return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key, float.MaxValue) : float.MaxValue;
    }

    public static int LoadBestMedal(string trackSuffix)
    {
        return PlayerPrefs.GetInt(KeyBestMedalPrefix + trackSuffix, 0);
    }

    public static void SaveTrackResult(string trackSuffix, float bestTime, int medalTier, float[] bestSplits)
    {
        string timeKey = KeyBestTimePrefix + trackSuffix;
        string medalKey = KeyBestMedalPrefix + trackSuffix;

        float savedBest = PlayerPrefs.HasKey(timeKey) ? PlayerPrefs.GetFloat(timeKey, float.MaxValue) : float.MaxValue;
        bool improvedTime = bestTime < savedBest;
        if (improvedTime)
        {
            PlayerPrefs.SetFloat(timeKey, bestTime);
            SaveBestSplits(trackSuffix, bestSplits);
        }

        int savedMedal = PlayerPrefs.GetInt(medalKey, 0);
        if (medalTier > savedMedal)
            PlayerPrefs.SetInt(medalKey, medalTier);

        PlayerPrefs.Save();
    }

    public static void SaveBestSplits(string trackSuffix, float[] splits)
    {
        if (splits == null || splits.Length == 0) return;
        var sb = new StringBuilder(splits.Length * 8);
        for (int i = 0; i < splits.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(splits[i].ToString("F3", CultureInfo.InvariantCulture));
        }
        PlayerPrefs.SetString(KeyBestSplitsPrefix + trackSuffix, sb.ToString());
    }

    public static float[] LoadBestSplits(string trackSuffix)
    {
        string raw = PlayerPrefs.GetString(KeyBestSplitsPrefix + trackSuffix, string.Empty);
        if (string.IsNullOrEmpty(raw)) return null;

        string[] parts = raw.Split(',');
        float[] result = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]))
                return null;
        }
        return result;
    }

    public static void SaveBestGhost(string trackSuffix, List<GhostRunner.Sample> samples)
    {
        if (string.IsNullOrEmpty(trackSuffix) || samples == null || samples.Count < 2) return;

        // Compact decimated encoding (max ~180 samples) so PlayerPrefs stays light on WebGL IndexedDB
        int stride = Mathf.Max(1, samples.Count / 180);
        var sb = new StringBuilder(samples.Count * 16);
        for (int i = 0; i < samples.Count; i += stride)
        {
            AppendSample(sb, samples[i]);
        }
        if ((samples.Count - 1) % stride != 0)
            AppendSample(sb, samples[samples.Count - 1]);

        PlayerPrefs.SetString(KeyBestGhostPrefix + trackSuffix, sb.ToString());
        PlayerPrefs.Save();
    }

    public static List<GhostRunner.Sample> LoadBestGhost(string trackSuffix)
    {
        if (string.IsNullOrEmpty(trackSuffix)) return null;
        string raw = PlayerPrefs.GetString(KeyBestGhostPrefix + trackSuffix, string.Empty);
        if (string.IsNullOrEmpty(raw)) return null;

        string[] entries = raw.Split(';');
        var list = new List<GhostRunner.Sample>(entries.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            if (string.IsNullOrEmpty(entries[i])) continue;
            string[] cols = entries[i].Split(',');
            if (cols.Length != 4) continue;
            if (float.TryParse(cols[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float t) &&
                float.TryParse(cols[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(cols[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(cols[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float a))
            {
                list.Add(new GhostRunner.Sample { elapsed = t, pos = new Vector2(x, y), angleZ = a });
            }
        }
        return list.Count > 1 ? list : null;
    }

    static void AppendSample(StringBuilder sb, GhostRunner.Sample s)
    {
        if (sb.Length > 0) sb.Append(';');
        sb.Append(s.elapsed.ToString("F2", CultureInfo.InvariantCulture));
        sb.Append(',');
        sb.Append(s.pos.x.ToString("F2", CultureInfo.InvariantCulture));
        sb.Append(',');
        sb.Append(s.pos.y.ToString("F2", CultureInfo.InvariantCulture));
        sb.Append(',');
        sb.Append(s.angleZ.ToString("F1", CultureInfo.InvariantCulture));
    }

    public static void ResetAllProgress()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }
}
