using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// THE ON-SCREEN PORTRAIT AND DISPLAY-MODE SWITCH. One per scene, on the CompanionPortrait prefab.
///
///   - The portrait (top-left) is ALWAYS visible. It holds a blank image slot for future art.
///   - Q toggles Scene Mode / Portrait Mode (see CompanionDisplayMode). It only changes whether the 3D model
///     is visible. Scenes that need the screen (Calibration, minigames) add CompanionForcePortrait, which
///     locks Portrait Mode and makes Q do nothing.
///   - In Portrait Mode the speech bubble hangs beside the portrait instead of from Buddy's head.
///   - A small badge shows the key and the current mode. A status line says Speaking / Listening / Thinking
///     in words, so nothing depends on colour alone.
///
/// Hiding only turns off the model's renderers (like CompanionVisibilityToggle); the brain, voice, dialogue
/// and audio keep running, so Buddy can still talk while only the portrait is shown.
/// </summary>
public class CompanionDisplayController : MonoBehaviour
{
    [Header("Companion (leave empty to find the AvatarBrain in the scene)")]
    public AvatarBrain brain;

    [Header("Portrait UI")]
    [Tooltip("The portrait frame. The speech bubble is placed beside it.")]
    public RectTransform portraitFrame;
    [Tooltip("The image slot for future portrait art. Blank for now.")]
    public Image portraitImage;
    [Tooltip("Ring around the portrait that pulses while Buddy is speaking.")]
    public Image speakingRing;
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI statusLabel;
    [Tooltip("The little pill under the portrait: key cap and mode text.")]
    public TextMeshProUGUI badgeKey;
    public TextMeshProUGUI badgeLabel;
    public Image badgeBackground;
    public Button portraitButton;

    [Header("Behaviour")]
    public bool useHotkey = true;
#if ENABLE_INPUT_SYSTEM
    public UnityEngine.InputSystem.Key hotkey = UnityEngine.InputSystem.Key.Q;
#endif
    [Tooltip("Seconds the 'locked' hint stays up after pressing Q while portrait is forced.")]
    public float lockedHintSeconds = 3f;

    [Header("Texts")]
    public string sceneModeText = "Buddy is in the scene";
    public string portraitModeText = "Buddy is in the portrait";
    public string lockedText = "Portrait only during exercises";

    [Header("Events")]
    [Tooltip("Fired when the portrait is clicked. Hook up 'repeat last instruction' here later.")]
    public UnityEvent onPortraitClicked;

    public bool IsModelHidden { get { return _hidden.Count > 0; } }

    readonly List<Renderer> _hidden = new List<Renderer>();
    AvatarSpeechBubble _bubble;
    AudioSource _voice;
    float _nextFind;
    float _hintUntil;
    float _clickFlashUntil;
    Color _ringIdle;

    void Awake()
    {
        if (portraitButton == null && portraitFrame != null) portraitButton = portraitFrame.GetComponent<Button>();
        if (portraitButton != null) portraitButton.onClick.AddListener(OnClicked);
        if (speakingRing != null) _ringIdle = speakingRing.color;
    }

    void OnEnable()
    {
        CompanionDisplayMode.Changed += Refresh;
        Resolve();
        Refresh();
    }

    void OnDisable()
    {
        CompanionDisplayMode.Changed -= Refresh;
        ShowModel();
        if (_bubble != null) _bubble.useScreenAnchor = false;
    }

    void OnDestroy()
    {
        if (portraitButton != null) portraitButton.onClick.RemoveListener(OnClicked);
    }

    void Resolve()
    {
        if (brain == null) brain = FindAnyObjectByType<AvatarBrain>(FindObjectsInactive.Include);
        if (brain != null)
        {
            _bubble = brain.GetComponentInChildren<AvatarSpeechBubble>(true);
            _voice = brain.GetComponent<AudioSource>();
            if (nameLabel != null && brain.persona != null && !string.IsNullOrEmpty(brain.persona.characterName))
                nameLabel.text = brain.persona.characterName;
        }
    }

    void Update()
    {
        // Buddy may be created a moment after the portrait; keep looking until found.
        if (brain == null && Time.unscaledTime >= _nextFind)
        {
            _nextFind = Time.unscaledTime + 0.5f;
            Resolve();
            if (brain != null) Refresh();
        }

#if ENABLE_INPUT_SYSTEM
        if (useHotkey)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb[hotkey].wasPressedThisFrame)
            {
                if (!CompanionDisplayMode.Toggle()) _hintUntil = Time.unscaledTime + lockedHintSeconds;
                RefreshBadge();
            }
        }
#endif
    }

    void LateUpdate()
    {
        // Tell the bubble where the portrait is (GUI pixels, origin top-left).
        if (_bubble != null && portraitFrame != null)
        {
            var corners = new Vector3[4];
            portraitFrame.GetWorldCorners(corners);
            // Overlay canvas: world corners are already screen pixels (origin bottom-left).
            float xMin = corners[0].x, xMax = corners[2].x, yBottom = corners[0].y, yTop = corners[2].y;
            _bubble.screenAnchorRect = new Rect(xMin, Screen.height - yTop, xMax - xMin, yTop - yBottom);
            _bubble.useScreenAnchor = CompanionDisplayMode.Effective == CompanionDisplay.Portrait;
        }

        UpdateStatus();
    }

    void Refresh()
    {
        if (CompanionDisplayMode.Effective == CompanionDisplay.Portrait) HideModel(); else ShowModel();
        if (_bubble != null) _bubble.useScreenAnchor = CompanionDisplayMode.Effective == CompanionDisplay.Portrait;
        RefreshBadge();
    }

    void HideModel()
    {
        if (brain == null || _hidden.Count > 0) return;
        foreach (var r in brain.GetComponentsInChildren<Renderer>(true))
            if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
    }

    void ShowModel()
    {
        foreach (var r in _hidden) if (r != null) r.enabled = true;
        _hidden.Clear();
    }

    void RefreshBadge()
    {
        bool forced = CompanionDisplayMode.IsForced;
        bool portrait = CompanionDisplayMode.Effective == CompanionDisplay.Portrait;

        if (badgeKey != null) badgeKey.text = "Q";
        if (badgeLabel != null)
        {
            bool hint = forced && Time.unscaledTime < _hintUntil;
            badgeLabel.text = forced ? lockedText : (portrait ? portraitModeText : sceneModeText);
            badgeLabel.fontStyle = hint ? FontStyles.Bold : FontStyles.Normal;
        }
        if (badgeBackground != null)
            badgeBackground.color = forced ? new Color(0.25f, 0.25f, 0.28f, 0.85f) : new Color(0.1f, 0.35f, 0.45f, 0.9f);
    }

    void UpdateStatus()
    {
        bool speaking = (_voice != null && _voice.isPlaying) || (brain != null && brain.CurrentState == AvatarBrain.State.Speaking);
        string status = "";
        if (brain != null)
        {
            if (brain.CurrentState == AvatarBrain.State.Recording) status = "Listening...";
            else if (brain.CurrentState == AvatarBrain.State.Thinking) status = "Thinking...";
            else if (speaking) status = "Speaking...";
        }
        if (statusLabel != null) statusLabel.text = status;

        if (speakingRing != null)
        {
            float flash = Time.unscaledTime < _clickFlashUntil ? 1f : 0f;
            float pulse = speaking ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
            var c = _ringIdle;
            c.a = Mathf.Max(_ringIdle.a, Mathf.Max(pulse, flash));
            speakingRing.color = Color.Lerp(_ringIdle, new Color(1f, 0.85f, 0.3f, 1f), Mathf.Max(pulse, flash));
            speakingRing.color = new Color(speakingRing.color.r, speakingRing.color.g, speakingRing.color.b, c.a);
        }

        // The locked hint fades back to the normal text once its time is up.
        if (CompanionDisplayMode.IsForced && Time.unscaledTime >= _hintUntil && badgeLabel != null && badgeLabel.fontStyle != FontStyles.Normal)
            RefreshBadge();
    }

    void OnClicked()
    {
        _clickFlashUntil = Time.unscaledTime + 0.35f;
        onPortraitClicked.Invoke();
    }
}
