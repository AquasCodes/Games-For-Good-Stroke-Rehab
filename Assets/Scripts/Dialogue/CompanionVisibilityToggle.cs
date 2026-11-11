using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// SHOW / HIDE BUDDY. Reusable in any scene: put this on a UI button (or use the CompanionToggleCanvas
/// prefab), and point "Companion" at the AICompanion object (it finds one automatically if empty).
///
/// Hiding turns off ONLY what you can see: the model's renderers (so no shadow either) and the speech
/// bubble. The AICompanion object stays active, so the brain, memory, knowledge, dialogue director and
/// his voice keep running. Dialogue and audio are NOT interrupted: he can still talk while hidden, and
/// when shown again a line that is still playing picks the bubble back up in step with the audio.
///
/// Mouse-look locks the cursor during gameplay, so the on-screen button is only clickable while the
/// cursor is free (for example in the pause menu). The hotkey works any time.
/// </summary>
public class CompanionVisibilityToggle : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("The AICompanion object. Leave empty to find the AvatarBrain's object in the scene.")]
    public GameObject companion;

    [Header("UI")]
    [Tooltip("Leave empty to use a Button on this object or its children.")]
    public Button button;
    [Tooltip("Optional text that shows the action the next press will do.")]
    public Text label;
    public string hideLabel = "Hide Buddy";
    public string showLabel = "Show Buddy";

    [Header("Behaviour")]
    public bool startVisible = true;
    [Tooltip("Also hide the Avatar Kit's on-screen text (talk button, status, memory line) while Buddy is hidden. " +
             "Push-to-talk by holding SPACE still works either way.")]
    public bool hideBrainOverlay = false;

    [Header("Hotkey")]
    public bool useHotkey = true;
#if ENABLE_INPUT_SYSTEM
    public UnityEngine.InputSystem.Key hotkey = UnityEngine.InputSystem.Key.H;
#endif

    [Header("Events")]
    public UnityEvent onShown;
    public UnityEvent onHidden;

    public bool IsVisible { get; private set; }

    readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    AvatarSpeechBubble _bubble;
    AvatarBrain _brain;
    bool _savedShowUI = true;
    bool _applied;

    void Awake()
    {
        Resolve();
        if (button == null) button = GetComponentInChildren<Button>(true);
        if (button != null) button.onClick.AddListener(Toggle);
    }

    void Start() { Apply(startVisible); }

    void OnDestroy() { if (button != null) button.onClick.RemoveListener(Toggle); }

    void Resolve()
    {
        if (companion == null)
        {
            var b = FindFirstObjectByType<AvatarBrain>(FindObjectsInactive.Include);
            if (b != null) companion = b.gameObject;
        }
        if (companion != null)
        {
            _brain = companion.GetComponentInChildren<AvatarBrain>(true);
            _bubble = companion.GetComponentInChildren<AvatarSpeechBubble>(true);
        }
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (useHotkey)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb[hotkey].wasPressedThisFrame) Toggle();
        }
#endif
    }

    [ContextMenu("Toggle")]
    public void Toggle() { Apply(!IsVisible); }
    public void Show() { Apply(true); }
    public void Hide() { Apply(false); }

    public void Apply(bool visible)
    {
        if (companion == null) Resolve();
        if (companion == null) { Debug.LogWarning("[Companion] No companion found to show/hide.", this); return; }
        if (_applied && visible == IsVisible) return;
        _applied = true;
        IsVisible = visible;

        if (!visible)
        {
            _hiddenRenderers.Clear();
            foreach (var r in companion.GetComponentsInChildren<Renderer>(true))
                if (r != null && r.enabled) { r.enabled = false; _hiddenRenderers.Add(r); }
        }
        else
        {
            foreach (var r in _hiddenRenderers) if (r != null) r.enabled = true;
            _hiddenRenderers.Clear();
        }

        // Disabling the bubble stops its drawing only. It never touches the audio, and on re-enable it
        // re-syncs to whatever the voice is doing.
        if (_bubble != null) _bubble.enabled = visible;

        if (hideBrainOverlay && _brain != null)
        {
            if (!visible) { _savedShowUI = _brain.showUI; _brain.showUI = false; }
            else _brain.showUI = _savedShowUI;
        }

        if (label != null) label.text = visible ? hideLabel : showLabel;
        if (visible) onShown.Invoke(); else onHidden.Invoke();
    }
}
