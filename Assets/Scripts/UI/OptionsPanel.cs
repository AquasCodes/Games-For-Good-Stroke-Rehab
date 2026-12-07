using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Options panel inside the pause menu. Cycles resolution, frame rate, and
/// overall volume; the Back button returns to the pause sidebar.
/// A scene-authored UI can be assigned in the Inspector (preferred so artists
/// can attach sprites/backgrounds); otherwise simple defaults are built at runtime.
/// </summary>
public class OptionsPanel : MonoBehaviour
{
    [Header("UI (optional - defaults built if empty)")]
    [SerializeField] private Button resolutionButton;
    [SerializeField] private Text resolutionLabel;
    [SerializeField] private Button framerateButton;
    [SerializeField] private Text framerateLabel;
    [SerializeField] private Button volumeButton;
    [SerializeField] private Text volumeLabel;
    [SerializeField] private Button backToPauseButton;

    [HideInInspector] public PauseMenu pauseMenu;

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private readonly int[] frameRates = { 30, 60, 90, 120, 144, -1 };
    private int resolutionIndex;
    private int framerateIndex = 1;
    private int volumeStep = 5;
    private bool built;
    private bool wired;

    private const float DefaultVolume = 0.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyDefaultVolume()
    {
        AudioListener.volume = DefaultVolume;
    }

    private void Awake()
    {
        BuildDefaults();
    }

    /// <summary>Builds missing default buttons and wires all controls once.</summary>
    public void BuildDefaults()
    {
        if (built) return;
        built = true;

        if (resolutionButton == null)
            resolutionButton = CreateDefaultButton("ResolutionButton", "Resolution", out resolutionLabel);
        else if (resolutionLabel == null)
            resolutionLabel = resolutionButton.GetComponentInChildren<Text>();

        if (framerateButton == null)
            framerateButton = CreateDefaultButton("FramerateButton", "Frame Rate", out framerateLabel);
        else if (framerateLabel == null)
            framerateLabel = framerateButton.GetComponentInChildren<Text>();

        if (volumeButton == null)
            volumeButton = CreateDefaultButton("VolumeButton", "Volume", out volumeLabel);
        else if (volumeLabel == null)
            volumeLabel = volumeButton.GetComponentInChildren<Text>();

        if (backToPauseButton == null)
            backToPauseButton = CreateDefaultButton("BackToPauseButton", "Back", out _);

        WireControls();
    }

    private void WireControls()
    {
        if (wired) return;
        wired = true;

        BuildResolutionList();
        SyncSelectionsFromCurrentSettings();

        if (resolutionButton != null) resolutionButton.onClick.AddListener(CycleResolution);
        if (framerateButton != null) framerateButton.onClick.AddListener(CycleFrameRate);
        if (volumeButton != null) volumeButton.onClick.AddListener(CycleVolume);
        if (backToPauseButton != null) backToPauseButton.onClick.AddListener(HideOptions);

        RefreshLabels();
    }

    public void ShowOptions()
    {
        BuildDefaults();
        SyncSelectionsFromCurrentSettings();
        RefreshLabels();
        gameObject.SetActive(true);
    }

    public void HideOptions() => gameObject.SetActive(false);

    private void CycleResolution()
    {
        if (resolutions.Count == 0) return;

        resolutionIndex = (resolutionIndex + 1) % resolutions.Count;
        Vector2Int r = resolutions[resolutionIndex];
        Screen.SetResolution(r.x, r.y, Screen.fullScreen);
        RefreshLabels();
    }

    private void CycleFrameRate()
    {
        framerateIndex = (framerateIndex + 1) % frameRates.Length;
        Application.targetFrameRate = frameRates[framerateIndex];
        RefreshLabels();
    }

    private void CycleVolume()
    {
        volumeStep = (volumeStep + 1) % 11;
        AudioListener.volume = volumeStep / 10f;
        RefreshLabels();
    }

    private void BuildResolutionList()
    {
        resolutions.Clear();

        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int size = new Vector2Int(r.width, r.height);
            if (!resolutions.Contains(size)) resolutions.Add(size);
        }

        if (resolutions.Count == 0)
        {
            resolutions.Add(new Vector2Int(Screen.width, Screen.height));
        }

        resolutions.Sort((a, b) => (a.x * a.y).CompareTo(b.x * b.y));
    }

    private void SyncSelectionsFromCurrentSettings()
    {
        resolutionIndex = 0;
        for (int i = 0; i < resolutions.Count; i++)
        {
            if (resolutions[i].x == Screen.width && resolutions[i].y == Screen.height)
            {
                resolutionIndex = i;
                break;
            }
        }

        framerateIndex = 1;
        for (int i = 0; i < frameRates.Length; i++)
        {
            if (frameRates[i] == Application.targetFrameRate)
            {
                framerateIndex = i;
                break;
            }
        }

        volumeStep = Mathf.Clamp(Mathf.RoundToInt(AudioListener.volume * 10f), 0, 10);
    }

    private void RefreshLabels()
    {
        if (resolutionLabel != null)
        {
            if (resolutions.Count > 0)
            {
                Vector2Int r = resolutions[Mathf.Clamp(resolutionIndex, 0, resolutions.Count - 1)];
                resolutionLabel.text = $"Resolution: {r.x} x {r.y}";
            }
            else
            {
                resolutionLabel.text = "Resolution";
            }
        }

        if (framerateLabel != null)
        {
            int fps = frameRates[Mathf.Clamp(framerateIndex, 0, frameRates.Length - 1)];
            framerateLabel.text = fps < 0 ? "Frame Rate: Unlimited" : $"Frame Rate: {fps}";
        }

        if (volumeLabel != null)
        {
            volumeLabel.text = $"Volume: {volumeStep * 10}%";
        }
    }

    private Button CreateDefaultButton(string name, string label, out Text text)
    {
        RectTransform area = PauseMenu.GetOrCreateControlsArea(transform);
        Button button = PauseMenu.CreateButton(name, label, area);
        text = button.GetComponentInChildren<Text>();
        return button;
    }
}
