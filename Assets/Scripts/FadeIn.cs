using UnityEngine;

/// <summary>
/// Fades a CanvasGroup from 0 to 1 over a duration. Shared by the minigame
/// status text (FishingMinigame and ClimbingMinigame).
/// </summary>
public class FadeIn : MonoBehaviour
{
    private CanvasGroup fader;
    private float duration;
    private float t;

    public void Begin(float fadeDuration)
    {
        duration = fadeDuration;
        t = 0f;
        if (fader == null) fader = GetComponent<CanvasGroup>();
        if (fader != null) fader.alpha = 0f;
    }

    private void Update()
    {
        if (fader == null || t >= duration || fader.alpha >= 1f) return;

        t += Time.deltaTime;
        fader.alpha = Mathf.Clamp01(t / duration);
    }
}