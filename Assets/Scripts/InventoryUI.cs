using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Inventory UI: a small toggle button at the bottom-right opens a panel that
/// slides in from the right edge. Shows a grid of caught fish; hovering a cell
/// thickens its outline and shows that fish's icon/weight/size/rarity in the
/// left detail pane of the panel.
///
/// Fish are added automatically via FishingMinigame's FishCaught event. The
/// panel UI can be built in the editor and assigned, or defaults are generated.
/// Artist assets can replace the generated ones via the inspector later.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    [Header("Minigame")]
    [Tooltip("FishingMinigame whose FishCaught event feeds the inventory. Auto-found if empty.")]
    [SerializeField] private FishingMinigame minigame;

    [Header("UI (optional - defaults built if empty)")]
    [SerializeField] private GameObject inventoryRoot;   // whole canvas root (button + panel)
    [SerializeField] private Button toggleButton;        // bottom-right "Inventory" button
    [SerializeField] private GameObject panel;           // the sliding panel itself
    [SerializeField] private RectTransform gridContent;  // Grid Layout area
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField] private Text detailWeight;
    [SerializeField] private Text detailSize;
    [SerializeField] private Text detailRarity;
    [SerializeField] private Button closeButton;

    [Header("Slide Animation")]
    [SerializeField] private float slideDuration = 0.25f;
    [SerializeField] private AnimationCurve slideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Grid Appearance (default UI only)")]
    [SerializeField] private Color cellColor = new Color(0.2f, 0.22f, 0.28f, 1f);
    [SerializeField] private Color hoverOutlineColor = Color.white;
    [Tooltip("Outline thickness when hovering a cell.")]
    [SerializeField] private float hoverOutlineThickness = 4f;
    [Tooltip("Outline thickness when not hovering.")]
    [SerializeField] private float normalOutlineThickness = 1f;

    public bool IsOpen { get; private set; }

    private readonly List<CaughtFishEntry> catches = new List<CaughtFishEntry>();
    private RectTransform panelRt;
    private Vector2 panelHiddenPos;
    private Vector2 panelShownPos;
    private Coroutine slideRoutine;
    private CaughtFishEntry selectedEntry;
    private int selectedIndex = -1;
    private Text emptyMessage;
    private Transform emptyMessageArea;
    private readonly List<Outline> cellOutlines = new List<Outline>();

    private void Awake()
    {
        BuildDefaultUIIfMissing();

        if (minigame == null) minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame != null) minigame.FishCaught += OnFishCaught;

        if (toggleButton != null) toggleButton.onClick.AddListener(ToggleInventory);
        if (closeButton != null) closeButton.onClick.AddListener(CloseInventory);

        CapturePanelPositions();
        if (inventoryRoot != null) inventoryRoot.SetActive(true);
        if (panel != null) panel.SetActive(false);
    }

    private void Update()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
        {
            ToggleInventory();
        }

        // Scroll wheel cycles the detail preview through caught fish (left pane).
        if (IsOpen && catches.Count > 0)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.scroll.ReadValue().y != 0)
            {
                float delta = mouse.scroll.ReadValue().y;
                if (delta != 0) CycleSelection(delta > 0 ? 1 : -1);
            }
        }
    }

    private void OnDestroy()
    {
        if (minigame != null) minigame.FishCaught -= OnFishCaught;
    }

    // ---- Public API ----

    public void ToggleInventory()
    {
        if (IsOpen) CloseInventory();
        else OpenInventory();
    }

    public void OpenInventory()
    {
        if (IsOpen) return;
        IsOpen = true;
        RefreshGrid();

        if (panel != null)
        {
            panel.SetActive(true);
            if (slideRoutine != null) StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(SlidePanel(true));
        }
    }

    public void CloseInventory()
    {
        if (!IsOpen) return;
        IsOpen = false;

        if (panel != null)
        {
            if (slideRoutine != null) StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(SlidePanel(false));
        }
    }

    /// <summary>Adds a caught fish entry (also called via FishingMinigame.FishCaught).</summary>
    public void AddCatch(CaughtFishEntry entry)
    {
        if (entry == null) return;
        catches.Add(entry);
        if (IsOpen) RefreshGrid();
    }

    // ---- Event from minigame: roll this catch's stats from the species ranges ----

    private void OnFishCaught(string fishName)
    {
        Fish fish = minigame != null ? minigame.CurrentFish : null;
        float weight = fish != null ? fish.RollWeight() : 1f;
        float size = fish != null ? fish.RollSize() : 10f;
        Fish.Rarity rarity = fish != null ? fish.rarity : Fish.Rarity.Common;
        AddCatch(new CaughtFishEntry(fish, weight, size, rarity));
    }

    // ---- Grid + detail pane ----

    private void RefreshGrid()
    {
        if (gridContent == null) return;

        // Simple approach: rebuild cells each refresh (fine for template scale).
        for (int i = gridContent.childCount - 1; i >= 0; i--)
        {
            Destroy(gridContent.GetChild(i).gameObject);
        }
        cellOutlines.Clear();

        // Empty state: show a message instead of the grid cells.
        UpdateEmptyMessage();

        if (catches.Count == 0)
        {
            selectedIndex = -1;
            selectedEntry = null;
            ShowEmptyDetail();
            return;
        }

        foreach (CaughtFishEntry entry in catches)
        {
            CreateGridCell(entry);
        }

        // Clamp/restore selection and update highlight.
        selectedIndex = Mathf.Clamp(selectedIndex, 0, catches.Count - 1);
        ShowDetail(catches[selectedIndex]);
    }

    /// <summary>Scroll-wheel selection: cycles which fish the detail pane previews.</summary>
    private void CycleSelection(int direction)
    {
        if (catches.Count == 0) return;

        selectedIndex = (selectedIndex + direction) % catches.Count;
        if (selectedIndex < 0) selectedIndex = catches.Count - 1;
        ShowDetail(catches[selectedIndex]);
    }

    private void UpdateEmptyMessage()
    {
        if (gridContent == null) return;

        bool empty = catches.Count == 0;

        if (!empty)
        {
            if (emptyMessage != null) emptyMessage.gameObject.SetActive(false);
            return;
        }

        if (emptyMessage == null)
        {
            // Lives in the grid area (NOT inside GridContent, which is rebuilt on
            // every refresh - that's why it flickered on alternate opens), and
            // spans the grid half so the text centers over the fish grid only.
            Transform parentGo = emptyMessageArea != null ? emptyMessageArea
                : (panel != null ? panel.transform : gridContent.parent);

            GameObject go = new GameObject("EmptyMessage");
            go.transform.SetParent(parentGo, false);
            go.AddComponent<RectTransform>();
            emptyMessage = go.AddComponent<Text>();
            emptyMessage.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            emptyMessage.fontSize = 20;
            emptyMessage.alignment = TextAnchor.MiddleCenter;
            emptyMessage.color = new Color(0.8f, 0.8f, 0.85f, 1f);
            emptyMessage.raycastTarget = false;
            emptyMessage.gameObject.transform.SetAsLastSibling(); // on top of the scroll grid

            RectTransform rt = emptyMessage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
        }
        emptyMessage.text = "Inventory is empty.\nGo catch some fish!";
        emptyMessage.gameObject.SetActive(true);
    }

    private void ShowEmptyDetail()
    {
        if (detailIcon != null) detailIcon.enabled = false;
        if (detailName != null) detailName.text = "Inventory is empty";
        if (detailWeight != null) detailWeight.text = "-";
        if (detailSize != null) detailSize.text = "-";
        if (detailRarity != null) detailRarity.text = "-";
    }

    private void CreateGridCell(CaughtFishEntry entry)
    {
        GameObject cell = new GameObject($"Cell_{entry.DisplayName}");
        cell.transform.SetParent(gridContent, false);

        Image bg = cell.AddComponent<Image>();
        bg.color = cellColor;

        Outline outline = cell.AddComponent<Outline>();
        outline.effectColor = hoverOutlineColor;
        outline.effectDistance = new Vector2(normalOutlineThickness, normalOutlineThickness);
        cellOutlines.Add(outline);

        // Fish icon (or name fallback if no icon sprite set on the Fish asset)
        Fish fish = entry.fish;
        if (fish != null && fish.icon != null)
        {
            GameObject iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(cell.transform, false);
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = fish.icon;
            iconImg.raycastTarget = false;
            RectTransform iconRt = iconImg.rectTransform;
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(10f, 10f);
            iconRt.offsetMax = new Vector2(-10f, -10f);
        }
        else
        {
            GameObject labelGo = new GameObject("NameText");
            labelGo.transform.SetParent(cell.transform, false);
            Text t = labelGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 16;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = entry.DisplayName;
            t.raycastTarget = false;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
        }

        // Hover: thicken outline + preview in detail pane
        FisherCellHover hover = cell.AddComponent<FisherCellHover>();
        hover.outline = outline;
        hover.normalThickness = normalOutlineThickness;
        hover.hoverThickness = hoverOutlineThickness;
        hover.onHovered = () => ShowDetail(entry);
        hover.onExited = () => RestoreSelectionHighlight();
    }

    private void ShowDetail(CaughtFishEntry entry)
    {
        selectedEntry = entry;

        // Remember which grid slot is selected so the outline can track it.
        int idx = catches.IndexOf(entry);
        if (idx >= 0) selectedIndex = idx;
        UpdateSelectionHighlight();

        if (detailIcon != null)
        {
            detailIcon.sprite = entry.fish != null ? entry.fish.icon : null;
            detailIcon.enabled = detailIcon.sprite != null;
        }
        if (detailName != null) detailName.text = entry.DisplayName;
        if (detailWeight != null) detailWeight.text = $"Weight: {entry.weight:0.0} lbs";
        if (detailSize != null) detailSize.text = $"Size: {entry.size:0.0} in";
        if (detailRarity != null) detailRarity.text = $"Rarity: {entry.rarity}";
    }

    /// <summary>After mouse leaves a cell, snap the highlight back to the scroll-selected cell.</summary>
    private void RestoreSelectionHighlight()
    {
        if (selectedEntry != null) UpdateSelectionHighlight();
    }

    /// <summary>Thick outline on the currently selected cell, thin on all others.</summary>
    private void UpdateSelectionHighlight()
    {
        for (int i = 0; i < cellOutlines.Count; i++)
        {
            if (cellOutlines[i] == null) continue;
            float thickness = (i == selectedIndex) ? hoverOutlineThickness : normalOutlineThickness;
            cellOutlines[i].effectDistance = new Vector2(thickness, thickness);
        }
    }

    // ---- Slide in/out from the right edge ----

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
            yield return null;
        }

        panelRt.anchoredPosition = to;
        if (!shown) panel.SetActive(false);
        slideRoutine = null;
    }

    private void CapturePanelPositions()
    {
        if (panel == null || panelRt == null) return;
        panelShownPos = panelRt.anchoredPosition;
        float width = panelRt.rect.width;
        panelHiddenPos = new Vector2(panelShownPos.x + width + width * 0.1f, panelShownPos.y);
        panelRt.anchoredPosition = panelHiddenPos;
    }

    // ---- Default UI creation (used only when fields are empty in inspector) ----

    private void BuildDefaultUIIfMissing()
    {
        if (inventoryRoot != null && panel != null && gridContent != null) return;

        GameObject canvasGo = new GameObject("InventoryUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        inventoryRoot = canvasGo;

        // Bottom-right toggle button
        if (toggleButton == null)
        {
            GameObject btnGo = new GameObject("InventoryToggleButton");
            btnGo.transform.SetParent(canvasGo.transform, false);
            Image img = btnGo.AddComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.3f, 0.9f);

            toggleButton = btnGo.AddComponent<Button>();

            GameObject labelGo = new GameObject("Text");
            labelGo.transform.SetParent(btnGo.transform, false);
            Text t = labelGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 20;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = "Inventory (Tab)";
            t.raycastTarget = false;
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.sizeDelta = Vector2.zero;

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(180f, 50f);
            rt.anchoredPosition = new Vector2(-20f, 20f);
        }

        // Right-side sliding panel — vertically centered, compact (not full height)
        if (panel == null)
        {
            panel = new GameObject("InventoryPanel");
            panel.transform.SetParent(canvasGo.transform, false);
            Image panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0.08f, 0.09f, 0.11f, 0.95f);

            panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0.5f);
            panelRt.anchorMax = new Vector2(1f, 0.5f);
            panelRt.pivot = new Vector2(1f, 0.5f);
            panelRt.sizeDelta = new Vector2(560f, 480f);
            panelRt.anchoredPosition = Vector2.zero;
        }
        else
        {
            panelRt = panel.GetComponent<RectTransform>();
        }

        // Left half: detail pane
        GameObject detailGo = new GameObject("DetailPane");
        detailGo.transform.SetParent(panel.transform, false);
        Image detailBg = detailGo.AddComponent<Image>();
        detailBg.color = new Color(0.12f, 0.13f, 0.16f, 1f);
        RectTransform detailRt = detailGo.GetComponent<RectTransform>();
        detailRt.anchorMin = new Vector2(0f, 0f);
        detailRt.anchorMax = new Vector2(0.38f, 1f);
        detailRt.offsetMin = new Vector2(12f, 12f);
        detailRt.offsetMax = new Vector2(0f, -50f);

        if (detailIcon == null)
        {
            GameObject iconGo = new GameObject("DetailIcon");
            iconGo.transform.SetParent(detailGo.transform, false);
            detailIcon = iconGo.AddComponent<Image>();
            RectTransform ir = detailIcon.rectTransform;
            ir.anchorMin = new Vector2(0.5f, 1f);
            ir.anchorMax = new Vector2(0.5f, 1f);
            ir.pivot = new Vector2(0.5f, 1f);
            ir.sizeDelta = new Vector2(110f, 110f);
            ir.anchoredPosition = new Vector2(0f, -16f);
        }

        if (detailName == null) detailName = CreateDetailText("DetailName", 24, detailGo.transform, 175f);
        if (detailWeight == null) detailWeight = CreateDetailText("DetailWeight", 18, detailGo.transform, 215f);
        if (detailSize == null) detailSize = CreateDetailText("DetailSize", 18, detailGo.transform, 245f);
        if (detailRarity == null) detailRarity = CreateDetailText("DetailRarity", 18, detailGo.transform, 275f);

        // Right side: scrollable grid
        GameObject gridGo = new GameObject("GridArea");
        gridGo.transform.SetParent(panel.transform, false);
        Image gridBg = gridGo.AddComponent<Image>();
        gridBg.color = new Color(0.14f, 0.15f, 0.18f, 1f);
        RectTransform gridAreaRt = gridGo.GetComponent<RectTransform>();
        gridAreaRt.anchorMin = new Vector2(0.38f, 0f);
        gridAreaRt.anchorMax = new Vector2(1f, 1f);
        gridAreaRt.offsetMin = new Vector2(4f, 12f);
        gridAreaRt.offsetMax = new Vector2(-12f, -50f);
        emptyMessageArea = gridGo.transform;

        GameObject scrollGo = new GameObject("Scroll");
        scrollGo.transform.SetParent(gridGo.transform, false);
        ScrollRect scroll = scrollGo.AddComponent<ScrollRect>();
        Image scrollImg = scrollGo.AddComponent<Image>();
        scrollImg.color = new Color(0, 0, 0, 0.15f);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.sizeDelta = Vector2.zero;

        GameObject contentGo = new GameObject("GridContent");
        contentGo.transform.SetParent(scrollGo.transform, false);
        // Must add a UI component (or RectTransform) before the GameObject
        // converts from Transform to RectTransform.
        contentGo.AddComponent<RectTransform>();
        gridContent = contentGo.GetComponent<RectTransform>();
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0f, 1f);
        gridContent.sizeDelta = Vector2.zero;

        GridLayoutGroup grid = contentGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(96f, 96f);
        grid.spacing = new Vector2(10f, 10f);
        grid.padding = new RectOffset(10, 10, 10, 10);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperLeft;

        scroll.content = gridContent;
        scroll.vertical = true;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        // Title + close button
        Text title = CreateAnchoredText("Title", "INVENTORY", 24, panel.transform, 44f);
        title.alignment = TextAnchor.UpperCenter;

        if (closeButton == null)
        {
            closeButton = PauseMenu.CreateButton("CloseButton", "X", panel.transform);
            RectTransform crt = closeButton.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(36f, 36f);
            crt.anchoredPosition = new Vector2(-10f, -10f);
        }
    }

    private static Text CreateDetailText(string name, int size, Transform parent, float topOffset)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.alignment = TextAnchor.UpperCenter;
        t.color = Color.white;
        t.text = "-";

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(-20f, 30f);
        rt.anchoredPosition = new Vector2(0f, -topOffset);
        return t;
    }

    private static Text CreateAnchoredText(string name, string msg, int size, Transform parent, float height)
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
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, height);
        return t;
    }
}