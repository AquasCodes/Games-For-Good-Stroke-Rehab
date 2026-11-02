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

    [Header("Route Layout")]
    // Optional transform marking where the route starts; falls back to the trigger's collider top when empty
    [Tooltip("Optional: an empty object marking the spawn base. Ledges rise up from this position, with lanes " +
             "spread along its right axis. Left empty, the trigger collider's top face is used.")]
    [SerializeField] private Transform spawnOrigin;

    // Optional second section: its own origin, ledges stack along ITS local Y direction
    [Tooltip("Optional: second route section - ledges continue the run from this origin, " +
             "stacking along its LOCAL Y direction with its rotation as the base. " +
             "Spawn the same number of ledges per section.")]
    [SerializeField] private Transform spawnOrigin2;

    // Total number of ledges spawned per route (how high the player must climb)
    [Tooltip("Total number of ledges spawned per route. One grab per ledge.")]
    [SerializeField] private int ledgeCount = 10;

    // Min/max vertical gap between consecutive ledges (world units)
    [Tooltip("Minimum vertical gap between consecutive ledges.")]
    [SerializeField] private float ledgeMinGap = 1.0f;
    [Tooltip("Maximum vertical gap between consecutive ledges.")]
    [SerializeField] private float ledgeMaxGap = 2.0f;

    // Min/max gap between ledges in section 2 (world units); -1 = use the section 1 gap
    [Tooltip("Min gap between consecutive ledges in the SECOND section (world units). " +
             "Set the pair to -1 to reuse the first section's ledge gaps.")]
    [SerializeField] private Vector2 ledge2Gap = new Vector2(-1f, -1f);

    // Width of the lane strip; lanes are spread evenly inside it, centered on the trigger
    [Tooltip("Total width covered by the four lanes, centered on the trigger.")]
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

    // Scale multiplier applied to every spawned ledge (placeholder cubes scale on top of ledgeSize)
    [Tooltip("Scale multiplier for every spawned ledge. 1 = unchanged. For placeholder cubes this multiplies ledgeSize.")]
    [SerializeField] private Vector3 ledgeScaleMultiplier = Vector3.one;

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

    private float lastCountedInputTime = -999f;     // time of the last counted lane press
    private Coroutine previewRoutine;               // running RoutePreview coroutine, if any
    private Quaternion previewRestoreRotation;      // camera rotation to restore after the preview
    private MouseLook previewLockedLook;            // camera look locked while the preview plays
    private Transform previewCamera;                // the first-person camera used by the preview
    private bool previewLookWasEnabled;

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
        if (uiCanvas != null) uiCanvas.SetActive(false);
        Started?.Invoke();

        if (previewRoutine != null) StopCoroutine(previewRoutine);
        previewRoutine = StartCoroutine(RoutePreview());
    }

    /// <summary>Locks the camera's MouseLook during the cinematic pan so mouse look can't fight it.</summary>
    private void LockPreviewLook(Transform cam)
    {
        previewLockedLook = cam != null ? cam.GetComponentInChildren<MouseLook>() : null;
        if (previewLockedLook != null)
        {
            previewLookWasEnabled = previewLockedLook.enabled;
            previewLockedLook.enabled = false;
        }
    }

    /// <summary>Restores the camera's MouseLook after the preview (or mid-preview cancel).</summary>
    private void UnlockPreviewLook()
    {
        if (previewLockedLook != null)
        {
            previewLockedLook.enabled = previewLookWasEnabled;
            previewLockedLook = null;
        }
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
                cam.rotation = Quaternion.Slerp(camRestoreRotation, Quaternion.LookRotation(toTarget), eased);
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

        UnlockPreviewLook();

        previewRoutine = null;
        if (state == State.Preview)
        {
            state = State.Playing;
            routeStartTime = Time.unscaledTime;
            ShowText($"Climb! Press lane key [1][2][3][4] to grab the ledge. (Next: lane {laneOrder[0] + 1})");
        }
    }

    /// <summary>Rotation looking from the preview camera at the target point; hasAimPoint guards degenerate cases.</summary>
    private Quaternion SetPreviewAim(Vector3 targetPos)
    {
        Vector3 toTarget = targetPos - previewCamera.position;
        if (toTarget.sqrMagnitude < 0.0001f) return previewCamera.rotation;
        return Quaternion.LookRotation(toTarget);
    }

    /// <summary>
    /// Lane grab input (0 = key 1, ... 3 = key 4). Counts a correct grab when it
    /// matches the current target ledge's lane; a wrong press counts a miss.
    /// </summary>
    public void OnLaneInput(int lane)
    {
        if (!IsPlaying) return;
        if (lane < 0 || lane > 3) return;
        if (Time.unscaledTime - lastCountedInputTime < inputMinInterval) return;

        lastCountedInputTime = Time.unscaledTime;

        if (lane == laneOrder[currentLedge])
        {
            GrabLedge(currentLedge);
            currentLedge++;

            if (currentLedge >= spawnedLedges.Count)
            {
                float duration = Time.unscaledTime - routeStartTime;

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

        // Lane spread is shared across sections (centered on each origin)
        float laneSpacing = laneWidth / 3f;
        float startX = -laneWidth / 2f;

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

            // Per-section gap range: section 2 uses its own range when configured
            float gapMin = ledgeMinGap;
            float gapMax = ledgeMaxGap;
            if (section > 0 && ledge2Gap.x >= 0f && ledge2Gap.y >= 0f)
            {
                gapMin = ledge2Gap.x;
                gapMax = Mathf.Max(ledge2Gap.x, ledge2Gap.y);
            }

            float y = 0f;
            for (int i = 0; i < ledgeCount; i++)
            {
                int lane = UnityEngine.Random.Range(0, 4);
                laneOrder.Add(lane);

                Vector3 pos = basePosition
                    + rightAxis * (startX + lane * laneSpacing)
                    + upAxis * y;
                GameObject ledge = SpawnLedge(pos, rotation, lane, globalIndex);
                spawnedLedges.Add(ledge);

                y += UnityEngine.Random.Range(gapMin, gapMax);
                globalIndex++;
            }
        }
    }

    /// <summary>Instantiates one ledge (prefab or placeholder cube) and tags it with its lane via the Ledge component.</summary>
    private GameObject SpawnLedge(Vector3 position, Quaternion rotation, int lane, int index)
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
            ledge.transform.localScale = Vector3.Scale(scaleBefore, ledgeScaleMultiplier);
        }
        else
        {
            ledge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ledge.transform.position = position;
            ledge.transform.rotation = rotation * Quaternion.Euler(ledgeRotationOffset);
            ledge.transform.localScale = Vector3.Scale(Vector3.one * ledgeSize, ledgeScaleMultiplier);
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
        if (state != State.Playing || currentHoldLedge == null || inTransit) return;

        PlayerController player = PlayerController.Instance;
        if (player == null) return;

        player.transform.position = GetHoldPosition(currentHoldLedge);
        SnapHandsToLedge(currentHoldLedge);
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