using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Packs and unpacks a full DriftRacer track challenge (seed/level, laps, checkpoints,
/// target time, and delta-compressed ghost replay) into a compact URL-safe #c=... code
/// so players can share ghosts via a plain link with zero backend server.
/// </summary>
public static class ChallengeCodec
{
    private const byte FormatVersion = 1;
    private const int MaxEncodedSamples = 420;
    private const float PosScale = 50f;   // 2 cm precision, +/- 655 units range in Int16
    private const float AngleScale = 10f; // 0.1 deg precision

    public const string DefaultWebBaseUrl = "https://mightycoder8.github.io/DriftRacer/";

    public struct ChallengeData
    {
        public bool isCustomTrack;
        public int seedOrLevel;
        public int laps;
        public int checkpoints;
        public float targetTime;
        public List<GhostRunner.Sample> ghostSamples;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern string DriftRacer_GetUrlHash();

    [DllImport("__Internal")]
    private static extern string DriftRacer_GetPageBaseUrl();

    [DllImport("__Internal")]
    private static extern void DriftRacer_CopyToClipboard(string text);
#endif

    public static string GetLaunchUrlHash()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try { return DriftRacer_GetUrlHash() ?? string.Empty; }
        catch { return string.Empty; }
#else
        return string.Empty;
#endif
    }

    public static string GetShareBaseUrl()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            string url = DriftRacer_GetPageBaseUrl();
            if (!string.IsNullOrEmpty(url)) return url;
        }
        catch { }
#endif
        return DefaultWebBaseUrl;
    }

    public static bool CopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            DriftRacer_CopyToClipboard(text);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string BuildShareUrl(ChallengeData data)
    {
        string code = Encode(data);
        string baseUrl = GetShareBaseUrl();
        return $"{baseUrl}#c={code}";
    }

    /// <summary>
    /// Portal-compliant self-contained Challenge Code (zero external URLs — safe for CrazyGames / Poki QA).
    /// Friends paste this DRIFT:... code directly inside Compete to race the exact track and ghost.
    /// </summary>
    public static string BuildShareCode(ChallengeData data)
    {
        return $"DRIFT:{Encode(data)}";
    }

    public static string Encode(ChallengeData data)
    {
        List<GhostRunner.Sample> samples = DownsampleGhost(data.ghostSamples, MaxEncodedSamples);

        byte[] rawBytes;
        using (var ms = new MemoryStream())
        using (var bw = new BinaryWriter(ms))
        {
            bw.Write(FormatVersion);
            bw.Write((byte)(data.isCustomTrack ? 1 : 0));
            bw.Write(data.seedOrLevel);
            bw.Write((byte)Mathf.Clamp(data.laps, 1, 10));
            bw.Write((byte)Mathf.Clamp(data.checkpoints, 1, 20));
            bw.Write(Mathf.Max(0, Mathf.RoundToInt(data.targetTime * 1000f)));
            bw.Write((ushort)samples.Count);

            int prevTimeMs = 0;
            short prevX = 0;
            short prevY = 0;
            short prevAng = 0;

            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                int tMs = Mathf.Max(prevTimeMs, Mathf.RoundToInt(s.elapsed * 1000f));
                short qx = ClampToShort(Mathf.RoundToInt(s.pos.x * PosScale));
                short qy = ClampToShort(Mathf.RoundToInt(s.pos.y * PosScale));
                float wrappedAng = Mathf.Repeat(s.angleZ, 360f);
                short qa = ClampToShort(Mathf.RoundToInt(wrappedAng * AngleScale));

                if (i == 0)
                {
                    bw.Write((ushort)Mathf.Clamp(tMs, 0, ushort.MaxValue));
                    bw.Write(qx);
                    bw.Write(qy);
                    bw.Write(qa);
                }
                else
                {
                    int dt = Mathf.Clamp(tMs - prevTimeMs, 1, 255);
                    short dx = ClampToShort(qx - prevX);
                    short dy = ClampToShort(qy - prevY);
                    short da = ClampToShort(qa - prevAng);
                    bw.Write((byte)dt);
                    bw.Write(dx);
                    bw.Write(dy);
                    bw.Write(da);
                }

                prevTimeMs = tMs;
                prevX = qx;
                prevY = qy;
                prevAng = qa;
            }

            bw.Flush();
            rawBytes = ms.ToArray();
        }

        byte[] compressed = Compress(rawBytes);
        return ToBase64Url(compressed);
    }

    public static bool TryDecode(string urlOrCode, out ChallengeData data)
    {
        data = default;
        string code = ExtractCode(urlOrCode);
        if (string.IsNullOrEmpty(code)) return false;

        try
        {
            byte[] compressed = FromBase64Url(code);
            byte[] rawBytes = Decompress(compressed);

            using (var ms = new MemoryStream(rawBytes))
            using (var br = new BinaryReader(ms))
            {
                byte version = br.ReadByte();
                if (version != FormatVersion) return false;

                byte flags = br.ReadByte();
                bool isCustom = (flags & 1) != 0;
                int seedOrLevel = br.ReadInt32();
                int laps = Mathf.Clamp(br.ReadByte(), 1, 10);
                int checkpoints = Mathf.Clamp(br.ReadByte(), 1, 20);
                float targetTime = br.ReadInt32() / 1000f;
                int sampleCount = br.ReadUInt16();

                var samples = new List<GhostRunner.Sample>(sampleCount);
                int prevTimeMs = 0;
                short prevX = 0;
                short prevY = 0;
                short prevAng = 0;

                for (int i = 0; i < sampleCount; i++)
                {
                    int tMs;
                    short qx;
                    short qy;
                    short qa;

                    if (i == 0)
                    {
                        tMs = br.ReadUInt16();
                        qx = br.ReadInt16();
                        qy = br.ReadInt16();
                        qa = br.ReadInt16();
                    }
                    else
                    {
                        int dt = br.ReadByte();
                        short dx = br.ReadInt16();
                        short dy = br.ReadInt16();
                        short da = br.ReadInt16();
                        tMs = prevTimeMs + dt;
                        qx = (short)(prevX + dx);
                        qy = (short)(prevY + dy);
                        qa = (short)(prevAng + da);
                    }

                    samples.Add(new GhostRunner.Sample
                    {
                        elapsed = tMs / 1000f,
                        pos = new Vector2(qx / PosScale, qy / PosScale),
                        angleZ = qa / AngleScale
                    });

                    prevTimeMs = tMs;
                    prevX = qx;
                    prevY = qy;
                    prevAng = qa;
                }

                data = new ChallengeData
                {
                    isCustomTrack = isCustom,
                    seedOrLevel = seedOrLevel,
                    laps = laps,
                    checkpoints = checkpoints,
                    targetTime = targetTime,
                    ghostSamples = samples
                };
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[ChallengeCodec] Failed to decode challenge link: {ex.Message}");
            return false;
        }
    }

    public static string ExtractCode(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        string trimmed = input.Trim();

        if (trimmed.StartsWith("DRIFT:", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed.Substring(6).Trim();

        int hashIdx = trimmed.IndexOf("#c=", StringComparison.OrdinalIgnoreCase);
        if (hashIdx >= 0)
            trimmed = trimmed.Substring(hashIdx + 3);
        else
        {
            int queryIdx = trimmed.IndexOf("?c=", StringComparison.OrdinalIgnoreCase);
            if (queryIdx >= 0)
                trimmed = trimmed.Substring(queryIdx + 3);
            else
            {
                int ampIdx = trimmed.IndexOf("&c=", StringComparison.OrdinalIgnoreCase);
                if (ampIdx >= 0)
                    trimmed = trimmed.Substring(ampIdx + 3);
            }
        }

        int stop = trimmed.IndexOfAny(new[] { '&', '#', ' ', '\n', '\r' });
        if (stop >= 0)
            trimmed = trimmed.Substring(0, stop);

        return trimmed.Trim();
    }

    static List<GhostRunner.Sample> DownsampleGhost(List<GhostRunner.Sample> source, int maxSamples)
    {
        var result = new List<GhostRunner.Sample>();
        if (source == null || source.Count == 0) return result;

        // Target ~10 Hz (0.10s spacing), or slightly wider if very long multi-lap run
        float totalDur = Mathf.Max(0.1f, source[source.Count - 1].elapsed);
        float minStep = Mathf.Max(0.09f, totalDur / Mathf.Max(20, maxSamples - 1));

        result.Add(source[0]);
        float lastElapsed = source[0].elapsed;

        for (int i = 1; i < source.Count - 1; i++)
        {
            if (source[i].elapsed - lastElapsed >= minStep)
            {
                result.Add(source[i]);
                lastElapsed = source[i].elapsed;
                if (result.Count >= maxSamples - 1) break;
            }
        }

        if (source.Count > 1)
            result.Add(source[source.Count - 1]);

        return result;
    }

    static short ClampToShort(int v)
    {
        if (v < short.MinValue) return short.MinValue;
        if (v > short.MaxValue) return short.MaxValue;
        return (short)v;
    }

    static byte[] Compress(byte[] input)
    {
        using (var output = new MemoryStream())
        {
            using (var deflate = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true))
                deflate.Write(input, 0, input.Length);
            return output.ToArray();
        }
    }

    static byte[] Decompress(byte[] input)
    {
        using (var src = new MemoryStream(input))
        using (var deflate = new DeflateStream(src, CompressionMode.Decompress))
        using (var dst = new MemoryStream())
        {
            deflate.CopyTo(dst);
            return dst.ToArray();
        }
    }

    static string ToBase64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    static byte[] FromBase64Url(string s)
    {
        string padded = s.Replace('-', '+').Replace('_', '/');
        int mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        return Convert.FromBase64String(padded);
    }
}
