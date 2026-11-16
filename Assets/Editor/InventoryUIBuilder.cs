#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the inventory hierarchy in the open scene and wires every reference on
/// InventoryUI. Run Tools > G4G > Rebuild Inventory UI after opening the scene
/// that owns the inventory (currently FishingMiniGameScene).
/// </summary>
public static class InventoryUIBuilder
{
    private const string SlotBoxSpritePath = "Assets/UI Images/Inventory_UI/Slots/Slot_Box.png";

    [MenuItem("Tools/G4G/Assign Slot Box To Inventory Cells")]
    public static void AssignSlotBoxSprite()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[InventoryUIBuilder] Exit Play Mode before assigning assets.");
            return;
        }

        InventoryUI inventory = Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            Debug.LogWarning("[InventoryUIBuilder] No InventoryUI in the open scene.");
            return;
        }

        Sprite slotBox = AssetDatabase.LoadAssetAtPath<Sprite>(SlotBoxSpritePath);
        if (slotBox == null)
        {
            Debug.LogError($"[InventoryUIBuilder] Could not load a Sprite at '{SlotBoxSpritePath}'.");
            return;
        }

        SerializedObject so = new SerializedObject(inventory);
        SerializedProperty spriteProperty = so.FindProperty("cellBackgroundSprite");
        if (spriteProperty == null)
        {
            Debug.LogError("[InventoryUIBuilder] InventoryUI has no cellBackgroundSprite field yet. Wait for scripts to compile, then run again.");
            return;
        }

        spriteProperty.objectReferenceValue = slotBox;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(inventory);
        EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
        Debug.Log("[InventoryUIBuilder] Assigned Slot_Box as the generated inventory cell background.");
    }

    [MenuItem("Tools/G4G/Add 3D Fish Preview To Inventory")]
    public static void AddDetailModelPreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[InventoryUIBuilder] Exit Play Mode before building UI.");
            return;
        }

        InventoryUI inventory = Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            Debug.LogWarning("[InventoryUIBuilder] No InventoryUI in the open scene.");
            return;
        }

        SerializedObject so = new SerializedObject(inventory);
        SerializedProperty previewProperty = so.FindProperty("detailPreview");
        SerializedProperty iconProperty = so.FindProperty("detailIcon");
        if (previewProperty == null || iconProperty == null)
        {
            Debug.LogError("[InventoryUIBuilder] InventoryUI has no detail preview fields yet. Wait for scripts to compile, then run again.");
            return;
        }

        if (previewProperty.objectReferenceValue != null)
        {
            Debug.Log("[InventoryUIBuilder] Inventory already has a 3D detail preview.");
            return;
        }

        Image detailIcon = iconProperty.objectReferenceValue as Image;
        if (detailIcon == null)
        {
            Debug.LogError("[InventoryUIBuilder] InventoryUI has no DetailIcon. Run Tools > G4G > Rebuild Inventory UI first.");
            return;
        }

        Transform detailPane = detailIcon.transform.parent;
        if (detailPane == null)
        {
            Debug.LogError("[InventoryUIBuilder] DetailIcon has no parent pane.");
            return;
        }

        Transform existing = detailPane.Find("DetailModelView");
        FishModelPreview preview = existing != null ? existing.GetComponent<FishModelPreview>() : null;

        if (preview == null)
        {
            GameObject previewObject = NewUI("DetailModelView", detailPane);
            RawImage rawImage = previewObject.AddComponent<RawImage>();
            rawImage.raycastTarget = false;
            rawImage.enabled = false;

            RectTransform rect = rawImage.rectTransform;
            RectTransform iconRect = detailIcon.rectTransform;
            rect.anchorMin = iconRect.anchorMin;
            rect.anchorMax = iconRect.anchorMax;
            rect.pivot = iconRect.pivot;
            rect.sizeDelta = new Vector2(150f, 150f);
            rect.anchoredPosition = iconRect.anchoredPosition;

            preview = previewObject.AddComponent<FishModelPreview>();
        }

        previewProperty.objectReferenceValue = preview;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(inventory);
        EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
        Debug.Log("[InventoryUIBuilder] Added the 3D fish detail preview to the inventory hierarchy.");
    }

    [MenuItem("Tools/G4G/Parent Inventory Under Pause Menu")]
    public static void ParentInventoryUnderPauseMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[InventoryUIBuilder] Exit Play Mode before changing the hierarchy.");
            return;
        }

        InventoryUI inventory = Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            Debug.LogWarning("[InventoryUIBuilder] No InventoryUI in the open scene.");
            return;
        }

        PauseMenu pauseMenu = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pauseMenu == null)
        {
            Debug.LogWarning("[InventoryUIBuilder] No PauseMenu in the open scene.");
            return;
        }

        if (inventory.transform.IsChildOf(pauseMenu.transform))
        {
            Debug.Log("[InventoryUIBuilder] Inventory is already parented under the pause menu.");
            return;
        }

        Undo.SetTransformParent(inventory.transform, pauseMenu.transform, "Parent Inventory Under Pause Menu");

        SerializedObject menuSo = new SerializedObject(pauseMenu);
        SerializedProperty inventoryProperty = menuSo.FindProperty("inventoryPanel");
        if (inventoryProperty != null && inventoryProperty.objectReferenceValue == null)
        {
            inventoryProperty.objectReferenceValue = inventory;
            menuSo.ApplyModifiedProperties();
        }

        EditorUtility.SetDirty(pauseMenu);
        EditorUtility.SetDirty(inventory);
        EditorSceneManager.MarkSceneDirty(inventory.gameObject.scene);
        Debug.Log("[InventoryUIBuilder] Parented the Inventory hierarchy under the pause menu.");
    }

    [MenuItem("Tools/G4G/Rebuild Inventory UI")]
    public static void Rebuild()
    {
        InventoryUI inventory = Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            GameObject host = new GameObject("Inventory");
            Undo.RegisterCreatedObjectUndo(host, "Create Inventory");
            inventory = host.AddComponent<InventoryUI>();
        }

        GameObject hostGo = inventory.gameObject;
        if (!hostGo.scene.IsValid())
        {
            Debug.LogError("[InventoryUIBuilder] Open the gameplay scene first, then run this tool.");
            return;
        }

        PauseMenu pauseMenu = Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pauseMenu != null && !inventory.transform.IsChildOf(pauseMenu.transform))
        {
            Undo.SetTransformParent(inventory.transform, pauseMenu.transform, "Parent Inventory Under Pause Menu");
        }

        SerializedObject current = new SerializedObject(inventory);
        GameObject oldRoot = current.FindProperty("inventoryRoot").objectReferenceValue as GameObject;
        if (oldRoot != null && oldRoot != hostGo && oldRoot.transform.IsChildOf(hostGo.transform))
        {
            Object.DestroyImmediate(oldRoot);
        }

        GameObject canvasGo;
        Canvas hostCanvas = hostGo.GetComponent<Canvas>();
        if (hostCanvas != null && hostGo.GetComponent<RectTransform>() != null)
        {
            canvasGo = hostGo;
            for (int i = canvasGo.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(canvasGo.transform.GetChild(i).gameObject);
            }
        }
        else
        {
            Transform oldCanvas = hostGo.transform.Find("InventoryCanvas");
            if (oldCanvas != null) Object.DestroyImmediate(oldCanvas.gameObject);
            canvasGo = NewUI("InventoryCanvas", hostGo.transform);
            canvasGo.AddComponent<Canvas>();
        }

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (canvasGo.GetComponent<GraphicRaycaster>() == null)
        {
            canvasGo.AddComponent<GraphicRaycaster>();
        }

        GameObject panel = NewUI("InventoryPanel", canvasGo.transform);
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0.08f, 0.09f, 0.11f, 0.95f);
        RectTransform panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(1f, 0.5f);
        panelRt.anchorMax = new Vector2(1f, 0.5f);
        panelRt.pivot = new Vector2(1f, 0.5f);
        panelRt.sizeDelta = new Vector2(560f, 480f);
        panelRt.anchoredPosition = Vector2.zero;

        Text title = CreateText("Title", "INVENTORY", 24, panel.transform, TextAnchor.UpperCenter);
        title.fontStyle = FontStyle.Bold;
        RectTransform titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.sizeDelta = new Vector2(0f, 44f);
        titleRt.anchoredPosition = Vector2.zero;

        Button close = CreateButton("CloseButton", "X", panel.transform);
        RectTransform closeRt = close.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.pivot = new Vector2(1f, 1f);
        closeRt.sizeDelta = new Vector2(36f, 36f);
        closeRt.anchoredPosition = new Vector2(-10f, -10f);

        GameObject detail = NewUI("DetailPane", panel.transform);
        Image detailBg = detail.AddComponent<Image>();
        detailBg.color = new Color(0.12f, 0.13f, 0.16f, 1f);
        RectTransform detailRt = detail.GetComponent<RectTransform>();
        detailRt.anchorMin = new Vector2(0f, 0f);
        detailRt.anchorMax = new Vector2(0.38f, 1f);
        detailRt.offsetMin = new Vector2(12f, 12f);
        detailRt.offsetMax = new Vector2(0f, -50f);

        GameObject iconGo = NewUI("DetailIcon", detail.transform);
        Image icon = iconGo.AddComponent<Image>();
        icon.enabled = false;
        RectTransform iconRt = icon.rectTransform;
        iconRt.anchorMin = new Vector2(0.5f, 1f);
        iconRt.anchorMax = new Vector2(0.5f, 1f);
        iconRt.pivot = new Vector2(0.5f, 1f);
        iconRt.sizeDelta = new Vector2(110f, 110f);
        iconRt.anchoredPosition = new Vector2(0f, -16f);

        GameObject modelViewGo = NewUI("DetailModelView", detail.transform);
        RawImage modelImage = modelViewGo.AddComponent<RawImage>();
        modelImage.raycastTarget = false;
        modelImage.enabled = false;
        RectTransform modelRt = modelImage.rectTransform;
        modelRt.anchorMin = new Vector2(0.5f, 1f);
        modelRt.anchorMax = new Vector2(0.5f, 1f);
        modelRt.pivot = new Vector2(0.5f, 1f);
        modelRt.sizeDelta = new Vector2(150f, 150f);
        modelRt.anchoredPosition = new Vector2(0f, -16f);
        FishModelPreview detailPreview = modelViewGo.AddComponent<FishModelPreview>();

        Text detailName = CreateDetailText("DetailName", 24, detail.transform, 175f);
        Text detailWeight = CreateDetailText("DetailWeight", 18, detail.transform, 215f);
        Text detailSize = CreateDetailText("DetailSize", 18, detail.transform, 245f);
        Text detailRarity = CreateDetailText("DetailRarity", 18, detail.transform, 275f);

        GameObject gridArea = NewUI("GridArea", panel.transform);
        Image gridBg = gridArea.AddComponent<Image>();
        gridBg.color = new Color(0.14f, 0.15f, 0.18f, 1f);
        RectTransform gridAreaRt = gridArea.GetComponent<RectTransform>();
        gridAreaRt.anchorMin = new Vector2(0.38f, 0f);
        gridAreaRt.anchorMax = new Vector2(1f, 1f);
        gridAreaRt.offsetMin = new Vector2(4f, 12f);
        gridAreaRt.offsetMax = new Vector2(-12f, -50f);

        GameObject scrollGo = NewUI("Scroll", gridArea.transform);
        Image scrollBg = scrollGo.AddComponent<Image>();
        scrollBg.color = new Color(0f, 0f, 0f, 0.15f);
        ScrollRect scroll = scrollGo.AddComponent<ScrollRect>();
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        Stretch(scrollRt);

        GameObject viewport = NewUI("Viewport", scrollGo.transform);
        Image viewportImage = viewport.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
        viewport.AddComponent<RectMask2D>();
        RectTransform viewportRt = viewport.GetComponent<RectTransform>();
        Stretch(viewportRt);

        GameObject content = NewUI("GridContent", viewport.transform);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.sizeDelta = Vector2.zero;
        contentRt.anchoredPosition = Vector2.zero;

        GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(96f, 96f);
        grid.spacing = new Vector2(10f, 10f);
        grid.padding = new RectOffset(10, 10, 10, 10);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewportRt;
        scroll.content = contentRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;

        Text empty = CreateText("EmptyMessage", "Inventory is empty.\nGo catch some fish!",
            20, gridArea.transform, TextAnchor.MiddleCenter);
        Stretch(empty.rectTransform);
        empty.gameObject.SetActive(false);

        panel.SetActive(false);
        empty.gameObject.SetActive(false);
        canvasGo.SetActive(true);

        SerializedObject so = new SerializedObject(inventory);
        so.FindProperty("inventoryRoot").objectReferenceValue = canvasGo;
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("gridContent").objectReferenceValue = contentRt;
        so.FindProperty("detailIcon").objectReferenceValue = icon;
        SerializedProperty detailPreviewProperty = so.FindProperty("detailPreview");
        if (detailPreviewProperty != null) detailPreviewProperty.objectReferenceValue = detailPreview;
        so.FindProperty("detailName").objectReferenceValue = detailName;
        so.FindProperty("detailWeight").objectReferenceValue = detailWeight;
        so.FindProperty("detailSize").objectReferenceValue = detailSize;
        so.FindProperty("detailRarity").objectReferenceValue = detailRarity;
        so.FindProperty("emptyMessage").objectReferenceValue = empty;
        so.FindProperty("closeButton").objectReferenceValue = close;
        SerializedProperty cellSpriteProperty = so.FindProperty("cellBackgroundSprite");
        Sprite slotBox = AssetDatabase.LoadAssetAtPath<Sprite>(SlotBoxSpritePath);
        if (cellSpriteProperty != null && slotBox != null)
        {
            cellSpriteProperty.objectReferenceValue = slotBox;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(inventory);
        EditorSceneManager.MarkSceneDirty(hostGo.scene);
        Selection.activeGameObject = panel;
        Debug.Log("[InventoryUIBuilder] Rebuilt inventory UI under '" + hostGo.name +
                  "'. Save the scene (Ctrl+S) to keep it.");
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) go.layer = uiLayer;
        return go;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Text CreateText(string name, string message, int fontSize, Transform parent,
        TextAnchor alignment)
    {
        GameObject go = NewUI(name, parent);
        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = message;
        text.raycastTarget = false;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;
        return text;
    }

    private static Text CreateDetailText(string name, int fontSize, Transform parent, float topOffset)
    {
        Text text = CreateText(name, "-", fontSize, parent, TextAnchor.UpperCenter);
        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(-20f, 30f);
        rt.anchoredPosition = new Vector2(0f, -topOffset);
        return text;
    }

    private static Button CreateButton(string name, string label, Transform parent)
    {
        GameObject go = NewUI(name, parent);
        Image image = go.AddComponent<Image>();
        image.color = new Color(0.25f, 0.25f, 0.3f, 1f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        LayoutElement le = go.AddComponent<LayoutElement>();
        le.minHeight = 58f;
        le.preferredHeight = 58f;
        le.flexibleWidth = 1f;

        HorizontalLayoutGroup layout = go.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.padding = new RectOffset(16, 16, 10, 10);

        Text text = CreateText("Text", label, 26, go.transform, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        Stretch(text.rectTransform);
        return button;
    }
}
#endif
