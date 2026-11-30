using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Handles quick travel from the cable car map and the title screen: fades the
/// screen to black, loads the requested scene, then fades back in. The manager
/// is created once by a runtime bootstrap and survives scene loads, so no scene
/// or prefab needs to own an instance. The fade overlay is created in code and
/// also persists.
/// </summary>
public class FastTravelManager : MonoBehaviour
{
    // The bootstrap-created instance; survives scene loads
    private static FastTravelManager instance;

    [Header("Transition Settings")]
    // Duration of the fade-out and fade-in effects, in seconds
    [Tooltip("Duration of the fade-out and fade-in effects, in seconds.")]
    [SerializeField] private float fadeDuration = 0.5f;

    // The full-screen black image whose alpha is animated by Fade()
    private Image fadeImage;

    // True from the moment a travel is accepted until its transition ends
    private bool isTransitioning;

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
    /// Entry point used by cable car map buttons and the title screen: fades
    /// out, loads the scene, fades in. Instance-independent; creates the
    /// persistent manager on demand. Returns false only for an empty scene name
    /// or when the manager cannot be created. A request that arrives during an
    /// active transition is ignored and returns true.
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
            return true;
        }

        manager.isTransitioning = true;
        if (manager.fadeImage != null) manager.fadeImage.raycastTarget = true;
        manager.StartCoroutine(manager.LoadSceneRoutine(sceneName, fadeDurationOverride));
        return true;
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
        GameObject canvasObj = new GameObject("FadeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();
        DontDestroyOnLoad(canvasObj);

        GameObject imageObj = new GameObject("FadeImage");
        imageObj.transform.SetParent(canvasObj.transform, false);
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
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            fadeImage.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }
        fadeImage.color = new Color(0f, 0f, 0f, to);
    }
}
