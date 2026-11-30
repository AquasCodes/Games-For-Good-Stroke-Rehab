using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public enum InputModes
    {
        MouseAndKeyboard,
        Captury
    }
    
    [Header("Input Mode")]
    [SerializeField] public InputModes inputMode = InputModes.MouseAndKeyboard;
    
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 3.0f;
    [SerializeField] private float gravity = -9.81f;

    [Tooltip("Seconds to reach full walk speed when starting (lower = snappier).")]
    [SerializeField, Min(0.01f)] private float accelerationTime = 0.15f;

    [Tooltip("Seconds to come to a stop after releasing input (lower = less glide).")]
    [SerializeField, Min(0.01f)] private float decelerationTime = 0.12f;

    [Tooltip("Stick/axis dead zone below which the player is treated as not moving.")]
    [SerializeField, Range(0f, 0.5f)] private float inputDeadZone = 0.1f;

    [Header("Input")]
    [Tooltip("PlayerControls asset (Movement map). Falls back to legacy Input.GetAxis if not assigned.")]
    [SerializeField] private InputActionAsset inputActions;

    private CharacterController controller;
    private Vector3 velocity;
    private float currentSpeed;
    private Vector3 moveDirection;
    private InputAction moveAction;

    /// <summary>When false, movement input is ignored (gravity still applies).</summary>
    public bool InputEnabled { get; set; } = true;

    /// <summary>Clears accumulated gravity velocity (e.g. after teleporting or being held by a minigame).</summary>
    public void ResetVerticalVelocity()
    {
        velocity.y = 0f;
    }

    public static PlayerController Instance { get; private set; }

    /// <summary>
    /// True when the game is reading motion from Captury instead of mouse/keyboard.
    /// Used to suppress keyboard prompts (a gesture hint will replace them later).
    /// </summary>
    public static bool IsCapturyMode => Instance != null && Instance.inputMode == InputModes.Captury;
    
    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Instance = this;

        if (inputActions != null)
        {
            InputActionMap map = inputActions.FindActionMap("Movement", true);
            moveAction = map.FindAction("Move", true);
        }
    }

    private void OnEnable()
    {
        moveAction?.Enable();
    }

    private void OnDisable()
    {
        moveAction?.Disable();
    }

    private void Update()
    {
        // Skip movement while the controller is disabled externally (e.g. the
        // climbing minigame holds the player); velocity is reset on re-enable.
        if (!controller.enabled)
        {
            currentSpeed = 0f;
            return;
        }

        // Ground check to reset vertical velocity
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        // New Input System (Movement/Move): WASD and arrow keys.
        // Falls back to legacy axes if no asset is assigned.
        Vector2 input = GetMoveInput();
        if (!InputEnabled) input = Vector2.zero;
        if (input.sqrMagnitude < inputDeadZone * inputDeadZone) input = Vector2.zero;

        // Direction changes instantly with the input; only the SPEED eases in/out.
        // This keeps walking grounded instead of skating through turns.
        Vector3 direction = transform.right * input.x + transform.forward * input.y;
        float inputMagnitude = Mathf.Clamp01(direction.magnitude);
        if (inputMagnitude > 0.0001f) moveDirection = direction / direction.magnitude;

        float targetSpeed = inputMagnitude * moveSpeed;
        float rate = targetSpeed > currentSpeed
            ? moveSpeed / Mathf.Max(0.01f, accelerationTime)
            : moveSpeed / Mathf.Max(0.01f, decelerationTime);
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * Time.deltaTime);

        if (currentSpeed > 0.0001f && moveDirection.sqrMagnitude > 0.0001f)
        {
            controller.Move(moveDirection * (currentSpeed * Time.deltaTime));
        }

        // Apply basic gravity
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
    
    private bool hasFoundLimbs = false;

    private GameObject hips;
    private GameObject lFoot;
    private GameObject rFoot;
    
    private Vector2 GetMoveInput()
    {
        if (inputMode == InputModes.MouseAndKeyboard)
        {
            return moveAction != null && moveAction.enabled
                ? moveAction.ReadValue<Vector2>()
                : new Vector2(
                    InputEnabled ? Input.GetAxis("Horizontal") : 0f,
                    InputEnabled ? Input.GetAxis("Vertical") : 0f);
        }
        else
        {
            var body = UserBodyInterface.GetBodyObject();

            if (body)
            {
                if (!hasFoundLimbs)
                {
                    hips = UserBodyInterface.GetLimb("Hips");
                    lFoot = UserBodyInterface.GetLimb("LeftFoot");
                    rFoot = UserBodyInterface.GetLimb("RightFoot");
                }
                
                // Left Leg Forward
                Vector3 toLFoot = (lFoot.transform.position - hips.transform.position).normalized;
                float lDot = Vector3.Dot(toLFoot, Vector3.down);
                if (lDot < 0.96 && lFoot.transform.position.z - hips.transform.position.z > 0.1f) return new Vector2(0f, 1f);
                
                // Right Leg Forward
                Vector3 toRFoot = (rFoot.transform.position - hips.transform.position).normalized;
                float rDot = Vector3.Dot(toRFoot, Vector3.down);
                if (rDot < 0.96 && rFoot.transform.position.z - hips.transform.position.z > 0.1f) return new Vector2(0f, 1f);
            }

            return new Vector2(0f, 0f);
        }
    }
}