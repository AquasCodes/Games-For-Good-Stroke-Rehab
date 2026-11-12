using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays motion-clip popups while each fishing input is required, like the
/// charging meter: the cast clip loops while the cast is charging, the reel
/// clip loops while a fish is on the line (restarting per press), and the bite
/// clip plays once when a fish bites. Assign the .mp4 clips and (optionally)
/// an existing scene canvas + RawImage in the Inspector. Everything not
/// assigned is built at runtime. Each input's clip is optional - an empty slot
/// means no popup for that input.
/// </summary>
public class FishingMotionPopup : MonoBehaviour
{
    [Header("Motion Clips (optional per input)")]
    [Tooltip("Loops while the cast input is held (charging), until the cast is released.")]
    [SerializeField] private VideoClip castMotion;
    [Tooltip("Loops while a fish is on the line; restarts on every counted reel press, stops when the fish is landed/lost.")]
    [SerializeField] private VideoClip reelMotion;
    [Tooltip("Plays once when a fish bites (fish on the line).")]
    [SerializeField] private VideoClip biteMotion;

    [Header("Popup Display (assigned canvas wins; auto-built if empty)")]
    [Tooltip("Optional: an existing scene canvas (e.g. the coach bird bubble canvas) to show the motion on. Its own rendering rules apply (world/screen space as authored).")]
    [SerializeField] private Canvas popupCanvas;
    [Tooltip("The image the video renders into. Built as a child of the canvas at runtime when left empty.")]
    [SerializeField] private RawImage popupImage;
    [Tooltip("Player for the motion clips. Built at runtime when left empty.")]
    [SerializeField] private VideoPlayer videoPlayer;

    private RenderTexture renderTexture;   // clip render target (one per shown clip)
    private VideoClip playingClip;         // clip currently queued/playing (prepare guard)
    private Coroutine prepareRoutine;      // running Prepare-then-Play coroutine, if any
    [Header("Debug")]
    [Tooltip("Prints popup show/prepare/play/error steps to the Console.")]
    [SerializeField] private bool logPopups = false;

    private void Awake()
    {
        EnsureBuilt();
        if (videoPlayer != null)
        {
            videoPlayer.errorReceived += (source, message) => Debug.LogWarning($"[FishingMotionPopup] Video error: {message}");
            videoPlayer.prepareCompleted += (source) => Debug.Log("[FishingMotionPopup] Clip prepared");
            videoPlayer.started += (source) => Debug.Log("[FishingMotionPopup] Clip playing");
            // When the one-shot bite clip ends, the fight continues with the reel loop.
            videoPlayer.loopPointReached += (source) =>
            {
                if (playingClip == biteMotion && biteMotion != null)
                {
                    Show(reelMotion, loop: true);
                }
            };
        }
    }

    private void Start()
    {
        FishingMinigame minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame == null)
        {
            Debug.LogWarning("[FishingMotionPopup] No FishingMinigame in scene - motion popups disabled.");
            return;
        }

        minigame.Started += OnMinigameStarted;
        minigame.CastChargeStarted += OnCastChargeStarted;
        minigame.CastRequested += OnCastRequested;
        minigame.BiteStarted += OnBiteStarted;
        minigame.ReelPerformed += OnReelPerformed;
        minigame.FishCaught += OnFishCaught;
        minigame.FishEscaped += OnFishEscaped;
        minigame.Ended += Hide;

        EnsureBuilt();
        Hide();
    }

    private void OnDestroy()
    {
        FishingMinigame minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame == null) return;

        minigame.Started -= OnMinigameStarted;
        minigame.CastChargeStarted -= OnCastChargeStarted;
        minigame.CastRequested -= OnCastRequested;
        minigame.BiteStarted -= OnBiteStarted;
        minigame.ReelPerformed -= OnReelPerformed;
        minigame.FishCaught -= OnFishCaught;
        minigame.FishEscaped -= OnFishEscaped;
        minigame.Ended -= Hide;
    }

    /// <summary>Builds the popup display once (safe to call anytime when unset).</summary>
    private void EnsureBuilt()
    {
        if (popupImage != null && videoPlayer != null) return;

        // Existing display wins: own RawImage, any child RawImage, or one on
        // the assigned canvas. A display canvas is only created when none of
        // those exist (never nested inside another canvas).
        if (popupImage == null)
        {
            popupImage = GetComponentInChildren<RawImage>(true);
        }
        if (popupImage == null && popupCanvas != null)
        {
            popupImage = popupCanvas.GetComponentInChildren<RawImage>(true);
        }

        if (popupImage == null && popupCanvas == null)
        {
            GameObject canvasGo = new GameObject("FishingMotionPopupUI");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // above the minigame's status text
            popupCanvas = canvas;
        }

        if (popupImage == null)
        {
            GameObject imageGo = new GameObject("MotionImage");
            imageGo.transform.SetParent(popupCanvas.transform, false);
            popupImage = imageGo.AddComponent<RawImage>();
            RectTransform rt = popupImage.rectTransform;
            // Stretched to fill the canvas; resize/reposition in the editor afterwards
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        if (videoPlayer == null)
        {
            videoPlayer = popupImage.GetComponent<VideoPlayer>();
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
        videoPlayer.renderMode = VideoRenderMode.APIOnly; // frames go to targetTexture (raw API texture)
        videoPlayer.enabled = true;

        // Track the parent canvas so its state can be diagnosed when the
        // video plays but nothing appears on screen.
        if (popupCanvas == null)
        {
            popupCanvas = popupImage.GetComponentInParent<Canvas>(true);
        }

        if (logPopups)
        {
            if (popupCanvas == null)
            {
                Debug.LogWarning("[FishingMotionPopup] RawImage has NO parent canvas - it cannot render.");
            }
            else
            {
                Canvas rootCanvas = popupImage.canvas;
                Debug.Log($"[FishingMotionPopup] Display: canvas '{popupCanvas.name}' " +
                          $"mode={popupCanvas.renderMode} order={popupCanvas.sortingOrder} " +
                          $"canvasEnabled={popupCanvas.enabled} canvasActive={popupCanvas.gameObject.activeInHierarchy} " +
                          $"rootCanvas={(rootCanvas != null ? rootCanvas.name : "null")} " +
                          $"imageActive={popupImage.isActiveAndEnabled} " +
                          $"pos={popupImage.rectTransform.position} size={popupImage.rectTransform.rect.size}");
            }
        }

        // Never rely on deactivating the display GameObject (it would stop the
        // script + video player with it): the GameObject stays ACTIVE and the
        // RawImage's enabled flag does the show/hide.
        if (!popupImage.gameObject.activeSelf)
        {
            popupImage.gameObject.SetActive(true);
        }
        popupImage.enabled = false; // starts hidden; Show() toggles this
    }

    /// <summary>Session started: the cast prompt is showing - demo the cast motion
    /// before/independent of the actual charge hold.</summary>
    private void OnMinigameStarted() => Show(castMotion, loop: true);

    /// <summary>Cast input went down: loop the cast motion while charging (if assigned);
    /// no restart if the pre-prompt demo is already playing.</summary>
    private void OnCastChargeStarted()
    {
        if (playingClip == castMotion && videoPlayer != null && videoPlayer.isPlaying) return;
        Show(castMotion, loop: true);
    }

    /// <summary>Cast released: the charging window is over - hide the cast motion.</summary>
    private void OnCastRequested(float power) => HideCastMotion();

    /// <summary>A fish bit: play the hook motion once (if assigned).</summary>
    private void OnBiteStarted() => Show(biteMotion, loop: false);

    /// <summary>A reel press counted: keep the reel motion looping (no restart -
    /// it should run uninterrupted through the whole fight; if assigned).</summary>
    private void OnReelPerformed()
    {
        if (playingClip == reelMotion && videoPlayer != null && videoPlayer.isPlaying) return;
        Show(reelMotion, loop: true);
    }

    /// <summary>The fish was landed or lost: the reel window is over - hide the reel motion.</summary>
    private void OnFishCaught(string _) => Hide();
    private void OnFishEscaped() => Hide();

    /// <summary>While playing, guarantees the RawImage's texture has the frames:
    /// copies the player's output (targetTexture or, in case the player ignores
    /// the target and uses an internal buffer, that buffer) into the RawImage's
    /// RenderTexture every frame.</summary>
    private void Update()
    {
        if (videoPlayer == null || renderTexture == null || !videoPlayer.isPlaying) return;
        Texture source = videoPlayer.texture;
        if (source == null || source == renderTexture) return; // already our target
        Graphics.Blit(source, renderTexture);
    }

    /// <summary>Stops any playback and hides the popup.</summary>
    public void Hide()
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
        if (popupImage != null)
        {
            popupImage.enabled = false; // render-only hide: GO stays active
        }
        playingClip = null; // nothing is showing anymore - guards rely on this
        if (logPopups) Debug.Log("[FishingMotionPopup] Hide");
    }

    /// <summary>Cast released specifically stops the looping cast charge popup.</summary>
    private void HideCastMotion()
    {
        if (playingClip != castMotion) return;
        Hide();
    }

    /// <summary>Plays a clip on the popup; no-op when empty. Looping while the input window is open.</summary>
    public void Show(VideoClip clip, bool loop = false)
    {
        if (clip == null)
        {
            if (logPopups) Debug.Log("Popup skipped: no clip assigned for this input");
            return;
        }
        if (logPopups) Debug.Log($"[FishingMotionPopup] Show '{clip.name}' loop={loop} ({clip.width}x{clip.height})");

        EnsureBuilt();
        playingClip = clip;
        popupImage.enabled = true;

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
            renderTexture.Create();
            popupImage.texture = renderTexture;
        }
        // Bind in the order that survives internal resets:
        // Stop first, then clip, then the render target, then Prepare.
        videoPlayer.Stop();
        videoPlayer.isLooping = loop;
        videoPlayer.clip = clip;
        videoPlayer.targetTexture = renderTexture;
        popupImage.texture = renderTexture;
        popupImage.raycastTarget = false; // display only, never block clicks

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
            // Re-assert the render target: Stop()/clip swaps can clear it, at
            // which point the player silently renders to an internal TempBuffer.
            videoPlayer.targetTexture = renderTexture;
            videoPlayer.Play();
            if (logPopups)
            {
                StartCoroutine(LogRenderTargetAfter(0.5f));
            }
        }
    }

    /// <summary>Reads a center pixel of the render texture to prove frames are actually arriving.</summary>
    private IEnumerator LogRenderTargetAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (renderTexture == null || videoPlayer == null || !videoPlayer.isPlaying) yield break;

        var tex = videoPlayer.targetTexture;
        if (tex != renderTexture)
        {
            Debug.LogWarning($"[FishingMotionPopup] targetTexture lost! " +
                             $"now={(tex == null ? "null" : tex.name)} expected='{renderTexture.name}'");
            videoPlayer.targetTexture = renderTexture;
        }

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = renderTexture;
        Texture2D probe = new Texture2D(width: 2, height: 2, textureFormat: TextureFormat.RGBA32, mipChain: false);
        probe.ReadPixels(new Rect(renderTexture.width / 2f, renderTexture.height / 2f, 1, 1), 0, 0);
        probe.Apply();
        Color pixel = probe.GetPixel(0, 0);
        RenderTexture.active = prevActive;
        Destroy(probe);

        Debug.Log($"[FishingMotionPopup] RT probe {seconds}s in: pixel={pixel} " +
                  $"frame={videoPlayer.frame} playing={videoPlayer.isPlaying} " +
                  $"image.enabled={popupImage.enabled} goActive={popupImage.gameObject.activeInHierarchy}");
        if (pixel.a <= 0.001f)
        {
            Debug.LogWarning("[FishingMotionPopup] Render texture is still transparent/black - the player is not writing frames into it.");
        }
    }
}
