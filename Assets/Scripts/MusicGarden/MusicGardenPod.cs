using System.Collections;
using UnityEngine;

/// <summary>
/// A flower that appears in the bed for an active tone. Purely visual: the
/// palette buttons toggle it on/off, so it has no click handling.
/// </summary>
public class MusicGardenPod : MonoBehaviour
{
    [SerializeField] private Renderer bloomRenderer;
    [SerializeField] private TextMesh label;

    private MaterialPropertyBlock propertyBlock;
    private Vector3 baseScale;
    private Vector3 restScale;
    private bool baseScaleCaptured;
    private bool isGrowing;
    private int partIndex = -1;

    public int PartIndex => partIndex;

    /// <summary>Editor-time wiring for the bloom template used by the scene builder.</summary>
    public void Configure(Renderer bloom, TextMesh labelText)
    {
        bloomRenderer = bloom;
        label = labelText;
    }

    private void Awake()
    {
        CaptureBaseScale();
    }

    /// <summary>Shows the tone's color and short label on this bloom.</summary>
    public void SetTone(int index, Color color, string shortName)
    {
        partIndex = index;
        SetBloomColor(color);
        SetLabel(shortName);
    }

    public void ClearTone()
    {
        partIndex = -1;
        SetBloomColor(new Color(0.30f, 0.33f, 0.38f, 1f));
        SetLabel(string.Empty);
    }

    private void CaptureBaseScale()
    {
        if (baseScaleCaptured) return;
        baseScale = transform.localScale;
        restScale = baseScale;
        baseScaleCaptured = true;
    }

    private void SetBloomColor(Color color)
    {
        if (bloomRenderer == null) return;

        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
        bloomRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor("_Color", color);
        propertyBlock.SetColor("_BaseColor", color);
        bloomRenderer.SetPropertyBlock(propertyBlock);
    }

    private void SetLabel(string text)
    {
        if (label != null) label.text = text;
    }

    /// <summary>
    /// Grows the plant in when it is placed: starts at startScale (relative to the
    /// template's size) and eases up to endScale over duration seconds.
    /// </summary>
    public void Grow(float startScale, float endScale, float duration)
    {
        if (!isActiveAndEnabled) return;
        CaptureBaseScale();
        StopAllCoroutines();

        restScale = baseScale * Mathf.Max(0f, endScale);
        isGrowing = true;

        if (duration <= 0f)
        {
            transform.localScale = restScale;
            isGrowing = false;
            return;
        }

        StartCoroutine(GrowRoutine(Mathf.Max(0f, startScale), Mathf.Max(0f, endScale), duration));
    }

    private IEnumerator GrowRoutine(float startScale, float endScale, float duration)
    {
        transform.localScale = baseScale * startScale;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Ease-out: shoots up quickly as a sprout, then settles into full size.
            float eased = 1f - (1f - t) * (1f - t);
            transform.localScale = baseScale * Mathf.LerpUnclamped(startScale, endScale, eased);
            yield return null;
        }

        transform.localScale = restScale;
        isGrowing = false;
    }

    /// <summary>Small pop when the song loops. Skipped while the plant is still growing in.</summary>
    public void Pulse()
    {
        if (!isActiveAndEnabled || isGrowing) return;
        CaptureBaseScale();
        StopAllCoroutines();
        StartCoroutine(PulseRoutine());
    }

    private IEnumerator PulseRoutine()
    {
        const float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float bump = Mathf.Sin(t * Mathf.PI);
            transform.localScale = restScale * (1f + 0.12f * bump);
            yield return null;
        }

        transform.localScale = restScale;
    }
}
