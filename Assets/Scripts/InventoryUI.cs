using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Inventory UI opened from the pause menu. Shows a grid of caught fish; hovering
/// a cell previews that fish in the detail pane. The static hierarchy is authored
/// in the scene (build or rebuild it from Tools > G4G > Rebuild Inventory UI).
/// Grid cells are still instantiated at runtime because their count is dynamic.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    [Header("Minigame")]
    [Tooltip("FishingMinigame whose FishCaught event feeds the inventory. Auto-found if empty.")]
    [SerializeField] private FishingMinigame minigame;

    [Header("Authored UI (Tools > G4G > Rebuild Inventory UI)")]
    [SerializeField] private GameObject inventoryRoot;
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform gridContent;
    [SerializeField] private Image detailIcon;
    [SerializeField] private FishModelPreview detailPreview;
    [SerializeField] private Text detailName;
    [SerializeField] private Text detailWeight;
    [SerializeField] private Text detailSize;
    [SerializeField] private Text detailRarity;
    [SerializeField] private Text emptyMessage;
    [SerializeField] private Button closeButton;

    [Header("Slide Animation")]
    [SerializeField] private float slideDuration = 0.25f;
    [SerializeField] private AnimationCurve slideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Grid Appearance")]
    [Tooltip("Background sprite for each generated grid cell (Slot_Box).")]
    [SerializeField] private Sprite cellBackgroundSprite;
    [SerializeField] private Color cellColor = new Color(0.2f, 0.22f, 0.28f, 1f);
    [SerializeField] private Color hoverOutlineColor = Color.white;
    [Tooltip("Outline thickness when hovering a cell.")]
    [SerializeField] private float hoverOutlineThickness = 4f;
    [Tooltip("Outline thickness when not hovering.")]
    [SerializeField] private float normalOutlineThickness = 1f;

    public bool IsOpen { get; private set; }

    public bool IsConfigured =>
        inventoryRoot != null && panel != null && gridContent != null &&
        detailIcon != null && detailName != null && detailWeight != null &&
        detailSize != null && detailRarity != null && closeButton != null;

    private static readonly List<CaughtFishEntry> catches = new List<CaughtFishEntry>();
    private RectTransform panelRt;
    private Vector2 panelHiddenPos;
    private Vector2 panelShownPos;
    private Coroutine slideRoutine;
    private CaughtFishEntry selectedEntry;
    private int selectedIndex = -1;
    private readonly List<Outline> cellOutlines = new List<Outline>();

    private void Awake()
    {
        if (!ValidateAuthoredUI())
        {
            enabled = false;
            return;
        }

        panelRt = panel.GetComponent<RectTransform>();
        if (panelRt == null)
        {
            Debug.LogError("[InventoryUI] The inventory panel needs a RectTransform. " +
                           "Run Tools > G4G > Rebuild Inventory UI.", this);
            enabled = false;
            return;
        }

        if (minigame == null) minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame != null) minigame.FishCaught += OnFishCaught;

        if (closeButton != null) closeButton.onClick.AddListener(CloseInventory);

        EnsureDetailPreview();
        if (detailPreview != null) detailPreview.Clear();

        CapturePanelPositions();
        if (inventoryRoot != null) inventoryRoot.SetActive(true);
        panel.SetActive(false);
        if (emptyMessage != null) emptyMessage.gameObject.SetActive(false);
    }

    private bool ValidateAuthoredUI()
    {
        if (IsConfigured) return true;

        Debug.LogError("[InventoryUI] Authored inventory UI is incomplete. " +
                       "Open the scene and run Tools > G4G > Rebuild Inventory UI.", this);
        return false;
    }

    private void EnsureDetailPreview()
    {
        if (detailPreview != null || detailIcon == null) return;

        Transform parent = detailIcon.transform.parent;
        if (parent == null) return;

        GameObject previewObject = new GameObject("DetailModelView", typeof(RectTransform));
        previewObject.transform.SetParent(parent, false);

        int layer = LayerMask.NameToLayer("UI");
        if (layer >= 0) previewObject.layer = layer;

        RawImage rawImage = previewObject.AddComponent<RawImage>();
        rawImage.raycastTarget = false;

        RectTransform rect = rawImage.rectTransform;
        RectTransform iconRect = detailIcon.rectTransform;
        rect.anchorMin = iconRect.anchorMin;
        rect.anchorMax = iconRect.anchorMax;
        rect.pivot = iconRect.pivot;
        rect.sizeDelta = new Vector2(150f, 150f);
        rect.anchoredPosition = iconRect.anchoredPosition;

        detailPreview = previewObject.AddComponent<FishModelPreview>();
    }

    private void Update()
    {
        if (!IsOpen || catches.Count == 0) return;

        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return;

        float delta = mouse.scroll.ReadValue().y;
        if (delta != 0f) CycleSelection(delta > 0f ? 1 : -1);
    }

    private void OnDestroy()
    {
        if (minigame != null) minigame.FishCaught -= OnFishCaught;
    }

    // ---- Public API ----

    public void OpenInventory()
    {
        if (IsOpen) return;

        if (inventoryRoot != null) inventoryRoot.SetActive(true);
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

        for (int i = gridContent.childCount - 1; i >= 0; i--)
        {
            Destroy(gridContent.GetChild(i).gameObject);
        }
        cellOutlines.Clear();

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

        selectedIndex = Mathf.Clamp(selectedIndex, 0, catches.Count - 1);
        ShowDetail(catches[selectedIndex]);
    }

    private void CycleSelection(int direction)
    {
        if (catches.Count == 0) return;

        selectedIndex = (selectedIndex + direction) % catches.Count;
        if (selectedIndex < 0) selectedIndex = catches.Count - 1;
        ShowDetail(catches[selectedIndex]);
    }

    private void UpdateEmptyMessage()
    {
        if (emptyMessage == null) return;

        bool empty = catches.Count == 0;
        emptyMessage.gameObject.SetActive(empty);
        if (empty) emptyMessage.text = "Inventory is empty.\nGo catch some fish!";
    }

    private void ShowEmptyDetail()
    {
        if (detailPreview != null) detailPreview.Clear();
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
        bg.sprite = cellBackgroundSprite;
        bg.color = cellBackgroundSprite != null ? Color.white : cellColor;

        Outline outline = cell.AddComponent<Outline>();
        outline.effectColor = hoverOutlineColor;
        outline.effectDistance = new Vector2(normalOutlineThickness, normalOutlineThickness);
        cellOutlines.Add(outline);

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

        int idx = catches.IndexOf(entry);
        if (idx >= 0) selectedIndex = idx;
        UpdateSelectionHighlight();

        if (detailIcon != null)
        {
            detailIcon.sprite = entry.fish != null ? entry.fish.icon : null;
            detailIcon.enabled = detailIcon.sprite != null;
        }

        Fish fish = entry.fish;
        if (detailPreview != null && fish != null && fish.modelPrefab != null)
        {
            detailPreview.Show(fish);
            if (detailIcon != null) detailIcon.enabled = false;
        }
        else if (detailPreview != null)
        {
            detailPreview.Clear();
        }

        if (detailName != null) detailName.text = entry.DisplayName;
        if (detailWeight != null) detailWeight.text = $"Weight: {entry.weight:0.0} lbs";
        if (detailSize != null) detailSize.text = $"Size: {entry.size:0.0} in";
        if (detailRarity != null) detailRarity.text = $"Rarity: {entry.rarity}";
    }

    private void RestoreSelectionHighlight()
    {
        if (selectedEntry != null) UpdateSelectionHighlight();
    }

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
        if (!shown)
        {
            if (detailPreview != null) detailPreview.Clear();
            panel.SetActive(false);
        }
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
}
