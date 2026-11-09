using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Trigger zone for the rock-climbing spot. Shows the "Press [E] to start climbing"
/// prompt while the player is inside and bridges the ClimbingMinigame events to
/// the scene (same pattern as FishingTrigger).
/// Attach to the trigger collider object.
/// </summary>
public class ClimbingTrigger : MonoBehaviour
{
    [Header("Minigame")]
    // The minigame this spot starts; auto-found in the scene if left empty
    [SerializeField] private ClimbingMinigame minigame;

    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    [Header("Debug")]
    [Tooltip("Logs trigger entry/exit and containment checks to diagnose prompt/start issues.")]
    [SerializeField] private bool logTriggerState = false;

    private Text promptText;     // label inside the auto-built prompt panel (runtime only)
    private bool playerInside;   // true while the player is standing in the trigger

    // Collider used to mark the climb start; ledges are generated above its top face
    public Collider ZoneCollider { get; private set; }

    public ClimbingMinigame Minigame => minigame;

    /// <summary>
    /// True only when the player currently stands inside the zone volume. The
    /// enter/exit flags go stale across teleports (the summit climb moves the
    /// player out with the CharacterController disabled, so no OnTriggerExit
    /// fires), so a live bounds containment check is the source of truth.
    /// </summary>
    public bool PlayerInside
    {
        get { return playerInside && ContainsPlayerNow(); }
    }

    /// <summary>Live test: does the zone's volume overlap the player's collider right now?</summary>
    private bool ContainsPlayerNow()
    {
        Collider zone = ZoneCollider != null ? ZoneCollider : GetComponent<Collider>();
        if (zone == null)
        {
            if (logTriggerState) Debug.LogWarning("[ClimbingTrigger] No zone collider found; trusting trigger flags.");
            return true; // nothing to test against: trust OnTriggerEnter/Exit
        }

        PlayerController player = PlayerController.Instance;
        if (player == null)
        {
            // No player reference: fall back to the trigger edge flags (old behavior)
            if (logTriggerState) Debug.LogWarning("[ClimbingTrigger] No PlayerController.Instance; trusting trigger flags.");
            return true;
        }

        // Overlap the zone's bounds with the player's collider bounds (robust to
        // scale/pivot/rotation quirks of either, unlike closest-point tests)
        Collider playerCol = player.GetComponent<Collider>();
        if (playerCol == null)
        {
            playerCol = player.GetComponentInChildren<Collider>();
        }
        if (playerCol == null)
        {
            // No collider: fall back to the trigger edge flags (old behavior)
            if (logTriggerState) Debug.LogWarning("[ClimbingTrigger] No player collider found; trusting trigger flags.");
            return true;
        }

        if (zone.bounds.Intersects(playerCol.bounds)) return true;

        if (logTriggerState)
        {
            Debug.Log($"[ClimbingTrigger] Containment check FAILED: zoneBounds={zone.bounds} playerBounds={playerCol.bounds}");
        }
        return false;
    }

    /// <summary>
    /// Resolves unassigned references in this order: minigame (scene search),
    /// trigger collider (this object), prompt panel (built at runtime if missing).
    /// Subscribes to the minigame's Started/Ended events to drive the prompt.
    /// </summary>
    private void Start()
    {
        ZoneCollider = GetComponent<Collider>();

        if (minigame == null)
        {
            minigame = FindAnyObjectByType<ClimbingMinigame>();
        }

        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.Ended += OnMinigameEnded;
        }

        if (promptPanel == null)
        {
            BuildDefaultPrompt();
        }

        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
        else
        {
            HidePrompt();
        }
    }

    /// <summary>Unsubscribes from the minigame events so no calls leak to destroyed objects.</summary>
    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    /// <summary>Minigame start: hides the prompt.</summary>
    private void OnMinigameStarted()
    {
        HidePrompt();
    }

    /// <summary>Minigame end: shows the prompt again if the player is still inside the trigger.</summary>
    private void OnMinigameEnded(bool reachedTop)
    {
        if (PlayerInside)
        {
            ShowPrompt();
        }
    }

    /// <summary>
    /// Builds the fallback prompt UI at runtime (screen-space canvas with a
    /// centered label) when no promptPanel is assigned in the Inspector.
    /// </summary>
    private void BuildDefaultPrompt()
    {
        GameObject canvasGo = new GameObject("ClimbingPromptUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();

        GameObject textGo = new GameObject("PromptText");
        textGo.transform.SetParent(canvasGo.transform, false);
        promptText = textGo.AddComponent<Text>();
        promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        promptText.fontSize = 28;
        promptText.alignment = TextAnchor.MiddleCenter;
        promptText.text = "Press [E] to start climbing";
        promptText.color = Color.white;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = Color.black;

        RectTransform rt = promptText.rectTransform;
        rt.anchorMin = new Vector2(0.78f, 0.15f);
        rt.anchorMax = new Vector2(0.78f, 0.15f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, 60f);
        rt.anchoredPosition = Vector2.zero;

        promptPanel = canvasGo;
        canvasGo.SetActive(false);
    }

    /// <summary>Shows the fallback screen prompt while the minigame is idle.</summary>
    private void ShowPrompt()
    {
        if (minigame != null && minigame.IsPlaying) return;
        if (promptPanel != null) promptPanel.SetActive(true);
    }

    /// <summary>
    /// Per-frame staleness sweep: if the player is no longer inside the zone
    /// (e.g. the summit climb teleported them out) while the minigame is NOT
    /// running, reset the inside flag and hide the prompt. Mid-route ledge
    /// teleports are ignored - the session owns those.
    /// </summary>
    private void LateUpdate()
    {
        if (!playerInside) return;
        if (minigame != null && minigame.IsPlaying) return;
        if (ContainsPlayerNow()) return;

        if (logTriggerState)
        {
            Debug.Log($"[ClimbingTrigger] Stale inside-state cleared (player no longer in zone).");
        }
        playerInside = false;
        HidePrompt();
    }

    /// <summary>Hides the fallback screen prompt.</summary>
    private void HidePrompt()
    {
        if (promptPanel != null) promptPanel.SetActive(false);
    }

    /// <summary>Player entered the climbing spot: marks them inside, shows the prompt while the minigame is idle.</summary>
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        if (logTriggerState) Debug.Log($"[ClimbingTrigger] Player ENTERED '{name}'.");
        ShowPrompt();
    }

    /// <summary>Player left the climbing spot: hides the prompt and cancels an in-progress minigame.</summary>
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        if (minigame != null && minigame.IsPlaying)
        {
            minigame.CancelMinigame();
        }
    }
}