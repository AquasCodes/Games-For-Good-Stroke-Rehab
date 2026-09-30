using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FastTravelManager : MonoBehaviour
{
    public static FastTravelManager Instance { get; private set; }

    [Header("Transition Settings")]
    [Tooltip("Optional delay before scene loads (e.g., for a fade-out effect).")]
    [SerializeField] private float transitionDelay = 0.5f;

    private void Awake()
    {
        // Singleton pattern to persist across scene loads
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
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
        // Add additional transition logic here if needed (e.g., triggering a canvas fade-out)
        yield return new WaitForSeconds(transitionDelay);

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);

        while (!asyncLoad.isDone)
        {
            yield return null;
        }
    }
}