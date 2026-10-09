using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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
    [SerializeField] private Button backButton;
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
        pauseRoot = pausePanel != null ? pausePanel.transform.root.gameObject : null;
        if (pausePanel != null) panelRt = pausePanel.GetComponent<RectTransform>();

        if (inputActions != null)
        {
            // Prefer PlayerControls/Movement:Pause; fall back to a PauseMenu map if one is added later.
            InputActionMap map = inputActions.FindActionMap("Movement", false)
                               ?? inputActions.FindActionMap("PauseMenu", false);
            pauseAction = map != null ? map.FindAction("Pause", false) : null;
        }

        if (backButton != null) backButton.onClick.AddListener(OnClickBackToGame);
        if (optionsButton != null) optionsButton.onClick.AddListener(OnClickOptions);
        if (saveQuitButton != null) saveQuitButton.onClick.AddListener(OnClickSaveAndQuit);

        CapturePanelPositions();
        if (pauseRoot != null) pauseRoot.SetActive(false);
        IsPaused = false;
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
    }

    private void OnPauseActionPerformed(InputAction.CallbackContext _) => TogglePause();

    public void TogglePause() => SetPaused(!IsPaused);

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused) return;
        IsPaused = paused;

        if (paused && optionsPanel != null) optionsPanel.HideOptions();

        if (pauseRoot != null) pauseRoot.SetActive(true);

        if (hardPause) Time.timeScale = paused ? 0f : 1f;

        PlayerController player = PlayerController.Instance;
        if (player != null) player.InputEnabled = !paused;

        MouseLook mouseLook = FindAnyObjectByType<MouseLook>();
        if (mouseLook != null) mouseLook.enabled = !paused;

        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;

        // Sidle the panel in/out. Time.deltaTime still works because hardPause is off
        // by default; when hardPause is on, the slide runs unscaled so it still animates.
        if (panelRt != null)
        {
            if (slideRoutine != null) StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(SlidePanel(paused));
        }
        else if (dimGroup != null)
        {
            StartCoroutine(FadeDim(paused));
        }
    }

    private IEnumerator SlidePanel(bool shown)
    {
        Vector2 from = shown ? panelHiddenPos : panelShownPos;
        Vector2 to = shown ? panelShownPos : panelHiddenPos;

        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, slideDuration));
            float eased = slideCurve.Evaluate(t);
            panelRt.anchoredPosition = Vector2.Lerp(from, to, eased);
            if (dimGroup != null) dimGroup.alpha = Mathf.Lerp(shown ? 0f : 0.5f, shown ? 0.5f : 0f, eased);
            yield return null;
        }

        panelRt.anchoredPosition = to;
        if (dimGroup != null) dimGroup.alpha = shown ? 0.5f : 0f;

        if (!shown && pauseRoot != null) pauseRoot.SetActive(false);
        slideRoutine = null;
    }

    private IEnumerator FadeDim(bool shown)
    {
        float from = shown ? 0f : 0.5f;
        float to = shown ? 0.5f : 0f;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, slideDuration));
            dimGroup.alpha = Mathf.Lerp(from, to, t);
            yield return null;
        }
        if (!shown && pauseRoot != null) pauseRoot.SetActive(false);
    }

    private void CapturePanelPositions()
    {
        if (panelRt == null) return;

        // Shown = docked to the left edge; hidden = fully off-screen to the left.
        panelShownPos = panelRt.anchoredPosition;
        float width = panelRt.rect.width;
        panelHiddenPos = new Vector2(panelShownPos.x - width - panelRt.rect.width * 0.1f, panelShownPos.y);
        panelRt.anchoredPosition = panelHiddenPos;

        CanvasGroup cg = panelRt.GetComponent<CanvasGroup>();
        if (cg == null) return; // panel may not have a group; fine

        dimGroup = pausePanel.transform.root.GetComponentInChildren<CanvasGroup>(true);
    }

    public void OnClickBackToGame() => SetPaused(false);

    public void OnClickOptions()
    {
        if (optionsPanel != null) optionsPanel.ShowOptions();
    }

    public void OnClickSaveAndQuit()
    {
        // TODO: save player progress here, then load the start screen:
        // SceneManager.LoadScene("StartScreen");

#if UNITY_EDITOR
        SetPaused(false);
        Debug.Log("[PauseMenu] Save & Quit pressed - would load start screen; (editor) nothing closed.");
#else
        Application.Quit();
#endif
    }

    #region Default UI creation (used only when nothing is assigned in the inspector)

    private void BuildDefaultUIIfMissing()
    {
        if (pausePanel != null && optionsPanel != null) return;

        GameObject canvasGo = new GameObject("PauseMenuUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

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
        Text title = CreateText("Title", "PAUSED", 34, pausePanel.transform, new Vector2(0f, -60f), 260f, 50f);
        title.alignment = TextAnchor.UpperCenter;

        // Buttons stacked down the sidebar
        backButton = CreateButton("BackToGameButton", "Back to Game", pausePanel.transform, -140f);
        optionsButton = CreateButton("OptionsButton", "Options", pausePanel.transform, -210f);
        saveQuitButton = CreateButton("SaveQuitButton", "Save and Quit", pausePanel.transform, -280f);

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
            ConfigureOptionsLayout(optionsPanel);
            optionsGo.SetActive(false);
        }

        pauseRoot = canvasGo;
        canvasGo.SetActive(false);
        _ = title;
    }

    private void ConfigureOptionsLayout(OptionsPanel options)
    {
        // Positions match the narrow sidebar; BuildDefaults creates controls
        // centered inside it. Spacing keeps them spread down the column.
        options.BuildDefaults();
    }

    private static Text CreateText(string name, string msg, int size, Transform parent,
        Vector2 pos, float w, float h)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = msg;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = t.rectTransform;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = pos;
        return t;
    }

    internal static Button CreateButton(string name, string label, Transform parent, float yPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.25f, 0.25f, 0.3f, 1f);

        Button btn = go.AddComponent<Button>();
        GameObject labelGo = new GameObject("Text");
        labelGo.transform.SetParent(go.transform, false);
        Text t = labelGo.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 22;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = label;
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.sizeDelta = Vector2.zero;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(240f, 50f);
        rt.anchoredPosition = new Vector2(0f, yPos);
        return btn;
    }

    #endregion
}