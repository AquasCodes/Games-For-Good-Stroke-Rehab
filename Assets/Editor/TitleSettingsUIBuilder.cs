#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TitleSettingsUIBuilder
{
    [MenuItem("Tools/G4G/Build Title Settings UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[TitleSettingsUIBuilder] Exit Play Mode before building UI.");
            return;
        }

        Canvas titleCanvas = FindTitleCanvas();
        if (titleCanvas == null)
        {
            Debug.LogWarning("[TitleSettingsUIBuilder] No TitleScreen canvas found in the open scene.");
            return;
        }

        GameObject mainPanel = EnsureMainPanel(titleCanvas.transform);

        Button settingsButton = FindSettingsButton(titleCanvas.transform);
        if (settingsButton == null)
        {
            Debug.LogWarning("[TitleSettingsUIBuilder] No SettingsButton found under TitleScreen.");
            return;
        }

        OptionsPanel options = EnsurePanel(titleCanvas.transform, out GameObject panel);
        Button backButton = FindButton(panel.transform, "BackToPauseButton");
        WireButton(settingsButton, options, mainPanel);
        WireBackButton(backButton, mainPanel);

        EditorSceneManager.MarkSceneDirty(panel.scene);
        Selection.activeGameObject = panel;
        Debug.Log("[TitleSettingsUIBuilder] Built the title settings panel in the hierarchy.");
    }

    private static GameObject EnsureMainPanel(Transform canvasRoot)
    {
        Transform existing = canvasRoot.Find("MainPanel");
        if (existing != null)
        {
            if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
            return existing.gameObject;
        }

        GameObject mainPanel = NewUI("MainPanel", canvasRoot);
        RectTransform rect = mainPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);

        for (int i = canvasRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = canvasRoot.GetChild(i);
            if (child == mainPanel.transform) continue;
            if (child.name == "TitleSettingsPanel") continue;

            Undo.SetTransformParent(child, mainPanel.transform, "Group Title Main Panel");
        }

        mainPanel.transform.SetSiblingIndex(0);
        return mainPanel;
    }

    private static Button FindButton(Transform root, string name)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == name) return button;
        }
        return null;
    }

    private static Canvas FindTitleCanvas()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (canvas.gameObject.scene == scene && canvas.name == "TitleScreen") return canvas;
        }
        return null;
    }

    private static Button FindSettingsButton(Transform root)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == "SettingsButton") return button;
        }
        return null;
    }

    private static OptionsPanel EnsurePanel(Transform canvasRoot, out GameObject panel)
    {
        Transform existing = canvasRoot.Find("TitleSettingsPanel");
        panel = existing != null ? existing.gameObject : NewUI("TitleSettingsPanel", canvasRoot);

        if (existing == null)
        {
            Image background = panel.AddComponent<Image>();
            background.color = new Color(0.08f, 0.09f, 0.11f, 0.97f);

            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(600f, 520f);
            panelRt.anchoredPosition = Vector2.zero;
        }

        Text title = FindText(panel.transform, "Title");
        if (title == null)
        {
            title = CreateText("Title", "SETTINGS", 34, panel.transform);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(0f, 60f);
            titleRt.anchoredPosition = Vector2.zero;
        }

        RectTransform controls = EnsureControlsArea(panel.transform);

        Button resolutionButton = EnsureButton("ResolutionButton", "Resolution", controls, out Text resolutionLabel);
        Button framerateButton = EnsureButton("FramerateButton", "Frame Rate", controls, out Text framerateLabel);
        Button volumeButton = EnsureButton("VolumeButton", "Volume", controls, out Text volumeLabel);
        Button backButton = EnsureButton("BackToPauseButton", "Back", controls, out _);

        OptionsPanel options = panel.GetComponent<OptionsPanel>();
        if (options == null) options = panel.AddComponent<OptionsPanel>();

        SerializedObject serialized = new SerializedObject(options);
        serialized.FindProperty("resolutionButton").objectReferenceValue = resolutionButton;
        serialized.FindProperty("resolutionLabel").objectReferenceValue = resolutionLabel;
        serialized.FindProperty("framerateButton").objectReferenceValue = framerateButton;
        serialized.FindProperty("framerateLabel").objectReferenceValue = framerateLabel;
        serialized.FindProperty("volumeButton").objectReferenceValue = volumeButton;
        serialized.FindProperty("volumeLabel").objectReferenceValue = volumeLabel;
        serialized.FindProperty("backToPauseButton").objectReferenceValue = backButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (panel.activeSelf) panel.SetActive(false);
        return options;
    }

    private static void WireButton(Button settingsButton, OptionsPanel options, GameObject mainPanel)
    {
        bool hasShowOptions = false;
        bool hasHideMainPanel = false;

        for (int i = 0; i < settingsButton.onClick.GetPersistentEventCount(); i++)
        {
            Object target = settingsButton.onClick.GetPersistentTarget(i);
            string method = settingsButton.onClick.GetPersistentMethodName(i);

            if (target == options && method == "ShowOptions") hasShowOptions = true;
            if (target == mainPanel && method == "SetActive") hasHideMainPanel = true;
        }

        if (!hasShowOptions) UnityEventTools.AddPersistentListener(settingsButton.onClick, options.ShowOptions);
        if (!hasHideMainPanel) UnityEventTools.AddBoolPersistentListener(settingsButton.onClick, mainPanel.SetActive, false);
        EditorUtility.SetDirty(settingsButton);
    }

    private static void WireBackButton(Button backButton, GameObject mainPanel)
    {
        if (backButton == null) return;

        for (int i = 0; i < backButton.onClick.GetPersistentEventCount(); i++)
        {
            if (backButton.onClick.GetPersistentTarget(i) == mainPanel &&
                backButton.onClick.GetPersistentMethodName(i) == "SetActive")
            {
                return;
            }
        }

        UnityEventTools.AddBoolPersistentListener(backButton.onClick, mainPanel.SetActive, true);
        EditorUtility.SetDirty(backButton);
    }

    private static RectTransform EnsureControlsArea(Transform panel)
    {
        Transform existing = panel.Find("ControlsArea");
        if (existing is RectTransform existingRt) return existingRt;

        GameObject area = NewUI("ControlsArea", panel);
        VerticalLayoutGroup layout = area.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = 20f;

        RectTransform rect = area.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.08f);
        rect.anchorMax = new Vector2(1f, 0.82f);
        rect.offsetMin = new Vector2(30f, 0f);
        rect.offsetMax = new Vector2(-30f, 0f);
        return rect;
    }

    private static Button EnsureButton(string name, string label, Transform parent, out Text text)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            Button existingButton = existing.GetComponent<Button>();
            if (existingButton != null)
            {
                text = existing.GetComponentInChildren<Text>();
                if (text != null) return existingButton;
            }
        }

        GameObject buttonObject = NewUI(name, parent);
        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0.25f, 0.25f, 0.3f, 1f);

        Button button = buttonObject.AddComponent<Button>();
        button.targetGraphic = image;

        LayoutElement layoutElement = buttonObject.AddComponent<LayoutElement>();
        layoutElement.minHeight = 58f;
        layoutElement.preferredHeight = 58f;
        layoutElement.flexibleWidth = 1f;

        HorizontalLayoutGroup layout = buttonObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.padding = new RectOffset(16, 16, 10, 10);

        text = CreateText("Text", label, 26, buttonObject.transform);
        Stretch(text.rectTransform);
        return button;
    }

    private static Text FindText(Transform parent, string name)
    {
        foreach (Text text in parent.GetComponentsInChildren<Text>(true))
        {
            if (text.name == name) return text;
        }
        return null;
    }

    private static Text CreateText(string name, string message, int fontSize, Transform parent)
    {
        GameObject textObject = NewUI(name, parent);
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = message;
        text.raycastTarget = false;

        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        return text;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        int layer = LayerMask.NameToLayer("UI");
        if (layer >= 0) go.layer = layer;
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
#endif
