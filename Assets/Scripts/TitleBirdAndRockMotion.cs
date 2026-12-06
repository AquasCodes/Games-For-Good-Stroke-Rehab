using System.Collections.Generic;
using UnityEngine;

public sealed class TitleBirdAndRockMotion : MonoBehaviour
{
    public Transform rock;
    [Header("World-space drift (bird and rock move together)")]
    public Vector3 driftAmplitude = new Vector3(0.08f, 0.035f, 0.025f);
    [Min(1f)] public float driftPeriod = 6f;
    [Header("Two wing flaps per interval")]
    [Min(1f)] public float flapInterval = 7f;
    [Min(0.1f)] public float flapDuration = 1.6f;
    [Range(0f, 70f)] public float flapDegrees = 35f;
    public Vector3 flapAxisInBirdSpace = Vector3.forward;

    struct WingPose
    {
        public Transform wing;
        public Vector3 position, scale, pivot;
        public Quaternion rotation;
        public float side;
    }
    readonly List<WingPose> wings = new List<WingPose>();
    Vector3 birdStart, rockStart;
    float elapsed;
    bool ready;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        birdStart = transform.position;
        if (rock != null) rockStart = rock.position;
        elapsed = 0f;
        wings.Clear();
        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (part == transform || !part.name.ToLowerInvariant().Contains("wing")) continue;
            var mesh = part.GetComponent<MeshFilter>();
            if (mesh == null || mesh.sharedMesh == null) continue;
            Bounds bounds = mesh.sharedMesh.bounds;
            Vector3 center = transform.InverseTransformPoint(part.TransformPoint(bounds.center));
            // Shoulder: upper/inner portion of the folded wing, expressed in bird space.
            Vector3 pivot = center;
            pivot.x *= 0.55f;
            Vector3 top = transform.InverseTransformPoint(part.TransformPoint(bounds.center + Vector3.up * bounds.extents.y));
            pivot.y = Mathf.Max(center.y, top.y);
            wings.Add(new WingPose { wing = part, position = part.localPosition,
                rotation = part.localRotation, scale = part.localScale,
                pivot = pivot, side = center.x < 0f ? -1f : 1f });
        }
        if (wings.Count == 0) Debug.LogWarning("No independent wing meshes found for title bird.", this);
        ready = true;
    }

    void LateUpdate()
    {
        if (!ready) return;
        elapsed += Time.unscaledDeltaTime;
        float phase = elapsed * Mathf.PI * 2f / Mathf.Max(1f, driftPeriod);
        Vector3 offset = new Vector3(Mathf.Sin(phase) * driftAmplitude.x,
            Mathf.Sin(phase * 2f) * driftAmplitude.y,
            Mathf.Sin(phase) * driftAmplitude.z);
        transform.position = birdStart + offset;
        if (rock != null) rock.position = rockStart + offset;

        float cycle = Mathf.Repeat(elapsed + Mathf.Max(0f, flapInterval - 2f), Mathf.Max(1f, flapInterval));
        float duration = Mathf.Min(Mathf.Max(0.1f, flapDuration), Mathf.Max(1f, flapInterval));
        float flap = cycle < duration ? Mathf.Pow(Mathf.Sin(cycle / duration * Mathf.PI * 2f), 2f) : 0f;
        Vector3 axis = transform.TransformDirection(flapAxisInBirdSpace.normalized);
        foreach (WingPose pose in wings)
        {
            if (pose.wing == null) continue;
            pose.wing.localPosition = pose.position;
            pose.wing.localRotation = pose.rotation;
            pose.wing.localScale = pose.scale;
            pose.wing.RotateAround(transform.TransformPoint(pose.pivot), axis, pose.side * flapDegrees * flap);
        }
    }

    void OnDisable()
    {
        if (!ready) return;
        transform.position = birdStart;
        if (rock != null) rock.position = rockStart;
        foreach (WingPose pose in wings)
        {
            if (pose.wing == null) continue;
            pose.wing.localPosition = pose.position;
            pose.wing.localRotation = pose.rotation;
            pose.wing.localScale = pose.scale;
        }
        ready = false;
    }
}
