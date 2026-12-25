using UnityEngine;

/// <summary>
/// Clean, zero-dependency procedural arcade sound effects for DriftRacer.
/// Optional AudioClip fields let you swap in custom audio files anytime.
/// </summary>
public class RaceAudio : MonoBehaviour
{
    [Header("Volume Controls")]
    [Range(0f, 1f)] public float masterVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;
    [Range(0f, 1f)] public float engineVolume = 0.16f;
    [Range(0f, 1f)] public float driftVolume = 0.12f;

    [Header("Optional Custom Clips (Auto-generated if empty)")]
    public AudioClip countdownBeepClip;
    public AudioClip goChimeClip;
    public AudioClip splitAheadClip;
    public AudioClip splitBehindClip;
    public AudioClip finishClip;
    public AudioClip newBestClip;
    public AudioClip uiClickClip;
    public AudioClip wallBumpClip;
    public AudioClip boostClip;

    private AudioSource sfxSource;
    private AudioSource engineSource;
    private AudioSource driftSource;

    private AudioClip genCountdown;
    private AudioClip genGo;
    private AudioClip genSplitAhead;
    private AudioClip genSplitBehind;
    private AudioClip genFinish;
    private AudioClip genNewBest;
    private AudioClip genClick;
    private AudioClip genWallBump;
    private AudioClip genBoost;
    private AudioClip genEngine;
    private AudioClip genDrift;
    private float lastWallBumpTime;

    private const int SampleRate = 44100;

    void Awake()
    {
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        engineSource = gameObject.AddComponent<AudioSource>();
        engineSource.playOnAwake = false;
        engineSource.loop = true;
        engineSource.spatialBlend = 0f;
        engineSource.volume = 0f;

        driftSource = gameObject.AddComponent<AudioSource>();
        driftSource.playOnAwake = false;
        driftSource.loop = true;
        driftSource.spatialBlend = 0f;
        driftSource.volume = 0f;

        if (countdownBeepClip == null) countdownBeepClip = genCountdown = CreateTone("Beep", 440f, 0.12f, 0.45f);
        if (goChimeClip == null) goChimeClip = genGo = CreateChord("Go", new[] { 587.33f, 880f }, 0.30f, 0.40f);
        if (splitAheadClip == null) splitAheadClip = genSplitAhead = CreateArpeggio("SplitAhead", new[] { 659.25f, 880f }, 0.06f, 0.12f, 0.32f);
        if (splitBehindClip == null) splitBehindClip = genSplitBehind = CreateTone("SplitBehind", 293.66f, 0.14f, 0.28f);
        if (finishClip == null) finishClip = genFinish = CreateArpeggio("Finish", new[] { 523.25f, 659.25f, 783.99f }, 0.08f, 0.22f, 0.36f);
        if (newBestClip == null) newBestClip = genNewBest = CreateArpeggio("NewBest", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.075f, 0.28f, 0.42f);
        if (uiClickClip == null) uiClickClip = genClick = CreateTone("UiClick", 720f, 0.045f, 0.25f);
        if (wallBumpClip == null) wallBumpClip = genWallBump = CreateImpactNoise("WallBump", 0.09f, 0.45f);
        if (boostClip == null) boostClip = genBoost = CreateBoostSweep("Boost", 0.34f, 0.42f);

        genEngine = CreateEngineLoop("EngineLoop", 85f, 1.0f);
        genDrift = CreateNoiseLoop("DriftLoop", 1.0f);

        engineSource.clip = genEngine;
        driftSource.clip = genDrift;
    }

    void OnDestroy()
    {
        DestroyClip(genCountdown);
        DestroyClip(genGo);
        DestroyClip(genSplitAhead);
        DestroyClip(genSplitBehind);
        DestroyClip(genFinish);
        DestroyClip(genNewBest);
        DestroyClip(genClick);
        DestroyClip(genWallBump);
        DestroyClip(genBoost);
        DestroyClip(genEngine);
        DestroyClip(genDrift);
    }

    void DestroyClip(AudioClip clip)
    {
        if (clip != null) Destroy(clip);
    }

    public void PlayCountdownBeep() => PlayOneShot(countdownBeepClip, 0.85f);
    public void PlayGo() => PlayOneShot(goChimeClip, 1f);
    public void PlaySplit(bool ahead) => PlayOneShot(ahead ? splitAheadClip : splitBehindClip, 0.8f);
    public void PlayFinish(bool isNewBest) => PlayOneShot(isNewBest ? newBestClip : finishClip, 1f);
    public void PlayUiClick() => PlayOneShot(uiClickClip, 0.7f);
    public void PlayBoost() => PlayOneShot(boostClip, 0.95f);

    public void PlayWallBump(float intensity)
    {
        if (Time.unscaledTime - lastWallBumpTime < 0.09f) return;
        lastWallBumpTime = Time.unscaledTime;
        PlayOneShot(wallBumpClip, Mathf.Clamp(intensity, 0.25f, 1f));
    }

    public void UpdateCarLoops(bool active, float speedRatio, bool isSliding)
    {
        if (!active)
        {
            if (engineSource.isPlaying) engineSource.volume = Mathf.MoveTowards(engineSource.volume, 0f, Time.unscaledDeltaTime * 3f);
            if (driftSource.isPlaying) driftSource.volume = Mathf.MoveTowards(driftSource.volume, 0f, Time.unscaledDeltaTime * 4f);
            if (engineSource.volume <= 0.002f && engineSource.isPlaying) engineSource.Stop();
            if (driftSource.volume <= 0.002f && driftSource.isPlaying) driftSource.Stop();
            return;
        }

        if (!engineSource.isPlaying) engineSource.Play();
        if (!driftSource.isPlaying) driftSource.Play();

        float clamped = Mathf.Clamp01(speedRatio);
        float targetEngineVol = Mathf.Lerp(0.25f, 1f, clamped) * engineVolume * masterVolume;
        engineSource.volume = Mathf.Lerp(engineSource.volume, targetEngineVol, Time.deltaTime * 8f);
        engineSource.pitch = Mathf.Lerp(0.85f, 1.85f, clamped);

        float targetDriftVol = isSliding ? driftVolume * masterVolume * Mathf.Clamp01(clamped + 0.25f) : 0f;
        driftSource.volume = Mathf.Lerp(driftSource.volume, targetDriftVol, Time.deltaTime * 10f);
    }

    public void StopLoopsImmediate()
    {
        if (engineSource != null) { engineSource.volume = 0f; engineSource.Stop(); }
        if (driftSource != null) { driftSource.volume = 0f; driftSource.Stop(); }
    }

    void PlayOneShot(AudioClip clip, float scale)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, masterVolume * sfxVolume * scale);
    }

    AudioClip CreateTone(string name, float freq, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelope(i, samples, 0.008f, duration * 0.65f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * amplitude * env;
        }
        return BuildClip(name, data);
    }

    AudioClip CreateChord(string name, float[] freqs, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float norm = 1f / Mathf.Max(1, freqs.Length);
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float env = Envelope(i, samples, 0.01f, duration * 0.7f);
            float sum = 0f;
            for (int f = 0; f < freqs.Length; f++)
                sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
            data[i] = sum * norm * amplitude * env;
        }
        return BuildClip(name, data);
    }

    AudioClip CreateArpeggio(string name, float[] freqs, float stepDelay, float noteLen, float amplitude)
    {
        float totalDur = (freqs.Length - 1) * stepDelay + noteLen;
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * totalDur));
        float[] data = new float[samples];
        int noteSamples = Mathf.RoundToInt(SampleRate * noteLen);

        for (int n = 0; n < freqs.Length; n++)
        {
            int start = Mathf.RoundToInt(n * stepDelay * SampleRate);
            float freq = freqs[n];
            for (int i = 0; i < noteSamples && start + i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Envelope(i, noteSamples, 0.008f, noteLen * 0.65f);
                data[start + i] = Mathf.Clamp(
                    data[start + i] + Mathf.Sin(2f * Mathf.PI * freq * t) * amplitude * env,
                    -0.95f,
                    0.95f
                );
            }
        }
        return BuildClip(name, data);
    }

    AudioClip CreateEngineLoop(string name, float baseFreq, float duration)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        // Slight harmonics for a warm arcade hum, exact integer cycles so it loops seamlessly
        float cycles = Mathf.Round(baseFreq * duration);
        for (int i = 0; i < samples; i++)
        {
            float p = (i / (float)samples) * 2f * Mathf.PI * cycles;
            float s = 0.60f * Mathf.Sin(p) + 0.25f * Mathf.Sin(2f * p) + 0.15f * Mathf.Sin(3f * p);
            data[i] = s * 0.35f;
        }
        return BuildClip(name, data);
    }

    AudioClip CreateNoiseLoop(string name, float duration)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float lp = 0f;
        float hp = 0f;
        var rng = new System.Random(1337);
        for (int i = 0; i < samples; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Simple band-pass filter so tire noise sounds smooth instead of harsh static
            lp += (white - lp) * 0.22f;
            hp += (lp - hp) * 0.04f;
            data[i] = (lp - hp) * 0.55f;
        }
        return BuildClip(name, data);
    }

    AudioClip CreateImpactNoise(string name, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float lp = 0f;
        var rng = new System.Random(4242);
        for (int i = 0; i < samples; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * 0.35f;
            float env = Envelope(i, samples, 0.004f, duration * 0.85f);
            float thud = Mathf.Sin(2f * Mathf.PI * 130f * (i / (float)SampleRate)) * 0.35f;
            data[i] = Mathf.Clamp((lp * 0.85f + thud) * amplitude * env, -0.95f, 0.95f);
        }
        return BuildClip(name, data);
    }

    AudioClip CreateBoostSweep(string name, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float phase = 0f;
        float phase2 = 0f;
        for (int i = 0; i < samples; i++)
        {
            float u = i / (float)samples;
            float freq = Mathf.Lerp(260f, 920f, u * u);
            phase += 2f * Mathf.PI * freq / SampleRate;
            phase2 += 2f * Mathf.PI * (freq * 1.5f) / SampleRate;
            float env = Envelope(i, samples, 0.012f, duration * 0.55f);
            float sample = (0.65f * Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase2)) * amplitude * env;
            data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
        }
        return BuildClip(name, data);
    }

    float Envelope(int index, int total, float attackSec, float releaseSec)
    {
        int attack = Mathf.Max(1, Mathf.RoundToInt(SampleRate * attackSec));
        int release = Mathf.Max(1, Mathf.RoundToInt(SampleRate * releaseSec));
        float a = index < attack ? index / (float)attack : 1f;
        float r = index > total - release ? Mathf.Clamp01((total - index) / (float)release) : 1f;
        return a * r;
    }

    AudioClip BuildClip(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
