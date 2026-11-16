using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Speech bubble for the coach bird (Valheim-style): a world-space label that
/// floats beside/above the bird and always faces the player, so it looks like
/// the bird is talking. Supports a main start-prompt line plus an optional
/// secondary "how to play" line, with fade in/out.
/// Attach to the bird object (e.g. PigeonBasic). Assign a pre-built world-space
/// Canvas (built in the scene hierarchy) to use scene-authored UI; otherwise a
/// fallback bubble is created in code.
/// </summary>
public class CoachBirdPrompt : MonoBehaviour
{
    [Header("Scene UI (optional)")]
    [Tooltip("Pre-built world-space canvas; when set it replaces the auto-built bubble (fade fades its CanvasGroup).")]
    [SerializeField] private Canvas sceneCanvas;
    [Tooltip("When using sceneCanvas: the main label (e.g. the start prompt).")]
    [SerializeField] private Text sceneMessageLabel;
    [Tooltip("When using sceneCanvas: the secondary label (e.g. how to play); hidden when null/empty is shown.")]
    [SerializeField] private Text sceneInstructionsLabel;

    [Header("Fallback Text (used when sceneCanvas is unset)")]
    [Tooltip("Message shown in the bird's speech bubble.")]
    [SerializeField] private string message = "Press [E] to start fishing";
    [Tooltip("Secondary how-to-play line shown above the message; empty = hidden.")]
    [SerializeField] private string instructions = "";

    [Header("Placement")]
    [Tooltip("Distance from the bird, in world units.")]
    [SerializeField] private float leftDistance = 1.0f;
    [Tooltip("Height above the bird, in world units.")]
    [SerializeField] private float heightOffset = 0.6f;
    [Tooltip("Scale applied to the world-space canvas (1 canvas px = scale world units). Fallback build only.")]
    [SerializeField] private float canvasScale = 0.014f;

    [Header("Fade")]
    [Tooltip("Seconds the bubble takes to fade in.")]
    [SerializeField] private float fadeIn = 0.4f;
    [Tooltip("Seconds the bubble takes to fade out.")]
    [SerializeField] private float fadeOut = 0.3f;

    [Header("Billboard")]
    [Tooltip("Rotate the canvas so it always faces the player camera (position stays as authored in the scene).")]
    [SerializeField] private bool billboard = true;

    private GameObject bubble;               // canvas root, kept active; fades via CanvasGroup
    private Text label;
    private Text instructionsLabel;
    private Canvas canvas;
    private CanvasGroup fader;
    private Camera mainCamera;
    private float lastLateUpdateAt = -999f;  // debug: last time LateUpdate applied placement
    private Coroutine fadeRoutine;           // running fade coroutine, if any

    /// <summary>The bubble canvas root; shown/hidden via Show/Hide (fades in/out).</summary>
    public GameObject Panel
    {
        get
        {
            EnsureBuilt();
            return bubble;
        }
    }

    private void Awake()
    {
        EnsureBuilt();
    }

    /// <summary>Builds (or adopts the scene-authored) world-space canvas + labels once.</summary>
    public void EnsureBuilt()
    {
        if (bubble != null) return;

        if (sceneCanvas != null)
        {
            bubble = sceneCanvas.gameObject;
            label = sceneMessageLabel;
            instructionsLabel = sceneInstructionsLabel;
            canvas = sceneCanvas;
        }
        else
        {
            GameObject canvasGo = new GameObject("CoachBirdBubble");
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Canvas local size: 280 x 110 px, scaled by canvasScale
            RectTransform canvasRt = canvasGo.transform as RectTransform;
            canvasRt.sizeDelta = new Vector2(280f, 110f);
            canvasRt.localScale = Vector3.one * canvasScale;

            instructionsLabel = BuildFallbackLabel(canvasGo.transform, "InstructionsText", 24, TextAnchor.LowerCenter);
            instructionsLabel.color = Color.white;
            instructionsLabel.text = instructions;
            if (string.IsNullOrEmpty(instructions)) instructionsLabel.gameObject.SetActive(false);

            label = BuildFallbackLabel(canvasGo.transform, "BubbleText", 30, TextAnchor.MiddleCenter);
            label.text = message;

            bubble = canvasGo;
        }

        fader = bubble.GetComponent<CanvasGroup>();
        if (fader == null) fader = bubble.AddComponent<CanvasGroup>();
        fader.alpha = 0f;
    }

    /// <summary>Creates one outline-styled Text filling the canvas (fallback build only).</summary>
    private Text BuildFallbackLabel(Transform parent, string name, int size, TextAnchor anchor)
    {
        GameObject textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        Text text = textGo.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = anchor;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = text.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return text;
    }

    /// <summary>Sets the prompt text (and optional how-to-play line) and fades the bubble in.</summary>
    public void Show(string newMessage = null, string newInstructions = null)
    {
        EnsureBuilt();

        if (label != null && !string.IsNullOrEmpty(newMessage)) label.text = newMessage;

        if (instructionsLabel != null)
        {
            bool hasInstructions = !string.IsNullOrEmpty(newInstructions ?? instructions);
            instructionsLabel.gameObject.SetActive(hasInstructions);
            if (newInstructions != null) instructionsLabel.text = newInstructions;
        }

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(1f, fadeIn));
    }

    /// <summary>Fades the bubble out.</summary>
    public void Hide()
    {
        if (bubble == null) return;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(0f, fadeOut));
    }

    /// <summary>Coroutine that lerps the bubble's CanvasGroup alpha to the target over seconds.</summary>
    private IEnumerator FadeTo(float target, float duration)
    {
        if (fader == null) yield break;

        float start = fader.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            fader.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        fader.alpha = target;
        fadeRoutine = null;
    }

    /// <summary>Debug: prints whether the bubble exists and where it currently is.</summary>
    [ContextMenu("Print Bubble Status")]
    private void PrintBubbleStatus()
    {
        if (bubble == null)
        {
            Debug.Log("[CoachBirdPrompt] Bubble not built yet.");
            return;
        }

        Debug.Log($"[CoachBirdPrompt] Bubble using scene canvas: {sceneCanvas != null}, " +
                  $"position: {bubble.transform.position}, worldScale: {bubble.transform.lossyScale}, alpha: {fader?.alpha ?? -1f}, " +
                  $"lastLateUpdateAt: {lastLateUpdateAt:F2} (now {Time.time:F2}). " +
                  "If lastLateUpdateAt is stale while the bubble is showing, LateUpdate is not running.");
    }

    /// <summary>Debug: force-builds and shows the bubble immediately, e.g. to tune placement in edit mode.</summary>
    [ContextMenu("Preview Bubble")]
    private void PreviewBubble()
    {
        EnsureBuilt();
        Show();
    }

    /// <summary>
    /// Keeps the bubble to the camera-relative left of the bird at the configured
    /// height, and rotates it toward the camera so the text stays readable.
    /// Scene-authored canvases are only billboarded/rotated if
    /// placeWithFallbackLogic is on; position always follows the placement fields.
    /// </summary>
    private void LateUpdate()
    {
        if (bubble == null || fader == null || fader.alpha <= 0f) return;

        Camera cam = ResolveCamera();
        if (cam == null)
        {
            // No camera found at all - keep the last placement and skip this frame
            return;
        }

        if (cam != mainCamera && canvas != null) canvas.worldCamera = cam;
        mainCamera = cam;

        // Scene-authored bubbles keep their hand-placed position; only rotation
        // is driven here (billboard), unless the billboard toggle is off.
        if (sceneCanvas == null)
        {
            Vector3 cameraRight = cam.transform.right;
            bubble.transform.position = transform.position
                - cameraRight * leftDistance
                + Vector3.up * heightOffset;

            bubble.transform.localScale = Vector3.one * canvasScale;
        }

        if (billboard)
        {
            // Yaw-only look-at: keep the canvas upright (no pitch/roll) while
            // pointing its forward axis at the camera.
            Vector3 toCamera = bubble.transform.position - cam.transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.0001f)
            {
                bubble.transform.rotation = Quaternion.LookRotation(toCamera);
            }
        }

        lastLateUpdateAt = Time.time;
    }

    /// <summary>
    /// Camera for billboard/offset purposes: the player camera first, then any
    /// enabled camera (some scenes don't tag the player camera MainCamera).
    /// </summary>
    private Camera ResolveCamera()
    {
        Camera camera = PlayerCamera.Get();
        if (camera != null) return camera;

        Camera[] cameras = Camera.allCameras;
        foreach (Camera cam in cameras)
        {
            if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy) return cam;
        }

        return null;
    }

    /// <summary>
    /// Finds the coach bird in the scene by name (matches Pigeon/Pidgeon, prefers
    /// "Basic"); returns null when no bird object exists.
    /// </summary>
    public static CoachBirdPrompt FindInScene()
    {
        Transform best = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains("pigeon") && !n.Contains("pidgeon")) continue;
            // Skip the label/bubble helpers and child meshes; prefer root "Basic" bird
            if (n.Contains("bubble") || n.Contains("prompt")) continue;
            if (best == null || (n.Contains("basic") && !best.name.ToLowerInvariant().Contains("basic")))
            {
                best = t;
            }
        }

        if (best == null)
        {
            Debug.LogWarning("[CoachBirdPrompt] No pigeon-like object found in the scene for the coach bubble.");
            return null;
        }

        CoachBirdPrompt prompt = best.GetComponent<CoachBirdPrompt>();
        if (prompt == null) prompt = best.gameObject.AddComponent<CoachBirdPrompt>();

        // Report which object owns the bubble so Inspector edits target the right instance
        Debug.Log($"[CoachBirdPrompt] Coach bubble attached to '{best.name}', " +
                  $"on the '{prompt.gameObject.scene.name}' scene.");

        return prompt;
    }
}