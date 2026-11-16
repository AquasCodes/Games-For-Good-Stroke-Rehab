using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Quick-travel panel opened from the pause menu. Hub / Fishing / Rock Climbing
/// destinations plus a Back button. Travel uses the same transition as the
/// cable-car map (FastTravelManager), falling back to a direct scene load.
/// </summary>
public class TravelPanel : MonoBehaviour
{
    [Header("UI (optional - defaults built if empty)")]
    [SerializeField] private Button hubButton;
    [SerializeField] private Button fishingButton;
    [SerializeField] private Button rockClimbingButton;
    [SerializeField] private Button backButton;

    [Header("Scenes")]
    [SerializeField] private string hubScene = "HubScene";
    [SerializeField] private string fishingScene = "FishingMiniGameScene";
    [SerializeField] private string rockClimbingScene = "RockClimbingMinigameScene";

    [Header("Map Display (optional)")]
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private Image hubLocator;
    [SerializeField] private Image fishingLocator;
    [SerializeField] private Image rockClimbingLocator;

    [HideInInspector] public PauseMenu pauseMenu;

    private bool built;
    private bool wired;

    private void Awake()
    {
        BuildDefaults();
        if (mapPanel != null) mapPanel.SetActive(false);
    }

    /// <summary>Builds missing default buttons and wires them once.</summary>
    public void BuildDefaults()
    {
        if (built) return;
        built = true;

        if (hubButton == null) hubButton = CreateDefaultButton("HubButton", "Hub");
        if (fishingButton == null) fishingButton = CreateDefaultButton("FishingButton", "Fishing");
        if (rockClimbingButton == null) rockClimbingButton = CreateDefaultButton("RockClimbingButton", "Rock Climbing");
        if (backButton == null) backButton = CreateDefaultButton("BackButton", "Back");

        WireControls();
    }

    private void WireControls()
    {
        if (wired) return;
        wired = true;

        if (hubButton != null) hubButton.onClick.AddListener(() => Travel(hubScene));
        if (fishingButton != null) fishingButton.onClick.AddListener(() => Travel(fishingScene));
        if (rockClimbingButton != null) rockClimbingButton.onClick.AddListener(() => Travel(rockClimbingScene));
        if (backButton != null) backButton.onClick.AddListener(HideTravel);
    }

    public void ShowTravel()
    {
        BuildDefaults();
        gameObject.SetActive(true);
        if (mapPanel != null) mapPanel.SetActive(true);
    }

    public void HideTravel()
    {
        gameObject.SetActive(false);
        if (mapPanel != null) mapPanel.SetActive(false);
    }

    /// <summary>
    /// Closes the pause menu, then travels using the cable-car fade transition
    /// when available (otherwise loads the scene directly).
    /// </summary>
    public void Travel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        if (pauseMenu != null) pauseMenu.SetPaused(false);
        else HideTravel();

        if (!FastTravelManager.TravelToScene(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
    }

    private Button CreateDefaultButton(string name, string label)
    {
        return PauseMenu.CreateButton(name, label, PauseMenu.GetOrCreateControlsArea(transform));
    }
}
