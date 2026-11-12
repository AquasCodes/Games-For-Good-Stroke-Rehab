using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the ArrivalControls "Arrival/GetUp" action and tells ArrivalWalk to
/// stand the player up. Captury gestures can call RequestGetUp() from the same
/// place the keyboard path does.
/// </summary>
public class ArrivalWalkInputReader : MonoBehaviour
{
    // The ArrivalControls input asset containing the "Arrival" action map
    [Header("Asset")] [SerializeField] private InputActionAsset inputActions;

    // ArrivalWalk that waits for the Get Up input; auto-found when empty
    [Header("Target")]
    [Tooltip("ArrivalWalk that waits for the Get Up input. Auto-found in the scene when empty.")]
    [SerializeField]
    private ArrivalWalk arrivalWalk;

    // Prints each action to the console when enabled (debugging)
    [Header("Debug")] [SerializeField] private bool logActions;

    // The "Arrival" map's GetUp action, found in Awake
    private InputAction getUpAction;

    /// <summary>Finds the "Arrival" action map and its GetUp action once.</summary>
    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogWarning($"{name}: no InputActionAsset assigned on ArrivalWalkInputReader.");
            enabled = false;
            return;
        }

        InputActionMap map = inputActions.FindActionMap("Arrival", true);
        getUpAction = map.FindAction("GetUp", true);

        if (arrivalWalk == null) arrivalWalk = FindAnyObjectByType<ArrivalWalk>();
    }

    /// <summary>Enables the Arrival map and hooks the GetUp callback for this reader's lifetime.</summary>
    private void OnEnable()
    {
        if (getUpAction == null) return;

        getUpAction.performed += OnGetUp;
        inputActions.Enable();
    }

    /// <summary>Unhooks the callback and disables the map so nothing fires while inactive.</summary>
    private void OnDisable()
    {
        if (getUpAction == null) return;

        getUpAction.performed -= OnGetUp;
        inputActions.Disable();
    }

    /// <summary>"Get Up" action ([Space]): asks the arrival walk to stand the player up.</summary>
    private void OnGetUp(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[ArrivalInput] GetUp");
        RequestGetUp();
    }

    /// <summary>
    /// Requests the get-up transition. Hook a captury gesture here to replace or
    /// complement the keyboard binding without touching ArrivalWalk.
    /// </summary>
    public void RequestGetUp()
    {
        if (arrivalWalk == null) arrivalWalk = FindAnyObjectByType<ArrivalWalk>();
        if (arrivalWalk != null) arrivalWalk.GetUp();
    }
}
