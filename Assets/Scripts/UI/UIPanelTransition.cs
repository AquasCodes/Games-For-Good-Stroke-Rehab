using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Shared unscaled-time UI panel animations (slides/fades), so menus don't each
/// hand-roll the same lerp loop. Works while paused because it uses unscaled time.
/// </summary>
public static class UIPanelTransition
{
    /// <summary>
    /// Slides a RectTransform's anchoredPosition from <paramref name="from"/> to
    /// <paramref name="to"/> over the duration. onProgress receives the eased 0..1
    /// value (for syncing fades); onComplete runs when finished.
    /// </summary>
    public static IEnumerator SlideAnchoredPosition(RectTransform rect, Vector2 from, Vector2 to,
        float duration, AnimationCurve curve, Action<float> onProgress = null, Action onComplete = null)
    {
        if (rect == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        AnimationCurve easing = curve ?? AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        float safeDuration = Mathf.Max(0.01f, duration);
        float t = 0f;

        while (t < 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / safeDuration);
            float eased = easing.Evaluate(t);
            rect.anchoredPosition = Vector2.Lerp(from, to, eased);
            onProgress?.Invoke(eased);
            yield return null;
        }

        rect.anchoredPosition = to;
        onProgress?.Invoke(1f);
        onComplete?.Invoke();
    }

    /// <summary>Fades a CanvasGroup from one alpha to another over the duration (unscaled time).</summary>
    public static IEnumerator Fade(CanvasGroup group, float from, float to, float duration, Action onComplete = null)
    {
        if (group == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        float safeDuration = Mathf.Max(0.01f, duration);
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / safeDuration);
            group.alpha = Mathf.Lerp(from, to, t);
            yield return null;
        }

        group.alpha = to;
        onComplete?.Invoke();
    }
}
