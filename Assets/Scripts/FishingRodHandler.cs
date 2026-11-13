using System.Collections;
using UnityEngine;

/// <summary>
/// The rod sits in a "barrel" object in the scene until the minigame starts,
/// then attaches to the player's first-person camera so it looks held.
/// When the minigame ends, the rod returns to its spot in the barrel.
/// </summary>
public class FishingRodHandler : MonoBehaviour
{
    [Header("Rod")]
    // The rod object inside the barrel; can be left empty (auto-found below)
    [Tooltip("Optional: the rod object inside the barrel. Auto-found in children if not assigned.")]
    [SerializeField] private GameObject rod;

    // Rod's rest position relative to the camera while held (grip pose)
    [Tooltip("Where the rod sits relative to the camera while held.")]
    [SerializeField] private Vector3 heldLocalPosition = new Vector3(0.35f, -0.3f, 0.55f);
    // Rod's tilt while held: pitch, yaw, roll in degrees
    [Tooltip("Rod tilt while held (pitch, yaw, roll in degrees).")]
    [SerializeField] private Vector3 heldLocalEulerAngles = new Vector3(25f, 0f, 30f);
    // Extra scale multiplier while held, for rods sized differently than the grip pose
    [Tooltip("Scale the rod is set to while held (barrel rods vary in size).")]
    [SerializeField] private float heldScale = 1f;

    [Header("Bobber")]
    // The bobber transform; assigned in the Inspector and parented to the rod in the scene for organization
    [Tooltip("The fishing bobber. Parent it under the rod in the scene so it rides the rod automatically; it launches its cast from its own placed position.")]
    [SerializeField] private Transform bobber;

    [Header("Dock Facing")]
    // Optional dock reference used to pick which side of the dock the player faces
    [Tooltip("Optional: the dock object. When set, the player turns toward the nearer side of the dock instead of the swim-area center.")]
    [SerializeField] private Transform dock;

    // Portion of the dock's half-length treated as the end zone (face straight out)
    [Tooltip("Fraction of the dock's half-length treated as the end zone, where the player faces straight out along the dock instead of sideways.")]
    [SerializeField, Range(0.05f, 0.6f)] private float dockEndZone = 0.25f;

    [Header("Orientation")]
    // World direction the player turns to face when the minigame starts (diagonal between +X and +Z = the water)
    [Tooltip("World direction the player turns to face when the minigame starts (normalized).")]
    [SerializeField] private Vector3 lookDirection = new Vector3(0.7071f, 0f, 0.7071f);
    // Seconds the smooth turn animation takes
    [Tooltip("Seconds the smooth turn towards the water takes.")]
    [SerializeField] private float faceWaterDuration = 0.5f;

    // Downward camera pitch while fishing (positive looks down)
    [Tooltip("Downward camera pitch while fishing, in degrees (positive looks down).")]
    [SerializeField, Range(-45f, 45f)] private float waterLookPitch = 15f;

    // Optional scene target to turn towards; overrides lookDirection when set
    [Tooltip("Target in the scene whose position is looked at when the minigame starts. Overrides lookDirection if set.")]
    [SerializeField] private Transform waterLookTarget;

    // Auto-face the center of the FishSwimmingArea instead of a fixed direction
    [Tooltip("When on, the player faces the center of the FishSwimmingArea's volume (whole-lake areas welcome). waterLookTarget and lookDirection are fallbacks.")]
    [SerializeField] private bool faceSwimAreaCenter = true;

    private Transform cameraTransform;   // the first-person camera the rod is parented to
    private MouseLook mouseLook;         // used to reset the camera pitch after the turn
    private Transform barrelSlot;      // rod's original parent in the barrel
    private Vector3 barrelLocalPos;      // rod's local position inside the barrel (for PutAway)
    private Quaternion barrelLocalRot;   // rod's local rotation inside the barrel (for PutAway)
    private Vector3 barrelLocalScale;    // rod's local scale inside the barrel (for PutAway)
    private bool rodOut;                 // true while the rod is parented to the camera
    private Coroutine faceRoutine;       // the running FaceWater turn coroutine, if any

    /// <summary>
    /// Resolves references once: finds the rod (Inspector field, first child, or any
    /// child named "rod"), locates the player camera via MouseLook, then snapshots
    /// the rod's barrel pose so PutAway can restore it later.
    /// </summary>
    private void Start()
    {
        if (rod == null)
        {
            // First child under this object (the barrel) is assumed to be the rod
            Transform child = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (child != null && child.GetComponent<FishingRodHandler>() == null)
            {
                rod = child.gameObject;
            }
        }

        if (rod == null)
        {
            // Fallback: search all descendants for an object named like the rod
            Transform found = transform.Find("Rod");
            if (found == null)
            {
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    if (t != transform && t.name.ToLower().Contains("rod"))
                    {
                        found = t;
                        break;
                    }
                }
            }
            if (found != null) rod = found.gameObject;
        }

        if (rod == null)
        {
            Debug.LogWarning("[FishingRodHandler] No rod assigned and none found as a child of " + name + ". Rod pickup disabled.");
        }

        if (bobber == null)
        {
            // Fallback: find the scene bobber by name
            GameObject foundBobber = GameObject.Find("Bobber");
            if (foundBobber != null) bobber = foundBobber.transform;
        }

        // Camera the rod is held by: MouseLook's transform (the first-person camera)
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            mouseLook = player.GetComponentInChildren<MouseLook>();
            if (mouseLook != null) cameraTransform = mouseLook.transform;
        }

        // Fallback: parent straight to the main camera if MouseLook wasn't found
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform == null)
        {
            Debug.LogWarning("[FishingRodHandler] Could not find the player camera - rod will stay in the barrel.");
        }

        CacheBarrelPose();
    }

    /// <summary>
    /// Stores the rod's parent, position, rotation, and scale as currently seen in
    /// the barrel, so the rod can be returned to this exact pose by PutAway.
    /// </summary>
    private void CacheBarrelPose()
    {
        if (rod == null) return;
        barrelSlot = rod.transform.parent;
        barrelLocalPos = rod.transform.localPosition;
        barrelLocalRot = rod.transform.localRotation;
        barrelLocalScale = rod.transform.localScale;
    }

    /// <summary>
    /// Attaches the rod to the player camera at the held pose (heldLocalPosition/
    /// EulerAngles/Scale). Called by FishingTrigger when the minigame starts.
    /// </summary>
    public void PickUp()
    {
        if (rod == null || cameraTransform == null) return;

        if (barrelSlot == null) CacheBarrelPose();

        rod.transform.SetParent(cameraTransform, false);
        rod.transform.localPosition = heldLocalPosition;
        rod.transform.localRotation = Quaternion.Euler(heldLocalEulerAngles);
        rod.transform.localScale = barrelLocalScale * heldScale;
        rodOut = true;
    }

    /// <summary>
    /// Re-parents the rod back to the barrel and restores its original pose cached
    /// by CacheBarrelPose. Called by FishingTrigger when the minigame ends.
    /// </summary>
    public void PutAway()
    {
        if (mouseLook != null) mouseLook.SetPitchOffset(0f);

        if (rod == null) return;

        // Return to the exact spot it occupied in the barrel
        if (barrelSlot != null)
        {
            rod.transform.SetParent(barrelSlot, false);
            rod.transform.localPosition = barrelLocalPos;
            rod.transform.localRotation = barrelLocalRot;
            rod.transform.localScale = barrelLocalScale;
        }
        rodOut = false;
    }

    /// <summary>
    /// Starts the smooth turn coroutine that rotates the player body towards the
    /// water: the nearer side of the assigned dock, otherwise waterLookTarget,
    /// the swim-area center, or lookDirection. Also eases the camera down by
    /// waterLookPitch (MouseLook keeps control of the pitch).
    /// </summary>
    public void FaceWater()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        if (faceRoutine != null) StopCoroutine(faceRoutine);
        faceRoutine = StartCoroutine(FaceWaterRoutine(player.transform));
    }

    /// <summary>
    /// Eases the player's yaw towards the water and lowers the camera pitch by
    /// waterLookPitch over faceWaterDuration.
    /// </summary>
    private IEnumerator FaceWaterRoutine(Transform player)
    {
        // Direction to face: nearest side of the dock (if a dock is assigned),
        // else the center of the fish swimming area, else an explicit target,
        // else the configured world direction.
        Vector3 targetForward = lookDirection;
        if (TryGetDockForward(player, out Vector3 dockForward))
        {
            targetForward = dockForward;
        }
        else if (faceSwimAreaCenter && waterLookTarget == null)
        {
            FishSwimmingArea area = FindAnyObjectByType<FishSwimmingArea>();
            if (area != null)
            {
                targetForward = area.AreaCenterWorld - player.position;
            }
        }
        else if (waterLookTarget != null)
        {
            targetForward = waterLookTarget.position - player.position;
        }
        targetForward.y = 0f;
        if (targetForward.sqrMagnitude < 0.01f) yield break;
        targetForward.Normalize();

        Quaternion startRot = player.rotation;
        Quaternion endRot = Quaternion.LookRotation(targetForward, Vector3.up);
        float startPitch = mouseLook != null ? mouseLook.PitchOffset : 0f;

        float elapsed = 0f;
        while (elapsed < faceWaterDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / faceWaterDuration));
            player.rotation = Quaternion.Slerp(startRot, endRot, t);
            if (mouseLook != null)
            {
                mouseLook.SetPitchOffset(Mathf.Lerp(startPitch, waterLookPitch, t));
            }
            yield return null;
        }
        player.rotation = endRot;
        if (mouseLook != null) mouseLook.SetPitchOffset(waterLookPitch);

        // Camera pitch stays under MouseLook control; PutAway clears the offset.
        faceRoutine = null;
    }

    /// <summary>
    /// Resolves which way to face from the assigned dock: straight along the
    /// dock when the player is near either end, otherwise toward the nearer
    /// side edge. Returns false when no dock is assigned.
    /// </summary>
    private bool TryGetDockForward(Transform player, out Vector3 forward)
    {
        forward = Vector3.zero;
        if (dock == null) return false;

        Collider[] all = dock.GetComponentsInChildren<Collider>(true);
        Collider[] direct = System.Array.FindAll(
            all,
            col => col != null && (col.transform == dock || col.transform.parent == dock));
        Collider[] candidates = direct.Length > 0 ? direct : all;

        Vector3 playerPos = player.position;
        Collider nearest = null;
        float nearestDistance = float.PositiveInfinity;

        foreach (Collider col in candidates)
        {
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || col.isTrigger) continue;

            Vector3 closest = col.ClosestPoint(playerPos);
            Vector3 delta = closest - playerPos;
            delta.y = 0f;
            float distance = delta.sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = col;
            }
        }

        Transform reference = nearest != null ? nearest.transform : dock;

        // Pick the dock's width (side) axis from its box collider, then derive
        // the length axis as the horizontal perpendicular. This avoids relying
        // on which local axis the model author used for length.
        BoxCollider box = nearest as BoxCollider;
        Vector3 sideDir = reference.forward;
        if (box != null)
        {
            float worldX = box.size.x * Mathf.Abs(reference.lossyScale.x);
            float worldZ = box.size.z * Mathf.Abs(reference.lossyScale.z);
            sideDir = worldX >= worldZ ? reference.forward : reference.right;
        }
        sideDir.y = 0f;
        if (sideDir.sqrMagnitude < 0.0001f) return false;
        sideDir.Normalize();

        Vector3 longDir = Vector3.Cross(Vector3.up, sideDir);
        longDir.y = 0f;
        if (longDir.sqrMagnitude < 0.0001f) return false;
        longDir.Normalize();

        Vector3 center = nearest != null ? nearest.bounds.center : reference.position;
        Vector3 offset = playerPos - center;
        offset.y = 0f;

        // Combined span along the dock so a joint between two dock pieces is
        // not mistaken for an end.
        float combinedHalfLength = 0f;
        float combinedCenterAlong = 0f;
        if (longDir.sqrMagnitude > 0.0001f)
        {
            longDir.Normalize();
            float minAlong = float.PositiveInfinity;
            float maxAlong = float.NegativeInfinity;

            foreach (Collider col in candidates)
            {
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy || col.isTrigger) continue;

                Vector3 e = col.bounds.extents;
                float halfExtent = Mathf.Abs(longDir.x) * e.x
                                 + Mathf.Abs(longDir.y) * e.y
                                 + Mathf.Abs(longDir.z) * e.z;
                float alongCenter = Vector3.Dot(col.bounds.center, longDir);
                minAlong = Mathf.Min(minAlong, alongCenter - halfExtent);
                maxAlong = Mathf.Max(maxAlong, alongCenter + halfExtent);
            }

            if (minAlong <= maxAlong)
            {
                combinedHalfLength = (maxAlong - minAlong) * 0.5f;
                combinedCenterAlong = (minAlong + maxAlong) * 0.5f;
            }
        }

        float along = longDir.sqrMagnitude > 0.0001f
            ? Vector3.Dot(playerPos, longDir) - combinedCenterAlong
            : 0f;
        float endZone = Mathf.Max(0.75f, combinedHalfLength * dockEndZone);

        if (combinedHalfLength > 0.0001f && Mathf.Abs(along) >= combinedHalfLength - endZone)
        {
            // At an end: face straight out along the dock. When a water point
            // is available, only do this at the water-facing end; the shore
            // end keeps the left/right side behavior below.
            bool straightOut = true;
            Vector3 outDir = longDir * Mathf.Sign(along);

            if (TryGetWaterPoint(out Vector3 waterPoint))
            {
                Vector3 toWater = waterPoint - center;
                toWater.y = 0f;
                float waterAlong = Vector3.Dot(toWater, longDir);
                if (Mathf.Abs(waterAlong) > 0.5f)
                {
                    int waterSign = waterAlong >= 0f ? 1 : -1;
                    int playerSign = along >= 0f ? 1 : -1;
                    straightOut = waterSign == playerSign;
                    outDir = longDir * waterSign;
                }
            }

            if (straightOut)
            {
                forward = outDir;
                return forward.sqrMagnitude > 0.0001f;
            }
        }

        forward = Vector3.Dot(offset, sideDir) >= 0f ? sideDir : -sideDir;
        return true;
    }

    /// <summary>Returns a world point representing the water, if one is available.</summary>
    private bool TryGetWaterPoint(out Vector3 point)
    {
        if (waterLookTarget != null)
        {
            point = waterLookTarget.position;
            return true;
        }

        if (faceSwimAreaCenter)
        {
            FishSwimmingArea area = FindAnyObjectByType<FishSwimmingArea>();
            if (area != null)
            {
                point = area.AreaCenterWorld;
                return true;
            }
        }

        point = Vector3.zero;
        return false;
    }

    /// <summary>True while the rod is parented to the camera (in the player's hands).</summary>
    public bool RodOut => rodOut;

    /// <summary>The rod transform while held (world-space); null if no rod was found. Use for bobber/line visuals.</summary>
    public Transform RodTransform => rod != null ? rod.transform : null;

    /// <summary>The bobber transform resolved from the Inspector or scene; null if none found.</summary>
    public Transform BobberTransform => bobber;
}