using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("Sensitivity Settings")]
    [SerializeField] private float mouseSensitivity = 150f;
    [Tooltip("Sensitivity multiplier for gamepad right-stick look.")]
    [SerializeField] private float gamepadLookSensitivity = 100f;

    [Header("Player Body Reference")]
    [Tooltip("Drag the parent Player capsule object here.")]
    [SerializeField] private Transform playerBody;

    [Header("Input")]
    [Tooltip("PlayerControls asset (Movement/Look). Falls back to legacy Input axes if not assigned.")]
    [SerializeField] private InputActionAsset inputActions;

    private InputAction lookAction;
    private float xRotation = 0f;

    public void ResetPitch()
    {
        xRotation = 0f;
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    /// <summary>
    /// Re-derives the look state from the transform's CURRENT orientation after
    /// anything else rotated the camera while this component was disabled (e.g.
    /// scripted pans). Folds the camera-local yaw/roll left behind by
    /// world-space pans back onto the player body, and keeps the camera's local
    /// rotation at the Euler(pitch, 0, 0) form this component maintains - so
    /// re-enabling never snaps the view back to a stale pose.
    /// </summary>
    public void SyncLookFromTransform()
    {
        Quaternion bodyRot = playerBody != null ? playerBody.rotation : transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        Quaternion localAim = Quaternion.Inverse(bodyRot) * transform.rotation;
        Vector3 euler = localAim.eulerAngles;
        float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        float yaw = euler.y > 180f ? euler.y - 360f : euler.y;

        xRotation = Mathf.Clamp(pitch, -80f, 80f);

        if (playerBody != null)
        {
            // Re-compose the yaw on the body and reset the camera to pitch-only
            playerBody.rotation = bodyRot * Quaternion.Euler(0f, yaw, 0f);
        }
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    private void Awake()
    {
        if (inputActions != null)
        {
            InputActionMap map = inputActions.FindActionMap("Movement", true);
            lookAction = map.FindAction("Look", true);
        }
    }

    private void OnEnable()
    {
        lookAction?.Enable();
    }

    private void OnDisable()
    {
        lookAction?.Disable();
    }

    private void Start()
    {
        // Lock and hide the cursor for smooth first-person control
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        float mouseX;
        float mouseY;

        if (lookAction != null && lookAction.enabled)
        {
            // New Input System: Mouse/delta drives Look. Mouse delta is per-frame
            // (already frame-relative), so it is NOT multiplied by Time.deltaTime.
            Vector2 delta = lookAction.ReadValue<Vector2>();
            mouseX = delta.x * mouseSensitivity * 0.1f;
            mouseY = delta.y * mouseSensitivity * 0.1f;

            // Gamepad right-stick look (additive)
            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 stick = gamepad.rightStick.ReadValue();
                if (stick.sqrMagnitude > 0.01f)
                {
                    mouseX += stick.x * gamepadLookSensitivity * Time.deltaTime;
                    mouseY += stick.y * gamepadLookSensitivity * Time.deltaTime;
                }
            }
        }
        else
        {
            // Legacy fallback (previous behavior)
            mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
            mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;
        }

        // Vertical pitch (Up/Down) — clamped to avoid flipping upside down
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);

        // Apply vertical rotation to camera
        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // Rotate the player body horizontally (Left/Right)
        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseX);
        }
    }
}