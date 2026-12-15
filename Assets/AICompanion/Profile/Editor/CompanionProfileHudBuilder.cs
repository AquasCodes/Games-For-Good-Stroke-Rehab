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
    const string OutlineRingPath = "Assets/AICompanion/Profile/ActiveOutlineRing.png";
    const string BadgeCirclePath = "Assets/AICompanion/Profile/ProfileBadgeCircle.png";
    const float PencilSize = 46f;        // the badge's width and height (was 58)
    const float PencilIconInset = 8f;    // gap between the badge's edge and the pencil icon (was 10)

    [MenuItem("Tools/Companion/Build Profile HUD")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory("Assets/Resources");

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
        // The Ring only holds the parts; the portrait art draws its own gold frame. (Its circle used to show as a
        // blurry halo.)
        ring.GetComponent<Image>().enabled = false;

        var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image), typeof(Button));
        var outline = AddActiveOutline(ring.transform);

        portrait.transform.SetParent(ring.transform, false);
        var portraitRect = (RectTransform)portrait.transform;
        portraitRect.anchorMin = Vector2.zero; portraitRect.anchorMax = Vector2.one;
        portraitRect.offsetMin = new Vector2(8, 8); portraitRect.offsetMax = new Vector2(-8, -8);
        // The art is already round and see-through outside its frame, so it needs no mask (a mask cut the frame's
        // edge jagged). This clear image only catches clicks.
        var clickArea = portrait.GetComponent<Image>();
        clickArea.color = Color.clear;

        var art = new GameObject("PortraitArt", typeof(RectTransform), typeof(RawImage));
        art.transform.SetParent(portrait.transform, false);
        var artRect = (RectTransform)art.transform;
        artRect.anchorMin = Vector2.zero; artRect.anchorMax = Vector2.one; artRect.offsetMin = artRect.offsetMax = Vector2.zero;
        var rawImage = art.GetComponent<RawImage>();
        rawImage.raycastTarget = false;
        var button = portrait.GetComponent<Button>();
        button.targetGraphic = clickArea;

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

        AddPencil(ring.transform);

        var hud = root.AddComponent<CompanionProfileHud>();
        var serialized = new SerializedObject(hud);
        serialized.FindProperty("portraitButton").objectReferenceValue = button;
        serialized.FindProperty("portraitImage").objectReferenceValue = rawImage;
        serialized.FindProperty("actionLabel").objectReferenceValue = text;
        serialized.FindProperty("activeOutline").objectReferenceValue = outline;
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
                AddPencil(ring);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    [MenuItem("Tools/Companion/Add Active Outline To Profile HUD")]
    public static void AddActiveOutlineToExistingPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var ring = root.transform.Find("Profile/Ring");
            if (ring == null) { Debug.LogError("Profile/Ring not found in " + PrefabPath); return; }
            // Replace any older outline (it used to sit beside the ring) so it picks up the current image, size and colour.
            foreach (var path in new[] { "Profile/ActiveOutline", "Profile/Ring/ActiveOutline" })
            {
                var old = root.transform.Find(path);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var outline = AddActiveOutline(ring).transform;
            var serialized = new SerializedObject(root.GetComponent<CompanionProfileHud>());
            serialized.FindProperty("activeOutline").objectReferenceValue = outline.gameObject;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // A sharp green ring around the portrait frame (a 512 px image, so it stays crisp when scaled up). It sits inside
    // the HUD's Ring, behind the portrait art and the pencil, and its inner
    // edge meets the frame drawn in the portrait art. Hidden until the companion is out in 3D; at runtime it takes the
    // green of the companion's active Talk button.
    static GameObject AddActiveOutline(Transform ring)
    {
        const float size = 156f;   // the ring image's line is 11 of these units wide, so its inner edge is at 134
        var outline = new GameObject("ActiveOutline", typeof(RectTransform), typeof(Image));
        outline.transform.SetParent(ring, false);
        outline.transform.SetAsFirstSibling();
        var rect = (RectTransform)outline.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        var image = outline.GetComponent<Image>();
        image.sprite = LoadSprite(OutlineRingPath);
        image.color = new Color(.32f, .88f, .672f, 1);   // the Talk button's green (#52E0AB)
        image.raycastTarget = false;
        outline.SetActive(false);
        return outline;
    }

    [MenuItem("Tools/Companion/Sharpen Profile HUD Border")]
    public static void SharpenExistingPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var ring = root.transform.Find("Profile/Ring");
            var portrait = root.transform.Find("Profile/Ring/Portrait");
            var pencil = root.transform.Find("Profile/Ring/Pencil");
            if (ring == null || portrait == null) { Debug.LogError("Profile/Ring/Portrait not found in " + PrefabPath); return; }
            if (ring.TryGetComponent(out Image ringImage)) ringImage.enabled = false;
            if (portrait.TryGetComponent(out Mask mask)) Object.DestroyImmediate(mask);
            if (portrait.TryGetComponent(out Image clickArea)) { clickArea.sprite = null; clickArea.color = Color.clear; }
            if (pencil != null && pencil.TryGetComponent(out Image badge)) badge.sprite = LoadSprite(BadgeCirclePath);
            if (pencil != null)
            {
                ((RectTransform)pencil).sizeDelta = new Vector2(PencilSize, PencilSize);
                var icon = pencil.Find("Icon") as RectTransform;
                if (icon != null) { icon.offsetMin = new Vector2(PencilIconInset, PencilIconInset); icon.offsetMax = new Vector2(-PencilIconInset, -PencilIconInset); }
            }
            var hud = root.GetComponent<CompanionProfileHud>();
            if (hud != null)
            {
                var serialized = new SerializedObject(hud);
                serialized.FindProperty("showActiveOutline").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // Imports one of the HUD's own images as a sprite, with mipmaps so it stays smooth when drawn small.
    static Sprite LoadSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;   // stays smooth when drawn smaller than 512 px
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogError("HUD image missing: " + path);
        return sprite;
    }

    // A small badge on the portrait's lower-right edge; the P key opens customization.
    static void AddPencil(Transform ring)
    {
        var badge = new GameObject("Pencil", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(ring, false);
        var rect = (RectTransform)badge.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.86f, .14f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(PencilSize, PencilSize);
        var back = badge.GetComponent<Image>();
        back.sprite = LoadSprite(BadgeCirclePath);
        back.color = new Color(.94f, .90f, .83f, 1);
        back.raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        icon.transform.SetParent(badge.transform, false);
        var iconRect = (RectTransform)icon.transform;
        iconRect.anchorMin = Vector2.zero; iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(PencilIconInset, PencilIconInset); iconRect.offsetMax = new Vector2(-PencilIconInset, -PencilIconInset);
        var raw = icon.GetComponent<RawImage>();
        raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/CompanionCustomization/assets/icon_customize.png");
        raw.raycastTarget = false;
    }
}
#endif
