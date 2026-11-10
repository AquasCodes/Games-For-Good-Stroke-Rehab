using UnityEngine;

/// <summary>
/// Simple idle + talking motion for the rigid-part PigeonBasic (no skeleton, no Animator).
///
/// Idle:    slow breathing bob, gentle sway, an occasional head tilt.
/// Talking: head bobs and the beak flaps with the voice, body bounces a little.
///
/// Reads the speaking state from AvatarBody.CurrentMood and the loudness from
/// AvatarLipSync.CurrentOpen. At startup it groups the model's loose parts under
/// two runtime-created pivots (BodyRig, HeadRig); the scene and the FBX are not
/// modified. Everything is SET from the cached rest pose in LateUpdate, so
/// nothing accumulates.
/// </summary>
public class PigeonProceduralAnimator : MonoBehaviour
{
    [Header("Wiring (leave empty to auto-find by name)")]
    public AvatarBody body;
    public AvatarLipSync lipSync;
    public Transform head;       // "Head1"
    public Transform beakUpper;  // "polySurface1"
    public Transform beakLower;  // "polySurface2"
    [Tooltip("Extra parts that move with the head (beak, eyes, crest). Auto-filled by name.")]
    public Transform[] headParts;
    [Tooltip("Parts that stay planted (legs). Everything else bobs with the body.")]
    public Transform[] staticParts;

    [Header("Idle")]
    public float breathSpeed = 0.35f;        // cycles per second
    [Tooltip("Chest swell while breathing (fraction, 0.012 = 1.2%). Scales about the hip, so the legs never detach.")]
    public float breathScale = 0.012f;
    public float swayDegrees = 1f;
    public float idlePitchDegrees = 1f;      // slow forward/back rock about the hip
    public float tiltDegrees = 10f;
    public Vector2 tiltEvery = new Vector2(3f, 7f);
    public float tiltDuration = 1.2f;

    [Header("Talking")]
    public float talkBobDegrees = 6f;        // head nod at full voice
    public float talkBobSpeed = 5f;
    public float talkRockDegrees = 2.5f;     // body rocks about the hip at full voice
    [Range(0f, 1f), Tooltip("Where the head pivots: 0 = at the face, 1 = at the middle of the neck/chest piece.")]
    public float headPivotLow = 0.55f;
    public float beakOpenDegrees = 18f;
    public Vector3 beakAxis = Vector3.right; // local axis the beak halves open around (calibrate)
    public float blendSpeed = 5f;

    Transform _bodyRig, _headRig;
    Quaternion _headRestRot, _upperRest, _lowerRest;
    float _talk, _seed, _tiltTimer, _tiltPhase = -1f, _tiltSign = 1f, _energy;

    void Awake()
    {
        if (body == null) body = GetComponent<AvatarBody>();
        if (lipSync == null) lipSync = GetComponent<AvatarLipSync>();
        if (head == null) head = Find("Head1");
        if (beakUpper == null) beakUpper = Find("polySurface1");
        if (beakLower == null) beakLower = Find("polySurface2");
        if (headParts == null || headParts.Length == 0)
            headParts = Collect("Head1", "beakOpen", "eyeL1", "eyeR1", "feature1");
        if (staticParts == null || staticParts.Length == 0)
            staticParts = Collect("legs");

        if (head == null) { Debug.LogWarning("[AvatarKit] PigeonProceduralAnimator: no 'Head1' found."); enabled = false; return; }

        // BodyRig: everything except the legs. HeadRig (inside it): the head, beak, eyes, crest.
        _bodyRig = new GameObject("BodyRig").transform;
        _bodyRig.SetParent(transform, false);
        _headRig = new GameObject("HeadRig").transform;
        _headRig.SetParent(_bodyRig, false);
        // BodyRig pivots at the hips (so scale/rotation never lifts the body off the legs);
        // HeadRig pivots part-way down the neck so a nod doesn't swing the whole chest.
        var hip = transform.Find("body/Body");   // the torso mesh; its pivot sits at the hips
        _bodyRig.position = hip != null ? hip.position : transform.position;
        var hr = head.GetComponent<Renderer>();
        Vector3 neck = head.position;
        if (hr != null) neck.y = Mathf.Lerp(head.position.y, hr.bounds.center.y, headPivotLow);
        _headRig.position = neck;

        var skip = new System.Collections.Generic.HashSet<Transform>(staticParts);
        var heads = new System.Collections.Generic.HashSet<Transform>(headParts);
        var topLevel = new System.Collections.Generic.List<Transform>();
        foreach (Transform c in transform)
            if (c != _bodyRig) topLevel.Add(c);
        foreach (var c in topLevel)
        {
            if (skip.Contains(c)) continue;
            c.SetParent(heads.Contains(c) ? _headRig : _bodyRig, true);
        }

        _headRestRot = _headRig.localRotation;
        if (beakUpper != null) _upperRest = beakUpper.localRotation;
        if (beakLower != null) _lowerRest = beakLower.localRotation;

        _seed = Random.value * 100f;
        _tiltTimer = Random.Range(tiltEvery.x, tiltEvery.y);
    }

    Transform Find(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    Transform[] Collect(params string[] names)
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var n in names) { var t = Find(n); if (t != null) list.Add(t); }
        return list.ToArray();
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool talking = body != null && body.CurrentMood == AvatarBody.Mood.Talking;
        _talk = Mathf.MoveTowards(_talk, talking ? 1f : 0f, dt * blendSpeed * 0.5f);

        // Voice loudness 0..1. If the lip-sync isn't measuring, fall back to a steady value
        // so she still moves while talking.
        float target = lipSync != null ? Mathf.Clamp01(lipSync.CurrentOpen / 60f) : 0f;
        if (talking && target < 0.02f) target = 0.5f;
        _energy = Mathf.Lerp(_energy, talking ? target : 0f, dt * 12f);

        float t = Time.time + _seed;

        // ---- idle ----
        float breath = Mathf.Sin(t * Mathf.PI * 2f * breathSpeed);
        float sway = Mathf.Sin(t * Mathf.PI * 2f * 0.11f) * swayDegrees;
        float tilt = 0f;
        if (_tiltPhase >= 0f)
        {
            _tiltPhase += dt / tiltDuration;
            tilt = Mathf.Sin(Mathf.Clamp01(_tiltPhase) * Mathf.PI) * tiltDegrees * _tiltSign;
            if (_tiltPhase >= 1f) { _tiltPhase = -1f; _tiltTimer = Random.Range(tiltEvery.x, tiltEvery.y); }
        }
        else if (!talking && (_tiltTimer -= dt) <= 0f)
        {
            _tiltPhase = 0f;
            _tiltSign = Random.value < 0.5f ? -1f : 1f;
        }

        // ---- talking ----
        float talkWave = Mathf.Sin(t * talkBobSpeed);
        float headPitch = talkWave * talkBobDegrees * _energy;
        float headYaw = Mathf.Sin(t * talkBobSpeed * 0.5f) * 3f * _energy;
        float rock = Mathf.Sin(t * talkBobSpeed - 0.8f) * talkRockDegrees * _energy
                   + Mathf.Sin(t * Mathf.PI * 2f * 0.17f) * idlePitchDegrees;

        // No translation: the body only rotates and swells about the hips, so it stays attached to the legs.
        _bodyRig.localRotation = Quaternion.Euler(rock, 0f, sway);
        _bodyRig.localScale = new Vector3(1f, 1f + breath * breathScale, 1f + breath * breathScale * 0.5f);

        _headRig.localRotation = _headRestRot * Quaternion.Euler(headPitch, headYaw, tilt);

        // beak flaps with the voice while talking
        float open = _energy * beakOpenDegrees;
        if (beakUpper != null) beakUpper.localRotation = _upperRest * Quaternion.AngleAxis(-open, beakAxis);
        if (beakLower != null) beakLower.localRotation = _lowerRest * Quaternion.AngleAxis(open, beakAxis);
    }
}
