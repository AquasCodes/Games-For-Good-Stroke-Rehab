using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared runtime UI construction. Centralizes the Canvas/CanvasScaler/GraphicRaycaster
/// setup, the built-in font lookup, and the "Press [E]" prompt, so every runtime-built
/// screen and overlay scales and renders the same way.
/// </summary>
public static class UIFactory
{
    /// <summary>Reference resolution used by every runtime screen-space canvas.</summary>
    public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    private static Font defaultFont;

    /// <summary>Cached built-in font (loaded once instead of per widget).</summary>
    public static Font DefaultFont
    {
        get
        {
            if (defaultFont == null)
            {
                defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return defaultFont;
        }
    }

    /// <summary>
    /// Creates a screen-space overlay canvas with a consistent CanvasScaler and a
    /// GraphicRaycaster. Optionally survives scene loads (e.g. the fade overlay).
    /// </summary>
    public static Canvas CreateScreenCanvas(string name, int sortingOrder = 0, bool persistAcrossScenes = false)
    {
        GameObject canvasGo = new GameObject(name);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        if (persistAcrossScenes) Object.DontDestroyOnLoad(canvasGo);

        return canvas;
    }

    /// <summary>
    /// Creates the simple screen-space prompt used by the interaction triggers and the
    /// arrival walk: an overlay canvas with one centered, outlined label. Starts active.
    /// </summary>
    public static GameObject CreatePrompt(string rootName, string message, int fontSize,
        Vector2 screenAnchor, Vector2 size, int sortingOrder = 0)
    {
        Canvas canvas = CreateScreenCanvas(rootName, sortingOrder);

        GameObject textGo = new GameObject("PromptText");
        textGo.transform.SetParent(canvas.transform, false);

        Text text = textGo.AddComponent<Text>();
        text.font = DefaultFont;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = message;
        text.color = Color.white;
        text.raycastTarget = false;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = text.rectTransform;
        rt.anchorMin = screenAnchor;
        rt.anchorMax = screenAnchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        return canvas.gameObject;
    }

    /// <summary>Creates a UI Text under <paramref name="parent"/> with the shared font and optional outline.</summary>
    public static Text CreateText(string name, Transform parent, int fontSize, TextAnchor alignment,
        string message = null, bool outline = true)
    {
        GameObject textGo = new GameObject(name, typeof(RectTransform));
        textGo.transform.SetParent(parent, false);

        Text text = textGo.AddComponent<Text>();
        text.font = DefaultFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        if (message != null) text.text = message;

        if (outline)
        {
            Outline outlineEffect = textGo.AddComponent<Outline>();
            outlineEffect.effectColor = Color.black;
        }

        return text;
    }
}
