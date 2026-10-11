using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Singleton that handles quick travel from the cable car map: fades the screen
/// to black, loads the requested scene, then fades back in. The fade overlay
/// (FadeCanvas/FadeImage + FadeClickBlocker) is created in code and also persists.
/// </summary>
public class FastTravelManager : MonoBehaviour
{
    // The surviving instance; created in Awake, survives scene loads
    public static FastTravelManager Instance { get; private set; }

    [Header("Transition Settings")]
    // Duration of the fade-out and fade-in effects, in seconds
    [Tooltip("Duration of the fade-out and fade-in effects, in seconds.")]
    [SerializeField] private float fadeDuration = 0.5f;

    // The full-screen black image whose alpha is animated by Fade()
    private Image fadeImage;

    /// <summary>
    /// Sets up the singleton: first instance detaches from the CableCar prefab
    /// (DontDestroyOnLoad only works on root objects) so its coroutines survive
    /// scene loads; later duplicates stay alive as proxies that forward
    /// TravelToScene calls to the real instance (their scene's buttons are
    /// wired to them).
    /// </summary>
    private void Awake()
    {
        // Singleton pattern to persist across scene loads
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad only works on root objects; this manager lives
            // as a child inside the CableCar prefab, so detach it first or the
            // coroutine dies when the scene unloads (black screen, no fade-in).
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            CreateFadeOverlay();
        }
    }

    /// <summary>
    /// Builds the persistent screen-space overlay: a full-screen invisible black
    /// Image used by Fade(), plus FadeClickBlocker to stop clicks while it is visible.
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

        // Block clicks during fades so the map buttons can't be double-pressed
        var blocker = imageObj.AddComponent<FadeClickBlocker>();
        blocker.image = fadeImage;
    }

    /// <summary>
    /// Entry point used by cable car map buttons: fades out, loads the scene, fades in.
    /// Safe to call from UI Button OnClick with the exact target scene name.
    /// Duplicates forward the call to the persistent instance.
    /// </summary>
    public void TravelToScene(string sceneName)
    {
        if (Instance != null && Instance != this)
        {
            Instance.TravelToScene(sceneName);
            return;
        }

        StartCoroutine(LoadSceneRoutine(sceneName));
    }

    /// <summary>
    /// The full transition: fade to black (input blocked), load the scene
    /// asynchronously with SceneManager, then fade back in and unblock input.
    /// </summary>
    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        // Fade to black, blocking input while fading
        fadeImage.raycastTarget = true;
        yield return Fade(0f, 1f);

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        // Fade back in once the new scene is loaded
        yield return Fade(1f, 0f);
        fadeImage.raycastTarget = false;
    }

    /// <summary>Animates the overlay's alpha from `from` to `to` over fadeDuration; unscaled so pauses don't freeze the fade.</summary>
    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeDuration));
            fadeImage.color = new Color(0f, 0f, 0f, alpha);
            yield return null;
        }
        fadeImage.color = new Color(0f, 0f, 0f, to);
    }
}