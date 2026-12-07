using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps the mouse cursor visible and unlocked while the title screen is active.
///
/// Cursor lock/visibility is global state. Gameplay scenes lock and hide it via
/// MouseLook/PlayerSessionControl, and TitleScene has no cursor-owning scripts of
/// its own, so arriving at the title from gameplay (or re-entering play mode)
/// can leave the cursor hidden and make the Adventure button unclickable.
///
/// The guard is created once per play session and persists across scene loads,
/// so no scene or prefab needs to reference it.
/// </summary>
public sealed class TitleCursorGuard : MonoBehaviour
{
    private const string TitleSceneName = "TitleScene";

    private static TitleCursorGuard instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;

        GameObject go = new GameObject("TitleCursorGuard");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TitleCursorGuard>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == TitleSceneName) ShowCursor();
    }

    private void Update()
    {
        // Re-assert every frame while the title is active so any late cursor state
        // change cannot leave the menu unclickable. This is cheap and title-only.
        if (SceneManager.GetActiveScene().name == TitleSceneName) ShowCursor();
    }

    private static void ShowCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
