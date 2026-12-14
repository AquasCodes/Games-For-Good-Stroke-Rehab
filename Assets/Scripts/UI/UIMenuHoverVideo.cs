using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays a short video overlay on the currently active menu button (keyboard
/// selection or mouse hover). The clip is loaded from Resources by default. The video
/// is parented just behind the button's label so the text draws on top, stays visible
/// on its last frame after ending, and restarts when the button is re-selected.
/// </summary>
public class UIMenuHoverVideo : MonoBehaviour
{
    private VideoPlayer videoPlayer;
    private RawImage rawImage;
    private RenderTexture renderTexture;
    private VideoClip clip;
    private float heightMultiplier = 1.25f;
    private float widthMultiplier = 1f;

    /// <summary>Creates the overlay under the given canvas and caches the clip.</summary>
    public void Initialize(Transform canvasRoot, VideoClip hoverClip, float heightScale = 1.25f,
        float keyThreshold = 0.08f, float keySoftness = 0.08f, float widthScale = 1f)
    {
        clip = hoverClip;
        heightMultiplier = Mathf.Max(0.1f, heightScale);
        widthMultiplier = Mathf.Max(0.1f, widthScale);

        if (canvasRoot == null) return;

        GameObject go = new GameObject("MenuHoverVideo", typeof(RectTransform));
        go.transform.SetParent(canvasRoot, false);

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) go.layer = uiLayer;

        // Ignore any layout group on whichever button we get parented under.
        LayoutElement layout = go.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;

        rawImage = go.AddComponent<RawImage>();
        rawImage.raycastTarget = false;
        rawImage.color = Color.white;

        // Key the video's black background out so it composites over the button even
        // when the imported clip has no usable alpha channel.
        Shader keyShader = Resources.Load<Shader>("UIChromaKey");
        if (keyShader != null)
        {
            Material keyMaterial = new Material(keyShader);
            keyMaterial.SetColor("_KeyColor", Color.black);
            keyMaterial.SetFloat("_KeyThreshold", Mathf.Clamp01(keyThreshold));
            keyMaterial.SetFloat("_KeySoftness", Mathf.Max(0.001f, keySoftness));
            rawImage.material = keyMaterial;
        }
        else
        {
            Debug.LogWarning("[UIMenuHoverVideo] UIChromaKey shader not found in Resources; black background will show.");
        }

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
        videoPlayer.errorReceived += (_, message) => Debug.LogWarning($"[UIMenuHoverVideo] Video error: {message}");
        // No hide-on-end: the last frame stays visible while the button remains active.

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

        AttachTo(target);
        EnsureRenderTexture();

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

    /// <summary>
    /// Parents the video under the button and sizes it to the button's rect with the
    /// configured width and height scales. Inserted as the first child so the button's label
    /// (its sibling) renders in front of the video.
    /// </summary>
    private void AttachTo(RectTransform target)
    {
        Transform t = rawImage.transform;
        if (t.parent != target) t.SetParent(target, false);
        t.SetSiblingIndex(0);

        RectTransform rect = rawImage.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.sizeDelta = new Vector2(target.rect.width * widthMultiplier, target.rect.height * heightMultiplier);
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
}
