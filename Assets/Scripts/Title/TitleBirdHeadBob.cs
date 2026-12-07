using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class TitleBirdHeadBob : MonoBehaviour
{
    [Header("Auto-finds BirdAnimations joints when empty")]
    public Transform neck;
    public Transform head;

    [Header("Quick forward nod, then settle")]
    public Vector2 pauseBetweenBobs = new Vector2(1.2f, 3.2f);
    [Range(0f, 20f)] public float nodDegrees = 7f;
    [Min(0.05f)] public float dartTime = 0.10f;
    [Min(0.05f)] public float returnTime = 0.24f;
    [Range(0f, 1f)] public float doubleBobChance = 0.35f;

    [Header("Occasional curious head tilt")]
    public Vector2 pauseBetweenTilts = new Vector2(4f, 8f);
    [Range(0f, 20f)] public float tiltDegrees = 8f;
    [Min(0.2f)] public float tiltDuration = 1.3f;

    Quaternion neckRest, headRest;
    Vector3 pitchAxisInNeckParent, rollAxisInHeadParent;
    float bobWait, bobTime, tiltWait, tiltTime;
    float bobStrength, tiltStrength;
    bool bobbing, tilting, secondBob, ready;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        neck = FindJoint(neck, "jnt_neck");
        head = FindJoint(head, "jnt_head");
        if (neck == null || head == null || neck == head)
        {
            Debug.LogWarning("Head bob: assign separate jnt_neck and jnt_head joints.", this);
            return;
        }
        neckRest = neck.localRotation;
        headRest = head.localRotation;

        // Derive anatomical axes from the actual rig instead of assuming FBX Euler axes.
        Transform spine = FindJoint(null, "jnt_spine");
        Vector3 facing = head.position - (spine != null ? spine.position : neck.position);
        facing = Vector3.ProjectOnPlane(facing, transform.up);
        if (facing.sqrMagnitude < 0.000001f) facing = transform.forward;
        facing.Normalize();
        Vector3 right = Vector3.Cross(transform.up, facing).normalized;
        pitchAxisInNeckParent = ParentDirection(neck, right);
        rollAxisInHeadParent = ParentDirection(head, facing);

        bobWait = RandomPause(pauseBetweenBobs);
        tiltWait = RandomPause(pauseBetweenTilts);
        bobbing = tilting = secondBob = false;
        followUpPending = false;
        bobTime = tiltTime = 0f;
        ready = true;
    }

    static Vector3 ParentDirection(Transform bone, Vector3 worldDirection)
    {
        return bone.parent != null ? bone.parent.InverseTransformDirection(worldDirection).normalized : worldDirection;
    }

    Transform FindJoint(Transform assigned, string exactName)
    {
        if (assigned != null && assigned.IsChildOf(transform)) return assigned;
        foreach (Transform joint in GetComponentsInChildren<Transform>(true))
        {
            string jointName = joint.name;
            int colon = jointName.LastIndexOf(':');
            if (colon >= 0) jointName = jointName.Substring(colon + 1);
            if (jointName == exactName) return joint;
        }
        return null;
    }

    static float RandomPause(Vector2 range)
    {
        float min = Mathf.Max(0.1f, Mathf.Min(range.x, range.y));
        return Random.Range(min, Mathf.Max(min, Mathf.Max(range.x, range.y)));
    }

    void LateUpdate()
    {
        if (!ready || neck == null || head == null) return;
        float dt = Time.unscaledDeltaTime;
        float nod = 0f, tilt = 0f;
        if (!bobbing)
        {
            bobWait -= dt;
            if (bobWait <= 0f)
            {
                bobbing = true;
                bobTime = 0f;
                bobStrength = Random.Range(0.7f, 1f);
                secondBob = !followUpPending && Random.value < doubleBobChance;
                followUpPending = false;
            }
        }
        if (bobbing)
        {
            bobTime += dt;
            float dart = Mathf.Max(0.05f, dartTime);
            float settle = Mathf.Max(0.05f, returnTime);
            if (bobTime < dart)
                nod = Mathf.SmoothStep(0f, 1f, bobTime / dart);
            else if (bobTime < dart + settle)
                nod = 1f - Mathf.SmoothStep(0f, 1f, (bobTime - dart) / settle);
            else
            {
                bobbing = false;
                bobWait = secondBob ? 0.16f : RandomPause(pauseBetweenBobs);
                // A follow-up bob never schedules another follow-up.
                if (secondBob) followUpPending = true;
            }
            nod *= nodDegrees * bobStrength;
        }

        if (!tilting)
        {
            tiltWait -= dt;
            if (tiltWait <= 0f)
            {
                tilting = true;
                tiltTime = 0f;
                tiltStrength = Random.Range(0.65f, 1f) * (Random.value < 0.5f ? -1f : 1f);
            }
        }
        if (tilting)
        {
            tiltTime += dt;
            float progress = tiltTime / Mathf.Max(0.2f, tiltDuration);
            if (progress < 0.25f) tilt = Mathf.SmoothStep(0f, 1f, progress / 0.25f);
            else if (progress < 0.65f) tilt = 1f;
            else if (progress < 1f) tilt = 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.65f) / 0.35f);
            else
            {
                tilting = false;
                tiltWait = RandomPause(pauseBetweenTilts);
            }
            tilt *= tiltDegrees * tiltStrength;
        }

        // Set from rest, never add to last frame: no rotation drift or high-frequency jitter.
        neck.localRotation = Quaternion.AngleAxis(nod, pitchAxisInNeckParent) * neckRest;
        head.localRotation = Quaternion.AngleAxis(tilt, rollAxisInHeadParent) * headRest;
    }

    bool followUpPending;

    void OnDisable()
    {
        if (!ready) return;
        if (neck != null) neck.localRotation = neckRest;
        if (head != null) head.localRotation = headRest;
        ready = false;
        followUpPending = false;
    }
}
