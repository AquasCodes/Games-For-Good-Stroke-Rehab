using UnityEngine;

/// <summary>
/// Stateless button glue for the cable-car map and title screen. Buttons point
/// their onClick at this component instead of at a manager instance; it
/// forwards the target scene to the persistent FastTravelManager bootstrap.
/// </summary>
public class FastTravelButton : MonoBehaviour
{
    // Negative uses the manager's default fade; zero makes the transition instant
    [Tooltip("Optional fade override for this button. Negative uses the manager default; zero makes the transition instant.")]
    [SerializeField] private float fadeDurationOverride = -1f;

    public void TravelToScene(string sceneName)
    {
        FastTravelManager.TravelToScene(sceneName, fadeDurationOverride);
    }

    public void TravelWithLoadingScreen(string sceneName)
    {
        FastTravelManager.TravelWithLoadingScreen(sceneName);
    }
}
