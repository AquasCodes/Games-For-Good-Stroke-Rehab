using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the FishingControls action map and forwards button presses to FishingMinigame.
/// Replace bindings with motion-control gestures here (or via rebinding) later.
/// </summary>
public class FishingInputReader : MonoBehaviour
{
    [Header("Asset")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("Target")]
    [Tooltip("Optional: FishingTrigger that receives the Start action. " +
             "Other actions resolve a FishingMinigame via the trigger or by scene search.")]
    [SerializeField] private FishingTrigger trigger;

    [Header("Debug")]
    [SerializeField] private bool logActions;

    private InputAction startAction, castAction, reelAction, confirmAction;
    private FishingMinigame cachedMinigame;

    public event Action StartPressed;
    public event Action CastPressed;
    public event Action ReelPressed;
    public event Action ConfirmPressed;

    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogWarning($"{name}: no InputActionAsset assigned on FishingInputReader.");
            enabled = false;
            return;
        }

        InputActionMap map = inputActions.FindActionMap("Fishing", true);
        startAction = map.FindAction("Start", true);
        castAction = map.FindAction("Cast", true);
        reelAction = map.FindAction("Reel", true);
        confirmAction = map.FindAction("Confirm", true);
    }

    private void OnEnable()
    {
        if (startAction == null) return;

        startAction.performed += OnStart;
        castAction.performed += OnCast;
        reelAction.performed += OnReel;
        reelAction.canceled += OnReelRelease;
        confirmAction.performed += OnConfirm;

        inputActions.Enable();
    }

    private void OnDisable()
    {
        if (startAction == null) return;

        startAction.performed -= OnStart;
        castAction.performed -= OnCast;
        reelAction.performed -= OnReel;
        reelAction.canceled -= OnReelRelease;
        confirmAction.performed -= OnConfirm;

        inputActions.Disable();
    }

    private void OnStart(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Start");
        StartPressed?.Invoke();

        FishingMinigame minigame = ResolveMinigame();
        if (minigame == null || minigame.IsPlaying) return;

        FishingTrigger t = trigger;
        if (t == null) t = FindAnyObjectByType<FishingTrigger>();

        if (t != null && t.PlayerInside)
        {
            minigame.StartMinigame();
        }
    }

    private void OnCast(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Cast");
        CastPressed?.Invoke();

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnCastInput();
    }

    private void OnReel(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Reel");
        ReelPressed?.Invoke();

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnReelInput();
    }

    private void OnReelRelease(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Reel release");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null) minigame.OnReelRelease();
    }

    private void OnConfirm(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Confirm");
        ConfirmPressed?.Invoke();

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnConfirmInput();
    }

    private FishingMinigame ResolveMinigame()
    {
        if (cachedMinigame != null) return cachedMinigame;
        if (trigger != null) cachedMinigame = trigger.Minigame;
        if (cachedMinigame == null) cachedMinigame = FindAnyObjectByType<FishingMinigame>();
        return cachedMinigame;
    }
}