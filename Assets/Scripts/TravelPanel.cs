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

    [HideInInspector] public PauseMenu pauseMenu;

    private bool built;
    private bool wired;

    private void Awake()
    {
        BuildDefaults();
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
    }

    public void HideTravel() => gameObject.SetActive(false);

    /// <summary>
    /// Closes the pause menu, then travels using the cable-car fade transition
    /// when available (otherwise loads the scene directly).
    /// </summary>
    public void Travel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;

        if (pauseMenu != null) pauseMenu.SetPaused(false);
        else HideTravel();

        if (FastTravelManager.Instance != null)
        {
            FastTravelManager.Instance.TravelToScene(sceneName);
        }
        else
        {
            SceneManager.LoadScene(sceneName);
        }
    }

    private Button CreateDefaultButton(string name, string label)
    {
        return PauseMenu.CreateButton(name, label, EnsureControlsArea());
    }

    #region Layout helpers

    private RectTransform controlsArea;

    private RectTransform EnsureControlsArea()
    {
        if (controlsArea != null) return controlsArea;

        Transform existing = transform.Find("ControlsArea");
        if (existing is RectTransform existingRt)
        {
            controlsArea = existingRt;
            return controlsArea;
        }

        GameObject go = new GameObject("ControlsArea", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = 20f;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.08f);
        rt.anchorMax = new Vector2(1f, 0.85f);
        rt.offsetMin = new Vector2(30f, 0f);
        rt.offsetMax = new Vector2(-30f, 0f);
        controlsArea = rt;
        return rt;
    }

    #endregion
}
