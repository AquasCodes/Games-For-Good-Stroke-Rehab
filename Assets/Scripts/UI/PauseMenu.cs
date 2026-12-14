using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Pause menu: Esc toggles it, gameplay freezes softly (no hard timescale stop by default),
/// cursor unlocks. The menu is a narrow sidebar docked to the left edge that slides
/// in/out for an immersive feel instead of a blocking centered popup.
/// Buttons: Back to Game, Options, Save & Quit. UI can be built in the editor and
/// assigned here, or a default canvas is generated if fields are empty.
/// Button assets made by the artists can replace the generated ones later.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Optional InputActionAsset with a PauseMenu/Pause action; otherwise raw Esc key is used.")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("UI (optional - defaults built if empty)")]
    [Tooltip("Panel that slides in from the left edge. If empty, one is generated.")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private OptionsPanel optionsPanel;
    [SerializeField] private TravelPanel travelPanel;
    [SerializeField] private InventoryUI inventoryPanel;
    [SerializeField] private Button backButton;
    [SerializeField] private Button travelButton;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Button scoreboardButton;
    [SerializeField] private GameObject scoreboardPanel;
    [SerializeField] private Text scoreboardText;
    [SerializeField] private Button scoreboardBackButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button saveQuitButton;

    [Header("Slide Animation")]
    [Tooltip("Seconds the sidebar takes to slide in/out.")]
    [SerializeField] private float slideDuration = 0.25f;
    [Tooltip("Animation curve for the slide (ease in/out).")]
    [SerializeField] private AnimationCurve slideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Behavior")]
    [Tooltip("If true, Time.timeScale is set to 0 while open (full pause). Leave false for a softer, more immersive feel.")]
    [SerializeField] private bool hardPause = false;

    [Tooltip("Scene loaded by the Save & Quit button (return to the title screen).")]
    [SerializeField] private string titleSceneName = "TitleScene";

    [Header("Menu Navigation")]
    [Tooltip("Video played over the active/hovered menu button. Falls back to Resources/HoverButtonSketchAnimation_White_NoOutline.")]
    [SerializeField] private VideoClip menuHoverClip;

    [Tooltip("Colours within this distance of black are keyed out of the hover video (removes its black background).")]
    [SerializeField, Range(0f, 1f)] private float hoverKeyThreshold = 0.08f;

    [Tooltip("Softness of the chroma-key edge on the hover video.")]
    [SerializeField, Range(0.001f, 1f)] private float hoverKeySoftness = 0.08f;

    [Tooltip("Width of the hover video relative to the button (1 = full button width).")]
    [SerializeField, Range(0.1f, 1.5f)] private float hoverWidthScale = 0.85f;

    public bool IsPaused { get; private set; }

    private InputAction pauseAction;
    private GameObject pauseRoot;
    private RectTransform panelRt;
    private Vector2 panelHiddenPos;
    private Vector2 panelShownPos;
    private Coroutine slideRoutine;
    private CanvasGroup dimGroup;

    private void Awake()
    {
        BuildDefaultUIIfMissing();
        if (pausePanel != null)
        {
            Transform parent = pausePanel.transform.parent;
            pauseRoot = parent != null ? parent.gameObject : pausePanel;
            panelRt = pausePanel.GetComponent<RectTransform>();
        }
        if (optionsPanel != null) optionsPanel.pauseMenu = this;
        if (travelPanel != null) travelPanel.pauseMenu = this;
        if (inventoryPanel == null) inventoryPanel = FindAnyObjectByType<InventoryUI>();

        if (scoreboardButton == null) EnsureScoreboardButton();
        if (scoreboardPanel == null) BuildDefaultScoreboard();
        HideScoreboard();

        if (inputActions != null)
        {
            // Prefer PlayerControls/Movement:Pause; fall back to a PauseMenu map if one is added later.
            InputActionMap map = inputActions.FindActionMap("Movement", false)
                               ?? inputActions.FindActionMap("PauseMenu", false);
            pauseAction = map != null ? map.FindAction("Pause", false) : null;
        }

        if (backButton != null) backButton.onClick.AddListener(OnClickBackToGame);
        if (travelButton != null) travelButton.onClick.AddListener(OnClickTravel);
        if (inventoryButton != null)
        {
            inventoryButton.onClick.AddListener(OnClickInventory);
            if (inventoryPanel == null || !inventoryPanel.IsConfigured)
            {
                inventoryButton.gameObject.SetActive(false);
            }
        }
        if (scoreboardButton != null) scoreboardButton.onClick.AddListener(OnClickScoreboard);
        if (scoreboardBackButton != null) scoreboardBackButton.onClick.AddListener(HideScoreboard);
        if (optionsButton != null) optionsButton.onClick.AddListener(OnClickOptions);
        if (saveQuitButton != null) saveQuitButton.onClick.AddListener(OnClickSaveAndQuit);

        SetupMenuNavigation();

        CapturePanelPositions();
        if (pauseRoot != null) pauseRoot.SetActive(false);
        IsPaused = false;
    }

    /// <summary>Adds WASD/E + mouse navigation (with the hover video) to the pause UI.</summary>
    private void SetupMenuNavigation()
    {
        if (pauseRoot == null || pausePanel == null) return;

        UIMenuNavigator navigator = pauseRoot.GetComponent<UIMenuNavigator>();
        if (navigator == null) navigator = pauseRoot.AddComponent<UIMenuNavigator>();

        VideoClip clip = menuHoverClip != null
            ? menuHoverClip
            : Resources.Load<VideoClip>("HoverButtonSketchAnimation_White_NoOutline");

        if (clip == null)
        {
            Debug.LogWarning("[PauseMenu] No menu hover video: assign Menu Hover Clip, or ensure " +
                             "Resources/HoverButtonSketchAnimation_White_NoOutline imports as a VideoClip.");
        }

        // Scale to the button width; stretch the height a little so the sketch reads taller.
        navigator.Initialize(pausePanel.transform, optionsPanel, travelPanel, inventoryPanel,
            scoreboardPanel, pauseRoot.transform, clip, 1.25f, hoverKeyThreshold, hoverKeySoftness, hoverWidthScale);
    }

    private void OnEnable()
    {
        if (pauseAction != null)
        {
            pauseAction.performed += OnPauseActionPerformed;
            pauseAction.Enable();
        }
    }

    private void OnDisable()
    {
        if (pauseAction != null)
        {
            pauseAction.performed -= OnPauseActionPerformed;
            pauseAction.Disable();
        }

        // Never leave the game frozen or cursor locked if this object is disabled.
        if (IsPaused) SetPaused(false);
    }

    private void Update()
    {
        if (pauseAction == null && Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            TogglePause();
        }

        HandleCaptury();
    }

    private void OnPauseActionPerformed(InputAction.CallbackContext _) => TogglePause();

    public void TogglePause()
    {
        if (!IsPaused && CompanionProfileHud.IsEditing) return; // the companion editor is open
        if (IsPaused && inventoryPanel != null && inventoryPanel.IsOpen)
        {
            inventoryPanel.CloseInventory();
            return;
        }
        SetPaused(!IsPaused);
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused) return;

        // Never open the pause menu while a minigame is running. Closing the menu
        // (paused == false) is always allowed.
        if (paused && MinigameSessionActivity.IsAnyActive()) return;

        IsPaused = paused;

        if (inventoryPanel != null) inventoryPanel.CloseInventory();
        if (optionsPanel != null) optionsPanel.HideOptions();
        if (travelPanel != null) travelPanel.HideTravel();
        HideScoreboard();

        if (pauseRoot != null) pauseRoot.SetActive(true);

        if (hardPause) Time.timeScale = paused ? 0f : 1f;

        // Compose control ownership so pausing over a running minigame doesn't
        // re-enable the player when the menu closes (the minigame still holds it).
        const PlayerSessionControl.Control menuControl =
            PlayerSessionControl.Control.Movement | PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor;

        if (paused) PlayerSessionControl.HoldControl(this, menuControl);
        else PlayerSessionControl.ReleaseControl(this, menuControl);

        // Sidle the panel in/out. Time.deltaTime still works because hardPause is off
        // by default; when hardPause is on, the slide runs unscaled so it still animates.
        // Skip if the object is inactive (e.g. during scene teardown) - StartCoroutine
        // would throw. Snap state instead.
        if (panelRt != null && isActiveAndEnabled)
        {
            if (slideRoutine != null) StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(SlidePanel(paused));
        }
        else if (panelRt != null)
        {
            panelRt.anchoredPosition = paused ? panelShownPos : panelHiddenPos;
        }
    }

    private IEnumerator SlidePanel(bool shown)
    {
        Vector2 from = shown ? panelHiddenPos : panelShownPos;
        Vector2 to = shown ? panelShownPos : panelHiddenPos;

        yield return UIPanelTransition.SlideAnchoredPosition(panelRt, from, to, slideDuration, slideCurve,
            eased =>
            {
                if (dimGroup != null) dimGroup.alpha = Mathf.Lerp(shown ? 0f : 0.5f, shown ? 0.5f : 0f, eased);
            },
            () =>
            {
                if (dimGroup != null) dimGroup.alpha = shown ? 0.5f : 0f;
                if (!shown && pauseRoot != null) pauseRoot.SetActive(false);
                slideRoutine = null;
            });
    }

    private void CapturePanelPositions()
    {
        if (panelRt == null) return;

        // Shown = docked to the left edge; hidden = fully off-screen to the left.
        panelShownPos = panelRt.anchoredPosition;
        float width = panelRt.rect.width;
        panelHiddenPos = new Vector2(panelShownPos.x - width - panelRt.rect.width * 0.1f, panelShownPos.y);
        panelRt.anchoredPosition = panelHiddenPos;

        Transform canvasRoot = pausePanel.transform.parent;
        if (canvasRoot != null)
        {
            Transform dim = canvasRoot.Find("DimBackground");
            if (dim != null) dimGroup = dim.GetComponent<CanvasGroup>();
        }
    }

    public void OnClickBackToGame() => SetPaused(false);

    public void OnClickOptions()
    {
        if (inventoryPanel != null) inventoryPanel.CloseInventory();
        if (travelPanel != null) travelPanel.HideTravel();
        HideScoreboard();
        if (optionsPanel != null) optionsPanel.ShowOptions();
    }

    public void OnClickTravel()
    {
        if (inventoryPanel != null) inventoryPanel.CloseInventory();
        if (optionsPanel != null) optionsPanel.HideOptions();
        HideScoreboard();
        if (travelPanel != null) travelPanel.ShowTravel();
    }

    public void OnClickInventory()
    {
        if (inventoryPanel == null) return;

        if (inventoryPanel.IsOpen)
        {
            inventoryPanel.CloseInventory();
            return;
        }

        if (optionsPanel != null) optionsPanel.HideOptions();
        if (travelPanel != null) travelPanel.HideTravel();
        HideScoreboard();
        inventoryPanel.OpenInventory();
    }

    public void OnClickScoreboard()
    {
        if (scoreboardPanel == null) BuildDefaultScoreboard();
        if (scoreboardPanel == null) return;

        if (scoreboardPanel.activeSelf)
        {
            HideScoreboard();
            return;
        }

        if (inventoryPanel != null) inventoryPanel.CloseInventory();
        if (optionsPanel != null) optionsPanel.HideOptions();
        if (travelPanel != null) travelPanel.HideTravel();

        RefreshScoreboard();
        scoreboardPanel.SetActive(true);
    }

    public void HideScoreboard()
    {
        if (scoreboardPanel != null) scoreboardPanel.SetActive(false);
    }

    private void RefreshScoreboard()
    {
        if (scoreboardText != null)
        {
            scoreboardText.text = MinigameResultsStore.GetResultsText();
        }
    }

    public void OnClickSaveAndQuit()
    {
        // Close the menu, then return to the title screen through the shared loader.
        SetPaused(false);
        FastTravelManager.TravelToScene(titleSceneName);
    }

    #region Default UI creation (used only when nothing is assigned in the inspector)

    private void EnsureScoreboardButton()
    {
        if (scoreboardButton != null || pausePanel == null) return;

        Transform buttonArea = pausePanel.transform.Find("ButtonArea");
        if (buttonArea == null) return;

        Transform existing = buttonArea.Find("ScoreboardButton");
        if (existing != null)
        {
            scoreboardButton = existing.GetComponent<Button>();
            if (scoreboardButton != null) return;
        }

        scoreboardButton = CreateButton("ScoreboardButton", "Scoreboard", buttonArea);
        if (inventoryButton != null)
        {
            scoreboardButton.transform.SetSiblingIndex(inventoryButton.transform.GetSiblingIndex() + 1);
        }
    }

    private void BuildDefaultScoreboard()
    {
        if (scoreboardPanel == null && pauseRoot != null)
        {
            Transform existingPanel = pauseRoot.transform.Find("ScoreboardPanel");
            if (existingPanel != null) scoreboardPanel = existingPanel.gameObject;
        }

        if (scoreboardPanel != null)
        {
            if (scoreboardText == null)
            {
                Transform existingText = scoreboardPanel.transform.Find("ScoreboardText");
                if (existingText != null) scoreboardText = existingText.GetComponent<Text>();
            }
            if (scoreboardBackButton == null)
            {
                Transform existingBack = scoreboardPanel.transform.Find("BackButton");
                if (existingBack != null) scoreboardBackButton = existingBack.GetComponent<Button>();
            }
            return;
        }

        if (pauseRoot == null) return;

        GameObject panelGo = new GameObject("ScoreboardPanel", typeof(RectTransform));
        panelGo.transform.SetParent(pauseRoot.transform, false);
        Image background = panelGo.AddComponent<Image>();
        background.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
        background.raycastTarget = true;

        RectTransform panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 0f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 0.5f);
        panelRt.sizeDelta = new Vector2(320f, 0f);
        panelRt.anchoredPosition = Vector2.zero;

        Text title = CreateAnchoredText("Title", "CLIMB RECORDS", 34, panelGo.transform, 50f);
        title.alignment = TextAnchor.UpperCenter;

        GameObject textGo = new GameObject("ScoreboardText", typeof(RectTransform));
        textGo.transform.SetParent(panelGo.transform, false);
        scoreboardText = textGo.AddComponent<Text>();
        scoreboardText.font = UIFactory.DefaultFont;
        scoreboardText.fontSize = 22;
        scoreboardText.alignment = TextAnchor.UpperLeft;
        scoreboardText.color = Color.white;
        scoreboardText.raycastTarget = false;
        scoreboardText.text = MinigameResultsStore.GetResultsText();

        RectTransform textRt = scoreboardText.rectTransform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(18f, 90f);
        textRt.offsetMax = new Vector2(-18f, -70f);

        scoreboardBackButton = CreateButton("BackButton", "Back", panelGo.transform);
        RectTransform backRt = scoreboardBackButton.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0.5f, 0f);
        backRt.anchorMax = new Vector2(0.5f, 0f);
        backRt.pivot = new Vector2(0.5f, 0f);
        backRt.sizeDelta = new Vector2(180f, 58f);
        backRt.anchoredPosition = new Vector2(0f, 24f);

        scoreboardPanel = panelGo;
        panelGo.SetActive(false);
    }

    private void BuildDefaultUIIfMissing()
    {
        // An authored UI is present: never build a duplicate over it.
        if (pausePanel != null) return;

        Canvas canvas = UIFactory.CreateScreenCanvas("PauseMenuUI", 100);
        GameObject canvasGo = canvas.gameObject;

        // Soft dim overlay behind the sidebar (immersive, not a hard block)
        GameObject dimGo = new GameObject("DimBackground");
        dimGo.transform.SetParent(canvasGo.transform, false);
        Image dim = dimGo.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.5f);
        dim.raycastTarget = false; // let the player still feel connected to the game world
        dimGroup = dimGo.AddComponent<CanvasGroup>();
        dimGroup.alpha = 0f;
        RectTransform dimRt = dim.rectTransform;
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;

        // Sidebar panel docked to the left edge, full height
        pausePanel = new GameObject("PauseSidebar");
        pausePanel.transform.SetParent(canvasGo.transform, false);
        Image panelImg = pausePanel.AddComponent<Image>();
        panelImg.color = new Color(0.08f, 0.09f, 0.11f, 0.92f);
        panelRt = pausePanel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 0f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 0.5f);
        panelRt.sizeDelta = new Vector2(320f, 0f);    // full height column
        panelRt.anchoredPosition = Vector2.zero;      // flush with left edge

        // Title at the top of the sidebar
        Text title = CreateAnchoredText("Title", "PAUSED", 34, pausePanel.transform, 50f);
        title.alignment = TextAnchor.UpperCenter;

        // Buttons: horizontal centering is anchor-based (stretch x, centered),
        // so they stay centered regardless of window size. VerticalLayoutGroup
        // spaces them evenly in the stretch area below the title.
        RectTransform buttonArea = CreateButtonArea(pausePanel.transform);

        backButton = CreateButton("BackToGameButton", "Back to Game", buttonArea);
        travelButton = CreateButton("TravelButton", "Travel", buttonArea);
        inventoryButton = CreateButton("InventoryButton", "Inventory", buttonArea);
        scoreboardButton = CreateButton("ScoreboardButton", "Scoreboard", buttonArea);
        optionsButton = CreateButton("SettingsButton", "Settings", buttonArea);
        saveQuitButton = CreateButton("SaveQuitButton", "Save and Quit", buttonArea);

        if (optionsPanel == null)
        {
            // Options slides over the sidebar area on the left.
            GameObject optionsGo = new GameObject("OptionsPanel");
            optionsGo.transform.SetParent(canvasGo.transform, false);
            Image bg = optionsGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
            bg.raycastTarget = true;
            RectTransform rt = optionsGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 0f);
            rt.anchoredPosition = Vector2.zero;

            optionsPanel = optionsGo.AddComponent<OptionsPanel>();
            optionsPanel.BuildDefaults();
            optionsGo.SetActive(false);
        }

        if (travelPanel == null)
        {
            // Travel slides over the sidebar area, same as options.
            GameObject travelGo = new GameObject("TravelPanel");
            travelGo.transform.SetParent(canvasGo.transform, false);
            Image bg = travelGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
            bg.raycastTarget = true;
            RectTransform rt = travelGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 0f);
            rt.anchoredPosition = Vector2.zero;

            travelPanel = travelGo.AddComponent<TravelPanel>();
            travelGo.SetActive(false);
        }

        pauseRoot = canvasGo;
        canvasGo.SetActive(false);
    }

    /// <summary>Stretch-x area under the title with a VerticalLayoutGroup that
    /// evenly spaces and horizontally centers the menu buttons at any window size.</summary>
    private static RectTransform CreateButtonArea(Transform parent)
    {
        GameObject go = new GameObject("ButtonArea");
        go.transform.SetParent(parent, false);

        VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = 24f;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.25f);   // below title
        rt.anchorMax = new Vector2(1f, 0.75f);   // stretch region, full sidebar width
        rt.offsetMin = new Vector2(30f, 0f);
        rt.offsetMax = new Vector2(-30f, 0f);
        return rt;
    }

    private static Text CreateAnchoredText(string name, string msg, int size, Transform parent,
        float height)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFactory.DefaultFont;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = msg;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, height);
        return t;
    }

    /// <summary>Finds or creates the shared "ControlsArea" vertical layout used by pause sub-panels.</summary>
    internal static RectTransform GetOrCreateControlsArea(Transform parent)
    {
        Transform existing = parent.Find("ControlsArea");
        if (existing is RectTransform existingRt) return existingRt;

        GameObject go = new GameObject("ControlsArea", typeof(RectTransform));
        go.transform.SetParent(parent, false);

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
        return rt;
    }

    internal static Button CreateButton(string name, string label, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.25f, 0.25f, 0.3f, 1f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        // Rectangular, full-width buttons sized by the VerticalLayoutGroup;
        // minHeight guarantees a comfortable clickable height.
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minHeight = 58f;
        le.preferredHeight = 58f;
        le.flexibleWidth = 1f;

        // Horizontal layout padding keeps the label away from the button edges.
        HorizontalLayoutGroup lg = go.AddComponent<HorizontalLayoutGroup>();
        lg.childAlignment = TextAnchor.MiddleCenter;
        lg.childControlWidth = true;
        lg.childControlHeight = true;
        lg.padding = new RectOffset(16, 16, 10, 10);

        GameObject labelGo = new GameObject("Text");
        labelGo.transform.SetParent(go.transform, false);
        Text t = labelGo.AddComponent<Text>();
        t.font = UIFactory.DefaultFont;
        t.fontSize = 26;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.resizeTextMaxSize = 26;
        t.resizeTextMinSize = 14;
        t.color = Color.white;
        t.text = label;
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.sizeDelta = Vector2.zero;

        return btn;
    }

    #endregion
    
    private bool hasFoundLimbs = false;
    
    private GameObject rightWrist;
    private GameObject leftWrist;
    
    private bool handsClapping = false;
    
    private void HandleCaptury()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rightWrist = UserBodyInterface.GetLimb("RightHand");
                leftWrist = UserBodyInterface.GetLimb("LeftHand");
            }
            
            HandleClapping();
        }
    }
    
    private void HandleClapping()
    {
        float handsSeparation = Vector3.Distance(rightWrist.transform.position, leftWrist.transform.position);

        if (handsClapping)
        {
            if (handsSeparation > 0.15f)
            {
                handsClapping = false;
            }
        }
        else
        {
            if (handsSeparation < 0.10f)
            {
                handsClapping = true;
                if (!IsPaused) OpenPauseMenuAfterDelay();
            }
        }
    }

    async Awaitable OpenPauseMenuAfterDelay()
    {
        await Awaitable.WaitForSecondsAsync(0.1f);
        SetPaused(true);
    }
}