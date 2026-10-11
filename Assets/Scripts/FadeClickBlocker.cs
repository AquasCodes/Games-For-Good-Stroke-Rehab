using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sits on the fade overlay image (created by FastTravelManager) and toggles
/// raycastTarget with the overlay's opacity, so the full-screen transparent
/// image blocks clicks only while a fade is visibly in progress.
/// </summary>
public class FadeClickBlocker : MonoBehaviour
{
    // The fade overlay image; assigned by FastTravelManager when built
    [HideInInspector] public Image image;

    /// <summary>Blocks clicks while the overlay is visible (alpha > ~1%), passes them through when clear.</summary>
    private void Update()
    {
        // Only intercept clicks while the fade overlay is visible
        image.raycastTarget = image.color.a > 0.01f;
    }
}