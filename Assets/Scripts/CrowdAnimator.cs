using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightweight single-component animator for all trackside spectators and stadium camera flashes.
/// Bobs in sync with the 128 BPM synth pulse and jumps/flashes enthusiastically on cheers.
/// </summary>
public class CrowdAnimator : MonoBehaviour
{
    public struct SpectatorEntry
    {
        public Transform transform;
        public Vector3 baseLocalPos;
        public float phase;
        public float bobAmp;
    }

    public struct FlashEntry
    {
        public SpriteRenderer renderer;
        public float timer;
        public float nextPopTime;
    }

    private readonly List<SpectatorEntry> spectators = new List<SpectatorEntry>();
    private readonly List<FlashEntry> flashes = new List<FlashEntry>();

    private float cheerEnergy;
    private float booEnergy;
    private float beatTime;

    // Matches RaceAudio's 128 BPM synth pulse (128 / 60 = 2.1333 beats/sec)
    private const float BeatsPerSecond = 128f / 60f;

    public int SpectatorCount => spectators.Count;

    public void RegisterSpectator(Transform tr, float phase, float bobAmp)
    {
        if (tr == null) return;
        spectators.Add(new SpectatorEntry
        {
            transform = tr,
            baseLocalPos = tr.localPosition,
            phase = phase,
            bobAmp = bobAmp
        });
    }

    public void RegisterCameraFlash(SpriteRenderer sr)
    {
        if (sr == null) return;
        Color c = sr.color;
        c.a = 0f;
        sr.color = c;
        flashes.Add(new FlashEntry
        {
            renderer = sr,
            timer = 0f,
            nextPopTime = Random.Range(0.4f, 4.5f)
        });
    }

    /// <summary>Triggers an excited crowd jump & camera-flash burst (e.g., GO!, checkpoint, lap, finish).</summary>
    public void TriggerCheer(float intensity = 1f)
    {
        booEnergy = 0f;
        cheerEnergy = Mathf.Clamp(Mathf.Max(cheerEnergy, intensity), 0f, 1.8f);

        // Immediately pop a few camera flashes across the stands
        for (int i = 0; i < flashes.Count; i++)
        {
            if (Random.value < 0.45f * Mathf.Clamp01(intensity))
            {
                FlashEntry f = flashes[i];
                f.timer = Random.Range(0.10f, 0.20f);
                f.nextPopTime = Random.Range(0.8f, 3.8f);
                flashes[i] = f;
            }
        }
    }

    /// <summary>Crowd slumps & shakes side-to-side in disappointment when the player crashes or falls off.</summary>
    public void TriggerBoo(float intensity = 1f)
    {
        cheerEnergy = 0f;
        booEnergy = Mathf.Clamp(Mathf.Max(booEnergy, intensity), 0f, 1.4f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        beatTime += dt * BeatsPerSecond * Mathf.PI * 2f;
        if (cheerEnergy > 0f)
            cheerEnergy = Mathf.MoveTowards(cheerEnergy, 0f, dt * 0.95f);
        if (booEnergy > 0f)
            booEnergy = Mathf.MoveTowards(booEnergy, 0f, dt * 0.95f);

        float ampScale = 1f + cheerEnergy * 2.2f;
        float speedMult = 1f + cheerEnergy * 1.15f;

        for (int i = 0; i < spectators.Count; i++)
        {
            SpectatorEntry s = spectators[i];
            if (s.transform == null) continue;

            if (booEnergy > 0.01f)
            {
                float shakeX = Mathf.Sin(Time.unscaledTime * 22f + s.phase) * 0.06f * booEnergy;
                s.transform.localPosition = s.baseLocalPos + new Vector3(shakeX, -0.04f * booEnergy, 0f);
            }
            else
            {
                float wave = Mathf.Abs(Mathf.Sin(beatTime * 0.5f * speedMult + s.phase));
                float jump = wave * s.bobAmp * ampScale;
                s.transform.localPosition = s.baseLocalPos + new Vector3(0f, jump, 0f);
            }
        }

        for (int i = 0; i < flashes.Count; i++)
        {
            FlashEntry f = flashes[i];
            if (f.renderer == null) continue;

            if (f.timer > 0f)
            {
                f.timer -= dt;
                float a = Mathf.Clamp01(f.timer / 0.14f) * 0.92f;
                f.renderer.color = new Color(1f, 0.98f, 0.92f, a);
            }
            else
            {
                f.nextPopTime -= dt * (1f + cheerEnergy * 2.4f);
                if (f.nextPopTime <= 0f)
                {
                    f.timer = Random.Range(0.08f, 0.16f);
                    f.nextPopTime = Random.Range(1.8f, 5.5f);
                }
                else if (f.renderer.color.a > 0.001f)
                {
                    f.renderer.color = new Color(1f, 0.98f, 0.92f, 0f);
                }
            }

            flashes[i] = f;
        }
    }
}
