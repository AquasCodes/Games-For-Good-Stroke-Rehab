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

    [Header("Input")]
    [Tooltip("PlayerControls asset (Movement map). Falls back to legacy Input.GetAxis if not assigned.")]
    [SerializeField] private InputActionAsset inputActions;

    private CharacterController controller;
    private Vector3 velocity;
    private InputAction moveAction;

    /// <summary>When false, movement input is ignored (gravity still applies).</summary>
    public bool InputEnabled { get; set; } = true;

    /// <summary>Clears accumulated gravity velocity (e.g. after teleporting or being held by a minigame).</summary>
    public void ResetVerticalVelocity()
    {
        velocity.y = 0f;
    }

    public static PlayerController Instance { get; private set; }
    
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
            return;
        }

        // Ground check to reset vertical velocity
        if (controller.isGrounded && velocity.y < 0)
        {
            velocity.y = -2f;
        }

        // New Input System (Movement/Move): WASD, arrows, gamepad stick.
        // Falls back to legacy axes if no asset is assigned.
        Vector2 input = GetMoveInput();
        if (!InputEnabled) input = Vector2.zero;

        Vector3 moveDirection = transform.right * input.x + transform.forward * input.y;
        controller.Move(moveDirection * (moveSpeed * Time.deltaTime));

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