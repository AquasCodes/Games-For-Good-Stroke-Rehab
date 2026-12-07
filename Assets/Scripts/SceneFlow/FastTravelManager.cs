using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Handles scene transitions through the game fade or the onboarding loading screen. The manager
/// is created once by a runtime bootstrap and survives scene loads, so no scene
/// or prefab needs to own an instance. The fade overlay is created in code and
/// also persists.
/// </summary>
public class FastTravelManager : MonoBehaviour
{
    // The bootstrap-created instance; survives scene loads
    private static FastTravelManager instance;
    private const string LoadingScene = "LoadingScene";

    [Header("Transition Settings")]
    // Duration of the fade-out and fade-in effects, in seconds
    [Tooltip("Duration of the fade-out and fade-in effects, in seconds.")]
    [SerializeField] private float fadeDuration = 0.5f;

    // The full-screen black image whose alpha is animated by Fade()
    private Image fadeImage;

    // True from the moment a travel is accepted until its transition ends
    private bool isTransitioning;
    public static bool IsTransitioning => instance != null && instance.isTransitioning;

    /// <summary>
    /// Creates the persistent manager once per play session, after the first
    /// scene loads. Scenes and prefabs no longer contain FastTravelManager
    /// components; buttons call the static TravelToScene entry point instead.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    /// <summary>
    /// The single scene-load entry point (cable car map, pause-menu travel, title
    /// screen): fades out, loads the scene, fades in. Instance-independent; creates
    /// the persistent manager on demand. Returns false for an empty name, when the
    /// manager cannot be created, or when the scene is not in Build Settings; true
    /// when a transition was started or one is already running.
    /// </summary>
    public static bool TravelToScene(string sceneName)
    {
        return TravelToScene(sceneName, -1f);
    }

    /// <summary>
    /// Travel overload with a per-button fade override. A negative override uses
    /// the manager default; zero makes the transition instant. Invalid or
    /// not-in-build scenes log an error and are ignored instead of starting a
    /// transition that could leave the screen black.
    /// </summary>
    public static bool TravelToScene(string sceneName, float fadeDurationOverride)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;

        FastTravelManager manager = EnsureInstance();
        if (manager == null) return false;

        if (manager.isTransitioning) return true;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[FastTravelManager] Cannot travel to '{sceneName}': " +
                           "the scene is not in Build Settings.");
            return false;
        }

        manager.isTransitioning = true;
        if (manager.fadeImage != null) manager.fadeImage.raycastTarget = true;
        manager.StartCoroutine(manager.LoadSceneRoutine(sceneName, fadeDurationOverride));
        return true;
    }

    public static bool TravelWithLoadingScreen(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName) || sceneName == LoadingScene ||
            !Application.CanStreamedLevelBeLoaded(sceneName) || !Application.CanStreamedLevelBeLoaded(LoadingScene))
        {
            Debug.LogError($"[FastTravelManager] The loading screen or destination '{sceneName}' is missing from Build Settings.");
            return false;
        }

        FastTravelManager manager = EnsureInstance();
        if (manager.isTransitioning) return false;

        manager.isTransitioning = true;
        manager.fadeImage.raycastTarget = true;
        manager.StartCoroutine(manager.LoadWithProgress(sceneName));
        return true;
    }

    private IEnumerator LoadWithProgress(string sceneName)
    {
        string sourceScene = SceneManager.GetActiveScene().name;
        AsyncOperation destination = null;
        try
        {
            AsyncOperation showScreen = SceneManager.LoadSceneAsync(LoadingScene);
            if (showScreen == null) yield break;
            yield return showScreen;

            var screen = FindAnyObjectByType<LoadingScreen>();
            if (screen != null) screen.SetProgress(0);
            yield return null;

            destination = SceneManager.LoadSceneAsync(sceneName);
            if (destination == null)
            {
                Debug.LogError($"[FastTravelManager] Failed to start loading '{sceneName}'. Returning to '{sourceScene}'.");
                yield return SceneManager.LoadSceneAsync(sourceScene);
                yield break;
            }

            if (screen == null)
            {
                Debug.LogError("[FastTravelManager] The loading scene has no progress display.");
                yield return destination;
                yield break;
            }

            destination.allowSceneActivation = false;
            // Unity stops at 0.9 when all scene data is loaded and ready for activation.
            while (destination.progress < .9f && !destination.isDone)
            {
                screen.SetProgress(destination.progress);
                yield return null;
            }

            screen.SetProgress(1);
            yield return null;
            destination.allowSceneActivation = true;
            yield return destination;
        }
        finally
        {
            if (destination != null) destination.allowSceneActivation = true;
            isTransitioning = false;
            if (fadeImage != null) fadeImage.raycastTarget = false;
        }
    }

    /// <summary>Creates the persistent manager on first use and returns it.</summary>
    private static FastTravelManager EnsureInstance()
    {
        if (instance != null) return instance;

        GameObject managerGo = new GameObject("FastTravelManager");
        DontDestroyOnLoad(managerGo);
        instance = managerGo.AddComponent<FastTravelManager>();
        instance.CreateFadeOverlay();
        return instance;
    }

    /// <summary>
    /// Fades to black, runs the callback while the screen is hidden (e.g. to
    /// teleport the player), then fades back in. Uses unscaled time, so it keeps
    /// working while paused. Does not load a scene.
    /// </summary>
    public static IEnumerator FadeOutThenIn(System.Action duringBlack, float fadeOutTime, float fadeInTime)
    {
        FastTravelManager manager = EnsureInstance();
        if (manager == null || manager.fadeImage == null)
        {
            duringBlack?.Invoke();
            yield break;
        }

        manager.isTransitioning = true;
        try
        {
            manager.fadeImage.raycastTarget = true;
            yield return manager.Fade(0f, 1f, fadeOutTime);

            duringBlack?.Invoke();

            yield return manager.Fade(1f, 0f, fadeInTime);
        }
        finally
        {
            manager.isTransitioning = false;
            if (manager.fadeImage != null)
            {
                manager.fadeImage.raycastTarget = false;
                manager.fadeImage.color = new Color(0f, 0f, 0f, 0f);
            }
        }
    }

    /// <summary>
    /// Immediately clears any in-progress fade overlay and resets the transition flag.
    /// Use when a coroutine driving FadeOutThenIn is stopped externally, so an
    /// interrupted fade cannot leave the screen black.
    /// </summary>
    public static void ClearTransientFade()
    {
        if (instance == null) return;

        instance.isTransitioning = false;
        if (instance.fadeImage != null)
        {
            instance.fadeImage.raycastTarget = false;
            instance.fadeImage.color = new Color(0f, 0f, 0f, 0f);
        }
    }

    /// <summary>
    /// Builds the persistent screen-space overlay: a full-screen invisible black
    /// Image used by Fade(). Its raycastTarget is toggled during transitions so
    /// map buttons cannot be double-pressed.
    /// </summary>
    private void CreateFadeOverlay()
    {
        Canvas canvas = UIFactory.CreateScreenCanvas("FadeCanvas", 32767, persistAcrossScenes: true);

        GameObject imageObj = new GameObject("FadeImage");
        imageObj.transform.SetParent(canvas.transform, false);
        fadeImage = imageObj.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
        RectTransform rect = fadeImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// The full transition: fade to black (input blocked), load the scene
    /// asynchronously with SceneManager, then fade back in and unblock input.
    /// Always clears the transition flag and overlay in finally so a failed or
    /// interrupted load cannot leave a permanent black screen.
    /// </summary>
    private IEnumerator LoadSceneRoutine(string sceneName, float fadeDurationOverride)
    {
        float duration = fadeDurationOverride >= 0f ? fadeDurationOverride : fadeDuration;

        try
        {
            fadeImage.raycastTarget = true;
            yield return Fade(0f, 1f, duration);

            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
            if (asyncLoad == null)
            {
                Debug.LogError($"[FastTravelManager] Failed to start loading '{sceneName}'. " +
                               "Returning to the current scene.");
                yield return Fade(1f, 0f, duration);
                yield break;
            }

            while (!asyncLoad.isDone)
            {
                yield return null;
            }

            yield return Fade(1f, 0f, duration);
        }
        finally
        {
            isTransitioning = false;
            if (fadeImage != null)
            {
                fadeImage.raycastTarget = false;
                fadeImage.color = new Color(0f, 0f, 0f, 0f);
            }
        }
    }

    /// <summary>Animates the overlay's alpha from `from` to `to` over duration; unscaled so pauses don't freeze the fade.</summary>
    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            fadeImage.color = new Color(0f, 0f, 0f, to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            float alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            fadeImage.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
            // A long frame during scene activation should not consume the whole fade-in.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
        }
        fadeImage.color = new Color(0f, 0f, 0f, to);
    }
}
