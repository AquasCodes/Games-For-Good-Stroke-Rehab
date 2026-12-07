using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Small arrival "cutscene": holds the player in the cable car until a Get Up
/// input is received (Space via ArrivalWalkInputReader, or ArrivalWalk.GetUp()
/// from a captury gesture), then walks them from wherever the SpawnPoint put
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

    [Tooltip("Optional intermediate nodes walked through, in order, before the final End Point. " +
             "Leave empty for the original single-destination walk (scenes that do not use routes).")]
    [SerializeField] private Transform[] waypoints;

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

    [Header("Get Up (Cutscene Start)")]
    [Tooltip("Wait for the Get Up input ([Space] via ArrivalWalkInputReader) before the scripted walk begins. " +
             "Captury gestures can call ArrivalWalk.GetUp() instead.")]
    [SerializeField] private bool waitForGetUp = true;

    [Tooltip("Optional prompt panel shown while waiting for Get Up. Left empty, a simple screen-space prompt is built at runtime.")]
    [SerializeField] private GameObject getUpPrompt;

    [Tooltip("Message shown by the auto-built Get Up prompt when no panel is assigned.")]
    [SerializeField] private string getUpPromptMessage = "Press Space to get up";

    [Header("Seated Camera")]
    [Tooltip("Lower the first-person camera while waiting to get up so the player looks seated.")]
    [SerializeField] private bool lowerCameraWhileSeated = true;

    [Tooltip("How far down (in camera-local units) to lower the camera while seated.")]
    [SerializeField, Min(0f)] private float seatedCameraDrop = 0.35f;

    [Tooltip("Seconds to lower the camera into the seated pose and raise it again on get up.")]
    [SerializeField, Min(0f)] private float seatedCameraMoveTime = 0.3f;

    private CharacterController controller;
    private PlayerController playerController;
    private Transform cameraTransform;
    private Vector3 standingCameraLocalPosition;
    private bool standingCameraPoseCaptured;
    private Rigidbody body;
    private bool bodyWasKinematic;
    private bool bodyUsedGravity;
    private bool bodyFrozen;
    private float verticalVelocity;
    private Coroutine walkRoutine;
    private bool waitingForGetUp;
    private bool getUpRequested;
    private GameObject autoGetUpPrompt;

    public bool IsWalking => walkRoutine != null && !waitingForGetUp;
    public bool IsWaitingForGetUp => waitingForGetUp;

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

    private void Update() => HandleCaptury();
    
    [ContextMenu("Play Arrival Walk")]
    public void Play()
    {
        if (walkRoutine != null) StopCoroutine(walkRoutine);
        waitingForGetUp = false;
        getUpRequested = false;
        HideGetUpPrompt();
        RestoreCameraInstant();
        walkRoutine = StartCoroutine(WalkRoutine());
    }

    /// <summary>
    /// Stands the player up so the scripted walk can begin. Called by
    /// ArrivalWalkInputReader ([Space]) and available for captury gestures.
    /// </summary>
    public void GetUp()
    {
        getUpRequested = true;
        waitingForGetUp = false;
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
        if (cameraTransform == null)
        {
            PlayerCamera.TryGetTransform(out cameraTransform);
            if (cameraTransform == null)
            {
                Camera cam = player.GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }
        }
        if (cameraTransform != null && !standingCameraPoseCaptured)
        {
            standingCameraLocalPosition = cameraTransform.localPosition;
            standingCameraPoseCaptured = true;
        }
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

    /// <summary>Lowers the first-person camera into the seated pose.</summary>
    private IEnumerator LowerCameraForSeat()
    {
        if (!lowerCameraWhileSeated || cameraTransform == null || !standingCameraPoseCaptured) yield break;

        Vector3 seated = standingCameraLocalPosition;
        seated.y -= seatedCameraDrop;
        yield return MoveCameraLocalPosition(seated, seatedCameraMoveTime);
    }

    /// <summary>Raises the camera back to the standing pose after get up.</summary>
    private IEnumerator RestoreCameraAfterStand()
    {
        if (cameraTransform == null || !standingCameraPoseCaptured) yield break;
        yield return MoveCameraLocalPosition(standingCameraLocalPosition, seatedCameraMoveTime);
    }

    /// <summary>Restores the standing camera pose immediately (used on abort or replay).</summary>
    private void RestoreCameraInstant()
    {
        if (cameraTransform == null || !standingCameraPoseCaptured) return;
        cameraTransform.localPosition = standingCameraLocalPosition;
    }

    /// <summary>Smoothly moves the camera's local position to a target pose.</summary>
    private IEnumerator MoveCameraLocalPosition(Vector3 target, float duration)
    {
        if (cameraTransform == null) yield break;

        Vector3 from = cameraTransform.localPosition;
        if (duration <= 0f)
        {
            cameraTransform.localPosition = target;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            cameraTransform.localPosition = Vector3.LerpUnclamped(from, target, t);
            yield return null;
        }
        cameraTransform.localPosition = target;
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
        // its gravity/grounding still applies while SpawnPoint positions the player.
        FreezeBody();
        PlayerSessionControl.HoldControl(this, PlayerSessionControl.Control.Movement);

        // Wait one frame so SpawnPoint.Start has positioned the player.
        yield return null;

        ResolveReferences();

        if (player == null || endPoint == null)
        {
            RestoreAfterIntro(force: true);
            walkRoutine = null;
            yield break;
        }

        // Stay seated until the player gets up (keyboard, UI, or captury gesture).
        if (waitForGetUp)
        {
            waitingForGetUp = true;
            ShowGetUpPrompt();

            // Hold them in the seat: no gravity/movement while waiting.
            if (playerController != null) playerController.enabled = false;

            // Settle into the lower, seated camera pose.
            yield return LowerCameraForSeat();

            while (waitingForGetUp && !getUpRequested)
            {
                // Safety net for when ArrivalWalkInputReader/its input asset is not
                // present yet (e.g., a scene using an older prefab instance).
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) GetUp();
                yield return null;
            }

            waitingForGetUp = false;
            HideGetUpPrompt();

            // Stand back up before the walk begins.
            yield return RestoreCameraAfterStand();
        }
        getUpRequested = false;

        PlayerSessionControl.HoldControl(this, PlayerSessionControl.Control.Look);

        if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);

        // Take over movement from here.
        if (playerController != null) playerController.enabled = false;
        verticalVelocity = 0f;

        // Walk through any intermediate route nodes first, then finish at the end point.
        if (waypoints != null)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                yield return WalkTo(waypoints[i]);
            }
        }

        yield return WalkTo(endPoint);

        RestoreAfterIntro();
        walkRoutine = null;
    }

    /// <summary>Walks the player toward a single target and returns once arriveDistance is reached.</summary>
    private IEnumerator WalkTo(Transform target)
    {
        if (target == null) yield break;

        while (true)
        {
            Vector3 toTarget = target.position - player.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance <= arriveDistance) yield break;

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
    }

    private void RestoreAfterIntro(bool force = false)
    {
        if (!force && !restoreControlOnArrival) return;

        RestoreCameraInstant();
        RestoreBody();

        if (playerController != null) playerController.enabled = true;

        // Release movement/look (resets vertical velocity when movement comes back).
        PlayerSessionControl.ReleaseAll(this);
    }

    /// <summary>Shows the assigned prompt panel, or builds a simple runtime one when none is assigned.</summary>
    private void ShowGetUpPrompt()
    {
        // Captury gets up by gesture; hide the keyboard prompt until a gesture hint
        // replaces it (the space-key fallback in the coroutine still works).
        if (PlayerController.IsCapturyMode) return;

        GameObject prompt = getUpPrompt;
        if (prompt == null)
        {
            BuildDefaultGetUpPrompt();
            prompt = autoGetUpPrompt;
        }
        if (prompt != null) prompt.SetActive(true);
    }

    /// <summary>Hides both the assigned and the auto-built prompt.</summary>
    private void HideGetUpPrompt()
    {
        if (getUpPrompt != null) getUpPrompt.SetActive(false);
        if (autoGetUpPrompt != null) autoGetUpPrompt.SetActive(false);
    }

    /// <summary>Builds the fallback "get up" prompt while the player is seated in the cable car.</summary>
    private void BuildDefaultGetUpPrompt()
    {
        if (autoGetUpPrompt != null) return;

        autoGetUpPrompt = UIFactory.CreatePrompt(
            "ArrivalGetUpPromptUI",
            getUpPromptMessage,
            30,
            new Vector2(0.5f, 0.18f),
            new Vector2(900f, 60f),
            sortingOrder: 100);
        autoGetUpPrompt.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        if (player != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(player.position, 0.35f);
        }

        Vector3 previous = player != null ? player.position : transform.position;

        if (waypoints != null)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform waypoint = waypoints[i];
                if (waypoint == null) continue;

                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(waypoint.position, 0.25f);
                Gizmos.DrawLine(previous, waypoint.position);
                previous = waypoint.position;
            }
        }

        if (endPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(endPoint.position, 0.35f);
            Gizmos.DrawLine(previous, endPoint.position);
        }
    }

    private bool hasFoundLimbs = false;
    
    private GameObject rightKnee;
    private GameObject leftKnee;
    private GameObject hip;

    private GameObject rightWrist;
    private GameObject leftWrist;

    private bool sitting = false;
    
    private void HandleCaptury()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rightKnee = UserBodyInterface.GetLimb("RightLeg");
                leftKnee = UserBodyInterface.GetLimb("LeftLeg");
                hip = UserBodyInterface.GetLimb("Hips");
            }

            float rightKneeSeparation = Mathf.Abs(hip.transform.position.y - rightKnee.transform.position.y);
            float leftKneeSeparation = Mathf.Abs(hip.transform.position.y - leftKnee.transform.position.y);
            
            if (sitting)
            {
                if (rightKneeSeparation > 0.35f && leftKneeSeparation > 0.35f)
                {
                    sitting = false;
                    GetUp();
                }
            }
            else
            {
                if (rightKneeSeparation < 0.3f && leftKneeSeparation < 0.3f)
                {
                    sitting = true;
                }
            }
        }
    }
}
