using System.Collections;
using UnityEngine;

/// <summary>
/// Populates a BoxCollider area with 3-5 fish that swim around to imitate a
/// fishing spot. Pairs with the FishingMinigame: when a bite starts one fish
/// swims up to the bobber and hooks itself to the line; on a successful catch
/// it reels up the line and is shown in front of the player; on an escape it
/// swims back into the area. Attach to the FishSwimmingArea object.
/// </summary>
public class FishSwimmingArea : MonoBehaviour
{
    [Header("Fish Pool")]
    // Species whose modelPrefab get spawned here; must match the minigame's pool
    [Tooltip("Fish species spawned in this area. Each needs a modelPrefab set.")]
    [SerializeField] private Fish[] fishPool = { };

    // Min/max fish alive in the area at once
    [Tooltip("Min/max fish swimming in the area at once.")]
    [SerializeField] private int minFish = 3;
    [SerializeField] private int maxFish = 5;

    [Header("Swimming")]
    // Normal wandering speed
    [Tooltip("Speed fish wander around the area.")]
    [SerializeField] private float swimSpeed = 1.5f;
    // How fast fish rotate toward their wander target
    [Tooltip("Turn rate (degrees/sec) while wandering.")]
    [SerializeField] private float turnSpeed = 90f;
    // Delay between picking a new wander point (min/max seconds)
    [Tooltip("Seconds between picking a new wander target (min, max).")]
    [SerializeField] private Vector2 wanderPointInterval = new Vector2(2f, 5f);

    [Header("Hook & Catch")]
    // Where the hooking fish swims to and attaches (auto-found by name "Bobber")
    [Tooltip("The bobber the hooked fish swims to and attaches to. Auto-found by name 'Bobber' if empty.")]
    [SerializeField] private Transform bobber;
    // Speed of a fish swimming toward the bobber once hooked
    [Tooltip("Speed the biting fish swims to the bobber once hooked/fighting (fast).")]
    [SerializeField] private float hookSwimSpeed = 6f;
    // Slow, cautious approach speed of a curious fish closing in on the bobber
    [Tooltip("Slow approach speed of the fish navigating to the bobber before the bite.")]
    [SerializeField] private float approachSpeed = 1.2f;
    // Where the caught fish hovers relative to the camera while shown
    [Tooltip("Camera-space position the caught fish is shown at (x/y/z meters; camera fallback only).")]
    [SerializeField] private Vector3 caughtShowOffset = new Vector3(0f, -0.1f, 0.9f);

    [Header("Bobber Cast")]
    // Seconds the bobber takes to fly from the rod tip into the water
    [Tooltip("Seconds the bobber takes to fly from the rod into the water.")]
    [SerializeField] private float castFlightDuration = 1.2f;
    // Height of the bobber's arc above the straight line from rod to landing point
    [Tooltip("Extra height (meters) of the bobber's cast arc.")]
    [SerializeField] private float castArcHeight = 1.5f;
    // Point where the bobber lands (auto-captured from the bobber's scene position)
    [Tooltip("Legacy full-power landing point. With aim-based casting this is only used as a fallback direction/height reference when no camera is found.")]
    [SerializeField] private Transform castLandingPoint;
    // Aim the cast where the player faces instead of a fixed landing point
    [Tooltip("Aim the cast along the player's facing direction instead of a fixed landing point.")]
    [SerializeField] private bool aimBasedCast = true;
    // Distance (meters) of an instant (minimum-power) cast, measured along the cast direction
    [Tooltip("Distance (meters) of a minimum-power cast, measured along the cast direction.")]
    [SerializeField] private float minCastDistance = 3f;
    // Optional max cast distance; 0 = auto from how far the cast ray stays inside the swim area
    [Tooltip("Fixed max cast distance (meters). 0 = auto: the cast goes as far as it can while landing inside the swim area.")]
    [SerializeField] private float maxCastDistance = 0f;
    // Padding kept between the landing point and the swim area's edge
    [Tooltip("Padding (meters) kept between the landing point and the edge of the swim area.")]
    [SerializeField] private float areaEdgePadding = 0.5f;
    // True: find the water surface by raycasting straight down at the landing point
    [Tooltip("When on, the landing height is found by raycasting straight down at the landing point onto the layers below (the water). Fallback: the bobber's scene placement height.")]
    [SerializeField] private bool raycastWaterSurface = true;
    // Layers the water-surface downwards raycast can hit
    [Tooltip("Layers the landing-point downwards raycast can hit (should include the water).")]
    [SerializeField] private LayerMask waterSurfaceLayers = ~0;
    // Height offset applied after the surface hit (e.g. for small models half-buried)
    [Tooltip("Height offset (meters) applied on top of the detected water surface.")]
    [SerializeField] private float waterSurfaceOffset = 0f;
    // Rod tip the cast flies from (falls back to the rod, then the player camera)
    [Tooltip("Rod tip the cast flies from. Auto-found via the FishingRodHandler's rod if empty.")]
    [SerializeField] private Transform rodTip;

    [Header("Debug")]
    [Tooltip("Prints cast start, power, and landing distances to the Console for tuning.")]
    [SerializeField] private bool debugCasting = false;

    private Transform rodRoot;              // the rod object itself (for live tip refresh)
    private Vector3 rodEndLocalA;           // cached mesh end (rod-local space) for live tip re-pick
    private Vector3 rodEndLocalB;           // cached mesh end (rod-local space) for live tip re-pick
    private bool hasRodMeshEnds;            // whether rodEndLocalA/B are valid
    // Bob amplitude while the bobber floats on the water
    [Tooltip("How far the bobber bobs up and down while floating after landing.")]
    [SerializeField] private float floatBobAmplitude = 0.05f;
    [Tooltip("Bobbing speed while the bobber floats.")]
    [SerializeField] private float floatBobSpeed = 1.5f;
    // Interest delay fallback when the fish species has no bite time set
    [Tooltip("Interest delay (seconds) fallback when the fish species' bite time is 0 (min, max).")]
    [SerializeField] private Vector2 fallbackInterestDelay = new Vector2(5f, 12f);

    private BoxCollider areaBounds;         // volume fish swim inside
    private FishingMinigame minigame;       // events drive the hook/catch sequence
    private System.Collections.Generic.List<SwimmingFish> fish =
        new System.Collections.Generic.List<SwimmingFish>();
    private SwimmingFish activeFish;        // fish currently hooked/displayed
    private Transform bobberHomeParent;     // what the bobber is parented to before the cast (e.g. the rod)
    private Vector3 bobberHomeLocalPos;     // bobber's original local pose, restored when the line comes in
    private Quaternion bobberHomeLocalRot;
    private Rigidbody[] bobberBodies;       // physics bodies on the bobber (disabled: ALL bobber motion is script-driven)
    private Vector3 lastBobberWrite;        // where the tip-hold last placed the bobber (external-motion watchdog)
    private bool hasLastBobberWrite;
    private Coroutine tipRefreshRoutine;    // delayed rod tip re-pick after rod pickup, if any
    private Vector3 bobberLandingPos;       // legacy full-power landing reference (fallback direction/height)
    private Vector3 bobberFloatPos;         // world position of THIS cast's landing (bobber bobs around it)
    private float castPower = 1f;           // normalized charge (0-1) of the cast in flight (0 = short, 1 = landing point)
    private Coroutine castRoutine;          // running cast flight coroutine, if any
    private Coroutine floatRoutine;         // running floating-bob coroutine, if any
    private bool bobberVisible;             // true while the bobber is landed and floating
    private bool sessionOver;               // true once the minigame has ended (confirm/timeout/cancel)

    private void Awake()
    {
        areaBounds = GetComponent<BoxCollider>();
        if (areaBounds == null)
        {
            Debug.LogWarning("[FishSwimmingArea] No BoxCollider found - fish have no swim volume.");
        }
    }

    private void Start()
    {
        if (bobber == null)
        {
            // Prefer the bobber registered on the rod handler (parent it under the
            // rod in the scene), then any object named "Bobber"
            FishingRodHandler rodHandler = FindAnyObjectByType<FishingRodHandler>();
            if (rodHandler != null && rodHandler.BobberTransform != null) bobber = rodHandler.BobberTransform;
            if (bobber == null)
            {
                GameObject found = GameObject.Find("Bobber");
                if (found != null) bobber = found.transform;
                else Debug.LogWarning("[FishSwimmingArea] No bobber assigned or found by name 'Bobber' - hooked fish will attach to the area center.");
            }
        }

        if (bobber != null)
        {
            // Remember the scene placement: it is both the landing spot and the
            // pose the bobber snaps back to on the rod when the line comes in.
            bobberHomeParent = bobber.parent;
            bobberHomeLocalPos = bobber.localPosition;
            bobberHomeLocalRot = bobber.localRotation;
            bobberLandingPos = castLandingPoint != null
                ? castLandingPoint.position
                : bobber.position;

            HideBobber(); // hidden until the player casts
            DisableBobberPhysics();
        }

        minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.CastRequested += OnCastRequested;
            minigame.BiteStarted += OnBiteStarted;
            minigame.FishCaught += OnFishCaught;
            minigame.FishEscaped += OnFishEscaped;
            minigame.Ended += OnMinigameEnded;
        }
        else
        {
            Debug.LogWarning("[FishSwimmingArea] No FishingMinigame found - fish will only wander.");
        }

        ResolveRodTip();
        SpawnFish();
    }

    /// <summary>
    /// Finds the rod tip the cast launches from: explicit override, a child
    /// named "Tip", or the end of the rod's mesh (farthest from the player),
    /// auto-marked with a child transform for later reuse.
    /// </summary>
    private void ResolveRodTip()
    {
        if (rodTip != null) return;

        FishingRodHandler handler = FindAnyObjectByType<FishingRodHandler>();
        Transform rod = handler != null ? handler.RodTransform : null;
        if (rod == null)
        {
            rodTip = null; // fallback: casts use the camera front instead
            return;
        }
        rodRoot = rod;

        // Cache both mesh end points (used at catch time to re-pick the far end)
        if (TryGetRodMeshEnds(rod, out rodEndLocalA, out rodEndLocalB))
        {
            hasRodMeshEnds = true;
        }

        // Prefer a child explicitly named like a tip (set up in the model)
        foreach (Transform child in rod.GetComponentsInChildren<Transform>(true))
        {
            if (child != rod && child.name.ToLower().Contains("tip"))
            {
                rodTip = child;
                return;
            }
        }

        // No named tip: resolve the rod mesh's two end points once, cache them,
        // and create a marker child at the end farthest from the player. The
        // cached ends also let RefreshRodTipToFarEnd re-pick correctly at
        // catch time (the marker alone can't be flipped).
        if (hasRodMeshEnds)
        {
            // Tip = the mesh end highest in the rod's LOCAL Y direction, so the
            // result is stable no matter how the rod is held or where you look.
            Vector3 localTip = rodEndLocalA.y >= rodEndLocalB.y ? rodEndLocalA : rodEndLocalB;

            GameObject tipGo = new GameObject("Tip");
            tipGo.transform.SetParent(rod, false);
            tipGo.transform.localPosition = localTip;
            rodTip = tipGo.transform;
        }
        else
        {
            // Fallback: highest child of the rod (better than the pivot for most rods)
            Transform best = null;
            foreach (Transform child in rod)
            {
                if (best == null || child.position.y > best.position.y)
                {
                    best = child;
                }
            }
            rodTip = best != null ? best : rod;
        }
    }

    /// <summary>
    /// Finds the rod mesh's two end points (rod-local space) along its longest
    /// axis. Returns false when no mesh is available.
    /// </summary>
    private bool TryGetRodMeshEnds(Transform rod, out Vector3 endALocal, out Vector3 endBLocal)
    {
        endALocal = Vector3.zero;
        endBLocal = Vector3.zero;

        Renderer rend = rod.GetComponentInChildren<Renderer>();
        if (rend == null) return false;

        Mesh mesh = null;
        MeshFilter mf = rend.GetComponent<MeshFilter>();
        if (mf != null) mesh = mf.sharedMesh;
        SkinnedMeshRenderer smr = rend as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null) mesh = smr.sharedMesh;
        if (mesh == null) return false;

        // Longest axis of the rod mesh (local space) = its length
        Bounds meshBounds = mesh.bounds;
        Vector3 size = meshBounds.size;
        int axis = 0;
        if (size.y >= size.x && size.y >= size.z) axis = 1;
        else if (size.z >= size.x && size.z >= size.y) axis = 2;

        // Both ends of that axis, in the mesh transform's local space
        Vector3 endA = meshBounds.center;
        Vector3 endB = meshBounds.center;
        endA[axis] += meshBounds.extents[axis];
        endB[axis] -= meshBounds.extents[axis];

        // Convert to the rod root's local space so we can re-evaluate later
        Transform meshT = rend.transform;
        endALocal = rod.InverseTransformPoint(meshT.TransformPoint(endA));
        endBLocal = rod.InverseTransformPoint(meshT.TransformPoint(endB));
        return true;
    }

    /// <summary>
    /// Called at catch time: moves the tip marker to the rod mesh end FARTHEST
    /// from the camera right now (using the cached exact mesh end points), so
    /// the caught fish always lands on the far end of the rod.
    /// </summary>
    public void RefreshRodTipToFarEnd()
    {
        if (rodRoot == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // Exact mesh end points cached at start; the "tip" is the end highest
        // in the rod's local Y direction (stable while held). Falls back to the
        // world AABB far corner when no mesh was found.
        Vector3 best;
        if (hasRodMeshEnds)
        {
            Vector3 localTip = rodEndLocalA.y >= rodEndLocalB.y ? rodEndLocalA : rodEndLocalB;
            best = rodRoot.TransformPoint(localTip);
        }
        else
        {
            Renderer rend = rodRoot.GetComponentInChildren<Renderer>();
            if (rend == null) return;

            Bounds b = rend.bounds;
            best = b.center;
            float bestSqr = -1f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center;
                corner.x += ((i & 1) == 0 ? -1f : 1f) * b.extents.x;
                corner.y += ((i & 2) == 0 ? -1f : 1f) * b.extents.y;
                corner.z += ((i & 4) == 0 ? -1f : 1f) * b.extents.z;
                float d = (corner - cam.transform.position).sqrMagnitude;
                if (d > bestSqr)
                {
                    bestSqr = d;
                    best = corner;
                }
            }
        }

        // Ensure the tip marker is a child of the rod (create it if the rod
        // itself was used as the tip), then move it to the far end.
        if (rodTip == null || rodTip == rodRoot || rodTip.parent != rodRoot)
        {
            GameObject tipGo = new GameObject("Tip");
            tipGo.transform.SetParent(rodRoot, false);
            rodTip = tipGo.transform;
        }
        rodTip.position = best;
    }

    /// <summary>True when the bobber is parented somewhere under the rod's hierarchy (rides the rod on its own).</summary>
    private bool BobberIsParentedToRod()
    {
        return bobber != null && rodRoot != null && bobber.IsChildOf(rodRoot);
    }

    /// <summary>World position the cast launches from: the rod-parented bobber's own placed position, then the rod tip, then the camera.</summary>
    private Vector3 GetCastStartPos()
    {
        // A bobber parented under the rod launches from where IT sits on the rod
        // (its placed position) - never below or behind the visual tip.
        if (bobber != null && !bobberVisible && BobberIsParentedToRod()) return bobber.position;

        // Otherwise use the tip marker: parented to the rod, set in rod-LOCAL
        // space so it stays on the rod's true tip in any held pose. Re-picked
        // per session/cast (RefreshRodTipToFarEnd), never per frame.
        if (rodTip != null) return rodTip.position;

        Camera cam = GetPlayerCamera();
        if (cam != null)
        {
            return cam.transform.position + cam.transform.forward * 0.4f;
        }
        return bobber != null ? bobber.position : transform.position;
    }

    /// <summary>While the rod is out but not cast yet, keep the bobber attached to the rod tip as it moves.</summary>
    private void Update()
    {
        if (bobber == null || bobberVisible || castRoutine != null) return;
        if (!bobber.gameObject.activeSelf)
        {
            hasLastBobberWrite = false;
            return;
        }
        if (BobberIsParentedToRod())
        {
            // Rides the rod on its own parenting - don't override its placement
            hasLastBobberWrite = false;
            return;
        }

        // Anything else moved the bobber since our last placement? Log it (watchdog).
        if (hasLastBobberWrite && debugCasting)
        {
            float drift = (bobber.position - lastBobberWrite).sqrMagnitude;
            if (drift > 0.0001f)
            {
                Debug.Log($"[FishSwimmingArea] External bobber motion: {lastBobberWrite:F3} -> {bobber.position:F3}; snapping back to the rod tip.");
            }
        }
        lastBobberWrite = GetCastStartPos();
        bobber.position = lastBobberWrite;
        hasLastBobberWrite = true;
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.CastRequested -= OnCastRequested;
            minigame.BiteStarted -= OnBiteStarted;
            minigame.FishCaught -= OnFishCaught;
            minigame.FishEscaped -= OnFishEscaped;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    /// <summary>
    /// Stops physics from fighting the scripted bobber motion. The bobber's
    /// position is fully driven by this script (rod-tip hold, cast flight arc,
    /// water bobbing), so any Rigidbody on it is made kinematic. Without this,
    /// gravity pulls it down while Update() snaps it to the rod tip, causing a
    /// flickering, slowly-descending placement before the cast.
    /// </summary>
    private void DisableBobberPhysics()
    {
        if (bobber == null) return;

        bobberBodies = bobber.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bobberBodies.Length; i++)
        {
            if (bobberBodies[i] == null || bobberBodies[i].isKinematic) continue;
            bobberBodies[i].isKinematic = true; // useGravity is ignored once kinematic
        }
    }

    /// <summary>Minigame begins with the rod in hand: show the bobber waiting on the rod tip.</summary>
    private void OnMinigameStarted()
    {
        sessionOver = false;
        if (bobber == null) return;
        DisableBobberPhysics(); // in case the bobber/rig changed since Start
        ResetBobberToHome();

        // Re-pick the rod tip once, next frame, when the rod is confirmed in the
        // player's hands (PickUp runs on the same Started event - order varies).
        if (tipRefreshRoutine != null) StopCoroutine(tipRefreshRoutine);
        tipRefreshRoutine = StartCoroutine(RefreshTipNextFrame());

        bobber.gameObject.SetActive(true);
    }

    /// <summary>Re-picks the rod tip one frame after the session starts.</summary>
    private IEnumerator RefreshTipNextFrame()
    {
        yield return null;
        RefreshRodTipToFarEnd();
        tipRefreshRoutine = null;
    }

    /// <summary>
    /// Watchdog: immediately after all per-frame writes, if the bobber moved
    /// since this script last placed it (pre-cast hold on the rod tip), snap it
    /// back and log - this catches any other system (stale script, particle,
    /// external rig) fighting over the bobber transform.
    /// </summary>
    private void LateUpdate()
    {
        if (bobber == null || bobberVisible || castRoutine != null) return;
        if (!bobber.gameObject.activeSelf)
        {
            hasLastBobberWrite = false;
            return;
        }

        // Anything else moved the bobber since our last placement? Snap it back and log it.
        if (hasLastBobberWrite)
        {
            float drift = (bobber.position - lastBobberWrite).sqrMagnitude;
            if (drift > 0.0001f)
            {
                if (debugCasting)
                {
                    Debug.Log($"[FishSwimmingArea] External bobber motion: {lastBobberWrite:F3} -> {bobber.position:F3}; snapping back to the rod tip.");
                }
            }
        }
        lastBobberWrite = GetCastStartPos();
        bobber.position = lastBobberWrite;
        hasLastBobberWrite = true;
    }

    /// <summary>Cast input released: launch the bobber flying from the rod tip to a spot scaled by the hold charge (0 = shortest, 1 = landing point).</summary>
    private void OnCastRequested(float power)
    {
        if (bobber == null || castRoutine != null || bobberVisible) return;

        castPower = Mathf.Clamp01(power);

        if (floatRoutine != null)
        {
            StopCoroutine(floatRoutine);
            floatRoutine = null;
        }

        castRoutine = StartCoroutine(CastFlightRoutine());
    }

    /// <summary>Picks a free wandering fish and sends it to the bobber (the fish's arrival counts as the bite).</summary>
    private void SendFishToBobber()
    {
        if (activeFish != null) return;

        SwimmingFish pick = null;
        for (int i = 0; i < fish.Count; i++)
        {
            if (fish[i] != null && fish[i].IsWandering)
            {
                pick = fish[i];
                break;
            }
        }
        if (pick == null) return;

        activeFish = pick;

        // Interest delay: the species' bite time, or a random fallback range
        float delay = pick.Species != null && pick.Species.biteTimeSeconds > 0f
            ? pick.Species.biteTimeSeconds
            : Random.Range(fallbackInterestDelay.x, fallbackInterestDelay.y);
        pick.SwimToBobber(delay);
    }

    /// <summary>Unparents the bobber and moves it along a simple arc from the rod tip into the water.</summary>
    private IEnumerator CastFlightRoutine()
    {
        // Capture the launch point BEFORE unparenting: a bobber parented to the
        // rod launches from its own placed position on the rod.
        Vector3 start = GetCastStartPos();

        if (bobberHomeParent != null && bobber.parent == bobberHomeParent)
        {
            bobber.SetParent(null, true); // world space for the flight
        }

        bobber.position = start; // snap to the launch point so it visibly leaves from there

        // Direction: aim along the player's facing (camera forward, flattened);
        // fall back to the rod-tip direction when no player camera is found
        Vector3 dir = (bobberLandingPos - start);
        Camera playerCam = GetPlayerCamera();
        if (aimBasedCast && playerCam != null)
        {
            Vector3 facing = playerCam.transform.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude >= 0.01f) dir = facing;
        }
        dir.y = 0f;
        dir = dir.sqrMagnitude >= 0.01f ? dir.normalized : (bobberLandingPos - start).normalized;

        // Max distance: how far the cast ray can travel and still land inside
        // the swim area (auto-scales with the area's size), unless overridden
        float maxDist = maxCastDistance > 0f
            ? maxCastDistance
            : GetMaxCastDistance(start, dir);

        // Charge scales the landing distance between the minimum and the max
        float dist = Mathf.Lerp(Mathf.Min(minCastDistance, maxDist), maxDist, castPower);
        Vector3 end = start + dir * dist;
        end.y = GetLandingHeight(end); // land on the actual water surface

        // Longer casts take longer in the air so the charge difference reads clearly
        float distRatio = maxDist > 0.01f ? Mathf.Clamp01(dist / maxDist) : 0f;
        float duration = Mathf.Max(0.1f, castFlightDuration * Mathf.Lerp(0.5f, 1f, distRatio));
        if (debugCasting)
        {
            Debug.Log($"[FishSwimmingArea] Cast: power={castPower:F2} start={start:F2} dir={dir:F2} dist={dist:F2}m max={maxDist:F2}m end={end:F2}");
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 pos = Vector3.Lerp(start, end, t);
            pos.y += Mathf.Sin(Mathf.PI * t) * castArcHeight;
            bobber.position = pos;
            bobber.rotation = Quaternion.Euler(0f, 0f, elapsed * 720f); // tumble through the air

            // Snap the landing pose if the minigame already moved on
            if (t >= 1f) break;
            yield return null;
        }

        bobber.position = end;
        bobber.rotation = Quaternion.identity;
        castRoutine = null;

        // Where this cast actually touched the water: the bobber bobs here and
        // hooked fish look at the bobber sitting at this spot.
        bobberFloatPos = end;
        StartFloating();

        // The bobber has hit the water: tell the minigame it can move on to
        // "Waiting for a fish...", and send the fish that will bite over now so
        // it is actively at the bobber when it arrives (arrival = the bite).
        if (minigame != null) minigame.OnBobberLanded();
        SendFishToBobber();
    }

    /// <summary>
    /// Landing height for a cast at world XZ "point": raycasts straight down
    /// onto waterSurfaceLayers (the water) when enabled; falls back to the
    /// bobber's scene placement height when the ray finds nothing.
    /// </summary>
    private float GetLandingHeight(Vector3 point)
    {
        if (raycastWaterSurface)
        {
            Vector3 top = point;
            if (areaBounds != null)
            {
                Vector3 center = transform.TransformPoint(areaBounds.center);
                Vector3 half = Vector3.Scale(areaBounds.size, transform.lossyScale) * 0.5f;
                top.y = center.y + Mathf.Abs(half.y) + 1f; // start just above the swim volume
            }
            else
            {
                top.y += 5f;
            }

            if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, 100f, waterSurfaceLayers, QueryTriggerInteraction.Collide))
            {
                return hit.point.y + waterSurfaceOffset;
            }
        }
        return bobberLandingPos.y + waterSurfaceOffset;
    }

    /// <summary>
    /// The player's camera: MainCamera first, then any camera under the Player tag.
    /// Camera.main fails when the camera isn't tagged "MainCamera", which used to
    /// silently disable aim-based casting.
    /// </summary>
    private Camera GetPlayerCamera()
    {
        if (Camera.main != null) return Camera.main;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Camera cam = player.GetComponentInChildren<Camera>();
            if (cam != null) return cam;
        }
        return null;
    }

    /// <summary>
    /// How far a horizontal cast ray from the rod tip can travel and still come
    /// down inside the swim area: the ray's exit distance from the area's world
    /// volume, minus the edge padding. Returns the fallback (distance to the
    /// legacy landing point) when no collider exists or the ray misses the area.
    /// </summary>
    private float GetMaxCastDistance(Vector3 start, Vector3 dir)
    {
        float fallback = (bobberLandingPos - start).magnitude;
        if (areaBounds == null) return fallback;

        // World-space volume of the area (same convention as GetRandomPointInBounds)
        Vector3 half = Vector3.Scale(areaBounds.size, transform.lossyScale) * 0.5f;
        Vector3 min = transform.TransformPoint(areaBounds.center) - half;
        Vector3 max = transform.TransformPoint(areaBounds.center) + half;

        // Slab method over the X and Z axes only: the landing height is the box's
        // top plane, so only the horizontal path needs to stay inside the area.
        // (Checking Y too would wrongly fail whenever the rod tip is above water.)
        float tExit = float.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            if (i == 1) continue; // skip Y

            float o = start[i], d = dir[i], lo = min[i], hi = max[i];
            if (Mathf.Abs(d) < 0.0001f)
            {
                if (o < lo || o > hi) return fallback; // pointing out of the area footprint
                continue;
            }
            float inverse = 1f / d;
            float tNear = (lo - o) * inverse;
            float tFar = (hi - o) * inverse;
            if (tNear > tFar)
            {
                float temp = tNear;
                tNear = tFar;
                tFar = temp;
            }
            if (tFar < tExit) tExit = tFar;
        }

        if (tExit <= 0f || float.IsInfinity(tExit)) return fallback;
        return Mathf.Max(0.1f, tExit - areaEdgePadding);
    }

    /// <summary>Gentle up-down bobbing while the bobber waits in the water for a bite.</summary>
    private void StartFloating()
    {
        if (floatRoutine != null) StopCoroutine(floatRoutine);
        bobberVisible = true;
        floatRoutine = StartCoroutine(FloatRoutine());
    }

    private IEnumerator FloatRoutine()
    {
        float elapsed = 0f;
        while (bobberVisible)
        {
            elapsed += Time.deltaTime;
            // Bob around the spot where this cast actually landed
            bobber.position = bobberFloatPos +
                new Vector3(
                    Mathf.Sin(elapsed * floatBobSpeed) * floatBobAmplitude,
                    Mathf.Sin(elapsed * floatBobSpeed * 2f) * floatBobAmplitude,
                    Mathf.Cos(elapsed * floatBobSpeed) * floatBobAmplitude);
            yield return null;
        }
        floatRoutine = null;
    }

    /// <summary>Returns the bobber to its rod pose from the scene setup.</summary>
    private void ResetBobberToHome()
    {
        if (bobberHomeParent != null)
        {
            bobber.SetParent(bobberHomeParent, false);
            bobber.localPosition = bobberHomeLocalPos;
            bobber.localRotation = bobberHomeLocalRot;
        }
        else
        {
            bobber.position = bobberLandingPos;
            bobber.rotation = Quaternion.identity;
        }
        bobberVisible = false;
    }

    /// <summary>Hides the bobber (session not running).</summary>
    private void HideBobber()
    {
        if (bobber == null) return;
        bobberVisible = false;
        if (castRoutine != null)
        {
            StopCoroutine(castRoutine);
            castRoutine = null;
        }
        if (floatRoutine != null)
        {
            StopCoroutine(floatRoutine);
            floatRoutine = null;
        }
        bobber.gameObject.SetActive(false);
    }

    /// <summary>Spawns a random number of fish (min to max) at random points in the bounds.</summary>
    private void SpawnFish()
    {
        if (fishPool == null || fishPool.Length == 0)
        {
            Debug.LogWarning("[FishSwimmingArea] Fish pool empty - assign Fish assets so fish can spawn.");
            return;
        }

        int count = Mathf.Max(0, Random.Range(minFish, maxFish + 1));
        for (int i = 0; i < count; i++)
        {
            SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
        }
    }

    /// <summary>Instantiates one fish model, wires its SwimmingFish behavior, and starts it wandering.</summary>
    private void SpawnOneFish(Fish species)
    {
        if (species == null || species.modelPrefab == null) return;

        GameObject go = Instantiate(species.modelPrefab, GetRandomPointInBounds(), Random.rotation);
        go.name = "SwimmingFish_" + species.fishName;
        ApplySpeciesLook(go, species);

        SwimmingFish swim = go.GetComponent<SwimmingFish>();
        if (swim == null) swim = go.AddComponent<SwimmingFish>();
        swim.Init(this, species);
        swim.StartWandering();
        fish.Add(swim);
    }

    /// <summary>Applies the species' material/texture overrides to every renderer on the spawned model.</summary>
    private static void ApplySpeciesLook(GameObject go, Fish species)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in renderers)
        {
            var mats = rend.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (species.materialOverride != null)
                {
                    mats[i] = species.materialOverride;
                }
                else if (species.texture != null && mats[i] != null)
                {
                    mats[i] = new Material(mats[i]) { mainTexture = species.texture };
                }
            }
            rend.sharedMaterials = mats;
        }
    }

    /// <summary>A random world point inside the swim volume.</summary>
    public Vector3 GetRandomPointInBounds()
    {
        if (areaBounds == null) return transform.position;

        Vector3 half = Vector3.Scale(areaBounds.size, transform.lossyScale) * 0.5f;
        half.x = Mathf.Max(0.1f, Mathf.Abs(half.x));
        half.y = Mathf.Max(0.1f, Mathf.Abs(half.y));
        half.z = Mathf.Max(0.1f, Mathf.Abs(half.z));
        Vector3 center = transform.TransformPoint(areaBounds.center);
        return center + new Vector3(
            Random.Range(-half.x, half.x),
            Random.Range(-half.y, half.y),
            Random.Range(-half.z, half.z));
    }

    public float SwimSpeed => swimSpeed;
    public float TurnSpeed => turnSpeed;
    public Vector2 WanderPointInterval => wanderPointInterval;
    public Transform Bobber => bobber;
    public float HookSwimSpeed => hookSwimSpeed;
    public float ApproachSpeed => approachSpeed;

    /// <summary>World-space center of the swim volume; used to auto-aim the player towards the water.</summary>
    public Vector3 AreaCenterWorld
    {
        get
        {
            if (areaBounds == null) return transform.position;
            return transform.TransformPoint(areaBounds.center);
        }
    }
    /// <summary>The rod tip transform the caught fish travels to; null when no rod was found.</summary>
    public Transform RodTip => rodTip;
    /// <summary>Camera-space offset used by the fish's fallback display point when no rod exists.</summary>
    public Vector3 CaughtShowOffset => caughtShowOffset;

    /// <summary>True once the minigame ended - the caught fish may release itself.</summary>
    public bool IsSessionOver => sessionOver;

    /// <summary>Bite started by the minigame's own timer: if no fish is swimming yet, send one as a fallback.</summary>
    private void OnBiteStarted()
    {
        if (activeFish == null)
        {
            SendFishToBobber();
        }
    }

    /// <summary>
    /// Called by the fish when it reaches the bobber. The arrival IS the bite
    /// signal: trigger the minigame's "Fish on!" then attach it to the line.
    /// </summary>
    public void NotifyHooked(SwimmingFish fishRef)
    {
        if (fishRef == null || fishRef != activeFish) return;

        if (minigame != null)
        {
            // No-op if the minigame's own bite timer already fired, so it is safe
            // to call on every arrival.
            minigame.OnFishOnLine();
        }
        fishRef.HookToBobber();
    }

    /// <summary>Catch success: hide the bobber (line pulled in) and send the fish up to the rod tip.</summary>
    private void OnFishCaught(string fishName)
    {
        if (activeFish == null) return;

        sessionOver = false;
        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }
        activeFish.ReelUp();
    }

    /// <summary>Escape/cancel: the line is effectively pulled in - hide the bobber immediately and let the fish leave.</summary>
    private void OnFishEscaped()
    {
        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }
        ReleaseActiveFish();
    }

    /// <summary>
    /// Minigame over (confirm, result timeout, or cancel): hide the bobber. A
    /// caught fish is allowed to finish travelling and dangles at the rod tip
    /// until this point, then is consumed; escaped fish flee as usual.
    /// </summary>
    private void OnMinigameEnded()
    {
        sessionOver = true;

        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }

        if (activeFish != null)
        {
            if (activeFish.WasCaught)
            {
                // Already displayed: consume now. Still traveling: let it arrive;
                // its display routine sees sessionOver and releases itself.
                if (activeFish.IsShown)
                {
                    ConsumeCaughtFish();
                    activeFish = null;
                }
            }
            else
            {
                activeFish.StopShowing();
                ReleaseActiveFish();
            }
        }
    }

    /// <summary>Detaches the active fish; a caught fish is destroyed+replaced, an escaped one swims back.</summary>
    private void ReleaseActiveFish()
    {
        if (activeFish == null) return;

        if (activeFish.WasCaught)
        {
            ConsumeCaughtFish();
        }
        else
        {
            activeFish.FleeBackToArea();
        }
        activeFish = null;
    }

    /// <summary>Removes the caught fish from the area (destroyed) and spawns a fresh one to keep the count up.</summary>
    private void ConsumeCaughtFish()
    {
        fish.Remove(activeFish);
        Destroy(activeFish.gameObject);

        if (fishPool != null && fishPool.Length > 0)
        {
            SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
        }
    }

    /// <summary>Called by a fish when it finishes being shown after a catch - it is consumed and replaced.</summary>
    public void NotifyShownFinished(SwimmingFish fishRef)
    {
        if (fishRef == activeFish)
        {
            ConsumeCaughtFish();
            activeFish = null;
        }
    }

    /// <summary>Called by the caught fish when it reaches the rod tip: the minigame shows the catch confirmation.</summary>
    public void OnCaughtFishArrived(SwimmingFish fishRef)
    {
        if (fishRef == null || fishRef != activeFish) return;
        if (minigame != null) minigame.OnCaughtFishArrived();
    }
}
