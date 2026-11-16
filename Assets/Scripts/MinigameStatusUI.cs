using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared status canvas/text used by the minigames. Owns the common
/// show/hide/fade behavior; each minigame keeps its serialized uiCanvas/uiText
/// Inspector overrides and passes them in.
/// </summary>
public class MinigameStatusUI
{
    private readonly string canvasName;
    private readonly string textName;
    private CanvasGroup fader;

    public MinigameStatusUI(GameObject canvasRoot, Text textLabel, string canvasName, string textName)
    {
        CanvasRoot = canvasRoot;
        TextLabel = textLabel;
        this.canvasName = canvasName;
        this.textName = textName;
        EnsureFader();
    }

    /// <summary>Root canvas object (can be assigned in the Inspector or built at runtime).</summary>
    public GameObject CanvasRoot { get; set; }

    /// <summary>Status text label (can be assigned in the Inspector or built at runtime).</summary>
    public Text TextLabel { get; set; }

    /// <summary>Ensures the status text has a CanvasGroup used for alpha fading.</summary>
    public void EnsureFader()
    {
        if (TextLabel == null) return;
        if (fader != null && fader.gameObject == TextLabel.gameObject) return;

        fader = TextLabel.GetComponent<CanvasGroup>();
        if (fader == null) fader = TextLabel.gameObject.AddComponent<CanvasGroup>();
    }

    /// <summary>Shows the status canvas with the message at full opacity (instant prompts).</summary>
    public void Show(string message)
    {
        if (CanvasRoot != null) CanvasRoot.SetActive(true);
        if (fader != null) fader.alpha = 1f;
        if (TextLabel != null) TextLabel.text = message;
    }

    /// <summary>Shows the message with a fade-in via FadeIn over the given duration.</summary>
    public void ShowFading(string message, float fadeDuration)
    {
        if (CanvasRoot != null) CanvasRoot.SetActive(true);
        if (TextLabel != null) TextLabel.text = message;
        if (fader == null) return;

        fader.alpha = 0f;
        FadeIn fadeIn = TextLabel.GetComponent<FadeIn>();
        if (fadeIn == null) fadeIn = TextLabel.gameObject.AddComponent<FadeIn>();
        fadeIn.Begin(fadeDuration);
    }

    /// <summary>Deactivates the status canvas between sessions.</summary>
    public void Hide()
    {
        if (CanvasRoot != null) CanvasRoot.SetActive(false);
    }

    /// <summary>
    /// Builds a fallback status canvas and text at runtime when none are assigned
    /// in the Inspector. Game-specific extras (e.g. a scoreboard) stay in the
    /// minigame after this call.
    /// </summary>
    public void BuildDefaultUI()
    {
        if (CanvasRoot == null)
        {
            GameObject canvasGo = new GameObject(canvasName);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            CanvasRoot = canvasGo;
        }

        if (TextLabel == null)
        {
            GameObject textGo = new GameObject(textName);
            textGo.transform.SetParent(CanvasRoot.transform, false);
            TextLabel = textGo.AddComponent<Text>();
            TextLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            TextLabel.fontSize = 32;
            TextLabel.alignment = TextAnchor.LowerCenter;
            TextLabel.color = Color.white;

            RectTransform rt = TextLabel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(800f, 120f);
            rt.anchoredPosition = new Vector2(0f, 60f);

            Outline outline = textGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
        }

        EnsureFader();
    }
}
