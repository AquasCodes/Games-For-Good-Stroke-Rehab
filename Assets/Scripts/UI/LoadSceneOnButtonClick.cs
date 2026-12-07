using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loads a scene when a UI Button is clicked, through the shared FastTravelManager
/// transition (fade + Build Settings validation). Attach this to the Adventure
/// button (or drag its Button into the Button field). The default scene is
/// CalibrationScene. If you prefer, disable Auto Wire and call LoadScene()
/// from the Button's OnClick list instead.
/// </summary>
[DisallowMultipleComponent]
public class LoadSceneOnButtonClick : MonoBehaviour
{
    [Header("Target Scene")]
    [Tooltip("Name of the scene to load. Must be included in the build profile's scene list.")]
    [SerializeField] private string sceneName = "CalibrationScene";

    [Header("Button")]
    [Tooltip("Button to listen to. Defaults to the Button on this GameObject.")]
    [SerializeField] private Button button;

    [Tooltip("Automatically listen for the button click. Disable if wiring LoadScene() in the Button's OnClick list.")]
    [SerializeField] private bool autoWire = true;

    private void Awake()
    {
        if (button == null) button = GetComponent<Button>();

        if (autoWire && button != null) button.onClick.AddListener(LoadScene);
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(LoadScene);
    }

    [ContextMenu("Load Scene")]
    public void LoadScene()
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("[LoadSceneOnButtonClick] No scene name assigned.", this);
            return;
        }

        // Single load path: FastTravelManager validates the Build Settings entry,
        // fades out/in, and logs an error if the scene cannot be loaded.
        FastTravelManager.TravelToScene(sceneName);
    }
}
