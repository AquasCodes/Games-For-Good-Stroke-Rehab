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
    [Tooltip("Optional: the rod object inside the barrel. Auto-found in children if not assigned.")]
    [SerializeField] private GameObject rod;

    [Tooltip("Where the rod sits relative to the camera while held.")]
    [SerializeField] private Vector3 heldLocalPosition = new Vector3(0.35f, -0.3f, 0.55f);
    [Tooltip("Rod tilt while held (pitch, yaw, roll in degrees).")]
    [SerializeField] private Vector3 heldLocalEulerAngles = new Vector3(25f, 0f, 30f);
    [Tooltip("Scale the rod is set to while held (barrel rods vary in size).")]
    [SerializeField] private float heldScale = 1f;

    [Header("Orientation")]
    [Tooltip("World direction the player turns to face when the minigame starts (normalized).")]
    [SerializeField] private Vector3 lookDirection = new Vector3(-1f, 0f, 0f);
    [Tooltip("Seconds the smooth turn towards the water takes.")]
    [SerializeField] private float faceWaterDuration = 0.5f;

    [Tooltip("Target in the scene whose position is looked at when the minigame starts. Overrides lookDirection if set.")]
    [SerializeField] private Transform waterLookTarget;

    private Transform cameraTransform;
    private MouseLook mouseLook;
    private Transform barrelSlot;      // rod's original parent in the barrel
    private Vector3 barrelLocalPos;
    private Quaternion barrelLocalRot;
    private Vector3 barrelLocalScale;
    private bool rodOut;
    private Coroutine faceRoutine;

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

    private void CacheBarrelPose()
    {
        if (rod == null) return;
        barrelSlot = rod.transform.parent;
        barrelLocalPos = rod.transform.localPosition;
        barrelLocalRot = rod.transform.localRotation;
        barrelLocalScale = rod.transform.localScale;
    }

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

    public void PutAway()
    {
        if (rod == null) return;

        // Return to the exact spot it occupied in the barrel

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

    public void FaceWater()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        if (faceRoutine != null) StopCoroutine(faceRoutine);
        faceRoutine = StartCoroutine(FaceWaterRoutine(player.transform));
    }

    private IEnumerator FaceWaterRoutine(Transform player)
    {
        // Direction to face: the target (if set) or the configured world direction (-X by default)
        Vector3 targetForward = lookDirection;
        if (waterLookTarget != null)
        {
            targetForward = waterLookTarget.position - player.position;
            targetForward.y = 0f;
        }
        targetForward.y = 0f;
        if (targetForward.sqrMagnitude < 0.01f) yield break;
        targetForward.Normalize();

        Quaternion startRot = player.rotation;
        Quaternion endRot = Quaternion.LookRotation(targetForward, Vector3.up);

        float elapsed = 0f;
        while (elapsed < faceWaterDuration)
        {
            elapsed += Time.deltaTime;
            player.rotation = Quaternion.Slerp(startRot, endRot, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / faceWaterDuration)));
            yield return null;
        }
        player.rotation = endRot;

        // Reset camera pitch so the view is level with the water
        if (mouseLook != null) mouseLook.ResetPitch();
        faceRoutine = null;
    }

    public bool RodOut => rodOut;
}