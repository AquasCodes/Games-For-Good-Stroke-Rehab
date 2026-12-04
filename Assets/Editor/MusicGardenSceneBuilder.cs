#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the hub music-garden hierarchy in the open scene: seven spawn slots on
/// the FlowerBed, an inactive bloom template, a proximity trigger, and the bottom
/// three-row palette panel. The hierarchy is authored into the scene (not built
/// at runtime). Run Tools > Highland Coasts > Build Music Garden (HubScene),
/// then save the scene.
/// </summary>
public static class MusicGardenSceneBuilder
{
    private const string RootName = "MusicGarden";
    private const int PodCount = 7;
    private const int RowCount = 3;
    private const int IconsPerRow = 4;

    [MenuItem("Tools/Highland Coasts/Build Music Garden (HubScene)")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MusicGardenSceneBuilder] Exit Play mode first.");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "HubScene")
        {
            Debug.LogWarning("[MusicGardenSceneBuilder] Open HubScene first. This minigame is hub-only.");
            return;
        }

        GameObject flowerBed = FindFlowerBed();
        if (flowerBed == null)
        {
            Debug.LogError("[MusicGardenSceneBuilder] Could not find a flower bed (a GameObject named 'FlowerBed') in HubScene.");
            return;
        }

        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            bool rebuild = EditorUtility.DisplayDialog("Rebuild Music Garden",
                "This replaces the existing Music Garden and resets its parts, clips, bloom models and " +
                "per-flower settings.\n\nUse Tools > Highland Coasts > Refresh Music Garden (HubScene) " +
                "to re-wire the camera/UI and keep your sounds.",
                "Rebuild anyway", "Cancel");

            if (!rebuild) return;

            Undo.DestroyObjectImmediate(existing);
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Music Garden");

        MusicGardenMinigame manager = root.AddComponent<MusicGardenMinigame>();

        Bounds bedBounds = GetBedBounds(flowerBed);
        Vector3 center = bedBounds.center;
        float top = bedBounds.max.y;

        GameObject slotsRoot = new GameObject("SpawnSlots");
        slotsRoot.transform.SetParent(root.transform, false);
        Transform[] spawnSlots = BuildSpawnSlots(slotsRoot.transform, center, top, bedBounds.size.x);

        GameObject bloomTemplate = CreateBloomTemplate(root.transform);

        GameObject uiRoot = BuildUI(root.transform, manager, out GameObject panel, out Text instruction,
            out Text loopLabel, out Image loopFill, out MusicGardenPaletteIcon[] icons, out GameObject prompt);

        Transform doneTransform = panel.transform.Find("DoneButton");
        if (doneTransform != null) manager.ConfigureDoneButton(doneTransform.GetComponent<Button>());

        GameObject triggerGo = new GameObject("MusicGardenTrigger");
        triggerGo.transform.SetParent(root.transform, false);
        triggerGo.transform.position = center;

        BoxCollider zone = triggerGo.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(0f, 1.5f, 0f);
        zone.size = new Vector3(bedBounds.size.x + 3f, 4f, bedBounds.size.z + 3f);

        MusicGardenTrigger trigger = triggerGo.AddComponent<MusicGardenTrigger>();
        trigger.Configure(manager, prompt);

        MusicGardenPart[] parts = MusicGardenMinigame.CreateDefaultParts();
        manager.ConfigureParts(parts);
        manager.ConfigureReferences(panel, instruction, loopLabel, loopFill, icons, bloomTemplate, spawnSlots,
            flowerBed.transform);

        // Author the sliding carousel into the scene itself (not just at runtime).
        manager.BuildCarouselInScene();

        SceneMusic hubMusic = Object.FindAnyObjectByType<SceneMusic>(FindObjectsInactive.Include);
        if (hubMusic != null) manager.ConfigureHubMusic(hubMusic);

        EditorUtility.SetDirty(manager);

        panel.SetActive(false);
        prompt.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;

        Debug.Log("[MusicGardenSceneBuilder] Built '" + RootName +
                  "': " + PodCount + " spawn slots, bloom template, proximity trigger, and a " + RowCount +
                  "-row palette. Save the scene (Ctrl+S). Audio is intentionally unwired; " +
                  "the loop uses a placeholder clock until stems are assigned.");
    }

    /// <summary>
    /// Non-destructive repair for an existing garden: re-wires the camera focus to the
    /// current flower-bed model and re-authors the carousel/Done UI into the scene,
    /// without touching the palette parts, clips or bloom models already set up.
    /// </summary>
    [MenuItem("Tools/Highland Coasts/Refresh Music Garden (HubScene)")]
    public static void Refresh()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[MusicGardenSceneBuilder] Exit Play mode first.");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "HubScene")
        {
            Debug.LogWarning("[MusicGardenSceneBuilder] Open HubScene first.");
            return;
        }

        GameObject root = GameObject.Find(RootName);
        MusicGardenMinigame manager = root != null ? root.GetComponent<MusicGardenMinigame>() : null;
        if (manager == null)
        {
            Debug.LogError("[MusicGardenSceneBuilder] No MusicGarden found. Run Build Music Garden first.");
            return;
        }

        GameObject flowerBed = FindFlowerBed();
        if (flowerBed != null)
        {
            manager.ConfigureFocusTarget(flowerBed.transform);
        }
        else
        {
            Debug.LogWarning("[MusicGardenSceneBuilder] No flower bed found; the camera will aim at the spawn slots instead.");
        }

        manager.BuildCarouselInScene();

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;

        Debug.Log("[MusicGardenSceneBuilder] Refreshed '" + RootName +
                  "': camera focus re-wired and carousel/Done UI re-authored in the scene. Parts were kept.");
    }

    /// <summary>
    /// Finds the current flower-bed model. Accepts the exact "FlowerBed" name or any
    /// object whose name contains "flowerbed" (case-insensitive), including inactive.
    /// </summary>
    private static GameObject FindFlowerBed()
    {
        GameObject exact = GameObject.Find("FlowerBed");
        if (exact != null) return exact;

        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Transform candidate = all[i];
            if (candidate == null) continue;

            string name = candidate.name;
            if (name.IndexOf("flowerbed", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("flower bed", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return candidate.gameObject;
            }
        }

        return null;
    }

    private static Bounds GetBedBounds(GameObject flowerBed)
    {
        Renderer renderer = flowerBed.GetComponent<Renderer>();
        if (renderer != null) return renderer.bounds;

        Renderer childRenderer = flowerBed.GetComponentInChildren<Renderer>();
        if (childRenderer != null) return childRenderer.bounds;

        return new Bounds(flowerBed.transform.position, flowerBed.transform.lossyScale);
    }

    private static Transform[] BuildSpawnSlots(Transform parent, Vector3 bedCenter, float bedTop, float bedWidth)
    {
        Transform[] slots = new Transform[PodCount];

        float usableWidth = Mathf.Max(1f, bedWidth - 1.5f);
        float spacing = Mathf.Min(0.95f, usableWidth / Mathf.Max(1, PodCount - 1));
        float mid = (PodCount - 1) * 0.5f;

        for (int i = 0; i < PodCount; i++)
        {
            float offset = i - mid;
            Vector3 position = new Vector3(
                bedCenter.x + offset * spacing,
                bedTop,
                bedCenter.z + 0.5f + Mathf.Abs(offset) * 0.25f);

            GameObject slot = new GameObject("SpawnSlot_" + (i + 1));
            slot.transform.SetParent(parent, false);
            slot.transform.position = position;
            slot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            slots[i] = slot.transform;
        }

        return slots;
    }

    private static GameObject CreateBloomTemplate(Transform parent)
    {
        GameObject template = new GameObject("BloomTemplate");
        template.transform.SetParent(parent, false);
        template.transform.localPosition = Vector3.zero;
        template.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        template.SetActive(false);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyCollider(body);
        body.name = "Stem";
        body.transform.SetParent(template.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        body.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);

        GameObject bloom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyCollider(bloom);
        bloom.name = "Bloom";
        bloom.transform.SetParent(template.transform, false);
        bloom.transform.localPosition = new Vector3(0f, 0.78f, 0f);
        bloom.transform.localScale = Vector3.one * 0.6f;

        GameObject labelGo = new GameObject("Label");
        labelGo.transform.SetParent(template.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        labelGo.transform.localRotation = Quaternion.identity;

        TextMesh label = labelGo.AddComponent<TextMesh>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 64;
        label.characterSize = 0.06f;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = Color.white;
        label.text = string.Empty;

        MeshRenderer labelRenderer = labelGo.GetComponent<MeshRenderer>();
        if (labelRenderer == null) labelRenderer = labelGo.AddComponent<MeshRenderer>();
        if (label.font != null) labelRenderer.sharedMaterial = label.font.material;

        MusicGardenPod pod = template.AddComponent<MusicGardenPod>();
        pod.Configure(bloom.GetComponent<Renderer>(), label);
        return template;
    }

    private static void DestroyCollider(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
    }

    private static GameObject BuildUI(Transform root, MusicGardenMinigame manager, out GameObject panel,
        out Text instruction, out Text loopLabel, out Image loopFill, out MusicGardenPaletteIcon[] icons,
        out GameObject prompt)
    {
        GameObject uiRoot = new GameObject("MusicGardenUI", typeof(RectTransform));
        uiRoot.transform.SetParent(root, false);

        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 115;

        CanvasScaler scaler = uiRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        uiRoot.AddComponent<GraphicRaycaster>();

        Sprite uiSprite = LoadBuiltinSprite("UI/Skin/UISprite.psd");
        Sprite knobSprite = LoadBuiltinSprite("UI/Skin/Knob.psd");

        panel = NewUI("GardenPanel", uiRoot.transform);
        Image panelBackground = panel.AddComponent<Image>();
        panelBackground.color = new Color(0.06f, 0.07f, 0.10f, 0.96f);
        ApplySprite(panelBackground, uiSprite);

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.sizeDelta = new Vector2(1200f, 440f);
        panelRect.anchoredPosition = new Vector2(0f, 20f);

        Text title = CreateText("Title", "MUSIC GARDEN", 30, panel.transform, TextAnchor.UpperLeft);
        title.fontStyle = FontStyle.Bold;
        PlaceText(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(420f, 48f), new Vector2(24f, -14f));

        instruction = CreateText("Instruction", "Pick a sound from the tray, then click a flower.",
            20, panel.transform, TextAnchor.MiddleCenter);
        PlaceText(instruction.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(700f, 40f), new Vector2(0f, -66f));

        GameObject loopBar = NewUI("LoopBar", panel.transform);
        Image loopBackground = loopBar.AddComponent<Image>();
        loopBackground.color = new Color(0f, 0f, 0f, 0.45f);
        ApplySprite(loopBackground, uiSprite);
        PlaceRect(loopBar.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(300f, 18f), new Vector2(-24f, -64f));

        GameObject fillGo = NewUI("Fill", loopBar.transform);
        loopFill = fillGo.AddComponent<Image>();
        loopFill.color = new Color(0.45f, 0.85f, 0.55f, 1f);
        loopFill.type = Image.Type.Filled;
        loopFill.fillMethod = Image.FillMethod.Horizontal;
        loopFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        loopFill.fillAmount = 0f;
        if (uiSprite != null) loopFill.sprite = uiSprite;
        Stretch(loopFill.rectTransform);

        loopLabel = CreateText("LoopLabel", "LOOP 1", 18, panel.transform, TextAnchor.MiddleRight);
        PlaceText(loopLabel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(300f, 24f), new Vector2(-24f, -86f));

        Button done = CreateButton("DoneButton", "DONE", panel.transform);
        PlaceRect(done.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(120f, 44f), new Vector2(-24f, -14f));
        UnityEventTools.AddPersistentListener(done.onClick, manager.StopGarden);

        GameObject rows = NewUI("Rows", panel.transform);
        RectTransform rowsRect = rows.GetComponent<RectTransform>();
        rowsRect.anchorMin = Vector2.zero;
        rowsRect.anchorMax = Vector2.one;
        rowsRect.offsetMin = new Vector2(24f, 20f);
        rowsRect.offsetMax = new Vector2(-24f, -116f);

        VerticalLayoutGroup rowsLayout = rows.AddComponent<VerticalLayoutGroup>();
        rowsLayout.spacing = 16f;
        rowsLayout.childAlignment = TextAnchor.MiddleCenter;
        rowsLayout.childControlWidth = true;
        rowsLayout.childControlHeight = true;
        rowsLayout.childForceExpandWidth = true;
        rowsLayout.childForceExpandHeight = true;

        MusicGardenPart[] parts = MusicGardenMinigame.CreateDefaultParts();
        icons = new MusicGardenPaletteIcon[parts.Length];

        for (int row = 0; row < RowCount; row++)
        {
            GameObject rowGo = NewUI("Row" + (row + 1), rows.transform);
            HorizontalLayoutGroup rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 30f;
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            for (int column = 0; column < IconsPerRow; column++)
            {
                int index = row * IconsPerRow + column;
                if (index >= parts.Length) break;

                icons[index] = CreatePaletteIcon(rowGo.transform, index, parts[index], knobSprite, manager);
            }
        }

        prompt = NewUI("PromptPanel", uiRoot.transform);
        Image promptBackground = prompt.AddComponent<Image>();
        promptBackground.color = new Color(0.05f, 0.06f, 0.08f, 0.90f);
        ApplySprite(promptBackground, uiSprite);
        PlaceRect(prompt.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(760f, 60f), new Vector2(0f, 120f));

        Text promptText = CreateText("PromptText", "Press [E] to play the music garden",
            24, prompt.transform, TextAnchor.MiddleCenter);
        promptText.fontStyle = FontStyle.Bold;
        Stretch(promptText.rectTransform);

        return uiRoot;
    }

    private static MusicGardenPaletteIcon CreatePaletteIcon(Transform parent, int index, MusicGardenPart part,
        Sprite knobSprite, MusicGardenMinigame manager)
    {
        GameObject iconGo = NewUI("PartIcon_" + (index + 1), parent);

        Image background = iconGo.AddComponent<Image>();
        background.sprite = knobSprite;
        background.color = part.color;
        background.raycastTarget = true;

        Button button = iconGo.AddComponent<Button>();
        button.targetGraphic = background;

        LayoutElement layout = iconGo.AddComponent<LayoutElement>();
        layout.minWidth = 64f;
        layout.minHeight = 64f;
        layout.preferredWidth = 90f;
        layout.preferredHeight = 90f;

        GameObject mark = NewUI("AssignedMark", iconGo.transform);
        Image markImage = mark.AddComponent<Image>();
        markImage.sprite = knobSprite;
        markImage.color = Color.white;
        markImage.raycastTarget = false;
        PlaceRect(mark.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(16f, 16f), new Vector2(0f, 2f));
        mark.SetActive(false);

        Text label = CreateText("Label", part.shortName, 28, iconGo.transform, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        Stretch(label.rectTransform);

        MusicGardenPaletteIcon icon = iconGo.AddComponent<MusicGardenPaletteIcon>();
        icon.Configure(index, manager, background, label, mark);
        UnityEventTools.AddPersistentListener(button.onClick, icon.OnClick);

        return icon;
    }

    private static Sprite LoadBuiltinSprite(string path)
    {
        Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(path);
        if (sprite == null) sprite = Resources.GetBuiltinResource<Sprite>(path);
        return sprite;
    }

    private static void ApplySprite(Image image, Sprite sprite)
    {
        if (sprite == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) go.layer = uiLayer;

        return go;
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

    private static Button CreateButton(string name, string label, Transform parent)
    {
        GameObject go = NewUI(name, parent);
        Image image = go.AddComponent<Image>();
        image.color = new Color(0.25f, 0.25f, 0.30f, 1f);

        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;

        Text text = CreateText("Text", label, 22, go.transform, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        Stretch(text.rectTransform);
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void PlaceText(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 size, Vector2 position)
    {
        PlaceRect(rect, anchorMin, anchorMax, pivot, size, position);
    }

    private static void PlaceRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 size, Vector2 position)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
#endif
