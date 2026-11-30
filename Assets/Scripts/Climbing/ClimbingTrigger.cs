using UnityEngine;

/// <summary>
/// Trigger zone for the rock-climbing spot. Enter/exit, prompt and event wiring live
/// in the base; this adds the zone collider the minigame spawns ledges above, a live
/// containment check (teleports bypass OnTriggerExit), and optional debug logging.
/// </summary>
public class ClimbingTrigger : MinigameTriggerBase
{
    [Header("Minigame")]
    [SerializeField] private ClimbingMinigame minigame;

    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    [Header("Debug")]
    [Tooltip("Logs trigger entry/exit and containment checks to diagnose prompt/start issues.")]
    [SerializeField] private bool logTriggerState = false;

    private Collider cachedPlayerCollider;
    private PlayerController cachedPlayerOwner;

    // Collider used to mark the climb start; ledges are generated above its top face
    public Collider ZoneCollider { get; private set; }

    public ClimbingMinigame Minigame => minigame;

    /// <summary>
    /// True only when the player currently stands inside the zone volume. The enter/exit
    /// flags go stale across teleports (the summit climb moves the player out), so a live
    /// bounds containment check is the source of truth.
    /// </summary>
    public override bool PlayerInside => playerInside && ContainsPlayerNow();

    protected override GameObject PromptPanel => promptPanel;

    private void Start()
    {
        ZoneCollider = GetComponent<Collider>();

        if (minigame == null) minigame = FindAnyObjectByType<ClimbingMinigame>();

        BindSession(minigame);

        if (promptPanel == null) BuildDefaultPrompt();
        HidePrompt();
    }

    /// <summary>Live test: does the zone's volume overlap the player's collider right now?</summary>
    private bool ContainsPlayerNow()
    {
        Collider zone = ZoneCollider;
        if (zone == null)
        {
            if (logTriggerState) Debug.LogWarning("[ClimbingTrigger] No zone collider found; trusting trigger flags.");
            return true;
        }

        PlayerController player = PlayerController.Instance;
        if (player == null)
        {
            if (logTriggerState) Debug.LogWarning("[ClimbingTrigger] No PlayerController.Instance; trusting trigger flags.");
            return true;
        }

        Collider playerCol = GetPlayerCollider(player);
        if (playerCol == null)
        {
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

    /// <summary>Caches the player's collider so the per-frame containment check doesn't GetComponent each call.</summary>
    private Collider GetPlayerCollider(PlayerController player)
    {
        if (player != cachedPlayerOwner)
        {
            cachedPlayerOwner = player;
            cachedPlayerCollider = player.GetComponent<Collider>();
            if (cachedPlayerCollider == null) cachedPlayerCollider = player.GetComponentInChildren<Collider>();
        }
        return cachedPlayerCollider;
    }

    /// <summary>
    /// Re-evaluates whether the player is inside the zone and updates the prompt.
    /// Used after a scripted teleport (e.g. returning the player from the summit),
    /// where no OnTriggerEnter/Exit events fire.
    /// </summary>
    public void RefreshInsideState()
    {
        playerInside = ContainsPlayerNow();

        if (playerInside && (Session == null || !Session.IsPlaying)) ShowPrompt();
        else HidePrompt();
    }

    /// <summary>
    /// Per-frame staleness sweep: if the player is no longer inside the zone (e.g. the
    /// summit climb teleported them out) while no session is running, clear the flag and
    /// hide the prompt. Mid-route ledge teleports are ignored - the session owns those.
    /// </summary>
    private void LateUpdate()
    {
        if (!playerInside) return;
        if (Session != null && Session.IsActiveSession) return;
        if (ContainsPlayerNow()) return;

        if (logTriggerState) Debug.Log("[ClimbingTrigger] Stale inside-state cleared (player no longer in zone).");
        playerInside = false;
        HidePrompt();
    }

    protected override void OnTriggerEnter(Collider other)
    {
        base.OnTriggerEnter(other);
        if (logTriggerState && other.CompareTag("Player")) Debug.Log($"[ClimbingTrigger] Player ENTERED '{name}'.");
    }

    protected override void OnTriggerExit(Collider other)
    {
        base.OnTriggerExit(other);
        if (logTriggerState && other.CompareTag("Player")) Debug.Log($"[ClimbingTrigger] Player LEFT '{name}'.");
    }

    /// <summary>Builds the fallback prompt UI at runtime when no promptPanel is assigned.</summary>
    private void BuildDefaultPrompt()
    {
        promptPanel = UIFactory.CreatePrompt(
            "ClimbingPromptUI",
            "Press [E] to start climbing",
            28,
            new Vector2(0.78f, 0.15f),
            new Vector2(600f, 60f));
        promptPanel.SetActive(false);
    }
}
