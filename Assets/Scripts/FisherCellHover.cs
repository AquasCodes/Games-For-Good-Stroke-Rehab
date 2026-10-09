using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hover behavior for an inventory grid cell: thickens the outline on hover
/// and invokes a callback (used to preview the fish in the detail pane).
/// </summary>
public class FisherCellHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Outline outline;
    public float normalThickness = 1f;
    public float hoverThickness = 4f;
    public System.Action onHovered;
    public System.Action onExited;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (outline != null)
        {
            outline.effectDistance = new Vector2(hoverThickness, hoverThickness);
        }
        onHovered?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (outline != null)
        {
            outline.effectDistance = new Vector2(normalThickness, normalThickness);
        }
        onExited?.Invoke();
    }
}