using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One button in the bottom music-garden palette. Clicking it toggles that tone:
/// it spawns (or removes) the matching flower in the bed. While toggled on the
/// icon is greyed out.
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

    public int PartIndex => partIndex;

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

    /// <summary>Button click: toggle this tone on or off.</summary>
    public void OnClick()
    {
        if (manager != null) manager.TogglePart(partIndex);
    }

    /// <summary>Updates the greyed-out visual for this icon.</summary>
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

        transform.localScale = baseScale;

        if (assignedMark != null)
        {
            assignedMark.SetActive(toggled);
        }
    }
}
