using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One tile in the bottom music-garden carousel. The tile currently in the center
/// is the selected one and can be toggled; its neighbours are shown smaller and
/// faded so the palette reads as a single sliding line rather than a grid.
/// </summary>
public class MusicGardenPaletteIcon : MonoBehaviour
{
    [SerializeField] private int partIndex;
    [SerializeField] private MusicGardenMinigame manager;
    [SerializeField] private Image background;
    [SerializeField] private Text label;
    [SerializeField] private GameObject assignedMark;

    private Vector3 baseScale;
    private bool baseScaleCaptured;
    private float scaleMultiplier = 1f;
    private float alpha = 1f;
    private bool centered;
    private CanvasGroup canvasGroup;
    private Outline focusOutline;

    public int PartIndex => partIndex;
    public bool IsFocused => centered;

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void Configure(int index, MusicGardenMinigame owner, Image iconBackground, Text iconLabel,
        GameObject assignmentMark)
    {
        partIndex = index;
        manager = owner;
        background = iconBackground;
        label = iconLabel;
        assignedMark = assignmentMark;
    }

    private void Awake()
    {
        CaptureBaseScale();
    }

    private void CaptureBaseScale()
    {
        if (baseScaleCaptured) return;
        baseScale = transform.localScale;
        baseScaleCaptured = true;
    }

    /// <summary>Button click: select this tile, or toggle it if it is already centered.</summary>
    public void OnClick()
    {
        if (manager != null) manager.OnPaletteClicked(partIndex);
    }

    /// <summary>
    /// Applies the carousel look for this tile: scale, opacity and centre highlight.
    /// Called every frame by the carousel while it slides.
    /// </summary>
    public void SetPresentation(float scale, float opacity, bool isCentered)
    {
        CaptureBaseScale();
        scaleMultiplier = scale;
        alpha = opacity;
        centered = isCentered;
        ApplyPresentation();
    }

    /// <summary>Updates the greyed-out visual for this icon (keeps the current carousel look).</summary>
    public void RefreshVisual(bool toggled)
    {
        CaptureBaseScale();

        if (background != null && manager != null)
        {
            Color color = manager.GetPartColor(partIndex);

            // Grey the icon out while the tone is toggled on.
            if (toggled)
            {
                float luminance = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
                Color gray = new Color(luminance, luminance, luminance, 1f);
                color = Color.Lerp(gray, new Color(0.32f, 0.32f, 0.35f), 0.45f);
            }

            background.color = color;
        }

        if (label != null && manager != null)
        {
            label.text = manager.GetPartShortName(partIndex);
        }

        ApplyPresentation();

        if (assignedMark != null)
        {
            assignedMark.SetActive(toggled);
        }
    }

    private void ApplyPresentation()
    {
        transform.localScale = baseScale * scaleMultiplier;

        EnsureCanvasGroup();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
            // Only tiles that are actually visible may receive clicks.
            canvasGroup.blocksRaycasts = alpha > 0.5f;
        }

        EnsureOutline();
        if (focusOutline != null) focusOutline.enabled = centered;
    }

    private void EnsureCanvasGroup()
    {
        if (canvasGroup != null) return;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void EnsureOutline()
    {
        if (focusOutline != null || background == null) return;

        focusOutline = background.GetComponent<Outline>();
        if (focusOutline == null) focusOutline = background.gameObject.AddComponent<Outline>();
        focusOutline.effectColor = Color.white;
        focusOutline.effectDistance = new Vector2(3f, -3f);
        focusOutline.useGraphicAlpha = false;
    }
}
