using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Proximity trigger for the hub flower-bed music garden. Enter/exit, prompt and event
/// wiring live in the base; this adds the keyboard start (E) and the reopen lock so the
/// confirm press on Done can't bounce straight back into the garden.
/// </summary>
public class MusicGardenTrigger : MinigameTriggerBase
{
    [SerializeField] private MusicGardenMinigame minigame;
    [SerializeField] private GameObject promptPanel;

    // Set when the garden closes so the same E press that closed it cannot
    // immediately reopen it; cleared once the key is released on a later frame.
    private bool ignoreStartUntilRelease;
    private int ignoreStartFrame = -1;

    protected override GameObject PromptPanel => promptPanel;

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void Configure(MusicGardenMinigame owner, GameObject prompt)
    {
        minigame = owner;
        promptPanel = prompt;
    }

    private void Start()
    {
        if (minigame == null) minigame = FindAnyObjectByType<MusicGardenMinigame>();

        BindSession(minigame);
        HidePrompt();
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

    protected override void OnSessionStarted()
    {
        ignoreStartUntilRelease = false;
        base.OnSessionStarted();
    }

    protected override void OnSessionEnded()
    {
        // Require the E key to be released before the trigger can reopen the garden,
        // so the confirm press on Done does not bounce straight back in.
        ignoreStartUntilRelease = true;
        ignoreStartFrame = Time.frameCount;
        base.OnSessionEnded();
    }
}
