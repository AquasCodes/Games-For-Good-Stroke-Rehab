#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds Assets/Resources/CompanionProfileHud.prefab as editable Unity UI.</summary>
public static class CompanionProfileHudBuilder
{
    const string PrefabPath = "Assets/Resources/CompanionProfileHud.prefab";

    [MenuItem("Tools/Companion/Build Profile HUD")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory("Assets/Resources");
        var circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        var root = new GameObject("CompanionProfileHud", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        var holder = new GameObject("Profile", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(root.transform, false);
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1, 1);
        holder.anchoredPosition = new Vector2(-40, -40);
        holder.sizeDelta = new Vector2(180, 210);

        var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ring.transform.SetParent(holder, false);
        var ringRect = (RectTransform)ring.transform;
        ringRect.anchorMin = ringRect.anchorMax = ringRect.pivot = new Vector2(.5f, 1);
        ringRect.anchoredPosition = Vector2.zero;
        ringRect.sizeDelta = new Vector2(160, 160);
        var ringImage = ring.GetComponent<Image>();
        ringImage.sprite = circle;
        ringImage.color = new Color(.94f, .90f, .83f, 1);
        ringImage.raycastTarget = false;

        var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(Button));
        portrait.transform.SetParent(ring.transform, false);
        var portraitRect = (RectTransform)portrait.transform;
        portraitRect.anchorMin = Vector2.zero; portraitRect.anchorMax = Vector2.one;
        portraitRect.offsetMin = new Vector2(8, 8); portraitRect.offsetMax = new Vector2(-8, -8);
        var mask = portrait.GetComponent<Image>();
        mask.sprite = circle;
        portrait.GetComponent<Mask>().showMaskGraphic = false;

        var art = new GameObject("PortraitArt", typeof(RectTransform), typeof(RawImage));
        art.transform.SetParent(portrait.transform, false);
        var artRect = (RectTransform)art.transform;
        artRect.anchorMin = Vector2.zero; artRect.anchorMax = Vector2.one; artRect.offsetMin = artRect.offsetMax = Vector2.zero;
        var rawImage = art.GetComponent<RawImage>();
        rawImage.raycastTarget = false;
        var button = portrait.GetComponent<Button>();
        button.targetGraphic = mask;

        var label = new GameObject("ActionLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(holder, false);
        var labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = new Vector2(0, 0); labelRect.anchorMax = new Vector2(1, 0); labelRect.pivot = new Vector2(.5f, 0);
        labelRect.anchoredPosition = Vector2.zero;
        labelRect.sizeDelta = new Vector2(0, 40);
        var text = label.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 26;
        text.color = Color.white;
        text.outlineWidth = .25f;
        text.outlineColor = new Color32(40, 30, 20, 255);
        text.raycastTarget = false;
        text.text = "Show companion";

        AddPencil(ring.transform, circle);

        var hud = root.AddComponent<CompanionProfileHud>();
        var serialized = new SerializedObject(hud);
        serialized.FindProperty("portraitButton").objectReferenceValue = button;
        serialized.FindProperty("portraitImage").objectReferenceValue = rawImage;
        serialized.FindProperty("actionLabel").objectReferenceValue = text;
        serialized.FindProperty("companionPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AICompanion/Companion.prefab");
        var portraits = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI/CompanionCustomization/PFPs" })
            .Select(guid => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid))).Where(t => t != null).ToArray();
        var list = serialized.FindProperty("portraits");
        list.arraySize = portraits.Length;
        for (int i = 0; i < portraits.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = portraits[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Built " + PrefabPath);
    }

    [MenuItem("Tools/Companion/Add Pencil To Profile HUD")]
    public static void AddPencilToExistingPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var ring = root.transform.Find("Profile/Ring");
            if (ring == null) { Debug.LogError("Profile/Ring not found in " + PrefabPath); return; }
            if (ring.Find("Pencil") == null)
                AddPencil(ring, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // A small badge on the portrait's lower-right edge; the P key opens customization.
    static void AddPencil(Transform ring, Sprite circle)
    {
        var badge = new GameObject("Pencil", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(ring, false);
        var rect = (RectTransform)badge.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.86f, .14f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(58, 58);
        var back = badge.GetComponent<Image>();
        back.sprite = circle;
        back.color = new Color(.94f, .90f, .83f, 1);
        back.raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        icon.transform.SetParent(badge.transform, false);
        var iconRect = (RectTransform)icon.transform;
        iconRect.anchorMin = Vector2.zero; iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(10, 10); iconRect.offsetMax = new Vector2(-10, -10);
        var raw = icon.GetComponent<RawImage>();
        raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/CompanionCustomization/assets/icon_customize.png");
        raw.raycastTarget = false;
    }
}
#endif
