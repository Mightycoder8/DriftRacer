using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Lightweight 5-second Player Feedback Survey + anonymous gameplay telemetry collector.
/// Saves responses locally (PlayerPrefs + JSONL) and optionally POSTs to a webhook
/// (Formspree, Discord Webhook, Google Apps Script, or Cloudflare Worker).
/// </summary>
public class PlayerSurveyManager : MonoBehaviour
{
    [Serializable]
    public struct SurveySubmission
    {
        public string timestampUtc;
        public int starRating;
        public string likedTags;
        public string comment;
        public int totalRaces;
        public int totalGolds;
        public string selectedCar;
        public string selectedTheme;
        public string platform;
        public string resolution;
    }

    [Header("Survey Config")]
    public int racesBeforeAutoPrompt = 2;
    public int surveyRewardCoins = 200;

    [Tooltip("Optional: Paste a Formspree, Discord Webhook, Google Apps Script, or custom JSON endpoint URL to receive live player responses.")]
    public string surveyWebhookUrl = "";

    private const string KeySurveySubmitted = "KXR_Portal_SurveyDone";
    private const string KeySurveyLastJson = "KXR_Portal_LastSurveyJson";

    public bool HasSubmittedSurvey => PlayerPrefs.GetInt(KeySurveySubmitted, 0) == 1;
    public bool HasPromptedThisSession { get; private set; }

    public bool ShouldAutoPrompt(int totalRacesPlayed)
    {
        return !HasSubmittedSurvey && !HasPromptedThisSession && totalRacesPlayed >= Mathf.Max(1, racesBeforeAutoPrompt);
    }

    public void MarkPromptedThisSession()
    {
        HasPromptedThisSession = true;
    }

    public int SubmitSurvey(
        int starRating,
        List<string> likedFeatures,
        string comment,
        PortalEconomyManager economy)
    {
        var payload = new SurveySubmission
        {
            timestampUtc = DateTime.UtcNow.ToString("o"),
            starRating = Mathf.Clamp(starRating, 1, 5),
            likedTags = likedFeatures != null ? string.Join(", ", likedFeatures) : string.Empty,
            comment = string.IsNullOrWhiteSpace(comment) ? string.Empty : comment.Trim(),
            totalRaces = economy != null ? economy.TotalRacesPlayed : 0,
            totalGolds = economy != null ? economy.TotalGoldsEarned : 0,
            selectedCar = economy != null ? economy.SelectedCarId : "apex_gt",
            selectedTheme = economy != null ? economy.SelectedThemeId : "midnight",
            platform = Application.platform.ToString(),
            resolution = $"{Screen.width}x{Screen.height}"
        };

        string json = JsonUtility.ToJson(payload);
        PlayerPrefs.SetString(KeySurveyLastJson, json);

        bool firstSubmission = !HasSubmittedSurvey;
        PlayerPrefs.SetInt(KeySurveySubmitted, 1);
        PlayerPrefs.Save();

        SaveLocalLog(json);
        Debug.Log($"[PlayerSurvey] Submitted: {json}");

        if (!string.IsNullOrWhiteSpace(surveyWebhookUrl))
            StartCoroutine(PostWebhookRoutine(surveyWebhookUrl.Trim(), payload, json));

        int reward = firstSubmission ? surveyRewardCoins : 0;
        if (reward > 0 && economy != null)
            economy.AddCoins(reward);

        return reward;
    }

    void SaveLocalLog(string jsonLine)
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        try
        {
            string path = Path.Combine(Application.persistentDataPath, "driftracer_surveys.jsonl");
            File.AppendAllText(path, jsonLine + "\n");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[PlayerSurvey] Could not write local survey log: {ex.Message}");
        }
#endif
    }

    IEnumerator PostWebhookRoutine(string url, SurveySubmission payload, string rawJson)
    {
        string body = rawJson;
        // Format cleanly if the user pastes a Discord Webhook URL
        if (url.Contains("discord.com/api/webhooks/"))
        {
            string safeComment = payload.comment.Replace("\"", "'");
            string content = $"**DriftRacer Feedback ({payload.starRating}/5 ★)**\\n" +
                             $"Liked: {payload.likedTags}\\n" +
                             $"Comment: {(string.IsNullOrEmpty(safeComment) ? "(none)" : safeComment)}\\n" +
                             $"Telemetry: {payload.totalRaces} races, {payload.totalGolds} golds, car={payload.selectedCar}, theme={payload.selectedTheme}, {payload.platform} ({payload.resolution})";
            body = $"{{\"content\":\"{content}\"}}";
        }

        using (var req = new UnityWebRequest(url, "POST"))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            req.uploadHandler = new UploadHandlerRaw(bytes);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
                Debug.LogWarning($"[PlayerSurvey] Webhook post failed: {req.error}");
            else
                Debug.Log("[PlayerSurvey] Webhook delivered successfully.");
        }
    }
}
