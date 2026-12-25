using System.Collections;
using UnityEngine;

/// <summary>
/// Visual feedback on each track checkpoint gate (floor timing strip + side pylons).
/// Flashes green when ahead of pace or coral/red when behind pace.
/// </summary>
public class CheckpointGateVisual : MonoBehaviour
{
    private SpriteRenderer[] renderers;
    private Color idleStripColor = new Color(0.75f, 0.85f, 1f, 0.16f);
    private Color idlePylonColor = new Color(0.85f, 0.90f, 0.96f, 0.72f);
    private Coroutine flashRoutine;

    public void Initialize(SpriteRenderer[] targetRenderers)
    {
        renderers = targetRenderers;
        ApplyIdle();
    }

    public void Flash(bool aheadOfPace)
    {
        if (renderers == null || renderers.Length == 0) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(aheadOfPace));
    }

    void ApplyIdle()
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].color = i == 0 ? idleStripColor : idlePylonColor;
        }
    }

    IEnumerator FlashRoutine(bool ahead)
    {
        Color flashColor = ahead
            ? new Color(0.133f, 0.773f, 0.369f, 0.92f)  // #22C55E green
            : new Color(0.937f, 0.267f, 0.267f, 0.92f); // #EF4444 coral-red

        Color settledStrip = new Color(flashColor.r, flashColor.g, flashColor.b, 0.26f);
        Color settledPylon = new Color(flashColor.r, flashColor.g, flashColor.b, 0.85f);

        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = flashColor;

        float elapsed = 0f;
        const float duration = 0.55f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].color = Color.Lerp(flashColor, i == 0 ? settledStrip : settledPylon, t);
            }
            yield return null;
        }

        flashRoutine = null;
    }
}
