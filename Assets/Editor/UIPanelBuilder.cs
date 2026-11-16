#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UIPanelBuilder
{
    private const string MenuRoot = "Tools/G4G/UI Panels/";
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    [MenuItem(MenuRoot + "Build Missing Panels In Open Scene", false, 0)]
    public static void BuildAll()
    {
        if (!ValidateScene()) return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        bool any = false;
        any |= BuildStatusUI();
        any |= BuildScoreboardUI();
        any |= BuildMotionPopupUI();
        any |= BuildPromptUI();

        InventoryUI inventory = UnityEngine.Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory != null && inventory.gameObject.scene == ActiveScene)
        {
            PauseMenu pauseMenu = UnityEngine.Object.FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
            if (pauseMenu != null && !inventory.transform.IsChildOf(pauseMenu.transform))
            {
                Undo.SetTransformParent(inventory.transform, pauseMenu.transform, "Parent Inventory Under Pause Menu");
                any = true;
            }

            if (!inventory.IsConfigured)
            {
                InventoryUIBuilder.Rebuild();
                any = true;
            }
        }

        Undo.CollapseUndoOperations(group);
        Finish(any, "panels");
    }

    [MenuItem(MenuRoot + "Build Minigame Status UI", false, 20)]
    public static void BuildMinigameStatus()
    {
        if (!ValidateScene()) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        bool any = BuildStatusUI();
        Undo.CollapseUndoOperations(group);
        Finish(any, "minigame status UI");
    }

    [MenuItem(MenuRoot + "Build Climbing Scoreboard", false, 21)]
    public static void BuildClimbingScoreboard()
    {
        if (!ValidateScene()) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        bool any = BuildScoreboardUI();
        Undo.CollapseUndoOperations(group);
        Finish(any, "climbing scoreboard");
    }

    [MenuItem(MenuRoot + "Build Fishing Motion Popup", false, 22)]
    public static void BuildFishingMotionPopup()
    {
        if (!ValidateScene()) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        bool any = BuildMotionPopupUI();
        Undo.CollapseUndoOperations(group);
        Finish(any, "fishing motion popup");
    }

    [MenuItem(MenuRoot + "Build Interaction Prompts", false, 23)]
    public static void BuildInteractionPrompts()
    {
        if (!ValidateScene()) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        bool any = BuildPromptUI();
        Undo.CollapseUndoOperations(group);
        Finish(any, "interaction prompts");
    }

    [MenuItem(MenuRoot + "Rebuild Inventory UI", false, 40)]
    public static void RebuildInventory()
    {
        if (!ValidateScene()) return;

        InventoryUI inventory = UnityEngine.Object.FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            Debug.LogWarning("[UIPanelBuilder] No InventoryUI in the open scene.");
            return;
        }

        InventoryUIBuilder.Rebuild();
    }

    [MenuItem(MenuRoot + "Rebuild Pause Menu Prefab", false, 41)]
    public static void RebuildPauseMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[UIPanelBuilder] Exit Play Mode before rebuilding UI.");
            return;
        }

        PauseMenuUIBuilder.Rebuild();
    }

    private static bool BuildStatusUI()
    {
        bool any = false;

        foreach (FishingMinigame fishing in UnityEngine.Object.FindObjectsByType<FishingMinigame>(FindObjectsInactive.Include))
        {
            any |= BuildStatusFor(fishing, "FishingMinigameUI", "FishingStatusText");
        }

        foreach (ClimbingMinigame climbing in UnityEngine.Object.FindObjectsByType<ClimbingMinigame>(FindObjectsInactive.Include))
        {
            any |= BuildStatusFor(climbing, "ClimbingMinigameUI", "ClimbingStatusText");
        }

        return any;
    }

    private static bool BuildStatusFor(Component owner, string canvasName, string textName)
    {
        SerializedObject serialized = new SerializedObject(owner);
        SerializedProperty canvasProperty = serialized.FindProperty("uiCanvas");
        SerializedProperty textProperty = serialized.FindProperty("uiText");
        if (canvasProperty == null || textProperty == null) return false;

        GameObject root = canvasProperty.objectReferenceValue as GameObject;
        Text text = textProperty.objectReferenceValue as Text;
        bool changed = false;

        if (root == null && text != null)
        {
            Canvas parentCanvas = text.GetComponentInParent<Canvas>(true);
            if (parentCanvas != null) root = parentCanvas.gameObject;
        }

        if (root == null)
        {
            root = FindCanvasRoot(canvasName);
        }

        if (root == null)
        {
            root = CreateCanvasRoot(canvasName, 50);
            changed = true;
        }

        if (text == null)
        {
            Transform existing = FindDeep(root.transform, textName);
            if (existing != null) text = existing.GetComponent<Text>();
        }

        if (text == null)
        {
            Transform existingPanel = FindDeep(root.transform, "StatusPanel");
            GameObject panel = existingPanel != null ? existingPanel.gameObject : CreateStatusPanel(root.transform);
            text = CreateText(textName, panel.transform, 32, TextAnchor.LowerCenter);
            Stretch(text.rectTransform);
            changed = true;
        }

        if (text.GetComponent<CanvasGroup>() == null)
        {
            Undo.AddComponent<CanvasGroup>(text.gameObject);
            changed = true;
        }

        if (canvasProperty.objectReferenceValue != root)
        {
            canvasProperty.objectReferenceValue = root;
            changed = true;
        }

        if (textProperty.objectReferenceValue != text)
        {
            textProperty.objectReferenceValue = text;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(owner);
        }

        return changed;
    }

    private static bool BuildScoreboardUI()
    {
        bool any = false;

        foreach (ClimbingMinigame climbing in UnityEngine.Object.FindObjectsByType<ClimbingMinigame>(FindObjectsInactive.Include))
        {
            any |= BuildScoreboardFor(climbing);
        }

        return any;
    }

    private static bool BuildScoreboardFor(ClimbingMinigame owner)
    {
        SerializedObject serialized = new SerializedObject(owner);
        SerializedProperty panelProperty = serialized.FindProperty("scoreboardPanel");
        SerializedProperty textProperty = serialized.FindProperty("scoreboardText");
        SerializedProperty buttonProperty = serialized.FindProperty("scoreboardToggleButton");
        if (panelProperty == null || textProperty == null || buttonProperty == null) return false;

        GameObject panel = panelProperty.objectReferenceValue as GameObject;
        Text text = textProperty.objectReferenceValue as Text;
        Button button = buttonProperty.objectReferenceValue as Button;
        bool changed = false;

        Canvas canvas = panel != null ? panel.GetComponentInParent<Canvas>(true) : null;
        GameObject root = canvas != null ? canvas.gameObject : FindCanvasRoot("ClimbingScoreboardUI");

        if (root == null)
        {
            root = CreateCanvasRoot("ClimbingScoreboardUI", 60);
            changed = true;
        }

        if (panel == null)
        {
            Transform existingPanel = FindDeep(root.transform, "ScoreboardPanel");
            if (existingPanel != null) panel = existingPanel.gameObject;
        }

        if (panel == null)
        {
            panel = CreateScoreboardPanel(root.transform);
            changed = true;
        }

        if (text == null)
        {
            Transform existingText = FindDeep(panel.transform, "ScoreboardText");
            if (existingText != null) text = existingText.GetComponent<Text>();
        }

        if (text == null)
        {
            text = CreateScoreboardText(panel.transform);
            changed = true;
        }

        if (button == null)
        {
            Transform existingButton = FindDeep(root.transform, "ScoreboardToggle");
            if (existingButton != null) button = existingButton.GetComponent<Button>();
        }

        if (button == null)
        {
            button = CreateScoreboardButton(root.transform);
            changed = true;
        }

        if (panelProperty.objectReferenceValue != panel)
        {
            panelProperty.objectReferenceValue = panel;
            changed = true;
        }

        if (textProperty.objectReferenceValue != text)
        {
            textProperty.objectReferenceValue = text;
            changed = true;
        }

        if (buttonProperty.objectReferenceValue != button)
        {
            buttonProperty.objectReferenceValue = button;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(owner);
        }

        if (panel != null && panel.activeSelf)
        {
            panel.SetActive(false);
        }

        return changed;
    }

    private static bool BuildMotionPopupUI()
    {
        bool any = false;

        foreach (FishingMotionPopup popup in UnityEngine.Object.FindObjectsByType<FishingMotionPopup>(FindObjectsInactive.Include))
        {
            any |= BuildMotionPopupFor(popup);
        }

        return any;
    }

    private static bool BuildMotionPopupFor(FishingMotionPopup owner)
    {
        SerializedObject serialized = new SerializedObject(owner);
        SerializedProperty canvasProperty = serialized.FindProperty("popupCanvas");
        SerializedProperty imageProperty = serialized.FindProperty("popupImage");
        if (canvasProperty == null || imageProperty == null) return false;

        Canvas canvas = canvasProperty.objectReferenceValue as Canvas;
        RawImage image = imageProperty.objectReferenceValue as RawImage;
        bool changed = false;

        if (canvas == null && image != null)
        {
            canvas = image.GetComponentInParent<Canvas>(true);
        }

        if (canvas == null)
        {
            Transform existing = FindDeep(owner.transform, "FishingMotionPopupUI");
            if (existing != null) canvas = existing.GetComponent<Canvas>();
        }

        if (canvas == null)
        {
            GameObject canvasObject = new GameObject("FishingMotionPopupUI", typeof(RectTransform));
            canvasObject.transform.SetParent(owner.transform, false);
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create FishingMotionPopupUI");
            SetUILayer(canvasObject);

            canvas = Undo.AddComponent<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = Undo.AddComponent<CanvasScaler>(canvasObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            Undo.AddComponent<GraphicRaycaster>(canvasObject);
            changed = true;
        }

        if (image == null)
        {
            Transform existingImage = FindDeep(canvas.transform, "MotionImage");
            if (existingImage != null) image = existingImage.GetComponent<RawImage>();
        }

        if (image == null)
        {
            GameObject imageObject = new GameObject("MotionImage", typeof(RectTransform));
            imageObject.transform.SetParent(canvas.transform, false);
            Undo.RegisterCreatedObjectUndo(imageObject, "Create MotionImage");
            SetUILayer(imageObject);

            image = Undo.AddComponent<RawImage>(imageObject);
            image.raycastTarget = false;
            image.enabled = false;
            Stretch(image.rectTransform);
            changed = true;
        }

        if (canvasProperty.objectReferenceValue != canvas)
        {
            canvasProperty.objectReferenceValue = canvas;
            changed = true;
        }

        if (imageProperty.objectReferenceValue != image)
        {
            imageProperty.objectReferenceValue = image;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(owner);
        }

        return changed;
    }

    private static bool BuildPromptUI()
    {
        bool any = false;
        bool hasCoachBird = UnityEngine.Object.FindAnyObjectByType<CoachBirdPrompt>(FindObjectsInactive.Include) != null;

        if (!hasCoachBird)
        {
            foreach (FishingTrigger trigger in UnityEngine.Object.FindObjectsByType<FishingTrigger>(FindObjectsInactive.Include))
            {
                any |= BuildPromptFor(trigger, "promptPanel", "FishingPromptUI",
                    "Press [E] to start fishing", 28, new Vector2(0.78f, 0.15f),
                    new Vector2(600f, 60f), 45);
            }
        }

        foreach (ClimbingTrigger trigger in UnityEngine.Object.FindObjectsByType<ClimbingTrigger>(FindObjectsInactive.Include))
        {
            any |= BuildPromptFor(trigger, "promptPanel", "ClimbingPromptUI",
                "Press [E] to start climbing", 28, new Vector2(0.78f, 0.15f),
                new Vector2(600f, 60f), 45);
        }

        foreach (ArrivalWalk arrival in UnityEngine.Object.FindObjectsByType<ArrivalWalk>(FindObjectsInactive.Include))
        {
            SerializedObject serialized = new SerializedObject(arrival);
            SerializedProperty messageProperty = serialized.FindProperty("getUpPromptMessage");
            string message = messageProperty != null && !string.IsNullOrEmpty(messageProperty.stringValue)
                ? messageProperty.stringValue
                : "Press Space to get up";

            any |= BuildPromptFor(arrival, "getUpPrompt", "ArrivalGetUpPromptUI",
                message, 30, new Vector2(0.5f, 0.18f),
                new Vector2(900f, 60f), 100);
        }

        return any;
    }

    private static bool BuildPromptFor(Component owner, string fieldName, string rootName,
        string message, int fontSize, Vector2 anchor, Vector2 size, int sortingOrder)
    {
        SerializedObject serialized = new SerializedObject(owner);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null || property.objectReferenceValue != null) return false;

        GameObject root = FindCanvasRoot(rootName);

        if (root == null)
        {
            root = CreateCanvasRoot(rootName, sortingOrder);
        }

        Transform existingText = FindDeep(root.transform, "PromptText");
        Text text = existingText != null ? existingText.GetComponent<Text>() : null;

        if (text == null)
        {
            text = CreateText("PromptText", root.transform, fontSize, TextAnchor.MiddleCenter);
            text.text = message;

            RectTransform rect = text.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        property.objectReferenceValue = root;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(owner);

        if (root.activeSelf) root.SetActive(false);
        return true;
    }

    private static GameObject CreateStatusPanel(Transform parent)
    {
        GameObject panel = new GameObject("StatusPanel", typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(panel, "Create StatusPanel");
        SetUILayer(panel);

        Image image = Undo.AddComponent<Image>(panel);
        image.color = Color.clear;
        image.raycastTarget = false;

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(800f, 120f);
        rect.anchoredPosition = new Vector2(0f, 60f);
        return panel;
    }

    private static GameObject CreateScoreboardPanel(Transform parent)
    {
        GameObject panel = new GameObject("ScoreboardPanel", typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(panel, "Create ScoreboardPanel");
        SetUILayer(panel);

        Image image = Undo.AddComponent<Image>(panel);
        image.color = new Color(0f, 0f, 0f, 0.75f);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(20f, -20f);
        rect.sizeDelta = new Vector2(420f, 400f);
        return panel;
    }

    private static Text CreateScoreboardText(Transform parent)
    {
        Text text = CreateText("ScoreboardText", parent, 22, TextAnchor.UpperLeft);
        text.text = "CLIMB RECORDS";

        RectTransform rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(15f, 10f);
        rect.offsetMax = new Vector2(-15f, -10f);
        return text;
    }

    private static Button CreateScoreboardButton(Transform parent)
    {
        GameObject buttonObject = new GameObject("ScoreboardToggle", typeof(RectTransform));
        buttonObject.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(buttonObject, "Create ScoreboardToggle");
        SetUILayer(buttonObject);

        Image image = Undo.AddComponent<Image>(buttonObject);
        image.color = new Color(0.2f, 0.22f, 0.28f, 0.9f);

        Button button = Undo.AddComponent<Button>(buttonObject);
        button.targetGraphic = image;

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.sizeDelta = new Vector2(170f, 50f);
        rect.anchoredPosition = new Vector2(20f, 20f);

        Text label = CreateText("Label", buttonObject.transform, 20, TextAnchor.MiddleCenter);
        label.text = "Scoreboard [Tab]";
        Stretch(label.rectTransform);
        return button;
    }

    private static GameObject CreateCanvasRoot(string name, int sortingOrder)
    {
        GameObject root = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create " + name);
        SetUILayer(root);

        Canvas canvas = Undo.AddComponent<Canvas>(root);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = Undo.AddComponent<CanvasScaler>(root);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        Undo.AddComponent<GraphicRaycaster>(root);
        return root;
    }

    private static Text CreateText(string name, Transform parent, int fontSize, TextAnchor alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(textObject, "Create " + name);
        SetUILayer(textObject);

        Text text = Undo.AddComponent<Text>(textObject);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;

        Outline outline = Undo.AddComponent<Outline>(textObject);
        outline.effectColor = Color.black;
        return text;
    }

    private static GameObject FindCanvasRoot(string name)
    {
        GameObject found = FindSceneObject(name);
        return found != null && found.GetComponent<Canvas>() != null ? found : null;
    }

    private static GameObject FindSceneObject(string name)
    {
        Scene scene = ActiveScene;
        foreach (Transform transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (transform.gameObject.scene == scene && transform.name == name)
            {
                return transform.gameObject;
            }
        }

        return null;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform transform in parent.GetComponentsInChildren<Transform>(true))
        {
            if (transform.name == name) return transform;
        }

        return null;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetUILayer(GameObject target)
    {
        int layer = LayerMask.NameToLayer("UI");
        if (layer >= 0) target.layer = layer;
    }

    private static Scene ActiveScene => EditorSceneManager.GetActiveScene();

    private static bool ValidateScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[UIPanelBuilder] Exit Play Mode before building UI.");
            return false;
        }

        if (!ActiveScene.IsValid())
        {
            Debug.LogWarning("[UIPanelBuilder] No valid scene is open.");
            return false;
        }

        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("[UIPanelBuilder] Close the prefab stage and open a gameplay scene first.");
            return false;
        }

        return true;
    }

    private static void Finish(bool changed, string label)
    {
        if (!changed)
        {
            Debug.Log($"[UIPanelBuilder] No missing {label} found in '{ActiveScene.name}'.");
            return;
        }

        EditorSceneManager.MarkSceneDirty(ActiveScene);
        Debug.Log($"[UIPanelBuilder] Built missing {label} in '{ActiveScene.name}'. Save the scene (Ctrl+S) to keep it.");
    }
}

public class UIPanelBuilderWindow : EditorWindow
{
    [MenuItem("Tools/G4G/UI Panel Builder", false, 100)]
    public static void Open()
    {
        GetWindow<UIPanelBuilderWindow>("G4G UI Panels");
    }

    private Vector2 scroll;

    private void OnGUI()
    {
        Scene scene = EditorSceneManager.GetActiveScene();

        EditorGUILayout.LabelField("Open Scene", scene.IsValid() ? scene.name : "(none)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Creates scene-authored containers for UI that is otherwise built only at runtime. " +
            "Existing references are never overwritten, so sprites, backgrounds and animations " +
            "you add in the hierarchy survive re-running the builder.",
            MessageType.Info);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        DrawRow("Minigame status UI", "Fishing/Climbing status canvas with an editable text panel.", UIPanelBuilder.BuildMinigameStatus);
        DrawRow("Climbing scoreboard", "Scoreboard panel, records text and toggle button.", UIPanelBuilder.BuildClimbingScoreboard);
        DrawRow("Fishing motion popup", "Canvas and RawImage used by the motion clip popup.", UIPanelBuilder.BuildFishingMotionPopup);
        DrawRow("Interaction prompts", "Trigger/get-up prompt canvases and labels.", UIPanelBuilder.BuildInteractionPrompts);

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("Existing Menu Panels", EditorStyles.boldLabel);
        DrawRow("Inventory UI", "Rebuilds the inventory hierarchy for the open Fishing scene (overwrites custom styling).", UIPanelBuilder.RebuildInventory);
        DrawRow("Parent inventory under pause menu", "Moves the Inventory hierarchy under the PauseMenu object without changing layout.", InventoryUIBuilder.ParentInventoryUnderPauseMenu);
        DrawRow("Inventory cell background", "Assigns Slot_Box as the background sprite for generated inventory cells.", InventoryUIBuilder.AssignSlotBoxSprite);
        DrawRow("Inventory 3D fish preview", "Adds a spinning 3D model view to the inventory detail pane.", InventoryUIBuilder.AddDetailModelPreview);
        DrawRow("Scoreboard button", "Adds a Scoreboard button below Inventory in the pause menu prefab.", PauseMenuUIBuilder.AddScoreboardButton);
        DrawRow("Pause menu prefab", "Rebuilds Assets/Prefabs/PauseMenu.prefab (overwrites prefab styling).", UIPanelBuilder.RebuildPauseMenu);

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("Build All Missing Panels In Open Scene", GUILayout.Height(34f)))
        {
            UIPanelBuilder.BuildAll();
        }
    }

    private static void DrawRow(string title, string description, Action action)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
        if (GUILayout.Button("Build")) action();
        EditorGUILayout.EndVertical();
    }
}
#endif
