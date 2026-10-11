using UnityEngine;
using UnityEngine.UI;

public class FadeClickBlocker : MonoBehaviour
{
    [HideInInspector] public Image image;

    private void Update()
    {
        // Only intercept clicks while the fade overlay is visible
        image.raycastTarget = image.color.a > 0.01f;
    }
}