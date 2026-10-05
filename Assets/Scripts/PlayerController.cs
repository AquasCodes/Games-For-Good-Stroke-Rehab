using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 3.0f;
    [SerializeField] private float gravity = -9.81f;

    private CharacterController controller;
    private Vector3 velocity;

    /// <summary>When false, movement input is ignored (gravity still applies).</summary>
    public bool InputEnabled { get; set; } = true;

    public static PlayerController Instance { get; private set; }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Instance = this;
    }

    private void Update()
    {
        // Ground check to reset vertical velocity
        if (controller.isGrounded && velocity.y < 0)
        {   
            velocity.y = -2f;
        }

        // Standard Button/Axis Inputs (WASD / Arrow Keys / Controller Stick)
        float horizontal = InputEnabled ? Input.GetAxis("Horizontal") : 0f;
        float vertical = InputEnabled ? Input.GetAxis("Vertical") : 0f;

        Vector3 moveDirection = transform.right * horizontal + transform.forward * vertical;
        controller.Move(moveDirection * moveSpeed * Time.deltaTime);

        // Apply basic gravity
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}