using UnityEngine;

/// <summary>
/// Drives the fishing rod's Animator from the FishingMinigame phases:
/// plays the charge state while the player holds the cast input, plays the
/// cast state on release (the actual cast), and plays the reel state while a
/// fish is being fought/reeled in. Mirrors FishingMotionPopup's event mapping
/// so the 3D rod and the on-screen motion clips stay in sync.
/// Looping is controlled entirely by each animation clip's Loop Time setting.
/// The Animator Controller needs states named "Idle", "Charge", "Cast", and
/// "Reel" (each name can be overridden in the Inspector).
/// </summary>
public class FishingRodAnimator : MonoBehaviour
{
    [Header("References")]
    // Minigame whose events drive the rod; auto-found in the scene if empty
    [Tooltip("Minigame whose phases drive the rod. Auto-found in the scene if empty.")]
    [SerializeField] private FishingMinigame minigame;

    // Animator on the rod; auto-found here, in children, or via FishingRodHandler
    [Tooltip("Animator on the rod. Auto-found on this object, its children, or the rod handler's rod.")]
    [SerializeField] private Animator animator;

    [Header("State Names")]
    // Rest state between cast/reel windows; leave empty to hold the last pose
    [Tooltip("State played between the cast and reel windows (rest pose). Leave empty to hold the last pose.")]
    [SerializeField] private string idleState = "Idle";
    // Charge state played while the cast input is held
    [Tooltip("State played while the player holds the cast input (charging). Loops if its clip has Loop Time on.")]
    [SerializeField] private string chargeState = "Charge";
    // Cast state played when the player releases the cast
    [Tooltip("State played when the cast is released (the actual throw). Loops if its clip has Loop Time on.")]
    [SerializeField] private string castState = "Cast";
    // Reel state played while a fish is on the line
    [Tooltip("State played while a fish is on the line and being reeled in. Loops if its clip has Loop Time on.")]
    [SerializeField] private string reelState = "Reel";

    [Header("Reel Timing")]
    // Restart the reel state on every counted press instead of letting it run continuously
    [Tooltip("Restart the reel state on every counted reel press instead of letting it run continuously (useful for a one-shot pump clip).")]
    [SerializeField] private bool restartReelPerPress = false;

    private string currentState;        // state last requested (empty = none)
    private bool warnedMissingState;    // only warn once about a missing state name

    /// <summary>
    /// Resolves the minigame and Animator, subscribes to the minigame events,
    /// and returns the rod to its rest pose.
    /// </summary>
    private void Start()
    {
        ResolveReferences();
        Subscribe();
        PlayIdle();
    }

    /// <summary>Unsubscribes from the minigame events so destroyed objects are not called.</summary>
    private void OnDestroy()
    {
        if (minigame == null) return;

        minigame.Started -= OnStarted;
        minigame.CastChargeStarted -= OnCastChargeStarted;
        minigame.CastRequested -= OnCastRequested;
        minigame.CastCompleted -= OnCastCompleted;
        minigame.ReelPerformed -= OnReelPerformed;
        minigame.FishCaught -= OnFishCaught;
        minigame.FishEscaped -= OnFishEscaped;
        minigame.ResultShown -= OnResultShown;
        minigame.Ended -= OnEnded;
    }

    /// <summary>Finds the minigame and Animator using the Inspector fields first, then scene/search fallbacks.</summary>
    private void ResolveReferences()
    {
        if (minigame == null) minigame = FindAnyObjectByType<FishingMinigame>();

        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            FishingRodHandler handler = FindAnyObjectByType<FishingRodHandler>();
            if (handler != null && handler.RodTransform != null)
            {
                animator = handler.RodTransform.GetComponentInChildren<Animator>(true);
            }
        }

        if (animator != null) animator.applyRootMotion = false;

        if (minigame == null)
        {
            Debug.LogWarning("[FishingRodAnimator] No FishingMinigame in scene - rod animation disabled.");
        }
        if (animator == null)
        {
            Debug.LogWarning("[FishingRodAnimator] No Animator found on the rod - rod animation disabled.");
        }
    }

    /// <summary>Subscribes to every phase event the rod reacts to.</summary>
    private void Subscribe()
    {
        if (minigame == null) return;

        minigame.Started += OnStarted;
        minigame.CastChargeStarted += OnCastChargeStarted;
        minigame.CastRequested += OnCastRequested;
        minigame.CastCompleted += OnCastCompleted;
        minigame.ReelPerformed += OnReelPerformed;
        minigame.FishCaught += OnFishCaught;
        minigame.FishEscaped += OnFishEscaped;
        minigame.ResultShown += OnResultShown;
        minigame.Ended += OnEnded;
    }

    #region Cast sequencing (charge -> cast)

    /// <summary>Session start: the rod waits in its rest pose until the player charges.</summary>
    private void OnStarted() => PlayIdle();

    /// <summary>Cast input down: the player is charging, so play the charge state.</summary>
    private void OnCastChargeStarted() => PlayCharge();

    /// <summary>Cast released: the actual throw begins, so play the cast state.</summary>
    private void OnCastRequested(float power) => PlayCast();

    /// <summary>Bobber landed: the casting window is over, so return to the rest pose.</summary>
    private void OnCastCompleted()
    {
        if (currentState == chargeState || currentState == castState) PlayIdle();
    }

    /// <summary>Plays the charge state while the cast input is held (loops if its clip has Loop Time on).</summary>
    public void PlayCharge() => PlayState(chargeState);

    /// <summary>Plays the cast state when the cast is released (loops if its clip has Loop Time on).</summary>
    public void PlayCast() => PlayState(castState);

    #endregion

    #region Reeling

    /// <summary>First counted reel press (the fight starts): play the reel state.</summary>
    private void OnReelPerformed()
    {
        if (restartReelPerPress) PlayReel();
        else if (!ReelIsPlaying()) PlayReel();
    }

    /// <summary>Fish landed: keep reeling while it travels up the line to the player; the confirmation stops it.</summary>
    private void OnFishCaught(string fishName)
    {
        if (!ReelIsPlaying()) PlayReel();
    }

    /// <summary>Fish escaped: the fight is over.</summary>
    private void OnFishEscaped() => PlayIdle();

    /// <summary>Catch confirmation appeared: the fish reached the player, so stop reeling.</summary>
    private void OnResultShown() => PlayIdle();

    /// <summary>Plays the reel state for the duration of the fight/travel (loops if its clip has Loop Time on).</summary>
    public void PlayReel() => PlayState(reelState);

    /// <summary>True while the reel state is on screen and still running, looping, or transitioning into it.</summary>
    private bool ReelIsPlaying()
    {
        if (animator == null) return false;
        if (animator.IsInTransition(0)) return true;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(reelState)) return false;
        if (info.normalizedTime < 1f) return true;

        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        return clips.Length > 0 && clips[0].clip != null && clips[0].clip.isLooping;
    }

    #endregion

    /// <summary>Session ended (confirm, timeout, or walking away): reset the rod.</summary>
    private void OnEnded() => PlayIdle();

    /// <summary>Returns to the rest state; holds the last pose when no idle state is configured.</summary>
    public void PlayIdle()
    {
        if (string.IsNullOrEmpty(idleState))
        {
            currentState = null;
            return;
        }
        PlayState(idleState);
    }

    /// <summary>Plays a state by name on layer 0, skipping (with one warning) when it does not exist.</summary>
    private void PlayState(string stateName)
    {
        if (animator == null || string.IsNullOrEmpty(stateName)) return;

        int hash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, hash))
        {
            if (!warnedMissingState)
            {
                Debug.LogWarning($"[FishingRodAnimator] Animator has no state '{stateName}' on layer 0.");
                warnedMissingState = true;
            }
            return;
        }

        animator.Play(hash, 0, 0f);
        currentState = stateName;
    }
}
