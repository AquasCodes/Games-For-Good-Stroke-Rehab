using UnityEngine;

/// <summary>
/// Trigger zone for a fishing spot. Shows the "Press [E] to start fishing" prompt
/// while the player is inside and acts as the bridge between the FishingMinigame
/// events and the rod/facing components (rod pickup via FishingRodHandler, water
/// facing via FishingWaterFacing). Attach to the trigger collider object.
/// </summary>
public class FishingTrigger : MonoBehaviour
{
    [Header("Minigame")]
    // The minigame this spot starts; auto-found in the scene if left empty
    [SerializeField] private FishingMinigame minigame;

    // Prompt panel shown while the player stands in the trigger area (auto-built if empty)
    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    // Handles rod pickup/return (auto-found in scene)
    [Header("Rod & Camera")]
    [Tooltip("Handles rod pickup and return. Auto-found in the scene if not assigned.")]
    [SerializeField] private FishingRodHandler rodHandler;

    // Turns the player/camera toward the water when fishing starts
    [Tooltip("Turns the player toward the water. Auto-found, or created at runtime if missing.")]
    [SerializeField] private FishingWaterFacing waterFacing;

    private bool playerInside;   // true while the player is standing in the trigger
    private CoachBirdPrompt coachBird;  // bird speech bubble when available; promptPanel fallback otherwise

    public FishingMinigame Minigame => minigame;
    public bool PlayerInside => playerInside;

    /// <summary>
    /// Resolves unassigned references in this order: minigame (scene search),
    /// rod handler (this object, then any object in the scene), prompt panel
    /// (built at runtime if missing). Subscribes to the minigame's Started/Ended
    /// events to drive the rod and prompt.
    /// </summary>
    private void Start()
    {
        if (minigame == null)
        {
            minigame = FindAnyObjectByType<FishingMinigame>();
        }

        if (rodHandler == null)
        {
            rodHandler = GetComponent<FishingRodHandler>();
        }

        // The handler usually lives on the barrel object; search the whole scene
        if (rodHandler == null)
        {
            rodHandler = FindAnyObjectByType<FishingRodHandler>();
        }

        // Facing can be authored as its own component; if missing, add one next to
        // the rod handler (or on this object) so the feature works without extra setup.
        if (waterFacing == null)
        {
            waterFacing = FindAnyObjectByType<FishingWaterFacing>();
        }
        if (waterFacing == null)
        {
            Transform host = rodHandler != null ? rodHandler.transform : transform;
            waterFacing = host.gameObject.AddComponent<FishingWaterFacing>();
        }

        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.Ended += OnMinigameEnded;
        }

        if (promptPanel == null)
        {
            // Prefer the coach bird's speech bubble; fall back to a screen prompt
            coachBird = CoachBirdPrompt.FindInScene();
            if (coachBird != null)
            {
                coachBird.EnsureBuilt();
            }
            else
            {
                BuildDefaultPrompt();
            }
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

    /// <summary>
    /// Minigame start: hides the prompt, turns the player to face the water, and
    /// takes the rod out of the barrel (PickUp).
    /// </summary>
    private void OnMinigameStarted()
    {
        HidePrompt();

        if (waterFacing != null) waterFacing.FaceWater();
        if (rodHandler != null) rodHandler.PickUp();
    }

    /// <summary>
    /// Minigame end: returns the rod to the barrel (PutAway), resets the camera pitch,
    /// and, if the player is still inside the trigger, shows the prompt again.
    /// </summary>
    private void OnMinigameEnded()
    {
        if (rodHandler != null) rodHandler.PutAway();
        if (waterFacing != null) waterFacing.ResetPitch();

        if (playerInside)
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
        promptPanel = UIFactory.CreatePrompt(
            "FishingPromptUI",
            "Press [E] to start fishing",
            28,
            new Vector2(0.78f, 0.15f),
            new Vector2(600f, 60f));
        promptPanel.SetActive(false);
    }

    /// <summary>Shows the coach bubble (faded) or the fallback screen prompt while the minigame is idle.</summary>
    private void ShowPrompt()
    {
        if (minigame != null && minigame.IsPlaying) return;

        // Captury interacts by gesture; hide the keyboard/mouse prompt until a
        // gesture hint replaces it.
        if (PlayerController.IsCapturyMode) return;

        if (coachBird != null)
        {
            coachBird.Show();
        }
        else if (promptPanel != null)
        {
            promptPanel.SetActive(true);
        }
    }

    /// <summary>Hides the coach bubble (faded) or the fallback screen prompt.</summary>
    private void HidePrompt()
    {
        if (coachBird != null)
        {
            coachBird.Hide();
        }
        else if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
    }

    /// <summary>Player entered the fishing spot: marks them inside, shows the prompt while the minigame is idle.</summary>
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        ShowPrompt();
    }

    /// <summary>
    /// Player left the fishing spot: hides the prompt and cancels an in-progress
    /// minigame. Walking away cancels the fishing session; the rod is put back in
    /// the barrel via the minigame's Ended event.
    /// </summary>
    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        // Walking away cancels the fishing session; the rod is put back in the
        // barrel via the minigame's Ended event.
        if (minigame != null && minigame.IsPlaying)
        {
            minigame.CancelMinigame();
        }
    }
}