using UnityEngine;
using UnityEngine.EventSystems;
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

    [Header("Map Highlight")]
    [Tooltip("Outline color drawn around the map locator that matches the highlighted travel button.")]
    [SerializeField] private Color locatorHighlightColor = new Color(1f, 0.85f, 0.15f, 1f);

    [Tooltip("Thickness of the locator outline in pixels.")]
    [SerializeField, Min(0f)] private float locatorHighlightThickness = 3f;

    private bool built;
    private bool wired;

    private Outline hubOutline;
    private Outline fishingOutline;
    private Outline rockClimbingOutline;

    private void Awake()
    {
        BuildDefaults();
        EnsureHighlights();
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
        EnsureHighlights();
        gameObject.SetActive(true);
        if (mapPanel != null) mapPanel.SetActive(true);
        ClearHighlights();
    }

    public void HideTravel()
    {
        ClearHighlights();
        gameObject.SetActive(false);
        if (mapPanel != null) mapPanel.SetActive(false);
    }

    private void Update()
    {
        if (EventSystem.current == null) return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        SetOutline(hubOutline, Matches(selected, hubButton));
        SetOutline(fishingOutline, Matches(selected, fishingButton));
        SetOutline(rockClimbingOutline, Matches(selected, rockClimbingButton));
    }

    private void EnsureHighlights()
    {
        hubOutline = GetOrAddOutline(hubLocator);
        fishingOutline = GetOrAddOutline(fishingLocator);
        rockClimbingOutline = GetOrAddOutline(rockClimbingLocator);
    }

    private Outline GetOrAddOutline(Image locator)
    {
        if (locator == null) return null;

        Outline outline = locator.GetComponent<Outline>();
        if (outline == null) outline = locator.gameObject.AddComponent<Outline>();

        outline.effectColor = locatorHighlightColor;
        outline.effectDistance = new Vector2(locatorHighlightThickness, -locatorHighlightThickness);
        outline.useGraphicAlpha = true;
        outline.enabled = false;
        return outline;
    }

    private void ClearHighlights()
    {
        if (hubOutline != null) hubOutline.enabled = false;
        if (fishingOutline != null) fishingOutline.enabled = false;
        if (rockClimbingOutline != null) rockClimbingOutline.enabled = false;
    }

    private static void SetOutline(Outline outline, bool on)
    {
        if (outline != null) outline.enabled = on;
    }

    private static bool Matches(GameObject selected, Button button)
    {
        if (selected == null || button == null) return false;
        if (selected == button.gameObject) return true;
        return selected.GetComponentInParent<Button>() == button;
    }

    /// <summary>
    /// Closes the pause menu, then travels through the single shared loader
    /// (FastTravelManager handles the fade and Build Settings validation).
    /// </summary>
    public void Travel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        if (pauseMenu != null) pauseMenu.SetPaused(false);
        else HideTravel();

        FastTravelManager.TravelToScene(sceneName);
    }

    private Button CreateDefaultButton(string name, string label)
    {
        return PauseMenu.CreateButton(name, label, PauseMenu.GetOrCreateControlsArea(transform));
    }
}
