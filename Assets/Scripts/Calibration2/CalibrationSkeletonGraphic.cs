using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class CalibrationSkeletonGraphic : MaskableGraphic
{
    static readonly string[] Joints =
    {
        "Hips", "Spine2", "Neck", "Head",
        "LeftArm", "LeftForeArm", "LeftHand",
        "RightArm", "RightForeArm", "RightHand",
        "LeftUpLeg", "LeftLeg", "LeftFoot",
        "RightUpLeg", "RightLeg", "RightFoot"
    };

    static readonly (int From, int To)[] Bones =
    {
        (0, 1), (1, 2), (2, 3),
        (2, 4), (4, 5), (5, 6), (2, 7), (7, 8), (8, 9),
        (0, 10), (10, 11), (11, 12), (0, 13), (13, 14), (14, 15)
    };
    static readonly Vector3 ScreenRight = Quaternion.Euler(0, 205, 0) * Vector3.right;

    readonly Transform[] joints = new Transform[Joints.Length];
    readonly Vector2[] points = new Vector2[Joints.Length];
    GameObject body;
    bool resolved;
    Vector2 framedCenter;
    float framedScale;

    public bool HasTracking { get; private set; }

    void LateUpdate()
    {
        GameObject current = UserBodyInterface.GetBodyObject();
        if (current != body)
        {
            body = current;
            resolved = false;
            framedScale = 0;
        }

        bool tracked = body && body.activeInHierarchy && SamplePose();
        if (tracked || tracked != HasTracking)
        {
            HasTracking = tracked;
            SetVerticesDirty();
        }
    }

    bool SamplePose()
    {
        if (!resolved)
        {
            for (int i = 0; i < Joints.Length; i++)
            {
                var limb = UserBodyInterface.GetLimb(Joints[i]);
                if (!limb) return false;
                joints[i] = limb.transform;
            }
            resolved = true;
        }

        Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < joints.Length; i++)
        {
            if (!joints[i])
            {
                resolved = false;
                return false;
            }

            Vector3 position = joints[i].position;
            // Keep the original camera's mirrored sides and show some depth in the frontal panel.
            Vector2 projected = new(Vector3.Dot(position, ScreenRight), position.y);
            if (!float.IsFinite(projected.x) || !float.IsFinite(projected.y)) return false;
            points[i] = projected;
            min = Vector2.Min(min, projected);
            max = Vector2.Max(max, projected);
        }

        Vector2 size = max - min;
        if (size.y < .05f) return false;
        Rect area = rectTransform.rect;
        Vector2 center = (min + max) * .5f;
        float fit = Mathf.Min(area.width * .82f / Mathf.Max(size.x, .05f), area.height * .82f / size.y);
        if (framedScale == 0)
        {
            framedScale = fit;
            framedCenter = center;
        }
        else
        {
            float blend = 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime);
            framedCenter = Vector2.Lerp(framedCenter, center, blend);
            framedScale = Mathf.Min(fit, Mathf.Lerp(framedScale, fit, blend));
        }

        for (int i = 0; i < points.Length; i++)
            points[i] = area.center + (points[i] - framedCenter) * framedScale;
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!HasTracking) return;

        foreach (var bone in Bones)
        {
            Vector2 start = points[bone.From];
            Vector2 end = points[bone.To];
            Vector2 normal = Vector2.Perpendicular(end - start).normalized * 3;
            int first = mesh.currentVertCount;
            mesh.AddVert(start - normal, color, Vector2.zero);
            mesh.AddVert(start + normal, color, Vector2.zero);
            mesh.AddVert(end + normal, color, Vector2.zero);
            mesh.AddVert(end - normal, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        for (int i = 0; i < points.Length; i++)
        {
            float radius = i == 3 ? 15 : 6;
            int center = mesh.currentVertCount;
            mesh.AddVert(points[i], color, Vector2.zero);
            const int segments = 12;
            for (int vertex = 0; vertex < segments; vertex++)
            {
                float angle = vertex * (2 * Mathf.PI / segments);
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                mesh.AddVert(points[i] + offset, color, Vector2.zero);
                mesh.AddTriangle(center, center + 1 + vertex, center + 1 + (vertex + 1) % segments);
            }
        }
    }
}
