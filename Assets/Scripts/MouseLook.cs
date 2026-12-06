using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("Sensitivity Settings")]
    [SerializeField] private float mouseSensitivity = 150f;

    [Header("Player Body Reference")]
    [Tooltip("Drag the parent Player capsule object here.")]
    [SerializeField] private Transform playerBody;

    [Header("Input")]
    [Tooltip("PlayerControls asset (Movement/Look). Falls back to legacy Input axes if not assigned.")]
    [SerializeField] private InputActionAsset inputActions;

    private InputAction lookAction;
    private float xRotation = 0f;
    private float pitchOffset = 0f;

    private PlayerController playerController;

    /// <summary>Extra pitch applied on top of look control (positive looks down).</summary>
    public float PitchOffset => pitchOffset;

    public void ResetPitch()
    {
        xRotation = 0f;
        transform.localRotation = Quaternion.Euler(pitchOffset, 0f, 0f);
    }

    /// <summary>
    /// Applies an extra pitch offset (positive looks down) without fighting the
    /// normal mouse/Captury look control. Use 0 to restore the neutral pitch.
    /// </summary>
    public void SetPitchOffset(float degrees)
    {
        pitchOffset = Mathf.Clamp(degrees, -80f, 80f);
        transform.localRotation = Quaternion.Euler(Mathf.Clamp(xRotation + pitchOffset, -80f, 80f), 0f, 0f);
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

        xRotation = Mathf.Clamp(pitch - pitchOffset, -80f, 80f);

        if (playerBody != null)
        {
            // Re-compose the yaw on the body and reset the camera to pitch-only
            playerBody.rotation = bodyRot * Quaternion.Euler(0f, yaw, 0f);
        }
        transform.localRotation = Quaternion.Euler(Mathf.Clamp(xRotation + pitchOffset, -80f, 80f), 0f, 0f);
    }

    private void Awake()
    {
        GameObject parent = gameObject.transform.parent.gameObject;
        playerController = parent.GetComponent<PlayerController>();
        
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
        Vector2 mouseDelta = GetMouseMovement();

        // Vertical pitch (Up/Down) — clamped to avoid flipping upside down
        xRotation -= mouseDelta.y;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);

        // Lock vertical rotation to just look straight forward in captury mode
        if (UserBodyInterface.GetInstance().inputMode == UserBodyInterface.InputModes.Captury) xRotation = 0f;
        
        // Apply vertical rotation to camera
        transform.localRotation = Quaternion.Euler(Mathf.Clamp(xRotation + pitchOffset, -80f, 80f), 0f, 0f);

        // Rotate the player body horizontally (Left/Right)
        if (playerBody != null)
        {
            playerBody.Rotate(Vector3.up * mouseDelta.x);
        }
    }

    private bool hasFoundLimbs = false;

    private GameObject upperBack;
    private GameObject hips;
    
    private Vector2 GetMouseMovement()
    {
        if (UserBodyInterface.GetInstance().inputMode == UserBodyInterface.InputModes.MouseAndKeyboard)
        {
            Vector2 mouseDelta = Vector2.zero;
            if (lookAction != null && lookAction.enabled)
            {
                // New Input System: Mouse/delta drives Look. Mouse delta is per-frame
                // (already frame-relative), so it is NOT multiplied by Time.deltaTime.
                Vector2 delta = lookAction.ReadValue<Vector2>();
                mouseDelta.x = delta.x * mouseSensitivity * 0.1f;
                mouseDelta.y = delta.y * mouseSensitivity * 0.1f;
            }
            else
            {
                // Legacy fallback (previous behavior)
                mouseDelta.x = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
                mouseDelta.y = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;
            }
            
            return mouseDelta;
        }
        else
        {
            var body = UserBodyInterface.GetBodyObject();

            if (body)
            {
                if (!hasFoundLimbs)
                {
                    upperBack = UserBodyInterface.GetLimb("Spine4");
                    hips = UserBodyInterface.GetLimb("Hips");
                }
                
                Vector3 spineDirection = (upperBack.transform.position - hips.transform.position).normalized;
                float uprightness = Vector3.Dot(spineDirection, Vector3.up);
                if (uprightness < 0.975f)
                {
                    float dir = upperBack.transform.position.x > hips.transform.position.x ? 1f : -1f;
                    return new Vector2(dir, 0) * (Time.deltaTime * 17.5f);
                }
            }
            
            return Vector2.zero;
        }
    }
}