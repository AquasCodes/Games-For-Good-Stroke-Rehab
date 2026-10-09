using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Options panel inside the pause menu. Settings (resolution, audio, framerate)
/// are stubs - wire real behaviors later. Shown/hidden by PauseMenu.
/// Artist-made controls can replace the generated defaults via the inspector.
/// </summary>
public class OptionsPanel : MonoBehaviour
{
    [Header("UI (optional - defaults built if empty)")]
    [SerializeField] private Dropdown resolutionDropdown;
    [SerializeField] private Dropdown qualityDropdown;
    [SerializeField] private Dropdown framerateDropdown;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private Button backToPauseButton;

    [HideInInspector] public PauseMenu pauseMenu;

    public void BuildDefaults()
    {
        if (resolutionDropdown == null) resolutionDropdown = CreateDummy("ResolutionDropdown", "Resolution");
        if (qualityDropdown == null) qualityDropdown = CreateDummy("QualityDropdown", "Quality");
        if (framerateDropdown == null) framerateDropdown = CreateDummy("FramerateDropdown", "Framerate");
        if (masterVolumeSlider == null) masterVolumeSlider = CreateDummySlider("MasterVolumeSlider", "Master Volume");
        if (musicVolumeSlider == null) musicVolumeSlider = CreateDummySlider("MusicVolumeSlider", "Music Volume");
        if (sfxVolumeSlider == null) sfxVolumeSlider = CreateDummySlider("SfxVolumeSlider", "SFX Volume");
        if (backToPauseButton == null)
        {
            backToPauseButton = PauseMenu.CreateButton("BackToPause", "Back", CreateControlsArea(transform));
        }

        resolutionDropdown.onValueChanged.AddListener(_ => ApplyResolutionStub());
        qualityDropdown.onValueChanged.AddListener(_ => ApplyQualityStub());
        framerateDropdown.onValueChanged.AddListener(_ => ApplyFramerateStub());
        masterVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("master"));
        musicVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("music"));
        sfxVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("sfx"));
        backToPauseButton.onClick.AddListener(HideOptions);

        // Reparent any existing (inspector-assigned) controls into the layout area
        // so everything centers correctly at any window size.
        RectTransform area = EnsureControlsArea();
        ReparentInto(area, resolutionDropdown.transform);
        ReparentInto(area, qualityDropdown.transform);
        ReparentInto(area, framerateDropdown.transform);
        ReparentInto(area, masterVolumeSlider.transform);
        ReparentInto(area, musicVolumeSlider.transform);
        ReparentInto(area, sfxVolumeSlider.transform);
        ReparentInto(area, backToPauseButton.transform);
    }

    public void ShowOptions() => gameObject.SetActive(true);

    public void HideOptions() => gameObject.SetActive(false);

    // ---- Setting stubs: implement real logic later ----

    private void ApplyResolutionStub()
    {
        // TODO: Screen.SetResolution(...)
    }

    private void ApplyQualityStub()
    {
        // TODO: QualitySettings.SetQualityLevel(...)
    }

    private void ApplyFramerateStub()
    {
        // TODO: Application.targetFrameRate = ...
    }

    private void ApplyAudioStub(string bus)
    {
        // TODO: apply volume via AudioMixer, e.g. mixer.SetFloat("MasterVol", Mathf.Log10(v) * 20f);
    }

    #region Layout helpers (center controls at any window size)

    private RectTransform controlsArea;

    /// <summary>Gets or creates the vertical layout area holding all option controls.</summary>
    private RectTransform EnsureControlsArea()
    {
        if (controlsArea != null) return controlsArea;
        return CreateControlsArea(transform);
    }

    private static RectTransform CreateControlsArea(Transform parent)
    {
        // Reuse an existing "ControlsArea" if already present.
        Transform existing = parent.Find("ControlsArea");
        if (existing != null) return (RectTransform)existing;

        GameObject go = new GameObject("ControlsArea");
        go.transform.SetParent(parent, false);

        VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = 24f;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.12f);
        rt.anchorMax = new Vector2(1f, 0.95f);
        rt.offsetMin = new Vector2(30f, 0f);
        rt.offsetMax = new Vector2(-30f, 0f);
        return rt;
    }

    private static void ReparentInto(RectTransform area, Transform child)
    {
        if (child == null || child.parent == area) return;
        child.SetParent(area, false);

        // Give each control consistent sizing inside the layout.
        LayoutElement le = child.GetComponent<LayoutElement>();
        if (le == null) le = child.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 240f;
        le.preferredHeight = 44f;
        le.minHeight = 44f;
    }

    #endregion

    #region Dummy UI (placeholders until artist assets/settings are wired)

    private Dropdown CreateDummy(string name, string label)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(EnsureControlsArea(), false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.25f, 1f);
        img.raycastTarget = false;

        // Placeholder: an inert Dropdown with label text (a real Dropdown needs a
        // template hierarchy; easier to assign artist-made controls in the inspector later).
        Dropdown dd = go.AddComponent<Dropdown>();
        dd.interactable = true;
        dd.options.Add(new Dropdown.OptionData(label));

        GameObject labelGo = new GameObject("PlaceholderText");
        labelGo.transform.SetParent(go.transform, false);
        Text lt = labelGo.AddComponent<Text>();
        lt.text = label;
        lt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lt.fontSize = 16;
        lt.alignment = TextAnchor.MiddleCenter;
        lt.color = new Color(0.7f, 0.9f, 0.7f, 1f);
        lt.raycastTarget = false;
        RectTransform ltRt = lt.rectTransform;
        ltRt.anchorMin = Vector2.zero;
        ltRt.anchorMax = Vector2.one;
        ltRt.sizeDelta = Vector2.zero;
        return dd;
    }

    private Slider CreateDummySlider(string name, string label)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(EnsureControlsArea(), false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.25f, 1f);
        img.raycastTarget = false;

        Slider s = go.AddComponent<Slider>();
        s.minValue = 0f;
        s.maxValue = 1f;
        s.value = 0.7f;

        GameObject labelGo = new GameObject("Label");
        labelGo.transform.SetParent(go.transform, false);
        Text lt = labelGo.AddComponent<Text>();
        lt.text = label;
        lt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lt.fontSize = 18;
        lt.alignment = TextAnchor.MiddleCenter;
        lt.color = Color.white;
        lt.raycastTarget = false;
        RectTransform ltRt = lt.rectTransform;
        ltRt.anchorMin = Vector2.zero;
        ltRt.anchorMax = Vector2.one;
        ltRt.sizeDelta = Vector2.zero;
        return s;
    }

    #endregion
}