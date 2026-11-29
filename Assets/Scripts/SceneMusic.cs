using System.Collections;
using UnityEngine;

/// <summary>
/// Per-scene background music. Add this to any GameObject in a scene (or the
/// camera), assign the scene's audio clip, and it plays on load. Audio is 2D by
/// default, so the AudioListener's position doesn't matter. Keep it playing
/// across the minigame? Place the GameObject under a persistent parent - by
/// default the music stops with the scene, which is the per-scene behavior.
/// </summary>
public class SceneMusic : MonoBehaviour
{
    [Tooltip("Audio clip played as this scene's background music.")]
    [SerializeField] private AudioClip clip;

    [Tooltip("Loop the clip while this scene is loaded.")]
    [SerializeField] private bool loop = true;

    [Tooltip("Music volume (0-1).")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.5f;

    [Tooltip("Seconds to fade in from silence at scene start. 0 = instant.")]
    [SerializeField, Min(0f)] private float fadeIn = 1f;

    private AudioSource source;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (clip == null) return;

        source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.loop = loop;
        source.volume = fadeIn > 0f ? 0f : volume;
        source.spatialBlend = 0f;    // 2D - plays regardless of listener position
        source.clip = clip;
        source.Play();

        if (fadeIn > 0f) fadeRoutine = StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        while (t < fadeIn && source != null)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Clamp01(t / fadeIn) * volume;
            yield return null;
        }
        if (source != null) source.volume = volume;
        fadeRoutine = null;
    }

    /// <summary>Fades the music out over seconds and stops it (call before scene transitions).</summary>
    public void StopWithFade(float seconds)
    {
        if (source == null || !source.isPlaying) return;

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (seconds <= 0f)
        {
            source.volume = 0f;
            source.Stop();
            return;
        }
        fadeRoutine = StartCoroutine(FadeOut(seconds));
    }

    /// <summary>Fades the scene music back in (after StopWithFade), restarting the clip if it stopped.</summary>
    public void ResumeWithFade(float seconds)
    {
        if (source == null || source.clip == null) return;

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (!source.isPlaying)
        {
            source.volume = 0f;
            source.Play();
        }

        if (seconds <= 0f)
        {
            source.volume = volume;
            return;
        }
        fadeRoutine = StartCoroutine(FadeTo(volume, seconds));
    }

    private IEnumerator FadeOut(float seconds)
    {
        float startVolume = source.volume;
        float t = 0f;
        while (t < seconds && source != null && source.isPlaying)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, 0f, t / seconds);
            yield return null;
        }
        if (source != null)
        {
            source.volume = 0f;
            source.Stop();
        }
        fadeRoutine = null;
    }

    private IEnumerator FadeTo(float targetVolume, float seconds)
    {
        float startVolume = source.volume;
        float t = 0f;
        while (t < seconds && source != null)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, targetVolume, t / seconds);
            yield return null;
        }
        if (source != null) source.volume = targetVolume;
        fadeRoutine = null;
    }
}