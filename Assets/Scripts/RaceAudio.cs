using UnityEngine;

/// <summary>
/// Clean, zero-dependency procedural arcade sound effects + dynamic 128 BPM synth pulse music.
/// Optional AudioClip fields let you swap in custom audio files anytime.
/// </summary>
public class RaceAudio : MonoBehaviour
{
    public enum MusicState
    {
        Home,
        Countdown,
        Racing,
        Paused,
        Finished
    }

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float masterVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;
    [Range(0f, 1f)] public float engineVolume = 0.16f;
    [Range(0f, 1f)] public float driftVolume = 0.12f;
    [Range(0f, 1f)] public float musicVolume = 0.28f;
    public bool enableDynamicMusic = true;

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
    public AudioClip lapCompleteClip;
    public AudioClip finalLapClip;
    public AudioClip crowdCheerClip;
    public AudioClip victoryCrowdClip;
    public AudioClip crowdBooClip;
    public AudioClip waterSplashClip;

    private AudioSource sfxSource;
    private AudioSource engineSource;
    private AudioSource driftSource;
    private AudioSource musicBaseSource;
    private AudioSource musicDriveSource;

    private AudioClip genCountdown;
    private AudioClip genGo;
    private AudioClip genSplitAhead;
    private AudioClip genSplitBehind;
    private AudioClip genFinish;
    private AudioClip genNewBest;
    private AudioClip genClick;
    private AudioClip genWallBump;
    private AudioClip genBoost;
    private AudioClip genLap;
    private AudioClip genFinalLap;
    private AudioClip genCrowdCheer;
    private AudioClip genVictoryCrowd;
    private AudioClip genCrowdBoo;
    private AudioClip genWaterSplash;
    private AudioClip genEngine;
    private AudioClip genDrift;
    private AudioClip genMusicBase;
    private AudioClip genMusicDrive;

    private float lastWallBumpTime;
    private float lastCheerTime;
    private float lastBooTime;
    private float lastSplashTime;
    private MusicState currentMusicState = MusicState.Home;
    private float targetSpeedRatio;
    private bool targetSliding;
    private bool targetBoosting;
    private bool targetFinalLap;

    private const int SampleRate = 44100;
    private const float MusicBpm = 128f;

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

        musicBaseSource = gameObject.AddComponent<AudioSource>();
        musicBaseSource.playOnAwake = false;
        musicBaseSource.loop = true;
        musicBaseSource.spatialBlend = 0f;
        musicBaseSource.volume = 0f;

        musicDriveSource = gameObject.AddComponent<AudioSource>();
        musicDriveSource.playOnAwake = false;
        musicDriveSource.loop = true;
        musicDriveSource.spatialBlend = 0f;
        musicDriveSource.volume = 0f;

        if (countdownBeepClip == null) countdownBeepClip = genCountdown = CreateTone("Beep", 440f, 0.12f, 0.45f);
        if (goChimeClip == null) goChimeClip = genGo = CreateChord("Go", new[] { 587.33f, 880f }, 0.30f, 0.40f);
        if (splitAheadClip == null) splitAheadClip = genSplitAhead = CreateArpeggio("SplitAhead", new[] { 659.25f, 880f }, 0.06f, 0.12f, 0.32f);
        if (splitBehindClip == null) splitBehindClip = genSplitBehind = CreateTone("SplitBehind", 293.66f, 0.14f, 0.28f);
        if (finishClip == null) finishClip = genFinish = CreateArpeggio("Finish", new[] { 523.25f, 659.25f, 783.99f }, 0.08f, 0.22f, 0.36f);
        if (newBestClip == null) newBestClip = genNewBest = CreateArpeggio("NewBest", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.075f, 0.28f, 0.42f);
        if (uiClickClip == null) uiClickClip = genClick = CreateTone("UiClick", 720f, 0.045f, 0.25f);
        if (wallBumpClip == null) wallBumpClip = genWallBump = CreateImpactNoise("WallBump", 0.09f, 0.45f);
        if (boostClip == null) boostClip = genBoost = CreateBoostSweep("Boost", 0.34f, 0.42f);
        if (lapCompleteClip == null) lapCompleteClip = genLap = CreateArpeggio("LapComplete", new[] { 587.33f, 739.99f, 880f }, 0.065f, 0.16f, 0.36f);
        if (finalLapClip == null) finalLapClip = genFinalLap = CreateArpeggio("FinalLap", new[] { 659.25f, 783.99f, 987.77f, 1318.5f }, 0.06f, 0.20f, 0.44f);
        if (crowdCheerClip == null) crowdCheerClip = genCrowdCheer = CreateCrowdCheerSwell("CrowdCheer", 1.15f, 0.28f);
        if (victoryCrowdClip == null) victoryCrowdClip = genVictoryCrowd = CreateVictoryCrowdCheer("VictoryCrowdCheer", 2.25f, 0.42f);
        if (crowdBooClip == null) crowdBooClip = genCrowdBoo = CreateCrowdBooGroan("CrowdBoo", 0.95f, 0.30f);
        if (waterSplashClip == null) waterSplashClip = genWaterSplash = CreateWaterSplashSfx("WaterSplash", 0.34f, 0.36f);

        genEngine = CreateEngineLoop("EngineLoop", 85f, 1.0f);
        genDrift = CreateNoiseLoop("DriftLoop", 1.0f);
        engineSource.clip = genEngine;
        driftSource.clip = genDrift;

        // 16-beat seamless procedural synth pulse stems at 128 BPM (7.500s)
        genMusicBase = CreateSynthPulseBase("SynthPulseBase");
        genMusicDrive = CreateSynthPulseDrive("SynthPulseDrive");
        musicBaseSource.clip = genMusicBase;
        musicDriveSource.clip = genMusicDrive;

        if (enableDynamicMusic)
        {
            musicBaseSource.Play();
            musicDriveSource.Play();
        }
    }

    void Update()
    {
        if (!enableDynamicMusic || musicBaseSource == null || musicDriveSource == null)
            return;

        if (!musicBaseSource.isPlaying) musicBaseSource.Play();
        if (!musicDriveSource.isPlaying) musicDriveSource.Play();

        float baseGain = 0f;
        float driveGain = 0f;
        float targetPitch = 1f;

        switch (currentMusicState)
        {
            case MusicState.Home:
                baseGain = 0.24f;
                driveGain = 0f;
                targetPitch = 0.96f;
                break;

            case MusicState.Countdown:
                baseGain = 0.50f;
                driveGain = 0.10f;
                targetPitch = 1.00f;
                break;

            case MusicState.Racing:
                float spd = Mathf.Clamp01(targetSpeedRatio);
                baseGain = Mathf.Lerp(0.65f, 0.92f, spd);
                driveGain = Mathf.Lerp(0.14f, 0.68f, spd);
                if (targetSliding) driveGain += 0.14f;
                if (targetBoosting) driveGain += 0.28f;
                if (targetFinalLap) driveGain += 0.18f;
                driveGain = Mathf.Clamp01(driveGain);

                bool inSlowMoFocus = Time.timeScale > 0.1f && Time.timeScale < 0.96f;
                targetPitch = 1.0f + (targetFinalLap ? 0.03f : 0f) + (targetBoosting ? 0.04f : 0f) - (inSlowMoFocus ? 0.06f : 0f);
                break;

            case MusicState.Paused:
                baseGain = 0.16f;
                driveGain = 0f;
                targetPitch = 0.94f;
                break;

            case MusicState.Finished:
                baseGain = 0.26f;
                driveGain = 0.12f;
                targetPitch = 0.98f;
                break;
        }

        float dt = Time.unscaledDeltaTime;
        float maxVol = masterVolume * musicVolume;
        musicBaseSource.volume = Mathf.Lerp(musicBaseSource.volume, baseGain * maxVol, dt * 4.5f);
        musicDriveSource.volume = Mathf.Lerp(musicDriveSource.volume, driveGain * maxVol, dt * 5.0f);

        float nextPitch = Mathf.Lerp(musicBaseSource.pitch, targetPitch, dt * 4f);
        musicBaseSource.pitch = nextPitch;
        musicDriveSource.pitch = nextPitch;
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
        DestroyClip(genLap);
        DestroyClip(genFinalLap);
        DestroyClip(genCrowdCheer);
        DestroyClip(genVictoryCrowd);
        DestroyClip(genCrowdBoo);
        DestroyClip(genWaterSplash);
        DestroyClip(genEngine);
        DestroyClip(genDrift);
        DestroyClip(genMusicBase);
        DestroyClip(genMusicDrive);
    }

    void DestroyClip(AudioClip clip)
    {
        if (clip != null) Destroy(clip);
    }

    public void PlayCountdownBeep() => PlayOneShot(countdownBeepClip, 0.85f);
    public void PlayGo() => PlayOneShot(goChimeClip, 1f);
    public void PlaySplit(bool ahead) => PlayOneShot(ahead ? splitAheadClip : splitBehindClip, 0.8f);
    public void PlayFinish(bool isNewBest) => PlayOneShot(isNewBest ? newBestClip : finishClip, 1f);
    public void PlayUiClick()
    {
        EnsureMusicStarted();
        PlayOneShot(uiClickClip, 0.7f);
    }

    public void EnsureMusicStarted()
    {
        if (!enableDynamicMusic) return;
        if (musicBaseSource != null && !musicBaseSource.isPlaying) musicBaseSource.Play();
        if (musicDriveSource != null && !musicDriveSource.isPlaying) musicDriveSource.Play();
    }
    public void PlayBoost() => PlayOneShot(boostClip, 0.95f);
    public void PlayLapComplete(bool isFinalLap) => PlayOneShot(isFinalLap ? finalLapClip : lapCompleteClip, 0.95f);

    public void PlayCrowdCheer(float intensity = 0.7f, bool force = false)
    {
        if (!force && Time.unscaledTime - lastCheerTime < 0.75f) return;
        lastCheerTime = Time.unscaledTime;
        PlayOneShot(crowdCheerClip, Mathf.Clamp(intensity, 0.3f, 1.0f));
    }

    public void PlayVictoryCrowdCheer(bool bigWin)
    {
        lastCheerTime = Time.unscaledTime;
        AudioClip clip = victoryCrowdClip != null ? victoryCrowdClip : crowdCheerClip;
        PlayOneShot(clip, bigWin ? 1.0f : 0.78f);
    }

    public void PlayCrowdBoo(float intensity = 0.85f)
    {
        if (Time.unscaledTime - lastBooTime < 1.35f) return;
        lastBooTime = Time.unscaledTime;
        PlayOneShot(crowdBooClip, Mathf.Clamp(intensity, 0.35f, 1.0f));
    }

    public void PlayWaterSplash()
    {
        if (Time.unscaledTime - lastSplashTime < 0.28f) return;
        lastSplashTime = Time.unscaledTime;
        PlayOneShot(waterSplashClip, 0.85f);
    }

    public void PlayWallBump(float intensity)
    {
        if (Time.unscaledTime - lastWallBumpTime < 0.09f) return;
        lastWallBumpTime = Time.unscaledTime;
        PlayOneShot(wallBumpClip, Mathf.Clamp(intensity, 0.25f, 1f));
    }

    public void UpdateRaceMusic(MusicState state, float speedRatio = 0f, bool isSliding = false, bool isBoosting = false, bool isFinalLap = false)
    {
        currentMusicState = state;
        targetSpeedRatio = speedRatio;
        targetSliding = isSliding;
        targetBoosting = isBoosting;
        targetFinalLap = isFinalLap;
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

    public void StopSfxImmediate()
    {
        if (sfxSource != null) sfxSource.Stop();
    }

    void PlayOneShot(AudioClip clip, float scale)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, masterVolume * sfxVolume * scale);
    }

    // =========================================================================
    // PROCEDURAL 128 BPM DYNAMIC SYNTH PULSE STEMS
    // =========================================================================
    AudioClip CreateSynthPulseBase(string clipName)
    {
        // 4 bars (16 beats) at 128 BPM = 7.500s exact seamless loop
        float beatDur = 60f / MusicBpm;
        float totalDur = 16f * beatDur;
        int samples = Mathf.RoundToInt(SampleRate * totalDur);
        float[] data = new float[samples];

        // Classic driving arcade motorsport progression: A1 -> F1 -> C2 -> G1
        float[] barRootFreqs = { 55.00f, 43.65f, 65.41f, 49.00f };
        float stepDur = beatDur * 0.25f; // 16th-note pulse
        float bassPhase = 0f;
        float lpBass = 0f;
        var rng = new System.Random(2026);

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float beatPos = t / beatDur;
            int barIdx = Mathf.Min(3, Mathf.FloorToInt(beatPos / 4f));
            float beatFrac = beatPos - Mathf.Floor(beatPos);

            float stepPos = t / stepDur;
            int stepIdx = Mathf.FloorToInt(stepPos);
            float stepFrac = stepPos - stepIdx;

            // 1. Punchy 4-on-the-floor arcade kick drum
            float kick = 0f;
            if (beatFrac < 0.28f)
            {
                float kEnv = Mathf.Exp(-beatFrac * 18f);
                float kFreq = 46f + 115f * Mathf.Exp(-beatFrac * 36f);
                kick = Mathf.Sin(2f * Mathf.PI * kFreq * (beatFrac * beatDur)) * kEnv * 0.56f;
            }

            // 2. Sidechained 16th-note saw/sub synth bassline
            float root = barRootFreqs[barIdx];
            float noteFreq = (stepIdx % 4 == 2) ? root * 2f : root; // Octave bounce on off-8ths
            bassPhase += 2f * Mathf.PI * noteFreq / SampleRate;
            if (bassPhase > Mathf.PI * 2f) bassPhase -= Mathf.PI * 2f;

            float saw = (bassPhase / Mathf.PI) - 1f;
            float sub = Mathf.Sin(bassPhase);
            float rawBass = saw * 0.45f + sub * 0.55f;
            float cutoff = 0.08f + 0.14f * Mathf.Exp(-stepFrac * 5.5f);
            lpBass += (rawBass - lpBass) * cutoff;

            // Sidechain duck right on the kick transient
            float sidechain = Mathf.Clamp01(beatFrac * 4.2f);
            float stepEnv = Mathf.Clamp01(stepFrac * 24f) * Mathf.Exp(-stepFrac * 2.2f);
            float bass = lpBass * stepEnv * (0.28f + 0.72f * sidechain) * 0.62f;

            // 3. Crisp off-beat hi-hat tick
            float hat = 0f;
            float offBeat = beatFrac - 0.5f;
            if (offBeat >= 0f && offBeat < 0.12f)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hEnv = Mathf.Exp(-offBeat * 55f);
                hat = white * hEnv * 0.11f;
            }

            data[i] = Mathf.Clamp(kick + bass + hat, -0.92f, 0.92f);
        }

        return BuildClip(clipName, data);
    }

    AudioClip CreateSynthPulseDrive(string clipName)
    {
        float beatDur = 60f / MusicBpm;
        float totalDur = 16f * beatDur;
        int samples = Mathf.RoundToInt(SampleRate * totalDur);
        float[] data = new float[samples];

        // Bright synthwave arpeggio chord tones per bar (Am -> F -> C -> G)
        float[][] arpChords =
        {
            new[] { 220.00f, 261.63f, 329.63f, 440.00f }, // Am
            new[] { 174.61f, 220.00f, 261.63f, 349.23f }, // F
            new[] { 261.63f, 329.63f, 392.00f, 523.25f }, // C
            new[] { 196.00f, 246.94f, 293.66f, 392.00f }  // G
        };

        float stepDur = beatDur * 0.25f;
        float arpPhase = 0f;
        float shimmerPhase = 0f;
        float lpNoise = 0f;
        var rng = new System.Random(9090);

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float beatPos = t / beatDur;
            int beatIdx = Mathf.FloorToInt(beatPos);
            int barIdx = Mathf.Min(3, beatIdx / 4);
            float beatFrac = beatPos - beatIdx;

            float stepPos = t / stepDur;
            int stepIdx = Mathf.FloorToInt(stepPos);
            float stepFrac = stepPos - stepIdx;

            // Driving 16th-note synth arpeggio
            float[] chord = arpChords[barIdx];
            int patternIdx = stepIdx % 8;
            int noteIdx = patternIdx < 4 ? patternIdx : (7 - patternIdx);
            float freq = chord[noteIdx];

            arpPhase += 2f * Mathf.PI * freq / SampleRate;
            if (arpPhase > Mathf.PI * 2f) arpPhase -= Mathf.PI * 2f;
            shimmerPhase += 2f * Mathf.PI * (freq * 2.003f) / SampleRate;
            if (shimmerPhase > Mathf.PI * 2f) shimmerPhase -= Mathf.PI * 2f;

            float tri = 2f * Mathf.Abs((arpPhase / Mathf.PI) - 1f) - 1f;
            float arpEnv = Mathf.Clamp01(stepFrac * 28f) * Mathf.Exp(-stepFrac * 4.5f);
            float arp = (tri * 0.65f + Mathf.Sin(shimmerPhase) * 0.35f) * arpEnv * 0.34f;

            // Tight synth snare/clap on beats 2 & 4
            float snare = 0f;
            if (beatIdx % 2 == 1 && beatFrac < 0.24f)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise += (white - lpNoise) * 0.32f;
                float sEnv = Mathf.Exp(-beatFrac * 24f);
                float body = Mathf.Sin(2f * Mathf.PI * 195f * (beatFrac * beatDur)) * Mathf.Exp(-beatFrac * 34f);
                snare = (lpNoise * 0.72f + body * 0.28f) * sEnv * 0.34f;
            }

            data[i] = Mathf.Clamp(arp + snare, -0.92f, 0.92f);
        }

        return BuildClip(clipName, data);
    }

    AudioClip CreateCrowdCheerSwell(string clipName, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float lp1 = 0f;
        float lp2 = 0f;
        float hp = 0f;
        var rng = new System.Random(7777);

        for (int i = 0; i < samples; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Warm mid-band crowd roar (band-passed noise with gentle organic swell)
            lp1 += (white - lp1) * 0.14f;
            lp2 += (lp1 - lp2) * 0.12f;
            hp += (lp2 - hp) * 0.025f;
            float band = lp2 - hp;

            float env = Envelope(i, samples, duration * 0.20f, duration * 0.62f);
            data[i] = Mathf.Clamp(band * amplitude * env * 2.8f, -0.90f, 0.90f);
        }

        return BuildClip(clipName, data);
    }

    AudioClip CreateVictoryCrowdCheer(string clipName, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        float lp1 = 0f, lp2 = 0f, hp = 0f;
        float clapLp = 0f;
        var rng = new System.Random(2029);

        // Pre-compute lively scattered crowd hand-clap burst times across the 2.25s cheer
        const int clapCount = 26;
        float[] clapTimes = new float[clapCount];
        float[] clapAmps = new float[clapCount];
        for (int c = 0; c < clapCount; c++)
        {
            clapTimes[c] = 0.08f + (c / (float)clapCount) * (duration * 0.78f) + (float)(rng.NextDouble() * 0.05);
            clapAmps[c] = 0.55f + (float)(rng.NextDouble() * 0.45);
        }

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float u = i / (float)samples;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // 1. Rich stadium crowd roar (band-passed noise with excited swell)
            lp1 += (white - lp1) * 0.16f;
            lp2 += (lp1 - lp2) * 0.14f;
            hp += (lp2 - hp) * 0.022f;
            float roarBand = (lp2 - hp) * 3.1f;
            float roarEnv = Envelope(i, samples, 0.12f, duration * 0.52f) * (0.85f + 0.15f * Mathf.Sin(t * 7.5f));

            // 2. Crisp scattered applause / hand-claps
            clapLp += (white - clapLp) * 0.42f;
            float clapHit = 0f;
            for (int c = 0; c < clapCount; c++)
            {
                float dt = t - clapTimes[c];
                if (dt >= 0f && dt < 0.032f)
                    clapHit += Mathf.Exp(-dt * 115f) * clapAmps[c];
            }
            float applause = (white - clapLp * 0.6f) * Mathf.Min(1.5f, clapHit) * 0.42f;

            // 3. Subtle celebratory motorsport stadium horn/fanfare chord right at the finish pop
            float horn = 0f;
            if (t < 0.55f)
            {
                float hEnv = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 4.2f);
                horn = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.45f
                      + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.35f
                      + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.25f) * hEnv * 0.22f;
            }

            data[i] = Mathf.Clamp((roarBand * roarEnv + applause + horn) * amplitude, -0.94f, 0.94f);
        }

        return BuildClip(clipName, data);
    }
    // =========================================================================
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

    AudioClip CreateCrowdBooGroan(string clipName, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        var rng = new System.Random(6143);
        float lp = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float u = i / (float)samples;
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f));
            float f1 = Mathf.Lerp(210f, 138f, u);
            float f2 = Mathf.Lerp(315f, 208f, u);
            float vocal = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.30f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.92f + noise * 0.08f;
            data[i] = Mathf.Clamp((vocal * 0.60f + lp * 1.15f) * env * amplitude, -0.95f, 0.95f);
        }
        return BuildClip(clipName, data);
    }

    AudioClip CreateWaterSplashSfx(string clipName, float duration, float amplitude)
    {
        int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
        float[] data = new float[samples];
        var rng = new System.Random(8831);
        float lp = 0f;
        for (int i = 0; i < samples; i++)
        {
            float u = i / (float)samples;
            float env = Mathf.Pow(1f - u, 1.6f) * Mathf.Clamp01(u * 18f);
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.65f + n * 0.35f;
            float spray = (n - lp) * 0.75f + lp * 0.55f;
            data[i] = Mathf.Clamp(spray * env * amplitude, -0.95f, 0.95f);
        }
        return BuildClip(clipName, data);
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
