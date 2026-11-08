using System.Collections;
using UnityEngine;

/// <summary>
/// Small arrival "cutscene": walks the player from wherever the SpawnPoint put
/// them to an end marker (e.g., the dock trigger), with player input disabled,
/// then hands control back. Place it under the cable car (or any scene object);
/// it finds the player automatically.
/// </summary>
public class ArrivalWalk : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The player to move. Leave empty to auto-find the Player tag / PlayerController.")]
    [SerializeField] private Transform player;

    [Tooltip("Where the player should walk to. Drag a scene marker here.")]
    [SerializeField] private Transform endPoint;

    [Header("Walk")]
    [Tooltip("Walking speed during the intro (m/s).")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 2.2f;

    [Tooltip("How fast the player turns toward the destination (degrees/second).")]
    [SerializeField, Min(0f)] private float turnSpeed = 360f;

    [Tooltip("Distance from the end marker at which the walk stops.")]
    [SerializeField, Min(0.05f)] private float arriveDistance = 0.4f;

    [Tooltip("Seconds to wait after the spawn point has placed the player.")]
    [SerializeField, Min(0f)] private float startDelay = 0.3f;

    [Tooltip("Gravity used while scripted-walking (keeps the player grounded).")]
    [SerializeField] private float gravity = -9.81f;

    [Header("Options")]
    [Tooltip("Play automatically when the scene starts.")]
    [SerializeField] private bool playOnStart = true;

    [Tooltip("Hand control back to the player when the walk finishes.")]
    [SerializeField] private bool restoreControlOnArrival = true;

    private CharacterController controller;
    private PlayerController playerController;
    private MouseLook mouseLook;
    private Rigidbody body;
    private bool bodyWasKinematic;
    private bool bodyUsedGravity;
    private bool bodyFrozen;
    private float verticalVelocity;
    private Coroutine walkRoutine;

    public bool IsWalking => walkRoutine != null;

    private void Awake()
    {
        if (!playOnStart) return;

        // Freeze the player's Rigidbody before the first physics step so it
        // cannot fall while the spawn point/intro delay plays out.
        ResolveReferences();
        FreezeBody();
    }

    private void Start()
    {
        if (playOnStart) Play();
    }

    [ContextMenu("Play Arrival Walk")]
    public void Play()
    {
        if (walkRoutine != null) StopCoroutine(walkRoutine);
        walkRoutine = StartCoroutine(WalkRoutine());
    }

    private void ResolveReferences()
    {
        if (playerController == null)
        {
            playerController = PlayerController.Instance;
            if (playerController != null) player = playerController.transform;
        }

        if (player == null)
        {
            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) player = tagged.transform;
        }

        if (player == null)
        {
            playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null) player = playerController.transform;
        }

        if (player == null) return;

        if (playerController == null) playerController = player.GetComponent<PlayerController>();
        if (controller == null) controller = player.GetComponent<CharacterController>();
        if (mouseLook == null) mouseLook = player.GetComponentInChildren<MouseLook>();
        if (body == null) body = player.GetComponent<Rigidbody>();

        // Prefab-friendly fallback: find the consistently named end marker.
        if (endPoint == null)
        {
            GameObject end = GameObject.Find("ArrivalWalkEnd");
            if (end != null) endPoint = end.transform;
        }
    }

    /// <summary>Stops an attached non-kinematic Rigidbody from pulling the player down mid-intro.</summary>
    private void FreezeBody()
    {
        if (body == null || bodyFrozen) return;

        bodyWasKinematic = body.isKinematic;
        bodyUsedGravity = body.useGravity;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.useGravity = false;
        body.isKinematic = true;
        bodyFrozen = true;
    }

    private void RestoreBody()
    {
        if (body == null || !bodyFrozen) return;

        body.isKinematic = bodyWasKinematic;
        body.useGravity = bodyUsedGravity;
        bodyFrozen = false;
    }

    private IEnumerator WalkRoutine()
    {
        ResolveReferences();

        if (player == null)
        {
            Debug.LogWarning("[ArrivalWalk] Could not find the player - walk skipped.");
            walkRoutine = null;
            yield break;
        }
        if (endPoint == null)
        {
            Debug.LogWarning("[ArrivalWalk] No end point assigned (or ArrivalWalkEnd marker found) - walk skipped.");
            walkRoutine = null;
            yield break;
        }

        // Freeze physics and ignore input, but keep PlayerController running so
        // its gravity/grounding still applies during the delay.
        FreezeBody();
        if (playerController != null) playerController.InputEnabled = false;

        // Wait one frame so SpawnPoint.Start has positioned the player.
        yield return null;

        ResolveReferences();

        if (player == null || endPoint == null)
        {
            RestoreAfterIntro(force: true);
            walkRoutine = null;
            yield break;
        }

        if (mouseLook != null) mouseLook.enabled = false;

        if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);

        // Take over movement from here.
        if (playerController != null) playerController.enabled = false;
        verticalVelocity = 0f;

        while (true)
        {
            Vector3 toTarget = endPoint.position - player.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= arriveDistance) break;

            Vector3 direction = toTarget / distance;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
                player.rotation = Quaternion.RotateTowards(player.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            if (controller != null && controller.enabled)
            {
                if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
                verticalVelocity += gravity * Time.deltaTime;

                Vector3 motion = direction * (walkSpeed * Time.deltaTime);
                motion.y = verticalVelocity * Time.deltaTime;
                controller.Move(motion);
            }
            else
            {
                player.position += direction * (walkSpeed * Time.deltaTime);
            }

            yield return null;
        }

        RestoreAfterIntro();
        walkRoutine = null;
    }

    private void RestoreAfterIntro(bool force = false)
    {
        if (!force && !restoreControlOnArrival) return;

        RestoreBody();

        if (playerController != null)
        {
            playerController.enabled = true;
            playerController.InputEnabled = true;
            playerController.ResetVerticalVelocity();
        }
        if (mouseLook != null) mouseLook.enabled = true;
    }

    private void OnDrawGizmosSelected()
    {
        if (player != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(player.position, 0.35f);
        }

        if (endPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(endPoint.position, 0.35f);
            if (player != null) Gizmos.DrawLine(player.position, endPoint.position);
        }
    }
}
