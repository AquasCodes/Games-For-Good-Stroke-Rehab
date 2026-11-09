using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the ClimbingControls action map and forwards button presses to ClimbingMinigame.
/// Replace the number-key bindings with motion-control gestures here (or via
/// rebinding) later, same as FishingInputReader.
/// </summary>
public class ClimbingInputReader : MonoBehaviour
{
    // The ClimbingControls input asset containing the "Climbing" action map
    [Header("Asset")]
    [SerializeField] private InputActionAsset inputActions;

    // ClimbingTrigger that receives the Start action; ledge inputs resolve a
    // ClimbingMinigame via the trigger or by scene search
    [Header("Target")]
    [Tooltip("Optional: ClimbingTrigger that receives the Start action. " +
             "Ledge actions resolve a ClimbingMinigame via the trigger or by scene search.")]
    [SerializeField] private ClimbingTrigger trigger;

    // Prints each action to the console when enabled (debugging)
    [Header("Debug")]
    [SerializeField] private bool logActions;

    // The "Climbing" map's five actions, found in Awake
    private InputAction startAction;
    private InputAction[] laneActions;
    // Input routing target; resolved once via ResolveMinigame and reused
    private ClimbingMinigame cachedMinigame;

    /// <summary>Finds the "Climbing" action map and the Start/Ledge1-4 actions once.</summary>
    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogWarning($"{name}: no InputActionAsset assigned on ClimbingInputReader.");
            enabled = false;
            return;
        }

        InputActionMap map = inputActions.FindActionMap("Climbing", true);
        startAction = map.FindAction("Start", true);
        laneActions = new[]
        {
            map.FindAction("Ledge1", true),
            map.FindAction("Ledge2", true),
            map.FindAction("Ledge3", true),
            map.FindAction("Ledge4", true)
        };
    }

    /// <summary>Enables the Climbing map and hooks the action callbacks for this reader's lifetime.
    /// Lane actions count only on a fresh press edge: "started" counts it, and the
    /// reader re-arms on "canceled" (release) so release events never register.</summary>
    private void OnEnable()
    {
        if (startAction == null) return;

        startAction.performed += OnStart;
        foreach (InputAction ledge in laneActions)
        {
            ledge.started += OnLedgeStarted;
            ledge.canceled += OnLedgeCanceled;
        }

        inputActions.Enable();
    }

    /// <summary>Unhooks callbacks and disables the Climbing map so nothing fires while inactive.</summary>
    private void OnDisable()
    {
        if (startAction == null) return;

        startAction.performed -= OnStart;
        foreach (InputAction ledge in laneActions)
        {
            ledge.started -= OnLedgeStarted;
            ledge.canceled -= OnLedgeCanceled;
        }

        inputActions.Disable();
    }

    /// <summary>
    /// "Start" action ([E]): starts the minigame only if a trigger was resolved
    /// and the player is inside it.
    /// </summary>
    private void OnStart(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[ClimbingInput] Start");

        ClimbingMinigame minigame = ResolveMinigame();
        if (minigame == null || minigame.IsPlaying) return;

        ClimbingTrigger t = trigger;
        if (t == null) t = FindAnyObjectByType<ClimbingTrigger>();

        if (t == null)
        {
            Debug.LogWarning("[ClimbingInput] No ClimbingTrigger found in the scene.");
            return;
        }

        if (!t.PlayerInside)
        {
            Debug.LogWarning("[ClimbingInput] Start ignored: player is not inside the trigger zone.");
            return;
        }

        minigame.StartMinigame();
    }

    /// <summary>True between a lane press and its release; blocks release/repeat events from counting.</summary>
    private bool laneAwaitingRelease;

    /// <summary>Lane action press edge: counts the lane once, then blocks until the key is released.</summary>
    private void OnLedgeStarted(InputAction.CallbackContext ctx)
    {
        if (laneAwaitingRelease) return;
        laneAwaitingRelease = true;

        int lane = System.Array.IndexOf(laneActions, ctx.action);

        if (logActions) Debug.Log($"[ClimbingInput] {ctx.action.name}");

        ClimbingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnLaneInput(lane);
    }

    /// <summary>Lane action release edge: re-arms so the next press counts.</summary>
    private void OnLedgeCanceled(InputAction.CallbackContext _)
    {
        laneAwaitingRelease = false;
    }

    /// <summary>
    /// Returns the minigame to route inputs to: first via ClimbingTrigger.Minigame
    /// (cached after the first successful lookup), then a scene-wide search.
    /// </summary>
    private ClimbingMinigame ResolveMinigame()
    {
        if (cachedMinigame != null) return cachedMinigame;
        if (trigger != null) cachedMinigame = trigger.Minigame;
        if (cachedMinigame == null) cachedMinigame = FindAnyObjectByType<ClimbingMinigame>();
        return cachedMinigame;
    }
}