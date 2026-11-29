using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hub flower-bed music sandbox (Incredibox / My Singing Monsters style).
/// The bottom palette is the only interaction: pressing a tone button toggles it
/// on/off. Toggling on spawns the matching flower in the bed; toggling off removes
/// it. Up to seven tones can be active at once. Audio is not wired yet; the loop
/// clock is a placeholder for the real song.
/// </summary>
public class MusicGardenMinigame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Text instructionText;
    [SerializeField] private Text loopLabel;
    [SerializeField] private Image loopFill;
    [SerializeField] private MusicGardenPaletteIcon[] paletteIcons;
    [SerializeField] private Transform focusTarget;

    [Header("Spawning")]
    [Tooltip("Inactive flower template that is cloned into a free spawn slot.")]
    [SerializeField] private GameObject bloomTemplate;

    [Tooltip("Seven empty transforms on the flower bed where blooms appear.")]
    [SerializeField] private Transform[] spawnSlots;

    [Header("Song")]
    [Tooltip("Parts shown in the palette and toggled on/off.")]
    [SerializeField] private MusicGardenPart[] parts;

    [Tooltip("Seconds per loop. Placeholder until real song audio is added.")]
    [SerializeField, Min(0.25f)] private float loopLength = 8f;

    [Header("Options")]
    [Tooltip("Turn the player to face the flower bed when the garden opens.")]
    [SerializeField] private bool faceFocusOnStart = true;

    [Tooltip("How far down to tilt the camera when the garden opens so the blooms sit above the panel.")]
    [SerializeField, Range(0f, 40f)] private float focusPitchDown = 12f;

    [Header("Hub Music")]
    [Tooltip("Scene music to fade out while the garden is open, then fade back in on exit.")]
    [SerializeField] private SceneMusic hubMusic;

    [Tooltip("Seconds for the hub music to fade out when the garden opens.")]
    [SerializeField, Min(0f)] private float hubMusicFadeOut = 0.6f;

    [Tooltip("Seconds for the hub music to fade back in when the garden closes.")]
    [SerializeField, Min(0f)] private float hubMusicFadeIn = 0.8f;

    private float loopTimer;
    private int loopCount = 1;
    private bool[] toggledParts;
    private int[] slotParts;
    private GameObject[] slotInstances;

    // Session-only arrangement so the garden survives leaving/re-entering the hub.
    private static int[] savedSlots;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        savedSlots = null;
    }

    public bool IsPlaying { get; private set; }

    public event Action Started;
    public event Action Ended;

    public int PartCount => parts != null ? parts.Length : 0;

    private void Awake()
    {
        if (parts == null || parts.Length == 0) parts = CreateDefaultParts();
        if (hubMusic == null) hubMusic = FindAnyObjectByType<SceneMusic>(FindObjectsInactive.Include);
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    private void Start()
    {
        RestoreArrangement();
    }

    private void OnDestroy()
    {
        SaveArrangement();
    }

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void ConfigureReferences(GameObject panel, Text instruction, Text loopText, Image loopFillImage,
        MusicGardenPaletteIcon[] iconList, GameObject flowerTemplate, Transform[] slots, Transform focus)
    {
        panelRoot = panel;
        instructionText = instruction;
        loopLabel = loopText;
        loopFill = loopFillImage;
        paletteIcons = iconList;
        bloomTemplate = flowerTemplate;
        spawnSlots = slots;
        focusTarget = focus;
    }

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void ConfigureParts(MusicGardenPart[] partList)
    {
        parts = partList;
    }

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void ConfigureHubMusic(SceneMusic music)
    {
        hubMusic = music;
    }

    /// <summary>Opens the garden and starts the loop clock.</summary>
    public void StartGarden()
    {
        if (IsPlaying) return;

        if (parts == null || parts.Length == 0) parts = CreateDefaultParts();
        EnsureStateArrays();
        RestoreArrangement();

        IsPlaying = true;
        loopTimer = 0f;
        loopCount = 1;

        RefreshPalette();
        UpdateLoopUI();

        if (instructionText != null)
        {
            instructionText.text = HasAnyBloom()
                ? "Your garden kept its blooms. Add or remove up to 7 sounds."
                : "Turn on up to 7 sounds to build the garden.";
        }

        if (panelRoot != null) panelRoot.SetActive(true);

        if (hubMusic != null) hubMusic.StopWithFade(hubMusicFadeOut);

        SetPlayerControl(false);
        if (faceFocusOnStart) FaceFocus();

        Started?.Invoke();
    }

    /// <summary>Closes the garden and gives the player control back.</summary>
    public void StopGarden()
    {
        if (!IsPlaying) return;

        IsPlaying = false;

        SaveArrangement();
        RefreshPalette();

        if (panelRoot != null) panelRoot.SetActive(false);

        if (hubMusic != null) hubMusic.ResumeWithFade(hubMusicFadeIn);

        SetPlayerControl(true);
        Ended?.Invoke();
    }

    private void Update()
    {
        if (!IsPlaying) return;

        // Keep the session in charge if pause/unpause re-enables player look/movement.
        KeepSessionControl();

        float length = Mathf.Max(0.25f, loopLength);
        loopTimer += Time.deltaTime;

        int safety = 0;
        while (loopTimer >= length && safety++ < 8)
        {
            loopTimer -= length;
            loopCount++;
            OnLoopBoundary();
        }

        UpdateLoopUI();
    }

    /// <summary>
    /// Toggles a tone. Turning it on spawns its flower in the next free slot
    /// (up to seven at once); turning it off removes that flower.
    /// </summary>
    public void TogglePart(int partIndex)
    {
        if (!IsPlaying) return;
        if (partIndex < 0 || partIndex >= PartCount) return;

        if (toggledParts[partIndex]) ToggleOff(partIndex);
        else ToggleOn(partIndex);

        SaveArrangement();
        RefreshPalette();
    }

    private void ToggleOn(int partIndex)
    {
        if (bloomTemplate == null || spawnSlots == null || spawnSlots.Length == 0)
        {
            if (instructionText != null)
            {
                instructionText.text = "Garden is not set up. Rebuild the Music Garden.";
            }
            return;
        }

        int slot = FindFreeSlot();
        if (slot < 0)
        {
            if (instructionText != null)
            {
                instructionText.text = "All 7 spots are filled. Turn one off first.";
            }
            return;
        }

        GameObject instance = SpawnBloom(partIndex, slot);
        if (instance == null)
        {
            if (instructionText != null)
            {
                instructionText.text = "No bloom template assigned.";
            }
            return;
        }

        slotParts[slot] = partIndex;
        slotInstances[slot] = instance;
        toggledParts[partIndex] = true;

        MusicGardenPod pod = instance.GetComponent<MusicGardenPod>();
        if (pod != null) pod.Pulse();

        if (instructionText != null)
        {
            instructionText.text = "Added '" + parts[partIndex].Label + "'. Press again to remove it.";
        }
    }

    private void ToggleOff(int partIndex)
    {
        for (int slot = 0; slot < slotParts.Length; slot++)
        {
            if (slotParts[slot] != partIndex) continue;

            if (slotInstances[slot] != null) Destroy(slotInstances[slot]);
            slotInstances[slot] = null;
            slotParts[slot] = -1;
            break;
        }

        toggledParts[partIndex] = false;

        if (instructionText != null)
        {
            instructionText.text = "Removed '" + parts[partIndex].Label + "'.";
        }
    }

    private GameObject SpawnBloom(int partIndex, int slotIndex)
    {
        if (bloomTemplate == null || spawnSlots == null) return null;
        if (slotIndex < 0 || slotIndex >= spawnSlots.Length) return null;

        Transform slot = spawnSlots[slotIndex];
        if (slot == null) return null;

        GameObject instance = Instantiate(bloomTemplate, slot.position, slot.rotation, slot);
        instance.name = "Tone_" + (partIndex + 1) + "_" + parts[partIndex].ShortLabel;
        instance.SetActive(true);

        MusicGardenPod pod = instance.GetComponent<MusicGardenPod>();
        if (pod != null)
        {
            pod.SetTone(partIndex, parts[partIndex].color, parts[partIndex].ShortLabel);
        }

        return instance;
    }

    private int FindFreeSlot()
    {
        if (slotParts == null) return -1;

        for (int i = 0; i < slotParts.Length; i++)
        {
            if (slotParts[i] < 0) return i;
        }

        return -1;
    }

    /// <summary>Remembers the current arrangement for the rest of the play session.</summary>
    private void SaveArrangement()
    {
        savedSlots = slotParts != null ? (int[])slotParts.Clone() : null;
    }

    /// <summary>
    /// Rebuilds the saved arrangement when the garden is loaded without it
    /// (for example, after traveling away from the hub and back).
    /// </summary>
    private void RestoreArrangement()
    {
        if (savedSlots == null || savedSlots.Length == 0) return;
        if (bloomTemplate == null || spawnSlots == null || spawnSlots.Length == 0) return;

        EnsureStateArrays();
        if (HasAnyBloom()) return;

        int count = Mathf.Min(savedSlots.Length, Mathf.Min(spawnSlots.Length, slotParts.Length));
        for (int i = 0; i < count; i++)
        {
            int partIndex = savedSlots[i];
            if (partIndex < 0 || partIndex >= PartCount) continue;
            if (toggledParts[partIndex]) continue;

            GameObject instance = SpawnBloom(partIndex, i);
            if (instance == null) continue;

            slotParts[i] = partIndex;
            slotInstances[i] = instance;
            toggledParts[partIndex] = true;
        }

        RefreshPalette();
    }

    private bool HasAnyBloom()
    {
        if (slotInstances == null) return false;

        for (int i = 0; i < slotInstances.Length; i++)
        {
            if (slotInstances[i] != null) return true;
        }

        return false;
    }

    private void OnLoopBoundary()
    {
        if (slotInstances == null) return;

        for (int i = 0; i < slotInstances.Length; i++)
        {
            if (slotInstances[i] == null) continue;
            MusicGardenPod pod = slotInstances[i].GetComponent<MusicGardenPod>();
            if (pod != null) pod.Pulse();
        }
    }

    private void RefreshPalette()
    {
        if (paletteIcons == null || toggledParts == null) return;

        for (int i = 0; i < paletteIcons.Length; i++)
        {
            MusicGardenPaletteIcon icon = paletteIcons[i];
            if (icon == null) continue;

            int index = icon.PartIndex;
            bool toggled = index >= 0 && index < toggledParts.Length && toggledParts[index];
            icon.RefreshVisual(toggled);
        }
    }

    private void UpdateLoopUI()
    {
        if (loopFill != null)
        {
            loopFill.fillAmount = Mathf.Clamp01(loopTimer / Mathf.Max(0.25f, loopLength));
        }

        if (loopLabel != null) loopLabel.text = "LOOP " + loopCount;
    }

    private void EnsureStateArrays()
    {
        int partCount = PartCount;
        int slotCount = spawnSlots != null ? spawnSlots.Length : 0;

        if (toggledParts == null || toggledParts.Length != partCount)
        {
            toggledParts = new bool[partCount];
        }

        if (slotParts == null || slotParts.Length != slotCount)
        {
            slotParts = new int[slotCount];
            for (int i = 0; i < slotParts.Length; i++) slotParts[i] = -1;
        }

        if (slotInstances == null || slotInstances.Length != slotCount)
        {
            slotInstances = new GameObject[slotCount];
        }
    }

    private void SetPlayerControl(bool enabled)
    {
        PlayerController player = PlayerController.Instance;
        if (player != null)
        {
            player.InputEnabled = enabled;
            if (enabled) player.ResetVerticalVelocity();
        }

        if (PlayerCamera.TryGetMouseLook(out MouseLook look))
        {
            if (enabled)
            {
                look.SetPitchOffset(0f);
                look.ResetPitch();
                look.enabled = true;
            }
            else
            {
                look.ResetPitch();
                look.enabled = false;
            }
        }

        Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled;
    }

    private void KeepSessionControl()
    {
        PlayerController player = PlayerController.Instance;
        if (player != null) player.InputEnabled = false;

        if (PlayerCamera.TryGetMouseLook(out MouseLook look) && look.enabled)
        {
            look.enabled = false;
        }

        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
    }

    private void FaceFocus()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null || focusTarget == null) return;

        Vector3 direction = focusTarget.position - player.transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude >= 0.0001f)
        {
            player.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        if (PlayerCamera.TryGetMouseLook(out MouseLook look))
        {
            look.SetPitchOffset(focusPitchDown);
        }
    }

    public Color GetPartColor(int partIndex)
    {
        if (parts == null || partIndex < 0 || partIndex >= parts.Length) return Color.gray;
        return parts[partIndex].color;
    }

    public string GetPartShortName(int partIndex)
    {
        if (parts == null || partIndex < 0 || partIndex >= parts.Length) return string.Empty;
        return parts[partIndex].ShortLabel;
    }

    public string GetPartName(int partIndex)
    {
        if (parts == null || partIndex < 0 || partIndex >= parts.Length) return string.Empty;
        return parts[partIndex].Label;
    }

    /// <summary>Twelve placeholder parts (four per row) until the real stems are assigned.</summary>
    public static MusicGardenPart[] CreateDefaultParts()
    {
        Color[] colors =
        {
            new Color(0.91f, 0.30f, 0.32f),
            new Color(0.96f, 0.58f, 0.24f),
            new Color(0.96f, 0.83f, 0.28f),
            new Color(0.45f, 0.78f, 0.38f),
            new Color(0.30f, 0.78f, 0.76f),
            new Color(0.33f, 0.62f, 0.93f),
            new Color(0.58f, 0.45f, 0.90f),
            new Color(0.88f, 0.40f, 0.78f),
            new Color(0.93f, 0.55f, 0.68f),
            new Color(0.70f, 0.85f, 0.35f),
            new Color(0.35f, 0.62f, 0.52f),
            new Color(0.86f, 0.72f, 0.35f)
        };

        MusicGardenPart[] result = new MusicGardenPart[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            result[i] = new MusicGardenPart
            {
                displayName = "Part " + (i + 1),
                shortName = (i + 1).ToString(),
                color = colors[i]
            };
        }

        return result;
    }
}
