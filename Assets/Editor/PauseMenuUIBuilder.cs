#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds a scene-authored uGUI hierarchy into Assets/Prefabs/PauseMenu.prefab:
/// pause sidebar plus an options panel with Resolution, Frame Rate, Volume and
/// Back buttons. Run once from Tools > G4G > Rebuild Pause Menu UI, then style
/// the Images (backgrounds/sprites) in the prefab or in any scene instance.
/// </summary>
public static class PauseMenuUIBuilder
{
    private const string PrefabPath = "Assets/Prefabs/PauseMenu.prefab";

    [MenuItem("Tools/G4G/Rebuild Pause Menu UI")]
    public static void Rebuild()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            BuildUI(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[PauseMenuUIBuilder] Rebuilt pause menu UI in {PrefabPath}");
    }

    [MenuItem("Tools/G4G/Add Inventory Button To Pause Menu")]
    public static void AddInventoryButton()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            PauseMenu menu = root.GetComponent<PauseMenu>();
            if (menu == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] No PauseMenu component on the prefab root.");
                return;
            }

            Transform buttonArea = root.transform.Find("PauseMenuUI/PauseSidebar/ButtonArea");
            if (buttonArea == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] Could not find PauseMenuUI/PauseSidebar/ButtonArea.");
                return;
            }

            Transform existing = buttonArea.Find("InventoryButton");
            Button button = existing != null ? existing.GetComponent<Button>() : null;
            if (button == null)
            {
                button = CreateButton("InventoryButton", "Inventory", buttonArea);
                Transform settings = buttonArea.Find("SettingsButton");
                Transform saveQuit = buttonArea.Find("SaveQuitButton");
                if (settings != null) button.transform.SetSiblingIndex(settings.GetSiblingIndex());
                else if (saveQuit != null) button.transform.SetSiblingIndex(saveQuit.GetSiblingIndex());
            }

            SerializedObject menuSo = new SerializedObject(menu);
            menuSo.FindProperty("inventoryButton").objectReferenceValue = button;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[PauseMenuUIBuilder] Inventory button added/wired in {PrefabPath}");
    }

    private static void BuildUI(GameObject root)
    {
        Transform old = root.transform.Find("PauseMenuUI");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        PauseMenu pauseMenu = root.GetComponent<PauseMenu>();
        if (pauseMenu == null) pauseMenu = root.AddComponent<PauseMenu>();

        // ---- Canvas ----
        GameObject canvasGo = NewUI("PauseMenuUI", root.transform);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // ---- Dim overlay ----
        GameObject dimGo = NewUI("DimBackground", canvasGo.transform);
        Image dim = dimGo.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.5f);
        dim.raycastTarget = false;
        CanvasGroup dimGroup = dimGo.AddComponent<CanvasGroup>();
        dimGroup.alpha = 0f;
        Stretch(dim.rectTransform);

        // ---- Pause sidebar ----
        GameObject sidebar = NewUI("PauseSidebar", canvasGo.transform);
        Image sidebarImage = sidebar.AddComponent<Image>();
        sidebarImage.color = new Color(0.08f, 0.09f, 0.11f, 0.92f);
        RectTransform sidebarRt = sidebar.GetComponent<RectTransform>();
        sidebarRt.anchorMin = new Vector2(0f, 0f);
        sidebarRt.anchorMax = new Vector2(0f, 1f);
        sidebarRt.pivot = new Vector2(0f, 0.5f);
        sidebarRt.sizeDelta = new Vector2(320f, 0f);
        sidebarRt.anchoredPosition = Vector2.zero;

        Text sidebarTitle = CreateText("Title", "PAUSED", 34, sidebar.transform);
        AnchorTop(sidebarTitle.rectTransform, 60f);

        RectTransform buttonArea = CreateVerticalArea("ButtonArea", sidebar.transform,
            new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), 24f);

        Button backToGame = CreateButton("BackToGameButton", "Back to Game", buttonArea);
        Button travelButton = CreateButton("TravelButton", "Travel", buttonArea);
        Button inventoryButton = CreateButton("InventoryButton", "Inventory", buttonArea);
        Button settingsButton = CreateButton("SettingsButton", "Settings", buttonArea);
        Button saveQuitButton = CreateButton("SaveQuitButton", "Save and Quit", buttonArea);

        // ---- Options panel ----
        GameObject optionsGo = NewUI("OptionsPanel", canvasGo.transform);
        Image optionsImage = optionsGo.AddComponent<Image>();
        optionsImage.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
        RectTransform optionsRt = optionsGo.GetComponent<RectTransform>();
        optionsRt.anchorMin = new Vector2(0f, 0f);
        optionsRt.anchorMax = new Vector2(0f, 1f);
        optionsRt.pivot = new Vector2(0f, 0.5f);
        optionsRt.sizeDelta = new Vector2(320f, 0f);
        optionsRt.anchoredPosition = Vector2.zero;

        OptionsPanel options = optionsGo.AddComponent<OptionsPanel>();

        Text optionsTitle = CreateText("Title", "SETTINGS", 34, optionsGo.transform);
        AnchorTop(optionsTitle.rectTransform, 60f);

        RectTransform optionsArea = CreateVerticalArea("ControlsArea", optionsGo.transform,
            new Vector2(0f, 0.08f), new Vector2(1f, 0.85f), 20f);

        Button resolutionButton = CreateButton("ResolutionButton", "Resolution", optionsArea);
        Text resolutionLabel = resolutionButton.GetComponentInChildren<Text>();

        Button framerateButton = CreateButton("FramerateButton", "Frame Rate", optionsArea);
        Text framerateLabel = framerateButton.GetComponentInChildren<Text>();

        Button volumeButton = CreateButton("VolumeButton", "Volume", optionsArea);
        Text volumeLabel = volumeButton.GetComponentInChildren<Text>();

        Button backToPauseButton = CreateButton("BackToPauseButton", "Back", optionsArea);

        // ---- Travel panel ----
        GameObject travelGo = NewUI("TravelPanel", canvasGo.transform);
        Image travelImage = travelGo.AddComponent<Image>();
        travelImage.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
        RectTransform travelRt = travelGo.GetComponent<RectTransform>();
        travelRt.anchorMin = new Vector2(0f, 0f);
        travelRt.anchorMax = new Vector2(0f, 1f);
        travelRt.pivot = new Vector2(0f, 0.5f);
        travelRt.sizeDelta = new Vector2(320f, 0f);
        travelRt.anchoredPosition = Vector2.zero;

        TravelPanel travel = travelGo.AddComponent<TravelPanel>();

        Text travelTitle = CreateText("Title", "TRAVEL", 34, travelGo.transform);
        AnchorTop(travelTitle.rectTransform, 60f);

        RectTransform travelArea = CreateVerticalArea("ControlsArea", travelGo.transform,
            new Vector2(0f, 0.08f), new Vector2(1f, 0.85f), 20f);

        Button hubButton = CreateButton("HubButton", "Hub", travelArea);
        Button fishingButton = CreateButton("FishingButton", "Fishing", travelArea);
        Button rockClimbingButton = CreateButton("RockClimbingButton", "Rock Climbing", travelArea);
        Button travelBackButton = CreateButton("BackButton", "Back", travelArea);

        canvasGo.SetActive(false);

        // ---- Wire serialized references ----
        SerializedObject menuSo = new SerializedObject(pauseMenu);
        menuSo.FindProperty("pausePanel").objectReferenceValue = sidebar;
        menuSo.FindProperty("optionsPanel").objectReferenceValue = options;
        menuSo.FindProperty("travelPanel").objectReferenceValue = travel;
        menuSo.FindProperty("backButton").objectReferenceValue = backToGame;
        menuSo.FindProperty("travelButton").objectReferenceValue = travelButton;
        menuSo.FindProperty("inventoryButton").objectReferenceValue = inventoryButton;
        menuSo.FindProperty("optionsButton").objectReferenceValue = settingsButton;
        menuSo.FindProperty("saveQuitButton").objectReferenceValue = saveQuitButton;
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject optionsSo = new SerializedObject(options);
        optionsSo.FindProperty("resolutionButton").objectReferenceValue = resolutionButton;
        optionsSo.FindProperty("resolutionLabel").objectReferenceValue = resolutionLabel;
        optionsSo.FindProperty("framerateButton").objectReferenceValue = framerateButton;
        optionsSo.FindProperty("framerateLabel").objectReferenceValue = framerateLabel;
        optionsSo.FindProperty("volumeButton").objectReferenceValue = volumeButton;
        optionsSo.FindProperty("volumeLabel").objectReferenceValue = volumeLabel;
        optionsSo.FindProperty("backToPauseButton").objectReferenceValue = backToPauseButton;
        optionsSo.FindProperty("pauseMenu").objectReferenceValue = pauseMenu;
        optionsSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject travelSo = new SerializedObject(travel);
        travelSo.FindProperty("hubButton").objectReferenceValue = hubButton;
        travelSo.FindProperty("fishingButton").objectReferenceValue = fishingButton;
        travelSo.FindProperty("rockClimbingButton").objectReferenceValue = rockClimbingButton;
        travelSo.FindProperty("backButton").objectReferenceValue = travelBackButton;
        travelSo.FindProperty("pauseMenu").objectReferenceValue = pauseMenu;
        travelSo.ApplyModifiedPropertiesWithoutUndo();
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

    private static void AnchorTop(RectTransform rt, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(0f, height);
        rt.anchoredPosition = Vector2.zero;
    }

    private static Text CreateText(string name, string message, int fontSize, Transform parent)
    {
        GameObject go = NewUI(name, parent);
        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = message;
        text.raycastTarget = false;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;
        return text;
    }

    private static RectTransform CreateVerticalArea(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, float spacing)
    {
        GameObject go = NewUI(name, parent);
        VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = spacing;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = new Vector2(30f, 0f);
        rt.offsetMax = new Vector2(-30f, 0f);
        return rt;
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

        Text text = CreateText("Text", label, 26, go.transform);
        Stretch(text.rectTransform);

        return button;
    }
}
#endif
