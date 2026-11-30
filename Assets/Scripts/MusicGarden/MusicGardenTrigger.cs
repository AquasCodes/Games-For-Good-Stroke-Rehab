using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Proximity trigger for the hub flower-bed music garden. Shows the "Press [E]"
/// prompt while the player is inside and starts the garden on E. Follows the same
/// player-in-zone pattern as FishingTrigger / ClimbingTrigger.
/// </summary>
public class MusicGardenTrigger : MonoBehaviour
{
    [SerializeField] private MusicGardenMinigame minigame;
    [SerializeField] private GameObject promptPanel;

    private bool playerInside;

    // Set when the garden closes so the same E press that closed it cannot
    // immediately reopen it; cleared once the key is released on a later frame.
    private bool ignoreStartUntilRelease;
    private int ignoreStartFrame = -1;

    public bool PlayerInside => playerInside;

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void Configure(MusicGardenMinigame owner, GameObject prompt)
    {
        minigame = owner;
        promptPanel = prompt;
    }

    private void Start()
    {
        if (minigame == null) minigame = FindAnyObjectByType<MusicGardenMinigame>();

        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.Ended += OnMinigameEnded;
        }

        HidePrompt();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    private void Update()
    {
        // Clear the reopen lock on a later frame once E is released. The frame check
        // also covers a press+release that happens within the closing frame.
        if (ignoreStartUntilRelease && Time.frameCount != ignoreStartFrame
            && Keyboard.current != null && !Keyboard.current.eKey.isPressed)
        {
            ignoreStartUntilRelease = false;
        }

        if (!playerInside) return;
        if (minigame == null || minigame.IsPlaying) return;
        if (ignoreStartUntilRelease) return;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            minigame.StartGarden();
        }
    }

    private void OnMinigameStarted()
    {
        ignoreStartUntilRelease = false;
        HidePrompt();
    }

    private void OnMinigameEnded()
    {
        // Require the E key to be released before the trigger can reopen the garden,
        // so the confirm press on Done does not bounce straight back in.
        ignoreStartUntilRelease = true;
        ignoreStartFrame = Time.frameCount;

        if (playerInside && (minigame == null || !minigame.IsPlaying)) ShowPrompt();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        if (minigame == null || !minigame.IsPlaying) ShowPrompt();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        if (minigame != null && minigame.IsPlaying) minigame.StopGarden();
    }

    private void ShowPrompt()
    {
        // Captury interacts by gesture; hide the keyboard/mouse prompt until a
        // gesture hint replaces it.
        if (PlayerController.IsCapturyMode) return;

        if (promptPanel != null) promptPanel.SetActive(true);
    }

    private void HidePrompt()
    {
        if (promptPanel != null) promptPanel.SetActive(false);
    }
}
