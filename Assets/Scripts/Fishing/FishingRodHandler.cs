using UnityEngine;

/// <summary>
/// The rod sits in a "barrel" object in the scene until the minigame starts,
/// then attaches to the player's first-person camera so it looks held.
/// When the minigame ends, the rod returns to its spot in the barrel.
/// Player/camera facing lives in FishingWaterFacing.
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

    private Transform cameraTransform;   // the first-person camera the rod is parented to
    private Transform barrelSlot;      // rod's original parent in the barrel
    private Vector3 barrelLocalPos;      // rod's local position inside the barrel (for PutAway)
    private Quaternion barrelLocalRot;   // rod's local rotation inside the barrel (for PutAway)
    private Vector3 barrelLocalScale;    // rod's local scale inside the barrel (for PutAway)
    private bool rodOut;                 // true while the rod is parented to the camera

    /// <summary>
    /// Resolves references once: finds the rod (Inspector field, first child, or any
    /// child named "rod"), locates the player camera, then snapshots the rod's barrel
    /// pose so PutAway can restore it later.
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

        // Camera the rod is held by: the shared player-camera resolver
        PlayerCamera.TryGetTransform(out cameraTransform);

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

    /// <summary>True while the rod is parented to the camera (in the player's hands).</summary>
    public bool RodOut => rodOut;

    /// <summary>The rod transform while held (world-space); null if no rod was found. Use for bobber/line visuals.</summary>
    public Transform RodTransform => rod != null ? rod.transform : null;

    /// <summary>The bobber transform resolved from the Inspector or scene; null if none found.</summary>
    public Transform BobberTransform => bobber;
}
