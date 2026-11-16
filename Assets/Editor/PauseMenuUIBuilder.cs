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
    private const string TravelMapSpritePath = "Assets/UI Images/Map.png";
    private const string LocatorIconSpritePath = "Assets/UI Images/Icons and Buttons/Locator Icon.png";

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

    [MenuItem("Tools/G4G/Add Scoreboard Button To Pause Menu")]
    public static void AddScoreboardButton()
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

            Transform canvasRoot = root.transform.Find("PauseMenuUI");
            if (canvasRoot == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] Could not find PauseMenuUI.");
                return;
            }

            Transform existing = buttonArea.Find("ScoreboardButton");
            Button button = existing != null ? existing.GetComponent<Button>() : null;
            if (button == null)
            {
                button = CreateButton("ScoreboardButton", "Scoreboard", buttonArea);
                Transform inventory = buttonArea.Find("InventoryButton");
                Transform settings = buttonArea.Find("SettingsButton");
                Transform saveQuit = buttonArea.Find("SaveQuitButton");
                if (inventory != null) button.transform.SetSiblingIndex(inventory.GetSiblingIndex() + 1);
                else if (settings != null) button.transform.SetSiblingIndex(settings.GetSiblingIndex());
                else if (saveQuit != null) button.transform.SetSiblingIndex(saveQuit.GetSiblingIndex());
            }

            Transform existingPanel = canvasRoot.Find("ScoreboardPanel");
            GameObject panel = EnsureScoreboardPanel(canvasRoot,
                existingPanel != null ? existingPanel.gameObject : null,
                out Text scoreboardText, out Button scoreboardBack);

            SerializedObject menuSo = new SerializedObject(menu);
            SerializedProperty buttonProperty = menuSo.FindProperty("scoreboardButton");
            SerializedProperty panelProperty = menuSo.FindProperty("scoreboardPanel");
            SerializedProperty textProperty = menuSo.FindProperty("scoreboardText");
            SerializedProperty backProperty = menuSo.FindProperty("scoreboardBackButton");
            if (buttonProperty == null || panelProperty == null || textProperty == null || backProperty == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] PauseMenu has no scoreboard fields yet. Wait for scripts to compile, then run again.");
                return;
            }

            buttonProperty.objectReferenceValue = button;
            panelProperty.objectReferenceValue = panel;
            textProperty.objectReferenceValue = scoreboardText;
            backProperty.objectReferenceValue = scoreboardBack;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[PauseMenuUIBuilder] Scoreboard button added/wired in {PrefabPath}");
    }

    [MenuItem("Tools/G4G/Add Travel Map To Pause Menu")]
    public static void AddTravelMap()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform canvasRoot = root.transform.Find("PauseMenuUI");
            if (canvasRoot == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] Could not find PauseMenuUI.");
                return;
            }

            Transform travelTransform = canvasRoot.Find("TravelPanel");
            TravelPanel travel = travelTransform != null ? travelTransform.GetComponent<TravelPanel>() : null;
            if (travel == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] Could not find the TravelPanel.");
                return;
            }

            Transform existingMap = canvasRoot.Find("TravelMapPanel");
            GameObject map = EnsureTravelMapPanel(canvasRoot,
                existingMap != null ? existingMap.gameObject : null,
                out Image hubLocator, out Image fishingLocator, out Image rockLocator);

            SerializedObject travelSo = new SerializedObject(travel);
            SerializedProperty mapProperty = travelSo.FindProperty("mapPanel");
            SerializedProperty hubProperty = travelSo.FindProperty("hubLocator");
            SerializedProperty fishingProperty = travelSo.FindProperty("fishingLocator");
            SerializedProperty rockProperty = travelSo.FindProperty("rockClimbingLocator");
            if (mapProperty == null || hubProperty == null || fishingProperty == null || rockProperty == null)
            {
                Debug.LogError("[PauseMenuUIBuilder] TravelPanel has no map fields yet. Wait for scripts to compile, then run again.");
                return;
            }

            mapProperty.objectReferenceValue = map;
            hubProperty.objectReferenceValue = hubLocator;
            fishingProperty.objectReferenceValue = fishingLocator;
            rockProperty.objectReferenceValue = rockLocator;
            travelSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[PauseMenuUIBuilder] Travel map added/wired in {PrefabPath}");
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
        Button scoreboardButton = CreateButton("ScoreboardButton", "Scoreboard", buttonArea);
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

        GameObject travelMap = EnsureTravelMapPanel(canvasGo.transform, null,
            out Image hubLocator, out Image fishingLocator, out Image rockLocator);

        // ---- Scoreboard panel ----
        GameObject scoreboardGo = EnsureScoreboardPanel(canvasGo.transform, null,
            out Text scoreboardText, out Button scoreboardBackButton);

        canvasGo.SetActive(false);

        // ---- Wire serialized references ----
        SerializedObject menuSo = new SerializedObject(pauseMenu);
        menuSo.FindProperty("pausePanel").objectReferenceValue = sidebar;
        menuSo.FindProperty("optionsPanel").objectReferenceValue = options;
        menuSo.FindProperty("travelPanel").objectReferenceValue = travel;
        menuSo.FindProperty("backButton").objectReferenceValue = backToGame;
        menuSo.FindProperty("travelButton").objectReferenceValue = travelButton;
        menuSo.FindProperty("inventoryButton").objectReferenceValue = inventoryButton;
        SerializedProperty scoreboardButtonProperty = menuSo.FindProperty("scoreboardButton");
        if (scoreboardButtonProperty != null) scoreboardButtonProperty.objectReferenceValue = scoreboardButton;
        SerializedProperty scoreboardPanelProperty = menuSo.FindProperty("scoreboardPanel");
        if (scoreboardPanelProperty != null) scoreboardPanelProperty.objectReferenceValue = scoreboardGo;
        SerializedProperty scoreboardTextProperty = menuSo.FindProperty("scoreboardText");
        if (scoreboardTextProperty != null) scoreboardTextProperty.objectReferenceValue = scoreboardText;
        SerializedProperty scoreboardBackProperty = menuSo.FindProperty("scoreboardBackButton");
        if (scoreboardBackProperty != null) scoreboardBackProperty.objectReferenceValue = scoreboardBackButton;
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
        SerializedProperty mapProperty = travelSo.FindProperty("mapPanel");
        if (mapProperty != null) mapProperty.objectReferenceValue = travelMap;
        SerializedProperty hubLocatorProperty = travelSo.FindProperty("hubLocator");
        if (hubLocatorProperty != null) hubLocatorProperty.objectReferenceValue = hubLocator;
        SerializedProperty fishingLocatorProperty = travelSo.FindProperty("fishingLocator");
        if (fishingLocatorProperty != null) fishingLocatorProperty.objectReferenceValue = fishingLocator;
        SerializedProperty rockLocatorProperty = travelSo.FindProperty("rockClimbingLocator");
        if (rockLocatorProperty != null) rockLocatorProperty.objectReferenceValue = rockLocator;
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

    private static GameObject EnsureTravelMapPanel(Transform canvasRoot, GameObject existingPanel,
        out Image hubLocator, out Image fishingLocator, out Image rockLocator)
    {
        hubLocator = null;
        fishingLocator = null;
        rockLocator = null;

        GameObject map = existingPanel;
        if (map == null)
        {
            map = NewUI("TravelMapPanel", canvasRoot);

            Image mapImage = map.AddComponent<Image>();
            mapImage.sprite = LoadSprite(TravelMapSpritePath);
            mapImage.color = Color.white;
            mapImage.preserveAspect = true;
            mapImage.raycastTarget = false;

            RectTransform mapRt = map.GetComponent<RectTransform>();
            mapRt.anchorMin = new Vector2(0.5f, 0.5f);
            mapRt.anchorMax = new Vector2(0.5f, 0.5f);
            mapRt.pivot = new Vector2(0.5f, 0.5f);
            mapRt.sizeDelta = new Vector2(760f, 760f);
            mapRt.anchoredPosition = new Vector2(170f, 0f);
        }

        Transform hub = map.transform.Find("HubLocator");
        if (hub != null) hubLocator = hub.GetComponent<Image>();
        if (hubLocator == null) hubLocator = CreateLocator("HubLocator", map.transform, new Vector2(0.55f, 0.50f));

        Transform fishing = map.transform.Find("FishingLocator");
        if (fishing != null) fishingLocator = fishing.GetComponent<Image>();
        if (fishingLocator == null) fishingLocator = CreateLocator("FishingLocator", map.transform, new Vector2(0.75f, 0.34f));

        Transform rock = map.transform.Find("RockClimbingLocator");
        if (rock != null) rockLocator = rock.GetComponent<Image>();
        if (rockLocator == null) rockLocator = CreateLocator("RockClimbingLocator", map.transform, new Vector2(0.30f, 0.78f));

        if (map.activeSelf) map.SetActive(false);
        if (map.transform.GetSiblingIndex() > 1) map.transform.SetSiblingIndex(1);
        return map;
    }

    private static Image CreateLocator(string name, Transform parent, Vector2 anchor)
    {
        GameObject locatorObject = NewUI(name, parent);
        Image image = locatorObject.AddComponent<Image>();
        image.sprite = LoadSprite(LocatorIconSpritePath);
        image.preserveAspect = true;
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(60f, 92f);
        rect.anchoredPosition = Vector2.zero;
        return image;
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null) return sprite;

        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite found) return found;
        }

        return null;
    }

    private static GameObject EnsureScoreboardPanel(Transform canvasRoot, GameObject existingPanel,
        out Text recordsText, out Button backButton)
    {
        recordsText = null;
        backButton = null;

        GameObject panel = existingPanel;
        if (panel == null)
        {
            panel = NewUI("ScoreboardPanel", canvasRoot);
            Image background = panel.AddComponent<Image>();
            background.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);
            background.raycastTarget = true;

            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 0.5f);
            panelRt.sizeDelta = new Vector2(320f, 0f);
            panelRt.anchoredPosition = Vector2.zero;
        }

        Transform title = panel.transform.Find("Title");
        if (title == null)
        {
            Text titleText = CreateText("Title", "CLIMB RECORDS", 34, panel.transform);
            AnchorTop(titleText.rectTransform, 60f);
        }

        Transform records = panel.transform.Find("ScoreboardText");
        if (records != null) recordsText = records.GetComponent<Text>();
        if (recordsText == null)
        {
            recordsText = CreateText("ScoreboardText", "No completed climbs yet.", 22, panel.transform);
            recordsText.fontStyle = FontStyle.Normal;
            recordsText.alignment = TextAnchor.UpperLeft;

            RectTransform recordsRt = recordsText.rectTransform;
            recordsRt.anchorMin = Vector2.zero;
            recordsRt.anchorMax = Vector2.one;
            recordsRt.offsetMin = new Vector2(18f, 90f);
            recordsRt.offsetMax = new Vector2(-18f, -70f);
        }

        Transform back = panel.transform.Find("BackButton");
        if (back != null) backButton = back.GetComponent<Button>();
        if (backButton == null)
        {
            backButton = CreateButton("BackButton", "Back", panel.transform);
            RectTransform backRt = backButton.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(0.5f, 0f);
            backRt.anchorMax = new Vector2(0.5f, 0f);
            backRt.pivot = new Vector2(0.5f, 0f);
            backRt.sizeDelta = new Vector2(180f, 58f);
            backRt.anchoredPosition = new Vector2(0f, 24f);
        }

        if (panel.activeSelf) panel.SetActive(false);
        return panel;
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
