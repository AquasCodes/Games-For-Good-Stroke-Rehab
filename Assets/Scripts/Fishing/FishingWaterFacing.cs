using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the player toward the fishing water when a session starts. Prefers the
/// nearest edge of the dock (left/right/front), falling back to an explicit target,
/// the swim-area center, or a configured world direction. Also eases the camera pitch
/// down while fishing and resets it when the session ends.
///
/// Kept separate from FishingRodHandler so rod visuals and player/camera orientation
/// stay independent.
/// </summary>
public class FishingWaterFacing : MonoBehaviour
{
    [Header("Dock Facing")]
    [Tooltip("Optional: the dock object. When set, the player turns toward the nearest edge of the dock instead of the swim-area center.")]
    [SerializeField] private Transform dock;

    [Header("Orientation")]
    [Tooltip("World direction to face when no dock/target is available (normalized).")]
    [SerializeField] private Vector3 lookDirection = new Vector3(0.7071f, 0f, 0.7071f);

    [Tooltip("Seconds the smooth turn toward the water takes.")]
    [SerializeField, Min(0f)] private float faceWaterDuration = 0.5f;

    [Tooltip("Downward camera pitch while fishing, in degrees (positive looks down).")]
    [SerializeField, Range(-45f, 45f)] private float waterLookPitch = 15f;

    [Tooltip("Optional scene target to turn toward. Overrides lookDirection when set.")]
    [SerializeField] private Transform waterLookTarget;

    [Tooltip("When on, and no dock is usable, face the center of the FishSwimmingArea's volume.")]
    [SerializeField] private bool faceSwimAreaCenter = true;

    private Coroutine faceRoutine;

    /// <summary>Starts the smooth turn that rotates the player body toward the water.</summary>
    public void FaceWater()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        if (faceRoutine != null) StopCoroutine(faceRoutine);
        faceRoutine = StartCoroutine(FaceWaterRoutine(player.transform));
    }

    /// <summary>Clears the fishing camera pitch (call when the session ends).</summary>
    public void ResetPitch()
    {
        PlayerSessionControl.SetPitchOffset(0f);
    }

    /// <summary>Eases the player's yaw toward the water and lowers the camera pitch.</summary>
    private IEnumerator FaceWaterRoutine(Transform player)
    {
        // Direction to face: nearest dock edge if possible, else swim-area center,
        // else an explicit target, else the configured world direction.
        Vector3 targetForward = lookDirection;
        if (TryGetDockForward(player, out Vector3 dockForward))
        {
            targetForward = dockForward;
            Debug.Log($"[FishingWaterFacing] Dock '{(dock != null ? dock.name : "none")}' facing {dockForward} from player {player.position}.");
        }
        else if (faceSwimAreaCenter && waterLookTarget == null)
        {
            FishSwimmingArea area = FindAnyObjectByType<FishSwimmingArea>();
            if (area != null)
            {
                targetForward = area.AreaCenterWorld - player.position;
                Debug.Log("[FishingWaterFacing] No usable dock; facing the swim-area center.");
            }
            else
            {
                Debug.LogWarning("[FishingWaterFacing] No usable dock or swim area; using lookDirection.");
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

        MouseLook look = PlayerSessionControl.Look;
        float startPitch = look != null ? look.PitchOffset : 0f;

        float elapsed = 0f;
        while (elapsed < faceWaterDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / faceWaterDuration));
            player.rotation = Quaternion.Slerp(startRot, endRot, t);
            if (look != null) look.SetPitchOffset(Mathf.Lerp(startPitch, waterLookPitch, t));
            yield return null;
        }

        player.rotation = endRot;
        if (look != null) look.SetPitchOffset(waterLookPitch);

        faceRoutine = null;
    }

    /// <summary>
    /// Faces outward from the closest edge of the dock footprint (left/right ends and
    /// sides), measured from exact collider corners so rotated, multi-piece docks work.
    /// Auto-finds the dock when the Inspector reference is missing or stale.
    /// </summary>
    private bool TryGetDockForward(Transform player, out Vector3 forward)
    {
        forward = Vector3.zero;
        if (!EnsureDock()) return false;

        Collider[] cols = CollectDockColliders(dock);
        if (cols.Length == 0) return false;

        Vector3 playerPos = player.position;

        // Nearest collider (used only by the single-piece fallback below).
        Collider nearest = null;
        float nearestDistance = float.PositiveInfinity;

        for (int i = 0; i < cols.Length; i++)
        {
            Vector3 closest = cols[i].ClosestPoint(playerPos);
            Vector3 delta = closest - playerPos;
            delta.y = 0f;
            float distance = delta.sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = cols[i];
            }
        }

        Transform reference = nearest != null ? nearest.transform : dock;

        // Length axis: direction between the dock's most-separated colliders.
        Vector3 longDir = LongestHorizontalAxis(cols);

        if (longDir.sqrMagnitude < 0.0001f)
        {
            // Single-piece fallback: width axis from the nearest piece's box, then the
            // horizontal perpendicular as the length axis.
            BoxCollider box = nearest as BoxCollider;
            Vector3 sideGuess;
            if (box != null)
            {
                float worldX = box.size.x * Mathf.Abs(reference.lossyScale.x);
                float worldZ = box.size.z * Mathf.Abs(reference.lossyScale.z);
                sideGuess = Flatten(worldX >= worldZ ? reference.forward : reference.right);
            }
            else
            {
                sideGuess = Flatten(reference.forward);
            }
            if (sideGuess.sqrMagnitude < 0.0001f) sideGuess = Flatten(reference.right);
            if (sideGuess.sqrMagnitude < 0.0001f) return false;

            longDir = Vector3.Cross(Vector3.up, sideGuess);
            longDir.y = 0f;
            if (longDir.sqrMagnitude < 0.0001f) return false;
            longDir.Normalize();
        }

        Vector3 sideDir = Vector3.Cross(Vector3.up, longDir);
        sideDir.y = 0f;
        if (sideDir.sqrMagnitude < 0.0001f) return false;
        sideDir.Normalize();

        // Oriented extents from exact collider corners, then face outward from the
        // closest of the four footprint edges.
        float minF = float.PositiveInfinity;
        float maxF = float.NegativeInfinity;
        float minR = float.PositiveInfinity;
        float maxR = float.NegativeInfinity;
        List<Vector3> corners = new List<Vector3>(8);

        for (int i = 0; i < cols.Length; i++)
        {
            corners.Clear();
            AddColliderCorners(cols[i], corners);

            for (int c = 0; c < corners.Count; c++)
            {
                float cf = Vector3.Dot(corners[c], longDir);
                float cr = Vector3.Dot(corners[c], sideDir);
                minF = Mathf.Min(minF, cf);
                maxF = Mathf.Max(maxF, cf);
                minR = Mathf.Min(minR, cr);
                maxR = Mathf.Max(maxR, cr);
            }
        }

        if (maxF <= minF || maxR <= minR) return false;

        float u = Vector3.Dot(playerPos, longDir);
        float v = Vector3.Dot(playerPos, sideDir);

        float distFwd = Mathf.Max(0f, maxF - u);
        float distBack = Mathf.Max(0f, u - minF);
        float distRight = Mathf.Max(0f, maxR - v);
        float distLeft = Mathf.Max(0f, v - minR);

        float nearestEdge = distFwd;
        Vector3 facing = longDir;

        if (distBack < nearestEdge) { nearestEdge = distBack; facing = -longDir; }
        if (distRight < nearestEdge) { nearestEdge = distRight; facing = sideDir; }
        if (distLeft < nearestEdge) { nearestEdge = distLeft; facing = -sideDir; }

        forward = facing;
        return forward.sqrMagnitude > 0.0001f;
    }

    /// <summary>Appends the 8 world-space corners of a collider (exact for BoxColliders, AABB otherwise).</summary>
    private static void AddColliderCorners(Collider col, List<Vector3> corners)
    {
        if (col is BoxCollider box)
        {
            Transform t = box.transform;
            Vector3 c = box.center;
            Vector3 h = box.size * 0.5f;

            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 local = c + new Vector3(x * h.x, y * h.y, z * h.z);
                corners.Add(t.TransformPoint(local));
            }
            return;
        }

        Bounds b = col.bounds;
        Vector3 min = b.min;
        Vector3 max = b.max;
        for (int x = 0; x <= 1; x++)
        for (int y = 0; y <= 1; y++)
        for (int z = 0; z <= 1; z++)
        {
            corners.Add(new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z));
        }
    }

    /// <summary>Returns true when a usable dock is available, auto-assigning one when needed.</summary>
    private bool EnsureDock()
    {
        if (dock != null && HasUsableColliders(dock)) return true;

        Transform found = FindDockInScene();
        if (found != null)
        {
            dock = found;
            return true;
        }

        return dock != null && HasUsableColliders(dock);
    }

    /// <summary>Finds the nearest dock-named object with walkable colliders.</summary>
    private Transform FindDockInScene()
    {
        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        Transform best = null;
        float bestDistance = float.PositiveInfinity;
        float bestFootprint = -1f;
        Vector3 origin = transform.position;

        for (int i = 0; i < all.Length; i++)
        {
            Transform candidate = all[i];
            if (candidate == null) continue;
            if (candidate.name.IndexOf("dock", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!HasUsableColliders(candidate)) continue;

            Collider[] cols = CollectDockColliders(candidate);
            if (cols.Length == 0) continue;

            Bounds bounds = CombinedBounds(cols);
            Vector3 closest = bounds.ClosestPoint(origin);
            float distance = (closest - origin).sqrMagnitude;
            float footprint = bounds.size.x * bounds.size.z;

            if (distance < bestDistance - 0.01f
                || (Mathf.Abs(distance - bestDistance) <= 0.01f && footprint > bestFootprint))
            {
                bestDistance = distance;
                bestFootprint = footprint;
                best = candidate;
            }
        }

        if (best != null)
        {
            Debug.Log($"[FishingWaterFacing] Auto-assigned dock '{best.name}' for water facing.");
        }
        return best;
    }

    private static bool HasUsableColliders(Transform root)
    {
        Collider[] cols = root.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            if (col != null && !col.isTrigger && col.enabled && col.gameObject.activeInHierarchy) return true;
        }
        return false;
    }

    /// <summary>All enabled, active, non-trigger colliders under the dock (handles nested hierarchies).</summary>
    private static Collider[] CollectDockColliders(Transform root)
    {
        Collider[] all = root.GetComponentsInChildren<Collider>(true);
        List<Collider> usable = new List<Collider>(all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            Collider col = all[i];
            if (col == null || col.isTrigger || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            usable.Add(col);
        }
        return usable.ToArray();
    }

    private static Bounds CombinedBounds(Collider[] cols)
    {
        Bounds bounds = cols[0].bounds;
        for (int i = 1; i < cols.Length; i++) bounds.Encapsulate(cols[i].bounds);
        return bounds;
    }

    /// <summary>Horizontal direction between the two most-separated colliders, i.e. the dock's length axis.</summary>
    private static Vector3 LongestHorizontalAxis(Collider[] cols)
    {
        Vector3 best = Vector3.zero;
        float bestSq = 0f;

        for (int i = 0; i < cols.Length; i++)
        {
            Vector3 a = cols[i].bounds.center;
            a.y = 0f;

            for (int j = i + 1; j < cols.Length; j++)
            {
                Vector3 b = cols[j].bounds.center;
                b.y = 0f;
                Vector3 delta = b - a;
                float sq = delta.sqrMagnitude;
                if (sq > bestSq)
                {
                    bestSq = sq;
                    best = delta;
                }
            }
        }

        if (bestSq < 0.5625f) return Vector3.zero;
        return best.normalized;
    }

    private static Vector3 Flatten(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }
}
