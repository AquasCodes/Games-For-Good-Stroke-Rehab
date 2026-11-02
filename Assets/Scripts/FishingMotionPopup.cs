using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays a fullscreen animation clip when fishing inputs happen: cast charge
/// (CastChargeStarted), each reel press (ReelPerformed), and the bite
/// (BiteStarted). Assign the .mp4 clips in the Inspector; the popup UI
/// (fullscreen RawImage + VideoPlayer) is auto-built when empty. Each input's
/// clip is optional - leave a slot empty to skip that popup.
/// </summary>
public class FishingMotionPopup : MonoBehaviour
{
    [Header("Motion Clips (optional per input)")]
    [Tooltip("Played when the cast input goes down and the cast starts charging.")]
    [SerializeField] private VideoClip castMotion;
    [Tooltip("Played on every counted reel press while a fish is on the line.")]
    [SerializeField] private VideoClip reelMotion;
    [Tooltip("Played when a fish bites (fish on the line).")]
    [SerializeField] private VideoClip biteMotion;

    [Header("Popup (auto-built if empty)")]
    [Tooltip("Fullscreen popup canvas. Built at runtime when left empty.")]
    [SerializeField] private Canvas popupCanvas;
    [Tooltip("The image the video renders into. Built at runtime when left empty.")]
    [SerializeField] private RawImage popupImage;
    [Tooltip("Player for the motion clips. Built at runtime when left empty.")]
    [SerializeField] private VideoPlayer videoPlayer;

    private RenderTexture renderTexture;   // clip render target (one per shown clip)
    private VideoClip playingClip;         // clip currently queued/playing (prepare guard)
    private Coroutine prepareRoutine;      // running Prepare-then-Play coroutine, if any

    private void Start()
    {
        FishingMinigame minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame == null)
        {
            Debug.LogWarning("[FishingMotionPopup] No FishingMinigame in scene - motion popups disabled.");
            return;
        }

        minigame.CastChargeStarted += OnCastChargeStarted;
        minigame.ReelPerformed += OnReelPerformed;
        minigame.BiteStarted += OnBiteStarted;

        EnsureBuilt();
        Hide();
    }

    /// <summary>Builds the fullscreen popup UI + video player once (safe to call anytime).</summary>
    private void EnsureBuilt()
    {
        if (videoPlayer != null && popupCanvas != null && popupImage != null) return;

        if (popupCanvas == null)
        {
            GameObject canvasGo = new GameObject("FishingMotionPopupUI");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // above the minigame's status text
            canvasGo.AddComponent<CanvasScaler>();
            popupCanvas = canvas;
        }

        if (popupImage == null)
        {
            popupImage = popupCanvas.GetComponentInChildren<RawImage>(true);
        }
        if (popupImage == null)
        {
            GameObject imageGo = new GameObject("MotionImage");
            imageGo.transform.SetParent(popupCanvas.transform, false);
            popupImage = imageGo.AddComponent<RawImage>();
            RectTransform rt = popupImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        if (videoPlayer == null)
        {
            videoPlayer = popupCanvas.GetComponentInChildren<VideoPlayer>(true);
        }
        if (videoPlayer == null)
        {
            videoPlayer = popupImage.gameObject.AddComponent<VideoPlayer>();
            AudioSource audio = popupImage.gameObject.AddComponent<AudioSource>(); // mute-capable audio output
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.SetTargetAudioSource(0, audio);
            audio.playOnAwake = false;
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.renderMode = VideoRenderMode.APIOnly;
    }

    /// <summary>Cast input went down: play the cast motion (if assigned).</summary>
    private void OnCastChargeStarted() => Show(castMotion);

    /// <summary>A reel press counted: play the pull-up motion (if assigned).</summary>
    private void OnReelPerformed() => Show(reelMotion);

    /// <summary>A fish bit: play the hook motion (if assigned).</summary>
    private void OnBiteStarted() => Show(biteMotion);

    /// <summary>Stops any playback and hides the popup (used between sessions).</summary>
    private void Hide()
    {
        if (prepareRoutine != null)
        {
            StopCoroutine(prepareRoutine);
            prepareRoutine = null;
        }
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
        }
        if (popupCanvas != null)
        {
            popupCanvas.gameObject.SetActive(false);
        }
    }

    /// <summary>Plays a clip fullscreen; no-op when empty or already showing it. Restarting restarts it.</summary>
    public void Show(VideoClip clip)
    {
        if (clip == null) return;

        EnsureBuilt();
        playingClip = clip;
        popupCanvas.gameObject.SetActive(true);

        // Match the target texture to the clip's size (only created/changed when needed)
        if (renderTexture != null &&
            (renderTexture.width != clip.width || renderTexture.height != clip.height))
        {
            videoPlayer.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
        if (renderTexture == null)
        {
            renderTexture = new RenderTexture((int)clip.width, (int)clip.height, 0, RenderTextureFormat.ARGB32);
            videoPlayer.targetTexture = renderTexture;
            popupImage.texture = renderTexture;
        }

        videoPlayer.Stop();
        videoPlayer.clip = clip;

        if (prepareRoutine != null) StopCoroutine(prepareRoutine);
        prepareRoutine = StartCoroutine(PrepareAndPlay());
    }

    private IEnumerator PrepareAndPlay()
    {
        videoPlayer.Prepare();
        while (videoPlayer.isPrepared == false)
        {
            yield return null;
        }
        prepareRoutine = null;
        if (videoPlayer.clip == playingClip && playingClip != null)
        {
            videoPlayer.Play();
        }
    }
}