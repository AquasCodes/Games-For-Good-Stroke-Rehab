using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// TEST-ONLY STAND-IN FOR THE LIVE CAPTURY BODY, for developing without the lab cameras.
///
/// Spawns a copy of the Captury avatar (defaultLive.fbx: same skeleton, same bone names, with a mesh) as a
/// child of the UserBodyInterface and plays a recorded humanoid clip on it. Calibration, BodyVisibilityEnabler
/// and the minigame readers then find it exactly like a live body.
///
/// Switches itself off whenever a real Captury body is present (any other active, non-camera child of the
/// UserBodyInterface), and back on when that body is gone, so the same scene works at home and in the lab.
///
/// To use another recording: change the Clip (any humanoid clip exported like unknown.fbx).
/// </summary>
public class MotionPlaybackController : MonoBehaviour
{
    [Header("Body and motion")]
    [Tooltip("The Captury avatar model (Assets/CapturyPlugin/Models/defaultLive.fbx). Same bone names as the live body.")]
    public GameObject bodyPrefab;
    [Tooltip("A humanoid clip to play on the body.")]
    public AnimationClip clip;
    [Tooltip("Leave empty to find the UserBodyInterface in the scene.")]
    public Transform bodyParent;

    [Tooltip("Lifts the body so its feet stand on the floor. The Captury model's origin is at hip height, so the " +
             "recorded pose would otherwise sink into the ground. Root motion is left off so the body stays in place.")]
    public float heightOffset = 0.9f;

    [Header("Playback")]
    public bool playOnStart = true;
    public bool loop = true;
    [Range(0.1f, 2f)] public float speed = 1f;

    [Header("Behaviour")]
    [Tooltip("Hide this fake body whenever a real Captury body is present.")]
    public bool yieldToLiveBody = true;
    [Tooltip("Show a small play / pause / scrub bar at the bottom of the screen.")]
    public bool showControls = true;

    public bool IsPlaying { get; private set; }
    public float Time01 { get { return clip != null && clip.length > 0f ? _time / clip.length : 0f; } }
    public GameObject FakeBody { get { return _body; } }

    GameObject _body;
    PlayableGraph _graph;
    AnimationClipPlayable _playable;
    float _time;
    bool _graphReady;
    bool _bodyActive;

    void Start()
    {
        if (bodyParent == null)
        {
            var ubi = FindAnyObjectByType<UserBodyInterface>();
            if (ubi != null) bodyParent = ubi.transform;
        }
        if (bodyParent == null || bodyPrefab == null || clip == null)
        {
            Debug.LogWarning("[MotionPlayback] Missing body parent, body prefab or clip; fake body not created.", this);
            enabled = false;
            return;
        }

        _body = Instantiate(bodyPrefab, bodyParent);
        _body.name = "FakeCapturyBody";
        _body.transform.localPosition = new Vector3(0f, heightOffset, 0f);
        _body.transform.localRotation = Quaternion.identity;

        var animator = _body.GetComponent<Animator>();
        if (animator == null) animator = _body.AddComponent<Animator>();
        animator.applyRootMotion = false;

        _graph = PlayableGraph.Create("FakeCapturyBody");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        _playable = AnimationClipPlayable.Create(_graph, clip);
        _playable.SetSpeed(0.0);   // time is driven by hand below, so scrub and loop are exact
        var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
        output.SetSourcePlayable(_playable);
        _graph.Play();
        _graphReady = true;

        _bodyActive = true;
        IsPlaying = playOnStart;
        Apply();
    }

    void Update()
    {
        if (!_graphReady) return;

        if (yieldToLiveBody)
        {
            bool live = LiveBodyPresent();
            if (live == _bodyActive)
            {
                _bodyActive = !live;
                _body.SetActive(_bodyActive);
            }
        }

        if (!_bodyActive) return;

        if (IsPlaying)
        {
            _time += UnityEngine.Time.deltaTime * speed;
            if (_time >= clip.length)
            {
                if (loop) _time %= clip.length;
                else { _time = clip.length; IsPlaying = false; }
            }
            Apply();
        }
    }

    void OnDestroy()
    {
        if (_graphReady) _graph.Destroy();
        if (_body != null) Destroy(_body);
    }

    public void Play() { IsPlaying = true; }
    public void Pause() { IsPlaying = false; }
    public void Restart() { _time = 0f; IsPlaying = true; Apply(); }

    /// <summary>Jump to a point in the clip (0 to 1) and hold there.</summary>
    public void Seek01(float t)
    {
        if (clip == null) return;
        _time = Mathf.Clamp01(t) * clip.length;
        Apply();
    }

    void Apply()
    {
        if (_graphReady) _playable.SetTime(_time);
    }

    bool LiveBodyPresent()
    {
        if (bodyParent == null) return false;
        foreach (Transform c in bodyParent)
        {
            if (c.gameObject == _body) continue;
            if (!c.gameObject.activeSelf) continue;
            if (c.GetComponent<Camera>()) continue;
            return true;
        }
        return false;
    }

    void OnGUI()
    {
        if (!showControls || !_graphReady) return;

        // Sits in the right half of the screen, under the body view (the left half is the instruction panel).
        float half = Screen.width * 0.5f;
        float w = Mathf.Min(560f, half - 20f);
        var r = new Rect(half + (half - w) * 0.5f, Screen.height - 54f, w, 44f);
        GUI.Box(r, GUIContent.none);
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 6f, r.width - 16f, r.height - 12f));
        GUILayout.BeginHorizontal();

        if (!_bodyActive)
        {
            GUILayout.Label("Fake body hidden: a live Captury body is present.");
        }
        else
        {
            if (GUILayout.Button(IsPlaying ? "Pause" : "Play", GUILayout.Width(60f))) IsPlaying = !IsPlaying;
            if (GUILayout.Button("Restart", GUILayout.Width(60f))) Restart();
            float t = GUILayout.HorizontalSlider(Time01, 0f, 1f, GUILayout.ExpandWidth(true));
            if (Mathf.Abs(t - Time01) > 0.0001f) { IsPlaying = false; Seek01(t); }
            GUILayout.Label(_time.ToString("0.0") + " / " + clip.length.ToString("0.0") + " s", GUILayout.Width(90f));
            loop = GUILayout.Toggle(loop, "Loop", GUILayout.Width(50f));
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
