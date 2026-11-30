using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays a short video overlay on the currently active menu button (keyboard
/// selection or mouse hover). The clip is loaded from Resources by default. If the
/// clip has an alpha channel it renders as a transparent effect; otherwise it appears
/// as an opaque rectangle over the button.
/// </summary>
public class UIMenuHoverVideo : MonoBehaviour
{
    private VideoPlayer videoPlayer;
    private RawImage rawImage;
    private RenderTexture renderTexture;
    private RectTransform canvasRect;
    private VideoClip clip;
    private float sizeMultiplier = 1.2f;

    /// <summary>Creates the overlay under the given canvas and caches the clip.</summary>
    public void Initialize(Transform canvasRoot, VideoClip hoverClip, float overlapScale = 1.2f)
    {
        clip = hoverClip;
        sizeMultiplier = Mathf.Max(1f, overlapScale);
        canvasRect = canvasRoot as RectTransform;

        if (canvasRoot == null) return;

        GameObject go = new GameObject("MenuHoverVideo", typeof(RectTransform));
        go.transform.SetParent(canvasRoot, false);
        go.transform.SetAsLastSibling();

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) go.layer = uiLayer;

        rawImage = go.AddComponent<RawImage>();
        rawImage.raycastTarget = false;
        rawImage.color = Color.white;

        RectTransform rect = rawImage.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(100f, 100f);

        videoPlayer = go.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None; // hover effect is silent
        videoPlayer.skipOnDrop = true;
        videoPlayer.loopPointReached += _ => Hide();
        videoPlayer.errorReceived += (_, message) => Debug.LogWarning($"[UIMenuHoverVideo] Video error: {message}");

        go.SetActive(false);
    }

    public bool HasClip => clip != null;

    /// <summary>Plays the clip over the given button, restarting if it was already playing.</summary>
    public void PlayFor(RectTransform target)
    {
        if (clip == null || target == null || rawImage == null || videoPlayer == null)
        {
            Hide();
            return;
        }

        EnsureRenderTexture();
        PositionOver(target);

        rawImage.gameObject.SetActive(true);
        rawImage.enabled = true;

        videoPlayer.Stop();
        videoPlayer.clip = clip;
        videoPlayer.targetTexture = renderTexture;
        rawImage.texture = renderTexture;
        videoPlayer.Play();
    }

    public void Hide()
    {
        if (videoPlayer != null) videoPlayer.Stop();
        if (rawImage == null) return;

        rawImage.enabled = false;
        rawImage.gameObject.SetActive(false);
    }

    private void EnsureRenderTexture()
    {
        int w = Mathf.Max(1, (int)clip.width);
        int h = Mathf.Max(1, (int)clip.height);
        if (renderTexture != null && renderTexture.width == w && renderTexture.height == h) return;

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }

        renderTexture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        renderTexture.Create();
    }

    private void PositionOver(RectTransform target)
    {
        if (canvasRect == null) return;

        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, target);
        RectTransform rect = rawImage.rectTransform;
        rect.anchoredPosition = new Vector2(bounds.center.x, bounds.center.y);
        rect.sizeDelta = new Vector2(bounds.size.x, bounds.size.y) * sizeMultiplier;
    }
}
