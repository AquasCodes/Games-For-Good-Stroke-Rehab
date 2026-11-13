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
    /// persistent manager on demand. Returns false for an empty scene name so
    /// callers can fall back to a direct load.
    /// </summary>
    public static bool TravelToScene(string sceneName)
    {
        return TravelToScene(sceneName, -1f);
    }

    /// <summary>
    /// Travel overload with a per-button fade override. A negative override uses
    /// the manager default; zero makes the transition instant.
    /// </summary>
    public static bool TravelToScene(string sceneName, float fadeDurationOverride)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;

        FastTravelManager manager = EnsureInstance();
        if (manager == null) return false;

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
    /// </summary>
    private IEnumerator LoadSceneRoutine(string sceneName, float fadeDurationOverride)
    {
        float duration = fadeDurationOverride >= 0f ? fadeDurationOverride : fadeDuration;

        // Fade to black, blocking input while fading
        fadeImage.raycastTarget = true;
        yield return Fade(0f, 1f, duration);

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        // Fade back in once the new scene is loaded
        yield return Fade(1f, 0f, duration);
        fadeImage.raycastTarget = false;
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
