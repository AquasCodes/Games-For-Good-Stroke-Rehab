using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Speech bubble for the coach bird (Valheim-style): a world-space Text label
/// that floats to the bird's left (from the camera's viewpoint) and always
/// faces the player, so it looks like the bird is talking.
/// Attach to the bird object (e.g. PigeonBasic); the bubble is built on Awake.
/// </summary>
public class CoachBirdPrompt : MonoBehaviour
{
    [Header("Text")]
    [Tooltip("Message shown in the bird's speech bubble.")]
    [SerializeField] private string message = "Press [E] to start fishing";

    [Header("Placement")]
    [Tooltip("Distance from the bird, in world units.")]
    [SerializeField] private float leftDistance = 1.0f;
    [Tooltip("Height above the bird, in world units.")]
    [SerializeField] private float heightOffset = 0.6f;
    [Tooltip("Scale applied to the world-space canvas (1 canvas px = scale world units).")]
    [SerializeField] private float canvasScale = 0.014f;

    private GameObject bubble;   // world-space canvas root, toggled by Show/Hide
    private Text label;
    private Canvas canvas;
    private Camera mainCamera;   // cached per-frame via LateUpdate
    private float lastLateUpdateAt = -999f;  // debug: last time LateUpdate applied placement

    /// <summary>The bubble canvas root; toggled active by FishingTrigger.</summary>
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

    /// <summary>Builds the world-space canvas + label once, positioned in LateUpdate.</summary>
    public void EnsureBuilt()
    {
        if (bubble != null) return;

        GameObject canvasGo = new GameObject("CoachBirdBubble");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Canvas local size: 280 x 90 px, scaled by canvasScale -> ~3.9 x 1.3 world units
        RectTransform canvasRt = canvasGo.transform as RectTransform;
        canvasRt.sizeDelta = new Vector2(280f, 90f);
        canvasRt.localScale = Vector3.one * canvasScale;

        GameObject textGo = new GameObject("BubbleText");
        textGo.transform.SetParent(canvasGo.transform, false);
        label = textGo.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 30;
        label.alignment = TextAnchor.MiddleCenter;
        label.text = message;
        label.color = Color.white;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform textRt = label.rectTransform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        bubble = canvasGo;
        bubble.SetActive(false);
    }

    /// <summary>Sets the bubble text and shows it.</summary>
    public void Show(string text)
    {
        EnsureBuilt();
        if (label != null && !string.IsNullOrEmpty(text)) label.text = text;
        bubble.SetActive(true);
    }

    /// <summary>Hides the bubble.</summary>
    public void Hide()
    {
        if (bubble != null) bubble.SetActive(false);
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

        Debug.Log($"[CoachBirdPrompt] Bubble active: {bubble.activeSelf}, " +
                  $"position: {bubble.transform.position}, worldScale: {bubble.transform.lossyScale}, " +
                  $"lastLateUpdateAt: {lastLateUpdateAt:F2} (now {Time.time:F2}). " +
                  "If lastLateUpdateAt is stale while the bubble is showing, LateUpdate is not running.");
    }

    /// <summary>Debug: force-builds and shows the bubble immediately, e.g. to tune placement in edit mode.</summary>
    [ContextMenu("Preview Bubble")]
    private void PreviewBubble()
    {
        EnsureBuilt();
        bubble.SetActive(true);
    }

    /// <summary>
    /// Keeps the bubble to the camera-relative left of the bird at the configured
    /// height, and rotates it toward the camera so the text stays readable.
    /// </summary>
    private void LateUpdate()
    {
        if (bubble == null || !bubble.activeSelf) return;

        Camera cam = ResolveCamera();
        if (cam == null)
        {
            // No camera found at all - keep the last placement and skip this frame
            return;
        }

        if (cam != mainCamera && canvas != null) canvas.worldCamera = cam;
        mainCamera = cam;

        Vector3 cameraRight = cam.transform.right;
        bubble.transform.position = transform.position
            - cameraRight * leftDistance
            + Vector3.up * heightOffset;

        bubble.transform.localScale = Vector3.one * canvasScale;
        lastLateUpdateAt = Time.time;

        Vector3 toCamera = bubble.transform.position - cam.transform.position;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude > 0.0001f)
        {
            bubble.transform.rotation = Quaternion.LookRotation(toCamera);
        }
    }

    /// <summary>
    /// Camera for billboard/offset purposes: Camera.main first, then any enabled
    /// camera (some scenes don't tag the player camera MainCamera).
    /// </summary>
    private Camera ResolveCamera()
    {
        if (Camera.main != null) return Camera.main;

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
                  $"on the '{prompt.gameObject.scene.name}' scene. Edit the CoachBirdPrompt component on that object to tune it.");

        return prompt;
    }
}