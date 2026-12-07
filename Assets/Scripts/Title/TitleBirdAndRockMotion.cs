using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class TitleBirdAndRockMotion : MonoBehaviour
{
    public Transform rock;
    [Header("Bird and log drift together (world units)")]
    public Vector3 driftAmplitude = new Vector3(0.08f, 0.035f, 0.025f);
    [Min(1f)] public float driftPeriod = 6f;
    [Header("Symmetrical wing motion")]
    [Min(2f)] public float flapInterval = 7f;
    [Min(0.2f)] public float flapDuration = 1.6f;
    [Range(0f, 55f)] public float wingLiftDegrees = 22f;
    public Transform leftWing, rightWing;
    [Header("Alternating foot steps")]
    [Min(2f)] public float stepInterval = 5.5f;
    [Min(0.2f)] public float stepDuration = 0.85f;
    [Range(0f, 0.3f)] public float stepHeightFraction = 0.12f;
    [Range(0f, 0.15f)] public float stepForwardFraction = 0.025f;
    public Transform leftLeg, leftKnee, leftAnkle;
    public Transform rightLeg, rightKnee, rightAnkle;
    [Tooltip("Pauses existing Animators while enabled; restores them on disable.")]
    public bool pauseExistingAnimators = true;

    struct Pose
    {
        public Transform bone;
        public Vector3 position;
        public Quaternion rotation;
    }
    readonly List<Pose> poses = new List<Pose>();
    readonly List<Animator> pausedAnimators = new List<Animator>();
    Vector3 birdStart, rockStart, forwardInRoot;
    float elapsed;
    bool ready, sharedDrift;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        leftWing = Resolve(leftWing, "jnt_L_wing1");
        rightWing = Resolve(rightWing, "jnt_R_wing1");
        leftLeg = Resolve(leftLeg, "jnt_L_leg");
        leftKnee = Resolve(leftKnee, "jnt_L_knee");
        leftAnkle = Resolve(leftAnkle, "jnt_L_ankle");
        rightLeg = Resolve(rightLeg, "jnt_R_leg");
        rightKnee = Resolve(rightKnee, "jnt_R_knee");
        rightAnkle = Resolve(rightAnkle, "jnt_R_ankle");
        poses.Clear();
        pausedAnimators.Clear();
        if (pauseExistingAnimators)
            foreach (Animator animator in GetComponentsInChildren<Animator>(true))
                if (animator.enabled)
                {
                    pausedAnimators.Add(animator);
                    animator.enabled = false;
                }
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            if (bone != transform && (bone.name.StartsWith("jnt_") || bone.name.Contains(":jnt_")))
                poses.Add(new Pose { bone = bone, position = bone.localPosition, rotation = bone.localRotation });
        birdStart = transform.position;
        if (rock != null) rockStart = rock.position;
        sharedDrift = rock != null && (rock == transform || rock.IsChildOf(transform) || transform.IsChildOf(rock));
        Transform head = Resolve(null, "jnt_head"), spine = Resolve(null, "jnt_spine");
        Vector3 facing = head != null && spine != null ? head.position - spine.position : transform.forward;
        facing = Vector3.ProjectOnPlane(facing, transform.up);
        forwardInRoot = transform.InverseTransformDirection(facing.sqrMagnitude > 0.000001f ? facing.normalized : transform.forward);
        elapsed = 0f;
        ready = true;
        if (leftWing == null || rightWing == null)
            Debug.LogWarning("Title bird: assign jnt_L_wing1 and jnt_R_wing1 if the joints were renamed.", this);
        if (!ValidLeg(leftLeg, leftKnee, leftAnkle) || !ValidLeg(rightLeg, rightKnee, rightAnkle))
            Debug.LogWarning("Title bird: incomplete leg chains; missing leg steps will be skipped.", this);
    }

    Transform Resolve(Transform assigned, string exactName)
    {
        if (assigned != null && assigned.IsChildOf(transform)) return assigned;
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
        {
            string name = bone.name;
            int colon = name.LastIndexOf(':');
            if (colon >= 0) name = name.Substring(colon + 1);
            if (name == exactName) return bone;
        }
        return null;
    }

    void RestoreBones()
    {
        foreach (Pose pose in poses)
        {
            if (pose.bone == null) continue;
            pose.bone.localPosition = pose.position;
            pose.bone.localRotation = pose.rotation;
        }
    }

    void LateUpdate()
    {
        if (!ready) return;
        elapsed += Time.unscaledDeltaTime;
        RestoreBones();
        float phase = elapsed * Mathf.PI * 2f / Mathf.Max(1f, driftPeriod);
        Vector3 offset = new Vector3(Mathf.Sin(phase) * driftAmplitude.x,
            Mathf.Sin(phase * 2f) * driftAmplitude.y, Mathf.Sin(phase) * driftAmplitude.z);
        if (rock != null && transform.IsChildOf(rock))
            rock.position = rockStart + offset;
        else
        {
            transform.position = birdStart + offset;
            if (rock != null && !sharedDrift) rock.position = rockStart + offset;
        }

        Vector3 forward = transform.TransformDirection(forwardInRoot).normalized;
        float interval = Mathf.Max(2f, flapInterval);
        float duration = Mathf.Min(Mathf.Max(0.2f, flapDuration), interval);
        float cycle = Mathf.Repeat(elapsed + interval - Mathf.Min(2f, interval), interval);
        // Two smooth lifts per burst; all joints return exactly to the cached rest pose.
        float flap = cycle < duration ? Mathf.Pow(Mathf.Sin(cycle / duration * Mathf.PI * 2f), 2f) : 0f;
        if (leftWing != null && rightWing != null)
        {
            Vector3 across = rightWing.position - leftWing.position;
            float sign = Vector3.Dot(Vector3.Cross(forward, across), transform.up) >= 0f ? 1f : -1f;
            // A shared world-space axis avoids mirrored FBX pre-rotation errors.
            leftWing.rotation = Quaternion.AngleAxis(-sign * wingLiftDegrees * flap, forward) * leftWing.rotation;
            rightWing.rotation = Quaternion.AngleAxis(sign * wingLiftDegrees * flap, forward) * rightWing.rotation;
        }
        float oneStep = Mathf.Max(0.2f, stepDuration);
        float stepCycle = Mathf.Repeat(elapsed, Mathf.Max(stepInterval, oneStep * 2f + 0.2f));
        StepLeg(leftLeg, leftKnee, leftAnkle, StepPulse(stepCycle, oneStep), forward);
        StepLeg(rightLeg, rightKnee, rightAnkle, StepPulse(stepCycle - oneStep - 0.15f, oneStep), forward);
    }

    static float StepPulse(float time, float duration)
    {
        if (time <= 0f || time >= duration) return 0f;
        float wave = Mathf.Sin(time / duration * Mathf.PI);
        return wave * wave;
    }

    static bool ValidLeg(Transform hip, Transform knee, Transform ankle)
    {
        return hip != null && knee != null && ankle != null && knee.IsChildOf(hip) && ankle.IsChildOf(knee);
    }

    void StepLeg(Transform hip, Transform knee, Transform ankle, float lift, Vector3 forward)
    {
        if (lift <= 0f || !ValidLeg(hip, knee, ankle)) return;
        Vector3 h = hip.position, k = knee.position, a = ankle.position;
        float upper = Vector3.Distance(h, k), lower = Vector3.Distance(k, a);
        if (upper < 0.00001f || lower < 0.00001f) return;
        Quaternion ankleRest = ankle.rotation;
        float length = upper + lower;
        Vector3 target = a + (transform.up * stepHeightFraction + forward * stepForwardFraction) * (length * lift);
        Vector3 delta = target - h;
        if (delta.sqrMagnitude < 0.00000001f) return;
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + length * 0.0001f, length * 0.9999f);
        Vector3 direction = delta.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(k - h, (a - h).normalized);
        if (bend.sqrMagnitude < length * length * 0.000001f) bend = forward;
        bend = Vector3.ProjectOnPlane(bend, direction).normalized;
        if (bend.sqrMagnitude < 0.001f) bend = Vector3.Cross(direction, transform.right).normalized;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 desiredKnee = h + direction * along + bend * height;
        hip.rotation = Quaternion.FromToRotation(k - h, desiredKnee - h) * hip.rotation;
        Vector3 clampedTarget = h + direction * distance;
        knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, clampedTarget - knee.position) * knee.rotation;
        // Keep the sole level; bend the connected leg chain instead of translating a detached foot.
        ankle.rotation = ankleRest;
    }

    void OnDisable()
    {
        if (!ready) return;
        if (rock != null) rock.position = rockStart;
        transform.position = birdStart;
        RestoreBones();
        foreach (Animator animator in pausedAnimators)
            if (animator != null) animator.enabled = true;
        pausedAnimators.Clear();
        ready = false;
    }
}
