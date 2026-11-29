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
        if (!playerInside) return;
        if (minigame == null || minigame.IsPlaying) return;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            minigame.StartGarden();
        }
    }

    private void OnMinigameStarted()
    {
        HidePrompt();
    }

    private void OnMinigameEnded()
    {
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
        if (promptPanel != null) promptPanel.SetActive(true);
    }

    private void HidePrompt()
    {
        if (promptPanel != null) promptPanel.SetActive(false);
    }
}
