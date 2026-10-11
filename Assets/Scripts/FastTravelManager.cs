using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class FastTravelManager : MonoBehaviour
{
    public static FastTravelManager Instance { get; private set; }

    [Header("Transition Settings")]
    [Tooltip("Duration of the fade-out and fade-in effects, in seconds.")]
    [SerializeField] private float fadeDuration = 0.5f;

    private Image fadeImage;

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
        else
        {
            Destroy(gameObject);
        }
    }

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
    /// Call this from a UI Button's OnClick event by passing the exact target scene name.
    /// </summary>
    public void TravelToScene(string sceneName)
    {
        StartCoroutine(LoadSceneRoutine(sceneName));
    }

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