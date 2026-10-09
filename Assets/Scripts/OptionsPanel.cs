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
        if (resolutionDropdown == null) resolutionDropdown = CreateDummy("ResolutionDropdown", "Resolution", new Vector2(0f, 90f));
        if (qualityDropdown == null) qualityDropdown = CreateDummy("QualityDropdown", "Quality", new Vector2(0f, 20f));
        if (framerateDropdown == null) framerateDropdown = CreateDummy("FramerateDropdown", "Framerate", new Vector2(0f, -50f));
        if (masterVolumeSlider == null) masterVolumeSlider = CreateDummySlider("MasterVolumeSlider", "Master Volume", new Vector2(0f, -130f));
        if (musicVolumeSlider == null) musicVolumeSlider = CreateDummySlider("MusicVolumeSlider", "Music Volume", new Vector2(0f, -180f));
        if (sfxVolumeSlider == null) sfxVolumeSlider = CreateDummySlider("SfxVolumeSlider", "SFX Volume", new Vector2(0f, -230f));
        if (backToPauseButton == null)
        {
            backToPauseButton = PauseMenu.CreateButton("BackToPause", "Back", transform, -300f);
        }

        resolutionDropdown.onValueChanged.AddListener(_ => ApplyResolutionStub());
        qualityDropdown.onValueChanged.AddListener(_ => ApplyQualityStub());
        framerateDropdown.onValueChanged.AddListener(_ => ApplyFramerateStub());
        masterVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("master"));
        musicVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("music"));
        sfxVolumeSlider.onValueChanged.AddListener(_ => ApplyAudioStub("sfx"));
        backToPauseButton.onClick.AddListener(HideOptions);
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

    #region Dummy UI (placeholders until artist assets/settings are wired)

    private Dropdown CreateDummy(string name, string label, Vector2 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.2f, 0.25f, 1f);
        img.raycastTarget = false;

        // Placeholder: an inert Button with label text (real Dropdown needs a template hierarchy;
        // easier to assign artist-made controls in the inspector later).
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

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(240f, 44f);
        rt.anchoredPosition = pos;
        return dd;
    }

    private Slider CreateDummySlider(string name, string label, Vector2 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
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
        ltRt.anchorMin = new Vector2(0f, 1f);
        ltRt.anchorMax = new Vector2(0f, 1f);
        ltRt.pivot = new Vector2(0f, 1f);
        ltRt.anchoredPosition = new Vector2(0f, 24f);
        ltRt.sizeDelta = new Vector2(240f, 20f);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(240f, 20f);
        rt.anchoredPosition = pos;
        return s;
    }

    #endregion
}