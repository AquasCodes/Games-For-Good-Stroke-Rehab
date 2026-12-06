using System.Collections;
using UnityEngine;

/// <summary>
/// Optional proximity map for the cable car's navigation panel (opens when the player
/// walks up, if Open On Approach is enabled). Distinct from the pause-menu TravelPanel
/// map: this one is world-anchored to the cable car. Cursor changes go through
/// PlayerSessionControl so they compose with menus/minigames.
/// </summary>
public class CableCarInteraction : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The map panel that scales in from the center of the screen.")]
    [SerializeField] private GameObject mapUIPanel;

    [Header("Trigger Behavior")]
    [Tooltip("Show the map automatically when the player enters the navigation trigger. Off by default; the pause-menu Travel panel now shows the map.")]
    [SerializeField] private bool openOnApproach = false;

    [Header("Map Anchor")]
    [Tooltip("Optional: a transform on the cable car's navigation panel. When set, the map opens from this " +
             "point on screen instead of the screen center, and tracks it while open. Left empty, the map " +
             "opens from the center of the screen as before.")]
    [SerializeField] private Transform navigationPanel;

    [Tooltip("Keep the map fully on screen when anchored to the navigation panel (clamps to these margins).")]
    [SerializeField] private bool clampToScreen = true;

    [Tooltip("Screen-space margin (pixels) used when clamping the map on screen.")]
    [SerializeField] private Vector2 screenMargin = new Vector2(40f, 40f);

    [Header("Animation Settings")]
    [Tooltip("Seconds it takes the map to fully grow in.")]
    [SerializeField] private float growDuration = 0.6f;
    [Tooltip("Scale the map grows to when fully open (x and y).")]
    [SerializeField] private Vector2 openScale = new Vector2(0.61f, 0.92f);

    private Coroutine growRoutine;
    private CanvasGroup panelGroup;
    private Vector3 openScaleVec;
    private bool mapOpen;           // the map is currently shown/opening

    // Cached so the per-frame anchoring doesn't call Camera.main / GetComponent each frame.
    private Camera cachedCamera;
    private RectTransform mapRect;
    private Canvas mapCanvas;

    private void Start()
    {
        if (mapUIPanel != null)
        {
            panelGroup = mapUIPanel.GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = mapUIPanel.AddComponent<CanvasGroup>();
            openScaleVec = new Vector3(openScale.x, openScale.y, 1f);

            mapRect = mapUIPanel.GetComponent<RectTransform>();
            mapCanvas = mapUIPanel.GetComponentInParent<Canvas>();
            cachedCamera = Camera.main;

            mapUIPanel.SetActive(false);
        }
    }

    private void Update()
    {
        // Keep the map anchored over the cable car's navigation panel while it is open,
        // so it stays visually "attached" if the car (or camera) moves.
        if (mapOpen && navigationPanel != null && mapUIPanel != null)
        {
            PositionMapOverNavigation();
        }
    }

    /// <summary>
    /// Moves the map panel so it appears to open from the navigation panel: projects the
    /// navigation panel's world position into screen space and places the map's center there,
    /// optionally clamped so it stays fully visible.
    /// </summary>
    private void PositionMapOverNavigation()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;
        Camera cam = cachedCamera;
        if (cam == null) return;

        if (mapRect == null && mapUIPanel != null) mapRect = mapUIPanel.GetComponent<RectTransform>();
        RectTransform rt = mapRect;
        if (rt == null) return;

        Vector3 screenPos = cam.WorldToScreenPoint(navigationPanel.position);
        if (screenPos.z <= 0f) return; // navigation panel is behind the camera; keep last position

        // Scale-aware center: the panel may be mid-grow, so clamp against its current on-screen size
        Vector2 margin = clampToScreen ? screenMargin : Vector2.zero;
        float halfW = rt.rect.width * rt.lossyScale.x * 0.5f;
        float halfH = rt.rect.height * rt.lossyScale.y * 0.5f;

        // Canvas overlay coordinates match Screen.width/height in overlay mode; other modes handled approximately
        if (mapCanvas == null && rt != null) mapCanvas = rt.GetComponentInParent<Canvas>();
        Vector2 canvasSize = mapCanvas != null ? mapCanvas.pixelRect.size : new Vector2(Screen.width, Screen.height);
        float scaleX = canvasSize.x / Screen.width;
        float scaleY = canvasSize.y / Screen.height;

        // Clamp, guarding against panel wider than the screen (min > max case)
        float minX = margin.x + halfW, maxX = canvasSize.x - margin.x - halfW;
        float minY = margin.y + halfH, maxY = canvasSize.y - margin.y - halfH;
        float x = maxX >= minX ? Mathf.Clamp(screenPos.x * scaleX, minX, maxX) : canvasSize.x * 0.5f;
        float y = maxY >= minY ? Mathf.Clamp(screenPos.y * scaleY, minY, maxY) : canvasSize.y * 0.5f;
        rt.position = new Vector3(x, y, rt.position.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!openOnApproach) return;

        if (other.CompareTag("Player") && mapUIPanel != null)
        {
            PlayerSessionControl.HoldControl(this, PlayerSessionControl.Control.Cursor);

            mapOpen = true;
            mapUIPanel.SetActive(true);
            mapUIPanel.transform.localScale = Vector3.zero;
            if (navigationPanel != null) PositionMapOverNavigation();
            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = StartCoroutine(GrowMap(true));
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!openOnApproach) return;

        if (other.CompareTag("Player") && mapUIPanel != null)
        {
            PlayerSessionControl.ReleaseControl(this, PlayerSessionControl.Control.Cursor);

            mapOpen = false;

            if (growRoutine != null) StopCoroutine(growRoutine);
            growRoutine = StartCoroutine(GrowMap(false));
        }
    }

    private IEnumerator GrowMap(bool open)
    {
        Vector3 startScale = mapUIPanel.transform.localScale;
        Vector3 openVec = openScaleVec;
        Vector3 startLerp = open ? startScale : openVec;
        Vector3 endLerp = open ? openVec : Vector3.zero;

        float aStart = panelGroup != null ? panelGroup.alpha : 1f;
        float aEnd = open ? 1f : 0f;

        float elapsed = 0f;
        while (elapsed < growDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / growDuration));
            mapUIPanel.transform.localScale = Vector3.LerpUnclamped(startLerp, endLerp, t);
            if (panelGroup != null) panelGroup.alpha = Mathf.Lerp(aStart, aEnd, t);
            yield return null;
        }

        mapUIPanel.transform.localScale = endLerp;
        if (panelGroup != null) panelGroup.alpha = aEnd;
        if (!open) mapUIPanel.SetActive(false);
    }
}