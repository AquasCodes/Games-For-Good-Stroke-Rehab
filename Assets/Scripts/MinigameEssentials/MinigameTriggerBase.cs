using UnityEngine;

/// <summary>
/// Shared scaffolding for the proximity triggers (fishing, climbing, music garden):
/// enters/exits, prompt show/hide (with the Captury gate), minigame Started/Ended
/// wiring, and cancel-on-exit. Concrete triggers supply the session and prompt, and
/// may override hooks for logging or extra start/end work.
/// </summary>
public abstract class MinigameTriggerBase : MonoBehaviour
{
    /// <summary>The session this trigger drives (null until bound in Start).</summary>
    protected IMinigameSession Session { get; private set; }

    /// <summary>True while the player is standing in the trigger volume.</summary>
    protected bool playerInside;

    /// <summary>Where the player is currently standing inside the zone. Climbing overrides with a live containment check.</summary>
    public virtual bool PlayerInside => playerInside;

    /// <summary>The prompt object to toggle (assigned in the Inspector or built at runtime).</summary>
    protected abstract GameObject PromptPanel { get; }

    /// <summary>Subscribes to the session's lifecycle so start/end drive the prompt.</summary>
    protected void BindSession(IMinigameSession session)
    {
        if (Session != null)
        {
            Session.Started -= OnSessionStarted;
            Session.Ended -= OnSessionEnded;
        }

        Session = session;

        if (Session != null)
        {
            Session.Started += OnSessionStarted;
            Session.Ended += OnSessionEnded;
        }
    }

    /// <summary>Shows the prompt unless a session is active or Captury mode hides it.</summary>
    protected virtual void ShowPrompt()
    {
        if (Session != null && Session.IsActiveSession) return;

        // Captury interacts by gesture; hide the keyboard/mouse prompt until a
        // gesture hint replaces it.
        if (PlayerController.IsCapturyMode) return;

        if (PromptPanel != null) PromptPanel.SetActive(true);
    }

    /// <summary>Hides the prompt.</summary>
    protected virtual void HidePrompt()
    {
        if (PromptPanel != null) PromptPanel.SetActive(false);
    }

    /// <summary>Session began: hide the prompt.</summary>
    protected virtual void OnSessionStarted()
    {
        HidePrompt();
    }

    /// <summary>Session ended: show the prompt again if the player is still inside.</summary>
    protected virtual void OnSessionEnded()
    {
        if (PlayerInside && (Session == null || !Session.IsActiveSession)) ShowPrompt();
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = true;
        ShowPrompt();
    }

    protected virtual void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playerInside = false;
        HidePrompt();

        if (Session != null && Session.IsActiveSession) Session.CancelMinigame();
    }

    protected virtual void OnDestroy()
    {
        if (Session != null)
        {
            Session.Started -= OnSessionStarted;
            Session.Ended -= OnSessionEnded;
        }
    }
}
