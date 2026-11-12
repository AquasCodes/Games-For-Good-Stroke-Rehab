using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Piano-tiles style rock-climbing minigame. When started, spawns a vertical
/// column of "ledges" above the climbing trigger zone, distributed across four
/// lanes with randomized placement. The player presses 1/2/3/4 to grab the
/// ledge in that lane; the lowest remaining ledge is always the current target.
/// Reaching the top of the route (grabbing every ledge) ends the session.
/// </summary>
public class ClimbingMinigame : MonoBehaviour
{
    private enum State
    {
        Idle,
        Preview,      // camera pans up the mountain and back; inputs blocked
        Playing,
        Result
    }

    [Header("Route Section 1")]
    // Transform marking where the route starts; ledges stack along its LOCAL Y
    [Tooltip("Empty object marking this section's spawn base. Ledges rise from this position, " +
             "stacking along its local Y direction, with lanes spread along its right axis. " +
             "Left empty, the trigger collider's top face is used.")]
    [SerializeField] private Transform spawnOrigin;

    // Ledges in section 1
    [Tooltip("Number of ledges spawned in this section. One grab per ledge.")]
    [SerializeField] private int ledgeCount = 10;

    // Horizontal (lane) gap between ledges: min/max spacing, randomized per section
    [Tooltip("Min/max spacing between the 4 lane columns (world units, along the origin's right axis). " +
             "Set the pair to -1 to spread lanes evenly across Lanes Width instead.")]
    [SerializeField] private Vector2 ledgeGapX = new Vector2(-1f, -1f);

    // Vertical gap between consecutive ledges
    [Tooltip("Min/max gap between consecutive ledges (world units, along the origin's local Y axis).")]
    [SerializeField] private Vector2 ledgeGapY = new Vector2(1f, 2f);

    // Scale multiplier for section 1's ledges
    [Tooltip("Scale multiplier for this section's ledges. 1 = unchanged. For placeholder cubes this multiplies Ledge Size.")]
    [SerializeField] private Vector3 ledgeScaleMultiplier = Vector3.one;

    [Header("Route Section 2")]
    // Optional second section: its own origin, ledges stack along ITS local Y direction
    [Tooltip("Optional: second route section - ledges continue the run from this origin, " +
             "stacking along its LOCAL Y direction with its rotation as the base.")]
    [SerializeField] private Transform spawnOrigin2;

    // Ledges in section 2
    [Tooltip("Number of ledges spawned in the second section. 0 = same as the first section.")]
    [SerializeField] private int ledgeCount2 = 0;

    // Horizontal (lane) gap between ledges in section 2
    [Tooltip("Min/max spacing between the 4 lane columns in the SECOND section. Set the pair to -1 to reuse the first section's lane gap.")]
    [SerializeField] private Vector2 ledge2GapX = new Vector2(-1f, -1f);

    // Vertical gap between ledges in section 2
    [Tooltip("Min/max gap between consecutive ledges in the SECOND section (along its local Y axis). Set the pair to -1 to reuse the first section's gaps.")]
    [SerializeField] private Vector2 ledge2GapY = new Vector2(-1f, -1f);

    // Scale multiplier in section 2; zero = use section 1's
    [Tooltip("Scale multiplier applied to the SECOND section's ledges. Zero vector = reuse the first section's scale multiplier.")]
    [SerializeField] private Vector3 ledge2ScaleMultiplier = Vector3.zero;

    // Width of the lane strip used when Gap X is (-1, -1); lanes spread evenly inside it
    [Tooltip("Total width covered by the four lanes, centered on the origin. Used when the section's Gap X is set to (-1, -1).")]
    [SerializeField] private float laneWidth = 4f;

    // Size of the placeholder ledge cube (replace with a prefab for visuals)
    [Tooltip("Size of the placeholder ledge cube.")]
    [SerializeField] private float ledgeSize = 0.6f;

    [Header("Spawned Ledge Adjustments")]
    // Positional offset applied to every spawned ledge, in route space (spawn origin's rotation)
    [Tooltip("Position offset applied to every spawned ledge, in route space (uses the spawn origin's rotation). " +
             "X = sideways across lanes, Y = up/down, Z = forward (away from the wall).")]
    [SerializeField] private Vector3 ledgePositionOffset = Vector3.zero;

    // Rotation offset (degrees) applied to every spawned ledge, on top of the route rotation
    [Tooltip("Rotation offset in degrees applied to every spawned ledge, on top of the route rotation. " +
             "Use e.g. Y = 180 to flip ledges around if they face the wrong way.")]
    [SerializeField] private Vector3 ledgeRotationOffset = Vector3.zero;

    [Header("Optional Prefab")]
    [Tooltip("Optional ledge prefab (e.g. a hold model). Falls back to a red cube placeholder when empty. " +
             "The prefab should be roughly ledgeSize wide/deep by default.")]
    [SerializeField] private GameObject ledgePrefab;

    // Player offset from the grabbed ledge, in route space (spawn origin's rotation).
    // Default places the player slightly below and in front of the ledge so they
    // look like they are hanging from it (mimicking rock climbing) instead of standing on it.
    [Tooltip("Player position relative to the grabbed ledge, in route space (uses the spawn origin's rotation). " +
             "Default: a bit below and in front of the ledge, like hanging from it. X = sideways, Y = up/down, Z = forward (away from the wall).")]
    [SerializeField] private Vector3 grabPlayerOffset = new Vector3(0f, -0.4f, 0.5f);

    // Seconds the player takes to move from their current position to the grabbed ledge
    [Tooltip("Seconds the player takes to glide from their current position to the grabbed ledge.")]
    [SerializeField] private float grabMoveTime = 0.5f;

    [Header("Player Hands (Placeholder)")]
    [Tooltip("Left hand shown while climbing. Drag your placeholder sphere here now and the final hand " +
             "model later. Left empty, an auto placeholder sphere is created at runtime.")]
    [SerializeField] private GameObject leftHand;

    [Tooltip("Right hand shown while climbing. Drag your placeholder sphere here now and the final hand " +
             "model later. Left empty, an auto placeholder sphere is created at runtime.")]
    [SerializeField] private GameObject rightHand;

    // Hand grip positions relative to the held ledge, in route space (spawn origin's rotation)
    [Tooltip("Left hand grip position relative to the held ledge, in route space (uses the spawn origin's " +
             "rotation). X = sideways, Y = up/down, Z = forward (away from the wall).")]
    [SerializeField] private Vector3 leftHandGripOffset = new Vector3(-0.25f, 0f, 0f);

    [Tooltip("Right hand grip position relative to the held ledge, in route space (uses the spawn origin's " +
             "rotation). X = sideways, Y = up/down, Z = forward (away from the wall).")]
    [SerializeField] private Vector3 rightHandGripOffset = new Vector3(0.25f, 0f, 0f);

    /// <summary>World axis along which the hold offset pushes the player's body (and camera) away from the ledge.</summary>
    private enum HoldOffsetAxis
    {
        X,
        Z
    }

    // Axis (x or z) along which the player is shifted away from the ledge while holding it
    [Tooltip("World axis along which to shift the player (and camera) away from the ledge while holding it.")]
    [SerializeField] private HoldOffsetAxis holdOffsetAxis = HoldOffsetAxis.X;

    // Amount of the shift on the chosen axis; positive or negative picks the direction
    [Tooltip("How far to shift the player on the chosen axis while holding a ledge. " +
             "Positive or negative selects the direction (e.g. +0.8 or -0.8 on X).")]
    [SerializeField] private float holdOffsetAmount = 0.8f;

    // Vertical shift applied to the player while holding a ledge
    [Tooltip("Vertical (Y) shift applied to the player while holding a ledge. " +
             "Positive or negative selects the direction.")]
    [SerializeField] private float holdOffsetAmountY = 0f;

    // Min seconds between counted lane inputs (prevents one keypress registering twice)
    [Tooltip("Minimum seconds between counted lane inputs (debounce).")]
    [SerializeField] private float inputMinInterval = 0.05f;

    [Header("Route Preview")]
    // Optional transform the camera pans to look at during the Route Preview;
    // falls back to the topmost spawned ledge when empty
    [Tooltip("Optional: the point the camera pans up to look at during the route preview " +
             "(e.g. 'topLookPos' under the spawn origin). Left empty, the camera looks at the topmost ledge instead.")]
    [SerializeField] private Transform previewLookTarget;

    // Seconds the camera takes to pan up from the player's view to the route top
    [Tooltip("Seconds the camera takes to pan up to the top of the mountain when the route starts.")]
    [SerializeField] private float previewPanUpTime = 1.2f;
    // Seconds the camera holds on the route top before panning back down
    [Tooltip("Seconds the camera holds on the top of the mountain before panning back down.")]
    [SerializeField] private float previewHoldTime = 0.6f;
    // Seconds the camera takes to return to the player's original view
    [Tooltip("Seconds the camera takes to return to the original view after the preview.")]
    [SerializeField] private float previewPanBackTime = 1.0f;

    [Header("Summit Ending")]
    // Seconds the player stays on the final ledge before climbing to the top position
    [Tooltip("Seconds the player stays on the final ledge before gliding up to the preview look target (the top position).")]
    [SerializeField] private float summitHoldDelay = 1f;

    [Header("Next Ledge Camera Aim")]
    [Tooltip("While climbing, turn the player's view toward the next ledge after each grab so the route ahead stays in view.")]
    [SerializeField] private bool aimCameraAtNextLedge = true;

    [Tooltip("Only auto-aim in Captury mode, where the camera's vertical look is locked. " +
             "Mouse & Keyboard keeps manual look control.")]
    [SerializeField] private bool aimOnlyInCapturyMode = true;

    [Tooltip("How quickly the view turns toward the next ledge (higher = snappier).")]
    [SerializeField, Min(0.01f)] private float aimTurnSpeed = 4f;

    [Tooltip("Maximum upward angle (degrees) used when aiming at a ledge, so a nearly overhead " +
             "ledge does not flip the view. MouseLook's own pitch limit is 80.")]
    [SerializeField, Range(1f, 89f)] private float aimMaxPitch = 79f;

    private float lastCountedInputTime = -999f;     // time of the last counted lane press
    private Coroutine previewRoutine;               // running RoutePreview coroutine, if any
    private Quaternion previewRestoreRotation;      // camera rotation to restore after the preview
    private Transform previewCamera;                // the first-person camera used by the preview
    private readonly List<MouseLook> lockedLooks = new List<MouseLook>();        // MouseLooks disabled during cinematics/session
    private readonly List<bool> lockedWasEnabled = new List<bool>();             // what to restore each to
    private Vector3 previewRollReference = Vector3.forward; // frozen roll reference for vertical aims
    private Coroutine summitRoutine;                // running SummitSequence coroutine, if any
    private bool summitActive;                      // blocks lane input during the summit ending
    private bool summitAwaitingInput;               // waiting for the final input that triggers the summit climb
    private bool climbAimActive;                    // auto-aim toward the next ledge is running
    private Transform climbAimTarget;               // ledge (or summit point) the camera is turning toward
    private Transform climbAimCamera;               // cached first-person camera used for the aim
    private Vector3 climbAimRollRef = Vector3.forward; // frozen horizon reference for vertical aims
    private Quaternion climbAimRotation;            // persisted aim pose (MouseLook resets the camera each Update)
    private bool climbAimRotationValid;             // the persisted aim pose has been initialized

    [Header("UI")]
    // Canvas showing the status text (auto-built if empty)
    [SerializeField] private GameObject uiCanvas;
    // Text label showing prompts/results (auto-built if empty)
    [SerializeField] private Text uiText;

    private State state = State.Idle;               // current minigame phase
    private ClimbingTrigger trigger;                // trigger zone providing the start area collider
    private List<GameObject> spawnedLedges;         // ledges spawned this route (bottom to top)
    private List<int> laneOrder;                    // lane index (0-3) of each spawned ledge
    private int currentLedge;                       // index of the ledge the player must grab next
    private int misses;                             // wrong-key count for this route
    private GameObject currentHoldLedge;            // ledge the player is currently hanging on
    private bool inTransit;                         // player is gliding toward the hold ledge
    private Coroutine moveRoutine;                  // running MoveToLedge coroutine, if any
    private Quaternion routeRotation = Quaternion.identity; // rotation the current route was spawned with
    private GameObject autoLeftHand;                // auto-built placeholder sphere when leftHand is empty
    private GameObject autoRightHand;               // auto-built placeholder sphere when rightHand is empty
    private GameObject prevHoldLedge;               // ledge held before the current transit (hands glide from here)
    private bool handsGripping;                     // hands are snapped to the current hold ledge
    private CanvasGroup textFader;                  // fades the status text via alpha
    private float routeStartTime;                   // unscaled time this route began
    private Text scoreboardText;                    // auto-built label listing past climb times
    private GameObject scoreboardPanel;             // auto-built scoreboard panel (toggled like the fish inventory)

    // Recorded climb results; static so the scoreboard survives scene reloads within a play session
    private static readonly List<ResultData> recordedResults = new List<ResultData>();

    // How many recent entries the scoreboard displays
    [Tooltip("Maximum number of recent climb results shown on the scoreboard.")]
    [SerializeField] private int scoreboardMaxEntries = 10;

    public bool IsPlaying => state == State.Playing;

    public event Action Started;
    public event Action<bool> Ended;   // bool: true if the player reached the top
    public event Action<int> LedgeGrabbed;   // lane 0-3

    private void Awake()
    {
        EnsureTextFader();
        HideUI();
    }

    private void Update()
    {
        // [Tab] toggles the climb scoreboard, like the fish inventory panel.
        // If the fish inventory is open, Tab closes that one instead so the two
        // panels never toggle on the same keypress.
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
        {
            InventoryUI inventory = FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Exclude);
            if (inventory == null || !inventory.IsOpen)
            {
                ToggleScoreboard();
            }
        }
    }

    private void Start()
    {
        if (uiCanvas == null || uiText == null)
        {
            BuildDefaultUI();
        }
        HideUI();
    }

    #region Input wiring (call these from ClimbingInputReader, UI buttons, or tests)

    /// <summary>
    /// Starts a route: resolves the trigger, spawns a fresh randomized row of
    /// ledges above the trigger collider's top face, and prompts for lane 1/2/3/4.
    /// </summary>
    public void StartMinigame()
    {
        if (IsPlaying) return;

        if (trigger == null) trigger = FindAnyObjectByType<ClimbingTrigger>();
        if (trigger == null || trigger.ZoneCollider == null)
        {
            Debug.LogWarning("[ClimbingMinigame] No ClimbingTrigger with a collider found in the scene.");
            return;
        }

        SpawnRoute();
        ReleasePlayer();

        EnsureHands();
        SetHandsVisible(true);

        state = State.Preview;
        currentLedge = 0;
        misses = 0;
        SetPlayerMovement(false);
        LockPreviewLook(null); // session owns the camera: no mouse reads until gameplay begins
        if (uiCanvas != null) uiCanvas.SetActive(false);
        Started?.Invoke();

        if (previewRoutine != null) StopCoroutine(previewRoutine);
        previewRoutine = StartCoroutine(RoutePreview());
    }

    /// <summary>
    /// Locks ALL MouseLook components on the player (the session owns the camera
    /// from start: no mouse reads fight any scripted camera move). Remembers what
    /// was enabled so the matching unlock restores exactly that.
    /// </summary>
    private void LockPreviewLook(Transform cam)
    {
        lockedLooks.Clear();
        lockedWasEnabled.Clear();

        PlayerController player = PlayerController.Instance;
        MouseLook[] all = player != null ? player.GetComponentsInChildren<MouseLook>(true) : new MouseLook[0];
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            lockedLooks.Add(all[i]);
            lockedWasEnabled.Add(all[i].enabled);
            all[i].enabled = false;
        }

        // Roll reference for vertical aims: frozen at lock time (before the camera
        // moves) so pan frames can't feed back onto the aim direction
        Vector3 rollRef = cam != null ? cam.forward : Vector3.forward;
        rollRef.y = 0f;
        previewRollReference = rollRef.sqrMagnitude > 0.0001f ? rollRef.normalized : Vector3.forward;
    }

    /// <summary>Restores the MouseLook(s) to their pre-lock state (syncing pitch to whatever pose the scripted camera ended in).</summary>
    private void UnlockPreviewLook()
    {
        for (int i = 0; i < lockedLooks.Count; i++)
        {
            if (lockedLooks[i] == null) continue;
            if (lockedWasEnabled[i])
            {
                lockedLooks[i].SyncLookFromTransform();
                lockedLooks[i].enabled = true;
            }
        }
        lockedLooks.Clear();
        lockedWasEnabled.Clear();
    }

    /// <summary>Hands the camera fully back to the player: unlocks everything and enables all MouseLooks (synced).</summary>
    private void EnablePlayerLook()
    {
        PlayerController player = PlayerController.Instance;
        MouseLook[] all = player != null ? player.GetComponentsInChildren<MouseLook>(true) : new MouseLook[0];
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            all[i].SyncLookFromTransform();
            all[i].enabled = true;
        }
        lockedLooks.Clear();
        lockedWasEnabled.Clear();
    }

    /// <summary>
    /// Pans the player's first-person camera up to the look target (if assigned),
    /// holds briefly, then pans back to the original orientation. Input is only
    /// accepted (state becomes Playing) once the preview finishes.
    /// The camera is the MouseLook component's transform — Camera.main is not
    /// reliably tagged in these scenes. MouseLook is disabled during the pan so
    /// mouse input can't fight it.
    /// </summary>
    private IEnumerator RoutePreview()
    {
        PlayerController player = PlayerController.Instance;
        Transform playerT = player != null ? player.transform : trigger.transform;

        // Resolve the actual first-person camera: MouseLook's transform is the
        // player camera (same approach as FishingRodHandler); Camera.main can
        // point at some other camera in scenes without a MainCamera tag.
        MouseLook look = player != null ? player.GetComponentInChildren<MouseLook>() : null;
        Transform cam = look != null ? look.transform
                      : Camera.main != null ? Camera.main.transform
                      : playerT;
        previewCamera = cam;

        Quaternion camRestoreRotation = cam.rotation;
        previewRestoreRotation = camRestoreRotation;

        LockPreviewLook(cam);

        // Aim point: the assigned look target, else the topmost ledge, else straight up
        Vector3 targetPos;
        if (previewLookTarget != null) targetPos = previewLookTarget.position;
        else if (spawnedLedges != null && spawnedLedges.Count > 0) targetPos = spawnedLedges[spawnedLedges.Count - 1].transform.position;
        else { targetPos = cam.position + Vector3.up * 100f; }

        // Pan up
        float elapsed = 0f;
        while (elapsed < previewPanUpTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / previewPanUpTime);
            float eased = 1f - (1f - t) * (1f - t);
            // Recompute the aim each frame so the pan always ends exactly on the target
            Vector3 toTarget = targetPos - cam.position;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                cam.rotation = Quaternion.Slerp(camRestoreRotation, StableLookRotation(toTarget, previewRollReference), eased);
            }
            yield return null;
        }
        SetPreviewAim(targetPos);

        // Hold on the top
        yield return new WaitForSeconds(previewHoldTime);

        // Pan back down
        elapsed = 0f;
        while (elapsed < previewPanBackTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / previewPanBackTime);
            float eased = 1f - (1f - t) * (1f - t);
            cam.rotation = Quaternion.Slerp(SetPreviewAim(targetPos), camRestoreRotation, eased);
            yield return null;
        }
        cam.rotation = camRestoreRotation;

        previewRoutine = null;
        if (state == State.Preview)
        {
            // Gameplay begins: hand the camera back to the player (look re-enabled, synced)
            EnablePlayerLook();
            state = State.Playing;
            routeStartTime = Time.unscaledTime;
            // Show the first ledge ahead so the climb has a readable starting point
            BeginClimbAim(spawnedLedges != null && spawnedLedges.Count > 0 && spawnedLedges[0] != null
                ? spawnedLedges[0].transform
                : null);
            ShowText($"Climb! Press lane key [1][2][3][4] to grab the ledge. (Next: lane {laneOrder[0] + 1})");
        }
    }

    /// <summary>Rotation looking from the preview camera at the target point; hasAimPoint guards degenerate cases.</summary>
    private Quaternion SetPreviewAim(Vector3 targetPos)
    {
        Vector3 toTarget = targetPos - previewCamera.position;
        if (toTarget.sqrMagnitude < 0.0001f) return previewCamera.rotation;
        return StableLookRotation(toTarget, previewRollReference);
    }

    /// <summary>
    /// A jitter-free look-at rotation. When the target is nearly straight
    /// overhead/down (the summit case), LookRotation's default up vector is
    /// unstable (look axis ~ parallel to up) and the aim tumbles every frame;
    /// a FIXED horizontal roll reference (captured once at lock time) keeps
    /// those aims smooth instead.
    /// </summary>
    private static Quaternion StableLookRotation(Vector3 toTarget, Vector3 rollRef, float maxPitch = 79f)
    {
        Vector3 flat = toTarget;
        flat.y = 0f;
        Quaternion aim = flat.sqrMagnitude < 0.05f
            ? Quaternion.LookRotation(toTarget, rollRef)
            : Quaternion.LookRotation(toTarget);

        // Clamp the aim pitch to MouseLook's range (its Update clamps at +/-80):
        // a scripted aim beyond that would snap when look control hands back.
        float limit = Mathf.Clamp(maxPitch, 1f, 89f);
        Vector3 euler = aim.eulerAngles;
        float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        if (pitch > limit) aim = Quaternion.Euler(limit, euler.y, 0f);
        else if (pitch < -limit) aim = Quaternion.Euler(-limit, euler.y, 0f);

        return aim;
    }

    /// <summary>
    /// Starts (or retargets) the automatic view toward the next ledge. The camera
    /// is aimed from LateUpdate, after MouseLook applies its own rotation, so this
    /// also works while Captury mode locks the vertical look. No-op when disabled,
    /// when there is no target, or in mouse mode while Aim Only In Captury Mode is on.
    /// </summary>
    private void BeginClimbAim(Transform target)
    {
        if (!aimCameraAtNextLedge || target == null)
        {
            climbAimActive = false;
            climbAimRotationValid = false;
            return;
        }

        PlayerController player = PlayerController.Instance;
        if (player == null
            || (aimOnlyInCapturyMode && player.inputMode != PlayerController.InputModes.Captury))
        {
            climbAimActive = false;
            climbAimRotationValid = false;
            return;
        }

        climbAimTarget = target;
        climbAimActive = true;

        // Freeze a horizon reference when the aim starts so the view does not roll
        // while the body (and therefore the camera's parent) turns.
        Transform cam = ResolveClimbCamera();
        Vector3 forward = cam != null ? cam.forward : player.transform.forward;
        forward.y = 0f;
        climbAimRollRef = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

        // Seed the persisted pose once; later retargets continue from the current aim.
        if (!climbAimRotationValid)
        {
            climbAimRotation = cam != null ? cam.rotation : player.transform.rotation;
            climbAimRotationValid = true;
        }
    }

    /// <summary>
    /// Applies the current climb view aim. Runs from LateUpdate so it wins over
    /// MouseLook.Update, which would otherwise reset the camera each frame.
    /// </summary>
    private void UpdateClimbAim(PlayerController player)
    {
        if (!climbAimActive || climbAimTarget == null || summitActive) return;
        if (aimOnlyInCapturyMode && player.inputMode != PlayerController.InputModes.Captury) return;

        Transform cam = ResolveClimbCamera();
        if (cam == null) return;

        Vector3 toTarget = climbAimTarget.position - cam.position;
        if (toTarget.sqrMagnitude < 0.0001f) return;

        Quaternion desired = StableLookRotation(toTarget, climbAimRollRef, aimMaxPitch);
        float t = 1f - Mathf.Exp(-aimTurnSpeed * Time.deltaTime);

        // Carry our own pose forward: MouseLook.Update resets the camera's local
        // rotation each frame, so Slerping from cam.rotation would restart from the
        // pre-aim view every frame (the "snap back" flicker).
        if (!climbAimRotationValid)
        {
            climbAimRotation = cam.rotation;
            climbAimRotationValid = true;
        }
        climbAimRotation = Quaternion.Slerp(climbAimRotation, desired, t);
        cam.rotation = climbAimRotation;
    }

    /// <summary>Resolves and caches the first-person camera (MouseLook's transform, like RoutePreview).</summary>
    private Transform ResolveClimbCamera()
    {
        if (climbAimCamera != null) return climbAimCamera;

        PlayerController player = PlayerController.Instance;
        MouseLook look = player != null ? player.GetComponentInChildren<MouseLook>() : null;
        climbAimCamera = look != null ? look.transform
                       : Camera.main != null ? Camera.main.transform
                       : player != null ? player.transform : null;
        return climbAimCamera;
    }

    /// <summary>
    /// Lane grab input (0 = key 1, ... 3 = key 4). Counts a correct grab when it
    /// matches the current target ledge's lane; a wrong press counts a miss.
    /// </summary>
    public void OnLaneInput(int lane)
    {
        if (!IsPlaying) return;
        if (summitActive)
        {
            // One final input at the summit point triggers the climb to the top
            if (summitAwaitingInput && lane >= 0 && lane <= 3 && Time.unscaledTime - lastCountedInputTime >= inputMinInterval)
            {
                lastCountedInputTime = Time.unscaledTime;
                summitAwaitingInput = false;
            }
            return;
        }
        if (lane < 0 || lane > 3) return;
        if (Time.unscaledTime - lastCountedInputTime < inputMinInterval) return;

        lastCountedInputTime = Time.unscaledTime;

        if (lane == laneOrder[currentLedge])
        {
            GrabLedge(currentLedge);
            currentLedge++;

            // Look ahead to the ledge the player must take next (the summit point
            // after the final grab) so the route stays readable while climbing.
            Transform nextLookTarget = null;
            if (currentLedge < spawnedLedges.Count && spawnedLedges[currentLedge] != null)
            {
                nextLookTarget = spawnedLedges[currentLedge].transform;
            }
            else if (previewLookTarget != null)
            {
                nextLookTarget = previewLookTarget;
            }
            BeginClimbAim(nextLookTarget);

            if (currentLedge >= spawnedLedges.Count)
            {
                // Summit ending: finish the glide to the last ledge, hold there,
                // pan the camera up to the mountain top, THEN complete the session.
                summitActive = true;
                if (summitRoutine != null) StopCoroutine(summitRoutine);
                summitRoutine = StartCoroutine(SummitSequence());
                return;
            }

            ShowText($"Nice grab! ({currentLedge}/{spawnedLedges.Count}) Next: lane {laneOrder[currentLedge] + 1}");
        }
        else
        {
            misses++;
            ShowText($"Wrong lane! ({currentLedge}/{spawnedLedges.Count}) Next: lane {laneOrder[currentLedge] + 1}");
        }

        LedgeGrabbed?.Invoke(lane);
    }

    /// <summary>
    /// Summit ending: waits for the player's glide to the final ledge to finish,
    /// hangs there for summitHoldDelay seconds, then prompts for ONE final lane
    /// input; that input glides the player up to the top position (preview look
    /// target) - arriving there completes the session.
    /// The camera is not scripted at all; the player keeps their view.
    /// </summary>
    private IEnumerator SummitSequence()
    {
        PlayerController player = PlayerController.Instance;

        // Wait for the settle on the final ledge, and for the summit wait
        while (inTransit || moveRoutine != null) yield return null;

        // Climb time is measured now, before the ending
        float duration = Time.unscaledTime - routeStartTime;

        yield return new WaitForSeconds(summitHoldDelay);

        // Wait for the ONE final input that pulls the player up to the top
        summitAwaitingInput = true;
        ShowText("Pull yourself up! Press any lane key to reach the top");
        while (summitAwaitingInput) yield return null;

        // Glide to the top position (camera untouched: no scripted look)
        if (player != null && previewLookTarget != null)
        {
            Vector3 targetPos = previewLookTarget.position;

            // Block the LateUpdate ledge-attach while gliding
            inTransit = true;
            Vector3 from = player.transform.position;
            float moveElapsed = 0f;
            while (moveElapsed < grabMoveTime)
            {
                moveElapsed += Time.deltaTime;
                float t = grabMoveTime <= 0f ? 1f : Mathf.Clamp01(moveElapsed / grabMoveTime);
                float eased = 1f - (1f - t) * (1f - t);
                player.transform.position = Vector3.Lerp(from, targetPos, eased);
                yield return null;
            }
            player.transform.position = targetPos;
            player.ResetVerticalVelocity();

            currentHoldLedge = null; // no longer hanging on a ledge
            inTransit = false;
            SetHandsVisible(false);
            EnablePlayerLook(); // look control handed back, synced to the arrival pose
        }

        // Complete the session
        summitActive = false;
        summitAwaitingInput = false;
        summitRoutine = null;

        ResultData routeResult = new ResultData
        {
            reachedTop = true,
            misses = misses,
            ledgesGrabbed = spawnedLedges.Count,
            durationSeconds = duration
        };
        CurrentResult = routeResult;
        recordedResults.Add(routeResult);
        UpdateScoreboard();

        SetState(State.Result);
        ShowTextFading($"You made it to the top!\nTime: {duration:0.0}s  ({misses} misses)");
        Ended?.Invoke(true);
        SetPlayerMovement(true);
        ReleasePlayer();
    }

    /// <summary>
    /// Force-ends the minigame from any active state (e.g. the player walked out of
    /// the trigger area). Fires Ended so external systems reset.
    /// </summary>
    public void CancelMinigame()
    {
        if (state == State.Preview)
        {
            // Restore the camera mid-preview and end the session
            if (previewRoutine != null)
            {
                StopCoroutine(previewRoutine);
                previewRoutine = null;
            }
            if (previewCamera != null)
            {
                previewCamera.rotation = previewRestoreRotation;
            }
            UnlockPreviewLook();
            EndMinigame(false);
            return;
        }

        if (!IsPlaying && state != State.Result) return;

        if (IsPlaying)
        {
            // Abort the summit ending mid-cinematic and restore the camera
            if (summitRoutine != null)
            {
                StopCoroutine(summitRoutine);
                summitRoutine = null;
            }
            summitActive = false;
            summitAwaitingInput = false;
            if (previewCamera != null && previewRestoreRotation != Quaternion.identity)
            {
                previewCamera.rotation = previewRestoreRotation;
            }
            UnlockPreviewLook();

            EndMinigame(false);
        }
    }

    #endregion

    /// <summary>Result data for UI/reader consumption; null while idle.</summary>
    public ResultData CurrentResult { get; private set; }

    public class ResultData
    {
        public bool reachedTop;
        public int ledgesGrabbed;
        public int misses;
        public float durationSeconds;
    }

    /// <summary>
    /// Spawns ledges for each route SECTION above its section's spawn base,
    /// following that section origin's local Y for stacking. Lane placement is
    /// randomized each run; ledges start at each base plus an initial gap and
    /// step up by a random gap.
    /// When a section origin is assigned, ledges rise from its position and
    /// lanes spread along its right axis; otherwise the trigger collider's
    /// bounds (top face, centered) are used. The second section (spawnOrigin2)
    /// continues the same run with its own origin when assigned.
    /// </summary>
    private void SpawnRoute()
    {
        ClearLedges();

        // Section origins: the main origin (or trigger fallback), then the
        // second section's origin when assigned
        Transform[] sectionOrigins = new Transform[2];
        sectionOrigins[0] = spawnOrigin;
        sectionOrigins[1] = spawnOrigin2;

        spawnedLedges = new List<GameObject>(ledgeCount * 2);
        laneOrder = new List<int>(ledgeCount * 2);

        int globalIndex = 0;
        for (int section = 0; section < sectionOrigins.Length; section++)
        {
            Transform origin = sectionOrigins[section];
            if (section > 0 && origin == null) continue; // only the first section has a trigger fallback

            Vector3 basePosition;
            Vector3 rightAxis;
            Vector3 upAxis;
            Quaternion rotation;
            if (origin != null)
            {
                basePosition = origin.position;
                rightAxis = origin.right;
                upAxis = origin.up;   // ledges stack along the origin's LOCAL Y direction
                rotation = origin.rotation;
            }
            else
            {
                Bounds zone = trigger.ZoneCollider.bounds;
                basePosition = new Vector3(zone.center.x, zone.max.y, zone.center.z);
                rightAxis = Vector3.right;
                upAxis = Vector3.up;
                rotation = trigger.transform.rotation;
            }

            if (section == 0) routeRotation = rotation;

            // Per-section settings: ledge count, lane spacing (Gap X), vertical
            // gap (Gap Y), and ledge scale; section 2 falls back to section 1
            // when its fields are left on their reuse sentinels (-1 / zero)
            int sectionCount = section > 0 && ledgeCount2 > 0 ? ledgeCount2 : ledgeCount;
            Vector2 gapY = section > 0 ? ResolveGap(ledge2GapY, ledgeGapY) : ledgeGapY;
            Vector2 gapX = section > 0 ? ResolveGap(ledge2GapX, ledgeGapX) : ledgeGapX;

            // Lane spacing: randomized once per section over Gap X
            // (sentinel (-1,-1) = even spread across Lanes Width)
            float laneSpacing;
            if (gapX.x < 0f || gapX.y < 0f)
            {
                laneSpacing = laneWidth / 3f;
            }
            else
            {
                laneSpacing = UnityEngine.Random.Range(
                    Mathf.Min(gapX.x, gapX.y),
                    Mathf.Max(gapX.x, gapX.y));
            }
            float startX = -laneSpacing * 1.5f;

            // Per-section ledge scale
            Vector3 sectionScale = section > 0 && ledge2ScaleMultiplier != Vector3.zero
                ? ledge2ScaleMultiplier
                : ledgeScaleMultiplier;

            float y = 0f;
            for (int i = 0; i < sectionCount; i++)
            {
                int lane = UnityEngine.Random.Range(0, 4);
                laneOrder.Add(lane);

                Vector3 pos = basePosition
                    + rightAxis * (startX + lane * laneSpacing)
                    + upAxis * y;
                GameObject ledge = SpawnLedge(pos, rotation, lane, globalIndex, sectionScale);
                spawnedLedges.Add(ledge);

                y += UnityEngine.Random.Range(
                    Mathf.Min(gapY.x, gapY.y),
                    Mathf.Max(gapY.x, gapY.y));
                globalIndex++;
            }
        }
    }

    /// <summary>Second-section gap override: falls back to the section 1 gap when on its (-1, -1) sentinel.</summary>
    private static Vector2 ResolveGap(Vector2 sectionGap, Vector2 fallback)
    {
        return (sectionGap.x < 0f || sectionGap.y < 0f) ? fallback : sectionGap;
    }

    /// <summary>Instantiates one ledge (prefab or placeholder cube) and tags it with its lane via the Ledge component.</summary>
    private GameObject SpawnLedge(Vector3 position, Quaternion rotation, int lane, int index, Vector3 scaleMultiplier)
    {
        position += rotation * ledgePositionOffset;

        GameObject ledge;
        if (ledgePrefab != null)
        {
            ledge = Instantiate(ledgePrefab, position, rotation);

            // Apply the rotation offset around the object's visual center, not its pivot,
            // so an off-center mesh doesn't swing to the other side of its lane.
            Vector3 centerBefore = GetLedgeBoundsCenter(ledge);
            Quaternion rotated = rotation * Quaternion.Euler(ledgeRotationOffset);
            if (rotated != rotation)
            {
                ledge.transform.rotation = rotated;
                Vector3 centerAfter = GetLedgeBoundsCenter(ledge);
                ledge.transform.position += centerBefore - centerAfter;
            }

            Vector3 scaleBefore = ledge.transform.localScale;
            ledge.transform.localScale = Vector3.Scale(scaleBefore, scaleMultiplier);
        }
        else
        {
            ledge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ledge.transform.position = position;
            ledge.transform.rotation = rotation * Quaternion.Euler(ledgeRotationOffset);
            ledge.transform.localScale = Vector3.Scale(Vector3.one * ledgeSize, scaleMultiplier);
            ledge.GetComponent<Renderer>().material.color = new Color(0.85f, 0.35f, 0.2f);
        }

        ledge.name = $"Ledge_{index:D2}_Lane{lane + 1}";
        ledge.transform.SetParent(trigger.transform, true);
        return ledge;
    }

    /// <summary>
    /// World-space center of the ledge's visual mesh (all child renderers combined).
    /// Used to rotate ledges around what you actually see instead of their pivot.
    /// Falls back to the transform position if there are no renderers.
    /// </summary>
    private static Vector3 GetLedgeBoundsCenter(GameObject ledge)
    {
        Renderer[] renderers = ledge.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return ledge.transform.position;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds.center;
    }

    /// <summary>
    /// Marks a ledge as grabbed and attaches the player to it: the CharacterController
    /// is disabled so gravity/movement stop, and the player is held at the ledge
    /// (re-place any climb animation here later).
    /// </summary>
    private void GrabLedge(int index)
    {
        GameObject ledge = spawnedLedges[index];
        if (ledge == null) return;

        prevHoldLedge = currentHoldLedge;   // where the hands grip right now
        currentHoldLedge = ledge;
        PlayerController player = PlayerController.Instance;
        if (player != null)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;

            if (moveRoutine != null) StopCoroutine(moveRoutine);
            moveRoutine = StartCoroutine(MoveToLedge(ledge, player));
        }

        Renderer renderer = ledge.GetComponent<Renderer>();
        if (renderer != null) renderer.material.color = Color.green;
    }

    /// <summary>Glides the player from their current position to the hold position over grabMoveTime seconds.</summary>
    private IEnumerator MoveToLedge(GameObject ledge, PlayerController player)
    {
        inTransit = true;
        Vector3 from = player.transform.position;
        Vector3 to = GetHoldPosition(ledge);

        float elapsed = 0f;
        while (elapsed < grabMoveTime)
        {
            elapsed += Time.deltaTime;
            float t = grabMoveTime <= 0f ? 1f : Mathf.Clamp01(elapsed / grabMoveTime);
            // Ease out for a natural climb feel
            float eased = 1f - (1f - t) * (1f - t);
            player.transform.position = Vector3.Lerp(from, to, eased);
            // Hands reach for the new ledge in sync with the player's glide
            MoveHandsWithPlayer(prevHoldLedge, ledge, player.transform, eased);
            yield return null;
        }

        player.transform.position = GetHoldPosition(ledge);
        player.ResetVerticalVelocity();
        prevHoldLedge = ledge;
        SnapHandsToLedge(ledge);
        inTransit = false;
        moveRoutine = null;
    }

    /// <summary>
    /// Keeps the player attached to the current hold ledge every frame while the
    /// session runs (picks up any later ledge bobbing/animation offsets too).
    /// </summary>
    private void LateUpdate()
    {
        if (state != State.Playing) return;

        PlayerController player = PlayerController.Instance;
        if (player == null) return;

        // Keep the player attached to the current hold ledge (skipped while gliding,
        // and while the summit ending has released the hold).
        if (currentHoldLedge != null && !inTransit)
        {
            player.transform.position = GetHoldPosition(currentHoldLedge);
            SnapHandsToLedge(currentHoldLedge);
        }

        // Runs after MouseLook.Update, so the scripted view still wins in Captury
        // mode where the vertical look is locked.
        UpdateClimbAim(player);
    }

    /// <summary>Route-space rotation of a ledge: its own rotation minus the ledge rotation offset.</summary>
    private Quaternion LedgeRouteRotation(GameObject ledge)
    {
        return ledge.transform.rotation * Quaternion.Euler(-ledgeRotationOffset);
    }

    /// <summary>
    /// Where the player hangs while holding a ledge: the ledge position plus
    /// grabPlayerOffset in that ledge's route space, plus the holdOffset shift on the
    /// configured world axis (moves the camera away from the ledges sideways).
    /// </summary>
    private Vector3 GetHoldPosition(GameObject ledge)
    {
        Vector3 shift = holdOffsetAxis == HoldOffsetAxis.X
            ? new Vector3(holdOffsetAmount, holdOffsetAmountY, 0f)
            : new Vector3(0f, holdOffsetAmountY, holdOffsetAmount);
        return ledge.transform.position + LedgeRouteRotation(ledge) * grabPlayerOffset + shift;
    }

    #region Player Hands

    /// <summary>
    /// Ensures the hand objects exist: uses the Inspector-assigned hands when set,
    /// otherwise builds a sphere placeholder (left blue, right red) for testing
    /// until the real hand models arrive.
    /// </summary>
    private void EnsureHands()
    {
        if (leftHand == null && autoLeftHand == null)
        {
            autoLeftHand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            autoLeftHand.name = "PlaceholderHand_Left";
            autoLeftHand.GetComponent<Renderer>().material.color = new Color(0.2f, 0.5f, 0.9f);
            autoLeftHand.transform.localScale = Vector3.one * 0.2f;
        }
        if (rightHand == null && autoRightHand == null)
        {
            autoRightHand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            autoRightHand.name = "PlaceholderHand_Right";
            autoRightHand.GetComponent<Renderer>().material.color = new Color(0.9f, 0.3f, 0.3f);
            autoRightHand.transform.localScale = Vector3.one * 0.2f;
        }
    }

    /// <summary>The actual hand GameObject for a slot: the assigned one, or the auto placeholder.</summary>
    private GameObject HandObject(bool left)
    {
        GameObject hand = left ? leftHand : rightHand;
        GameObject auto = left ? autoLeftHand : autoRightHand;
        return hand != null ? hand : auto;
    }

    /// <summary>Shows/hides both hands (assigned and auto placeholders).</summary>
    private void SetHandsVisible(bool visible)
    {
        SetHandVisible(true, visible);
        SetHandVisible(false, visible);
    }

    private void SetHandVisible(bool left, bool visible)
    {
        GameObject hand = HandObject(left);
        if (hand != null) hand.SetActive(visible);
    }

    /// <summary>World grip position of a hand on a ledge: the ledge position plus its grip offset in that ledge's route space.</summary>
    private Vector3 GetHandGrip(GameObject ledge, bool left)
    {
        Vector3 offset = left ? leftHandGripOffset : rightHandGripOffset;
        return ledge.transform.position + LedgeRouteRotation(ledge) * offset;
    }

    /// <summary>Snaps both hands to the grip points of the given ledge.</summary>
    private void SnapHandsToLedge(GameObject ledge)
    {
        if (ledge == null) return;
        PlaceHandAt(true, GetHandGrip(ledge, true));
        PlaceHandAt(false, GetHandGrip(ledge, false));
    }

    /// <summary>Moves one hand to the given world position.</summary>
    private void PlaceHandAt(bool left, Vector3 position)
    {
        GameObject hand = HandObject(left);
        if (hand != null) hand.transform.position = position;
    }

    /// <summary>Glides both hands from their previous grip (or the player) to the newly grabbed ledge.</summary>
    private void MoveHandsWithPlayer(GameObject fromLedge, GameObject toLedge, Transform playerT, float eased)
    {
        if (toLedge == null) return;

        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0;
            Vector3 to = GetHandGrip(toLedge, left);

            Vector3 from = fromLedge != null
                ? GetHandGrip(fromLedge, left)
                : playerT != null ? playerT.position + Vector3.up * 0.2f
                : to;

            PlaceHandAt(left, Vector3.Lerp(from, to, eased));
        }
    }

    #endregion

    /// <summary>Re-enables the player's CharacterController and clears held gravity velocity.</summary>
    private void ReleasePlayer()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }
        inTransit = false;

        // Stop the next-ledge aim when the session ends
        climbAimActive = false;
        climbAimTarget = null;
        climbAimRotationValid = false;

        // Hands are only visible while the player is hanging on a route
        SetHandsVisible(false);

        PlayerController player = PlayerController.Instance;
        if (player == null) return;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null && !controller.enabled)
        {
            controller.enabled = true;
        }

        player.ResetVerticalVelocity();
        currentHoldLedge = null;
        prevHoldLedge = null;
    }

    /// <summary>Destroys all ledges from the previous route.</summary>
    private void ClearLedges()
    {
        if (spawnedLedges == null) return;
        foreach (GameObject ledge in spawnedLedges)
        {
            if (ledge != null) Destroy(ledge);
        }
        spawnedLedges = null;
        laneOrder = null;
    }

    /// <summary>Enables/disables movement input while the session runs; used by StartMinigame and EndMinigame.</summary>
    private void SetPlayerMovement(bool enabled)
    {
        PlayerController player = PlayerController.Instance;
        if (player != null) player.InputEnabled = enabled;
    }

    /// <summary>Tears down the session: clears ledges, resets state to Idle, re-enables movement, hides the UI.</summary>
    private void EndMinigame(bool reachedTop)
    {
        ClearLedges();
        SetState(State.Idle);
        CurrentResult = null;
        SetPlayerMovement(true);
        EnablePlayerLook(); // hand look input back after the session
        ReleasePlayer();
        HideUI();
        Ended?.Invoke(reachedTop);
    }

    /// <summary>Sets the current state machine state; single place to change it for future side-effects/debugging.</summary>
    private void SetState(State newState)
    {
        state = newState;
    }

    #region UI

    /// <summary>Shows the status canvas with the message at full opacity (instant, for prompts).</summary>
    private void ShowText(string message)
    {
        if (uiCanvas != null) uiCanvas.SetActive(true);
        if (textFader != null) textFader.alpha = 1f;
        if (uiText != null) uiText.text = message;
    }

    /// <summary>Shows the message with a fade-in via the FadeIn component (results), like the fishing minigame.</summary>
    private void ShowTextFading(string message)
    {
        if (uiCanvas != null) uiCanvas.SetActive(true);
        if (uiText != null) uiText.text = message;
        if (textFader == null) return;

        textFader.alpha = 0f;
        FadeIn fadeIn = uiText.GetComponent<FadeIn>();
        if (fadeIn == null) fadeIn = uiText.gameObject.AddComponent<FadeIn>();
        fadeIn.Begin(0.8f);
    }

    /// <summary>Deactivates the status canvas between sessions.</summary>
    private void HideUI()
    {
        if (uiCanvas != null) uiCanvas.SetActive(false);
    }

    /// <summary>Ensures the status text has a CanvasGroup used to fade it; used by ShowText/ShowTextFading.</summary>
    private void EnsureTextFader()
    {
        if (uiText != null && textFader == null)
        {
            textFader = uiText.GetComponent<CanvasGroup>();
            if (textFader == null) textFader = uiText.gameObject.AddComponent<CanvasGroup>();
        }
    }

    /// <summary>Builds a fallback status canvas and text at runtime when none are assigned in the Inspector.</summary>
    private void BuildDefaultUI()
    {
        if (uiCanvas == null)
        {
            GameObject canvasGo = new GameObject("ClimbingMinigameUI");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            uiCanvas = canvasGo;
        }

        if (uiText == null)
        {
            GameObject textGo = new GameObject("ClimbingStatusText");
            textGo.transform.SetParent(uiCanvas.transform, false);
            uiText = textGo.AddComponent<Text>();
            uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiText.fontSize = 32;
            uiText.alignment = TextAnchor.LowerCenter;
            uiText.color = Color.white;

            RectTransform rt = uiText.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(800f, 120f);
            rt.anchoredPosition = new Vector2(0f, 60f);

            Outline outline = textGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
        }

        EnsureTextFader();
        BuildScoreboard();
    }

    /// <summary>
    /// Builds the climb scoreboard: a bottom-right "Scoreboard" toggle button
    /// (like the fish inventory's button) opening a panel listed with past climb
    /// times, newest first. Visible state starts hidden; open with [C] or the button.
    /// </summary>
    private void BuildScoreboard()
    {
        if (scoreboardPanel != null) return;

        GameObject canvasGo = new GameObject("ClimbingScoreboardUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.hideFlags = HideFlags.None;

        // Panel: upper-left card listing the records
        GameObject panelGo = new GameObject("ScoreboardPanel");
        panelGo.transform.SetParent(canvasGo.transform, false);
        Image panelImage = panelGo.AddComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.75f);
        scoreboardPanel = panelGo;

        GameObject textGo = new GameObject("ScoreboardText");
        textGo.transform.SetParent(panelGo.transform, false);
        scoreboardText = textGo.AddComponent<Text>();
        scoreboardText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        scoreboardText.fontSize = 22;
        scoreboardText.alignment = TextAnchor.UpperLeft;
        scoreboardText.color = Color.white;
        scoreboardText.rectTransform.anchorMin = Vector2.zero;
        scoreboardText.rectTransform.anchorMax = Vector2.one;
        scoreboardText.rectTransform.offsetMin = new Vector2(15f, 10f);
        scoreboardText.rectTransform.offsetMax = new Vector2(-15f, -10f);

        RectTransform panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(20f, -20f);
        panelRt.sizeDelta = new Vector2(420f, 400f);

        // Toggle button: bottom-left
        GameObject btnGo = new GameObject("ScoreboardToggle");
        btnGo.transform.SetParent(canvasGo.transform, false);
        Image btnImage = btnGo.AddComponent<Image>();
        btnImage.color = new Color(0.2f, 0.22f, 0.28f, 0.9f);
        Button btn = btnGo.AddComponent<Button>();
        btn.onClick.AddListener(ToggleScoreboard);

        RectTransform btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0f, 0f);
        btnRt.anchorMax = new Vector2(0f, 0f);
        btnRt.pivot = new Vector2(0f, 0f);
        btnRt.sizeDelta = new Vector2(170f, 50f);
        btnRt.anchoredPosition = new Vector2(20f, 20f);

        GameObject btnText = new GameObject("Label");
        btnText.transform.SetParent(btnGo.transform, false);
        Text label = btnText.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 20;
        label.alignment = TextAnchor.MiddleCenter;
        label.text = "Scoreboard [Tab]";
        label.color = Color.white;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;

        UpdateScoreboard();
        panelGo.SetActive(false);
    }

    /// <summary>Toggles the scoreboard panel visibility ([C] or the toggle button).</summary>
    public void ToggleScoreboard()
    {
        if (scoreboardPanel == null) return;

        bool show = !scoreboardPanel.activeSelf;
        scoreboardPanel.SetActive(show);
        if (show) UpdateScoreboard();
    }

    /// <summary>Rewrites the scoreboard label from the most recent recorded results.</summary>
    private void UpdateScoreboard()
    {
        if (scoreboardText == null) return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<b>CLIMB RECORDS</b>");

        if (recordedResults.Count == 0)
        {
            sb.AppendLine("No completed climbs yet!");
        }
        else
        {
            int start = Mathf.Max(0, recordedResults.Count - scoreboardMaxEntries);
            for (int i = recordedResults.Count - 1; i >= start; i--)
            {
                ResultData r = recordedResults[i];
                sb.AppendLine($"#{recordedResults.Count - i} — {r.durationSeconds:0.0}s  ({r.misses} miss{(r.misses == 1 ? "" : "es")})");
            }
        }

        scoreboardText.text = sb.ToString();
    }

    #endregion
}