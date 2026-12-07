using TMPro;
using UnityEngine;

public sealed class LoadingScreen : MonoBehaviour
{
    [SerializeField] RectTransform progressBar;
    [SerializeField] TMP_Text percentage;

    public void SetProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        progressBar.anchorMax = new Vector2(progress, 1);
        int percent = Mathf.FloorToInt(progress * 100f);
        percentage.SetText("{0}%", percent);
    }
}
