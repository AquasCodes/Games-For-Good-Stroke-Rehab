using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Hub flower-bed music sandbox (Incredibox / My Singing Monsters style).
/// The bottom palette is the only interaction: pressing a tone button toggles it
/// on/off. Toggling on spawns the matching flower in the bed; toggling off removes
/// it. Up to seven tones can be active at once. Audio is not wired yet; the loop
/// clock is a placeholder for the real song.
/// </summary>
public class MusicGardenMinigame : MonoBehaviour, IMinigameSession
{
    [Header("References")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Text instructionText;
    [SerializeField] private Text loopLabel;
    [SerializeField] private Image loopFill;
    [SerializeField] private MusicGardenPaletteIcon[] paletteIcons;
    [SerializeField] private Transform focusTarget;

    [Tooltip("Done button, highlighted as the last focus target. Auto-found in the panel if left empty.")]
    [SerializeField] private Button doneButton;

    [Header("Spawning")]
    [Tooltip("Inactive flower template that is cloned into a free spawn slot.")]
    [SerializeField] private GameObject bloomTemplate;

    [Tooltip("Seven empty transforms on the flower bed where blooms appear.")]
    [SerializeField] private Transform[] spawnSlots;

    [Header("Song")]
    [Tooltip("Parts shown in the palette and toggled on/off.")]
    [SerializeField] private MusicGardenPart[] parts;

    [Tooltip("Tempo of the song in beats per minute. The loop length is derived from this.")]
    [SerializeField, Min(1f)] private float beatsPerMinute = 120f;

    [Tooltip("Beats per measure (time-signature numerator, e.g. 4 for 4/4).")]
    [SerializeField, Min(1)] private int beatsPerMeasure = 4;

    [Tooltip("Measures per loop. Stems should be this many measures long.")]
    [SerializeField, Min(1)] private int measuresPerLoop = 4;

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
    private bool loopStarted;
    private bool[] toggledParts;
    private int[] slotParts;
    private GameObject[] slotInstances;
    private AudioSource[] partSources;
    private MusicGardenGain[] partGains;

    // Single-line carousel: the tile at SelectedIndex sits in the middle and is the
    // one that can be toggled. Moving the line slides every tile along by one slot.
    [Header("Carousel")]
    [Tooltip("Horizontal distance in UI pixels between neighbouring tiles.")]
    [SerializeField] private float carouselSpacing = 130f;

    [Tooltip("How quickly the line slides to its new position.")]
    [SerializeField, Min(0.01f)] private float carouselSnapSpeed = 14f;

    [Tooltip("How many tiles are shown on each side of the centre tile.")]
    [SerializeField, Min(1)] private int carouselVisibleRadius = 2;

    private int selectedIndex;
    private RectTransform carouselRoot;
    private float[] carouselX;
    private bool carouselReady;

    // The Done stop is the last cell of the line, moved out of the header at runtime.
    private RectTransform doneRect;
    private CanvasGroup doneCanvasGroup;
    private Outline doneOutline;
    private Vector3 doneBaseScale = Vector3.one;
    private bool doneBaseScaleCaptured;
    private int gardenOpenedFrame = -1;

    // Palette sounds plus the trailing Done stop.
    private int SelectionCount => PartCount + (doneRect != null ? 1 : 0);

    // Session-only arrangement so the garden survives leaving/re-entering the hub.
    private static int[] savedSlots;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        savedSlots = null;
    }

    public bool IsPlaying { get; private set; }

    /// <summary>True during the garden session; false when idle. Same as IsPlaying for the garden.</summary>
    public bool IsActiveSession => IsPlaying;

    /// <summary>The garden is a sandbox with no win/lose outcome, so there is no result.</summary>
    public MinigameResult CurrentResult => null;

    /// <summary>IMinigameSession alias for StartGarden (used by MinigameTriggerBase).</summary>
    public void StartMinigame() => StartGarden();

    /// <summary>IMinigameSession alias for StopGarden (used by MinigameTriggerBase).</summary>
    public void CancelMinigame() => StopGarden();

    public event Action Started;
    public event Action Ended;

    public int PartCount => parts != null ? parts.Length : 0;

    /// <summary>
    /// Loop length in seconds derived from the song tempo: one loop spans
    /// Measures Per Loop measures of Beats Per Measure at Beats Per Minute.
    /// </summary>
    public float LoopLength
    {
        get
        {
            float bpm = Mathf.Max(1f, beatsPerMinute);
            int beats = Mathf.Max(1, beatsPerMeasure);
            int measures = Mathf.Max(1, measuresPerLoop);
            float length = measures * beats * 60f / bpm;
            return Mathf.Max(0.25f, length);
        }
    }

    /// <summary>Index of the sound currently sitting in the centre of the carousel.</summary>
    public int SelectedIndex => selectedIndex;

    private void Awake()
    {
        // Guard against scenes saved before the tempo fields existed (values of 0).
        if (beatsPerMinute <= 0f) beatsPerMinute = 120f;
        if (beatsPerMeasure <= 0) beatsPerMeasure = 4;
        if (measuresPerLoop <= 0) measuresPerLoop = 4;

        if (parts == null || parts.Length == 0) parts = CreateDefaultParts();
        if (hubMusic == null) hubMusic = FindAnyObjectByType<SceneMusic>(FindObjectsInactive.Include);
        ResolveFocusTarget();
        ResolveDoneButton();
        EnsureCarousel();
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

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void ConfigureDoneButton(Button done)
    {
        doneButton = done;
        ResolveDoneButton();
    }

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void ConfigureFocusTarget(Transform focus)
    {
        focusTarget = focus;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Editor-time helper that authors the carousel hierarchy into the open scene:
    /// creates the Carousel if needed, re-homes the palette tiles and Done stop, and
    /// removes the legacy rows grid. At runtime the carousel is only ever read from
    /// the hierarchy, never created.
    /// </summary>
    public void BuildCarouselInScene()
    {
        ResolveDoneButton();
        EnsureCarouselHierarchy();

        // Store the authored tiles at their base scale. The carousel applies the
        // centred/neighbour zoom at runtime; saving the zoomed scale would make it
        // compound every time the scene is re-authored.
        if (paletteIcons != null)
        {
            for (int i = 0; i < paletteIcons.Length; i++)
            {
                MusicGardenPaletteIcon icon = paletteIcons[i];
                if (icon != null) icon.transform.localScale = Vector3.one;
            }
        }

        if (doneRect != null) doneRect.localScale = doneBaseScale;
    }

    /// <summary>
    /// Creates the Carousel container in the panel if it does not exist yet, then
    /// arranges the tiles into it and deletes the old rows grid.
    /// </summary>
    private void EnsureCarouselHierarchy()
    {
        if (panelRoot == null) return;

        Transform existing = panelRoot.transform.Find("Carousel");
        if (existing == null)
        {
            GameObject carouselGo = new GameObject("Carousel", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(carouselGo, "Author Music Garden Carousel");
            carouselGo.transform.SetParent(panelRoot.transform, false);

            RectTransform rect = carouselGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24f, 20f);
            rect.offsetMax = new Vector2(-24f, -116f);
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        carouselReady = false;
        EnsureCarousel();
        RemoveLegacyRows();
        RemoveLegacyLayoutComponents();
    }

    /// <summary>Deletes the old three-row grid; its tiles were moved into the Carousel.</summary>
    private void RemoveLegacyRows()
    {
        if (panelRoot == null) return;

        Transform rows = panelRoot.transform.Find("Rows");
        if (rows != null) Undo.DestroyObjectImmediate(rows.gameObject);
    }

    /// <summary>Removes the grid-era LayoutElement from tiles now positioned by the carousel.</summary>
    private void RemoveLegacyLayoutComponents()
    {
        if (paletteIcons == null) return;

        for (int i = 0; i < paletteIcons.Length; i++)
        {
            MusicGardenPaletteIcon icon = paletteIcons[i];
            if (icon == null) continue;

            LayoutElement layout = icon.GetComponent<LayoutElement>();
            if (layout != null) Undo.DestroyObjectImmediate(layout);
        }
    }
#endif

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
        // Only keep the clock running now if the garden already has blooms restored;
        // otherwise it waits for the first plant to be toggled on.
        loopStarted = HasAnyBloom();

        // Ignore the confirm key on the same frame the garden was opened with it.
        gardenOpenedFrame = Time.frameCount;

        selectedIndex = 0;
        ResolveFocusTarget();
        ResolveDoneButton();
        EnsureCarousel();
        RefreshPalette();
        SyncAudio();
        UpdateLoopUI();
        SnapCarousel();

        if (instructionText != null)
        {
            string hint = HasAnyBloom()
                ? "Your garden kept its blooms. Add or remove up to 7 sounds."
                : "Turn on up to 7 sounds to build the garden.";
            instructionText.text = hint + "  Slide the line, then select the centred sound.";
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
        loopStarted = false;
        loopTimer = 0f;
        loopCount = 1;

        SaveArrangement();
        RefreshPalette();
        StopAllAudio();

        if (panelRoot != null) panelRoot.SetActive(false);

        if (hubMusic != null) hubMusic.ResumeWithFade(hubMusicFadeIn);

        SetPlayerControl(true);
        Ended?.Invoke();
    }

    private void Update()
    {
        if (!IsPlaying) return;

        HandleNavigationInput();
        UpdateCarousel(Time.deltaTime);

        // Before the first plant is placed there is nothing to play, so the loop
        // clock stays parked. Once it has started it keeps running even if every
        // plant is later toggled off.
        if (loopStarted)
        {
            float length = LoopLength;
            loopTimer += Time.deltaTime;

            int safety = 0;
            while (loopTimer >= length && safety++ < 8)
            {
                loopTimer -= length;
                loopCount++;
                OnLoopBoundary();
            }
        }

        ApplyPartVolumes();
        UpdateLoopUI();
        HandleCaptury();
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

        selectedIndex = partIndex;

        SaveArrangement();
        RefreshPalette();
        SnapCarousel();
    }

    /// <summary>Mouse click on a tile: centre it, or toggle it when it is already centred.</summary>
    public void OnPaletteClicked(int partIndex)
    {
        if (!IsPlaying) return;
        if (partIndex < 0 || partIndex >= PartCount) return;

        if (partIndex == selectedIndex)
        {
            TogglePart(partIndex);
            return;
        }

        selectedIndex = partIndex;
        SnapCarousel();
    }

    /// <summary>
    /// Advances the centre to the next tile (the line slides left). This is the
    /// "D" / right action. Safe to call from a single discrete gesture edge, so it
    /// works with the Captury motion system.
    /// </summary>
    public void SelectNext()
    {
        if (!IsPlaying || SelectionCount <= 0) return;
        selectedIndex = WrapIndex(selectedIndex + 1);
    }

    /// <summary>Moves the centre to the previous tile (the line slides right).</summary>
    public void SelectPrevious()
    {
        if (!IsPlaying || SelectionCount <= 0) return;
        selectedIndex = WrapIndex(selectedIndex - 1);
    }

    /// <summary>
    /// Toggles the centred sound, or closes the garden when the Done stop is centred.
    /// Hook a single Captury gesture edge here to select.
    /// </summary>
    public void ActivateFocused()
    {
        if (!IsPlaying || SelectionCount <= 0) return;

        if (selectedIndex >= PartCount)
        {
            StopGarden();
            return;
        }

        TogglePart(selectedIndex);
    }

    private int WrapIndex(int index)
    {
        int count = SelectionCount;
        if (count <= 0) return 0;
        return ((index % count) + count) % count;
    }

    /// <summary>
    /// Converts the 3-row grid authored by the scene builder into a single sliding
    /// line: the palette tiles are moved under one centred strip and laid out
    /// manually, and the old rows are hidden.
    /// </summary>
    private void EnsureCarousel()
    {
        if (carouselReady) return;
        if (paletteIcons == null || paletteIcons.Length == 0) return;
        if (panelRoot == null) return;

        // Guard against defaults lost on scenes saved before these fields existed.
        if (carouselSpacing < 1f) carouselSpacing = 130f;
        if (carouselSnapSpeed < 0.01f) carouselSnapSpeed = 14f;
        if (carouselVisibleRadius < 1) carouselVisibleRadius = 2;

        carouselRoot = panelRoot.transform.Find("Carousel") as RectTransform;

        if (carouselRoot == null)
        {
            Debug.LogError("[MusicGardenMinigame] The garden panel is missing the 'Carousel' hierarchy. " +
                           "Run Tools > Highland Coasts > Refresh Music Garden (HubScene) to author it.");
            return;
        }

        for (int i = 0; i < paletteIcons.Length; i++)
        {
            MusicGardenPaletteIcon icon = paletteIcons[i];
            if (icon == null) continue;

            // Palette icons beyond the part count have no sound to show. Hide them so
            // they don't overlap the carousel (the part list can be shorter than the
            // authored icon count after sounds are removed in the inspector).
            if (i >= PartCount)
            {
                icon.gameObject.SetActive(false);
                continue;
            }

            icon.gameObject.SetActive(true);

            RectTransform rt = icon.transform as RectTransform;
            if (rt == null) continue;

            rt.SetParent(carouselRoot, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(90f, 90f);
            rt.anchoredPosition = Vector2.zero;
        }

        SetupDoneTile();

        carouselX = new float[SelectionCount];

        // Hide the leftover grid layout now that its tiles have been re-homed.
        Transform rows = panelRoot.transform.Find("Rows");
        if (rows != null) rows.gameObject.SetActive(false);

        carouselReady = true;
        SnapCarousel();
    }

    /// <summary>Moves the header Done button into the line as the final stop.</summary>
    private void SetupDoneTile()
    {
        doneRect = null;
        doneCanvasGroup = null;
        doneOutline = null;

        if (doneButton == null) return;

        doneRect = doneButton.transform as RectTransform;
        if (doneRect == null) return;

        // Preserve the authored shape/size (e.g. a circular Done button); the
        // carousel only positions and scales the tile, it does not restyle it.
        // Capture only once, since this runs again after the carousel has scaled it.
        if (!doneBaseScaleCaptured)
        {
            doneBaseScale = doneRect.localScale;
            doneBaseScaleCaptured = true;
        }

        doneRect.SetParent(carouselRoot, false);
        doneRect.anchorMin = new Vector2(0.5f, 0.5f);
        doneRect.anchorMax = new Vector2(0.5f, 0.5f);
        doneRect.pivot = new Vector2(0.5f, 0.5f);
        doneRect.anchoredPosition = Vector2.zero;

        Image doneImage = doneButton.targetGraphic as Image;
        if (doneImage == null) doneImage = doneButton.GetComponent<Image>();
        if (doneImage == null) return;

        doneCanvasGroup = doneImage.GetComponent<CanvasGroup>();
        if (doneCanvasGroup == null) doneCanvasGroup = doneImage.gameObject.AddComponent<CanvasGroup>();

        doneOutline = doneImage.GetComponent<Outline>();
        if (doneOutline == null) doneOutline = doneImage.gameObject.AddComponent<Outline>();
        doneOutline.effectColor = Color.white;
        doneOutline.effectDistance = new Vector2(3f, -3f);
        doneOutline.useGraphicAlpha = false;
        doneOutline.enabled = false;
    }

    /// <summary>Places every tile instantly at its slot (no slide). Used on open and on direct jumps.</summary>
    private void SnapCarousel()
    {
        if (!carouselReady || carouselX == null) return;

        int total = carouselX.Length;
        for (int i = 0; i < total; i++)
        {
            float offset = WrapOffset(i - selectedIndex, total);
            carouselX[i] = offset * carouselSpacing;
        }

        ApplyCarouselPositions();
    }

    /// <summary>Smoothly slides the line toward the selected tile each frame.</summary>
    private void UpdateCarousel(float deltaTime)
    {
        if (!carouselReady || carouselX == null) return;

        int total = carouselX.Length;
        float t = 1f - Mathf.Exp(-carouselSnapSpeed * Mathf.Max(0f, deltaTime));
        float wrapJump = carouselSpacing * total * 0.5f;

        for (int i = 0; i < total; i++)
        {
            float target = WrapOffset(i - selectedIndex, total) * carouselSpacing;

            // A tile that wrapped to the opposite end would otherwise slide across
            // the screen; teleport it instead (it is faded out at that distance).
            if (Mathf.Abs(target - carouselX[i]) > wrapJump) carouselX[i] = target;
            else carouselX[i] = Mathf.Lerp(carouselX[i], target, t);
        }

        ApplyCarouselPositions();
    }

    private void ApplyCarouselPositions()
    {
        if (carouselX == null) return;
        int total = carouselX.Length;

        for (int i = 0; i < total; i++)
        {
            float x = carouselX[i];

            // Distance from the centre in slot units drives size and fade. Tiles
            // fade out completely one slot past the visible radius.
            float distance = Mathf.Abs(x) / Mathf.Max(1f, carouselSpacing);
            float fadeRange = carouselVisibleRadius + 1f;
            float norm = Mathf.Clamp01(distance / fadeRange);
            bool centered = i == selectedIndex;

            float scale = centered ? 1.2f : Mathf.Lerp(1f, 0.55f, norm);
            float alpha = centered ? 1f : 1f - norm;

            // The line has exactly PartCount sound tiles; the final cell is Done.
            if (i < PartCount)
            {
                if (paletteIcons == null || i >= paletteIcons.Length) continue;

                MusicGardenPaletteIcon icon = paletteIcons[i];
                if (icon == null) continue;

                RectTransform rt = icon.transform as RectTransform;
                if (rt != null) rt.anchoredPosition = new Vector2(x, 0f);

                icon.SetPresentation(scale, alpha, centered);
            }
            else
            {
                ApplyDonePresentation(x, scale, alpha, centered);
            }
        }
    }

    /// <summary>Slides, scales and highlights the trailing Done tile like the other cells.</summary>
    private void ApplyDonePresentation(float x, float scale, float alpha, bool centered)
    {
        if (doneRect == null) return;

        doneRect.anchoredPosition = new Vector2(x, 0f);
        doneRect.localScale = doneBaseScale * scale;

        if (doneCanvasGroup != null)
        {
            doneCanvasGroup.alpha = alpha;
            doneCanvasGroup.blocksRaycasts = alpha > 0.5f;
        }

        if (doneOutline != null) doneOutline.enabled = centered;
    }

    /// <summary>Wraps a raw slot offset into the nearest ring distance (-n/2 .. n/2].</summary>
    private static float WrapOffset(int rawOffset, int count)
    {
        if (count <= 0) return 0f;

        float offset = rawOffset;
        float half = count * 0.5f;
        while (offset > half) offset -= count;
        while (offset < -half) offset += count;
        return offset;
    }

    /// <summary>
    /// Finds the Done button if it was not wired in the inspector. Searches the panel
    /// by name first, then any descendant button whose name contains "done".
    /// </summary>
    private void ResolveDoneButton()
    {
        if (doneButton != null) return;

        if (panelRoot != null)
        {
            Transform done = panelRoot.transform.Find("DoneButton");
            if (done != null) doneButton = done.GetComponent<Button>();

            if (doneButton == null)
            {
                Button[] panelButtons = panelRoot.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < panelButtons.Length; i++)
                {
                    Button button = panelButtons[i];
                    if (button != null && button.name.IndexOf("done", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        doneButton = button;
                        break;
                    }
                }
            }
        }

        if (doneButton == null)
        {
            Button[] sceneButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sceneButtons.Length; i++)
            {
                Button button = sceneButtons[i];
                if (button != null && button.name.IndexOf("done", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    doneButton = button;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Finds the flower bed transform if the focus target was lost (for example after
    /// swapping the bed model). Matches "FlowerBed" / "flower bed" case-insensitively.
    /// </summary>
    private void ResolveFocusTarget()
    {
        if (focusTarget != null) return;

        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform fallback = null;
        for (int i = 0; i < all.Length; i++)
        {
            Transform candidate = all[i];
            if (candidate == null) continue;

            string name = candidate.name;
            bool isBed = name.IndexOf("flowerbed", StringComparison.OrdinalIgnoreCase) >= 0
                         || name.IndexOf("flower bed", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isBed) continue;

            fallback = candidate;
            if (string.Equals(name, "FlowerBed", StringComparison.OrdinalIgnoreCase)) break;
        }

        if (fallback != null) focusTarget = fallback;
    }

    /// <summary>
    /// Keyboard fallback for the carousel so the panel is testable without motion
    /// capture. D / Right selects the next tile, A / Left the previous, and E
    /// toggles the centred tile (or Done). Captury gestures call the same public
    /// methods (SelectNext / SelectPrevious / ActivateFocused).
    /// </summary>
    private void HandleNavigationInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        bool next = keyboard.dKey.wasPressedThisFrame
                    || keyboard.rightArrowKey.wasPressedThisFrame
                    || keyboard.downArrowKey.wasPressedThisFrame;
        bool previous = keyboard.aKey.wasPressedThisFrame
                        || keyboard.leftArrowKey.wasPressedThisFrame
                        || keyboard.upArrowKey.wasPressedThisFrame;

        // Ignore the confirm key on the same frame the garden was opened with it.
        bool confirm = keyboard.eKey.wasPressedThisFrame && Time.frameCount != gardenOpenedFrame;

        // Esc is intentionally left to the pause menu.
        if (next) SelectNext();
        else if (previous) SelectPrevious();
        else if (confirm) ActivateFocused();
    }

    private void ToggleOn(int partIndex)
    {
        if (spawnSlots == null || spawnSlots.Length == 0)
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
                instructionText.text = "No bloom model assigned for this part.";
            }
            return;
        }

        slotParts[slot] = partIndex;
        slotInstances[slot] = instance;
        toggledParts[partIndex] = true;

        // The first plant starts the song immediately. Later plants still quantize
        // to the next loop boundary so the layers stay in time.
        bool startedNow = false;
        if (!loopStarted)
        {
            loopStarted = true;
            loopTimer = 0f;
            loopCount = 1;
            startedNow = true;
            SyncAudio();
        }

        MusicGardenPod pod = ResolvePod(instance);
        MusicGardenPart part = parts[partIndex];
        pod.Grow(part.growStartScale, part.growEndScale, part.growDuration);

        if (instructionText != null)
        {
            string timing = startedNow ? "It starts now." : "It starts next loop.";
            instructionText.text = "Added '" + parts[partIndex].Label + "'. " + timing +
                                   " Press again to remove it.";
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
        StopPart(partIndex);

        if (instructionText != null)
        {
            instructionText.text = "Removed '" + parts[partIndex].Label + "'.";
        }
    }

    #region Part audio

    /// <summary>
    /// Starts a part's stem as a 2D layer from the top of the loop. Called only at a
    /// loop boundary (or when the garden opens). No-op without a clip.
    /// </summary>
    private void PlayPart(int partIndex)
    {
        if (parts == null || partIndex < 0 || partIndex >= parts.Length) return;

        AudioClip clip = parts[partIndex].clip;
        if (clip == null) return;

        AudioSource source = PartSource(partIndex);
        if (source == null) return;

        ApplySourceVolume(partIndex, source);

        // Always start from the top of the loop; the loop clock (not the clip) drives
        // when each stem plays, so layers reset together every measures-per-loop.
        source.Stop();
        source.clip = clip;
        source.time = 0f;
        source.Play();
    }

    /// <summary>Stops a part's layer (no-op if it was never playing).</summary>
    private void StopPart(int partIndex)
    {
        if (partSources == null || partIndex < 0 || partIndex >= partSources.Length) return;

        AudioSource source = partSources[partIndex];
        if (source != null && source.isPlaying) source.Stop();
    }

    /// <summary>
    /// Restarts every active stem from the top of the loop and silences the rest.
    /// Called when the garden opens and again on every loop boundary, so the loop
    /// clock (not each clip) decides when the layers play.
    /// </summary>
    private void SyncAudio()
    {
        if (parts == null) return;

        for (int i = 0; i < parts.Length; i++)
        {
            bool on = toggledParts != null && i < toggledParts.Length && toggledParts[i];
            if (on) PlayPart(i);
            else StopPart(i);
        }
    }

    /// <summary>
    /// Applies each part's inspector volume to its live AudioSource every frame, so
    /// dragging a part's Volume slider during play changes the audio immediately.
    /// </summary>
    private void ApplyPartVolumes()
    {
        if (parts == null || partSources == null) return;

        int count = Mathf.Min(parts.Length, partSources.Length);
        for (int i = 0; i < count; i++)
        {
            AudioSource source = partSources[i];
            if (source == null) continue;

            ApplySourceVolume(i, source);
        }
    }

    /// <summary>
    /// Maps a part's inspector volume (0..2) onto its source. Native volume handles
    /// the 0..1 range and the gain filter supplies the boost above 1.
    /// </summary>
    private void ApplySourceVolume(int partIndex, AudioSource source)
    {
        float volume = Mathf.Max(0f, parts[partIndex].volume);
        source.volume = Mathf.Clamp01(volume);

        MusicGardenGain gain = GetGain(partIndex, source);
        if (gain != null) gain.gain = Mathf.Max(1f, volume);
    }

    /// <summary>Finds (or adds) the gain filter used to boost a part above volume 1.</summary>
    private MusicGardenGain GetGain(int partIndex, AudioSource source)
    {
        if (partGains == null || partGains.Length != parts.Length)
        {
            partGains = new MusicGardenGain[parts.Length];
        }

        MusicGardenGain gain = partGains[partIndex];
        if (gain != null || source == null) return gain;

        gain = source.GetComponent<MusicGardenGain>();
        if (gain == null) gain = source.gameObject.AddComponent<MusicGardenGain>();
        partGains[partIndex] = gain;
        return gain;
    }

    /// <summary>Stops every part's layer (called when the garden closes).</summary>
    private void StopAllAudio()
    {
        if (partSources == null) return;

        for (int i = 0; i < partSources.Length; i++)
        {
            AudioSource source = partSources[i];
            if (source != null && source.isPlaying) source.Stop();
        }
    }

    /// <summary>Lazily creates a dedicated looping 2D AudioSource for one part.</summary>
    private AudioSource PartSource(int partIndex)
    {
        if (parts == null) return null;

        if (partSources == null || partSources.Length != parts.Length)
        {
            partSources = new AudioSource[parts.Length];
            partGains = new MusicGardenGain[parts.Length];
        }

        AudioSource source = partSources[partIndex];
        if (source != null) return source;

        GameObject audioGo = new GameObject("PartAudio_" + (partIndex + 1));
        audioGo.transform.SetParent(transform, false);

        source = audioGo.AddComponent<AudioSource>();
        source.playOnAwake = false;
        // Stems are scheduled by the 4-measure loop, not by the clip looping itself.
        source.loop = false;
        source.spatialBlend = 0f; // 2D: audible regardless of listener/camera placement

        MusicGardenGain gain = audioGo.AddComponent<MusicGardenGain>();
        partGains[partIndex] = gain;

        partSources[partIndex] = source;
        return source;
    }

    #endregion

    /// <summary>
    /// Model used for a part: its own assigned prefab when set, otherwise the
    /// garden's shared Bloom Template fallback.
    /// </summary>
    private GameObject GetPartPrefab(int partIndex)
    {
        if (parts != null && partIndex >= 0 && partIndex < parts.Length)
        {
            GameObject partPrefab = parts[partIndex].bloomPrefab;
            if (partPrefab != null) return partPrefab;
        }

        return bloomTemplate;
    }

    private GameObject SpawnBloom(int partIndex, int slotIndex)
    {
        if (spawnSlots == null) return null;
        if (slotIndex < 0 || slotIndex >= spawnSlots.Length) return null;

        Transform slot = spawnSlots[slotIndex];
        if (slot == null) return null;

        GameObject prefab = GetPartPrefab(partIndex);
        if (prefab == null) return null;

        MusicGardenPart part = parts[partIndex];
        Vector3 spawnPosition = slot.position + Vector3.up * part.spawnHeightOffset;

        GameObject instance = Instantiate(prefab, spawnPosition, slot.rotation, slot);
        instance.name = "Tone_" + (partIndex + 1) + "_" + part.ShortLabel;
        instance.SetActive(true);

        // Custom models may not include the pod component; add it so the tint and
        // grow-in effect still work for every flower model.
        MusicGardenPod pod = ResolvePod(instance);
        pod.SetTone(partIndex, parts[partIndex].color, parts[partIndex].ShortLabel);

        return instance;
    }

    /// <summary>
    /// Finds the pod on a spawned flower (root or child). Adds one to the root when
    /// the assigned model has no MusicGardenPod wired up.
    /// </summary>
    private static MusicGardenPod ResolvePod(GameObject instance)
    {
        MusicGardenPod pod = instance.GetComponent<MusicGardenPod>();
        if (pod == null) pod = instance.GetComponentInChildren<MusicGardenPod>(true);
        if (pod == null) pod = instance.AddComponent<MusicGardenPod>();
        return pod;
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
        if (spawnSlots == null || spawnSlots.Length == 0) return;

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

            // Blooms remembered from a previous visit appear already full grown.
            MusicGardenPod pod = ResolvePod(instance);
            MusicGardenPart part = parts[partIndex];
            pod.Grow(part.growEndScale, part.growEndScale, 0f);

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
        // Restart every active stem together at the top of the new loop (and pick up
        // any parts that were toggled on during the previous loop).
        SyncAudio();

        if (slotInstances == null) return;

        for (int i = 0; i < slotInstances.Length; i++)
        {
            if (slotInstances[i] == null) continue;
            MusicGardenPod pod = ResolvePod(slotInstances[i]);
            pod.Pulse();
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
            loopFill.fillAmount = Mathf.Clamp01(loopTimer / LoopLength);
        }

        if (loopLabel != null) loopLabel.text = "LOOP " + loopCount;
    }

    private void EnsureStateArrays()
    {
        SanitizePartGrowth();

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

    /// <summary>
    /// Scenes saved before the growth fields existed deserialize them as 0. Restore
    /// sensible defaults so old gardens still grow in instead of shrinking to nothing.
    /// </summary>
    private void SanitizePartGrowth()
    {
        if (parts == null) return;

        for (int i = 0; i < parts.Length; i++)
        {
            MusicGardenPart part = parts[i];
            if (part == null) continue;

            if (part.growStartScale <= 0f && part.growEndScale <= 0f)
            {
                part.growStartScale = 0.33f;
                part.growEndScale = 1f;
                part.growDuration = 1.5f;
            }
        }
    }

    private void SetPlayerControl(bool enabled)
    {
        const PlayerSessionControl.Control gardenControl =
            PlayerSessionControl.Control.Movement | PlayerSessionControl.Control.Look | PlayerSessionControl.Control.Cursor;

        if (enabled)
        {
            PlayerSessionControl.SetPitchOffset(0f);
            PlayerSessionControl.ReleaseControl(this, gardenControl);
            PlayerSessionControl.ResetPitch();
        }
        else
        {
            PlayerSessionControl.HoldControl(this, gardenControl);
            PlayerSessionControl.ResetPitch();
        }
    }

    private void FaceFocus()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null) return;

        Vector3 target = focusTarget != null ? focusTarget.position : GetSpawnCenter();
        Vector3 direction = target - player.transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude >= 0.0001f)
        {
            player.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }

        PlayerSessionControl.SetPitchOffset(focusPitchDown);
    }

    /// <summary>Average position of the spawn slots, used when no focus target exists.</summary>
    private Vector3 GetSpawnCenter()
    {
        if (spawnSlots == null || spawnSlots.Length == 0) return transform.position;

        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int i = 0; i < spawnSlots.Length; i++)
        {
            if (spawnSlots[i] == null) continue;
            sum += spawnSlots[i].position;
            count++;
        }

        return count > 0 ? sum / count : transform.position;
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

    private bool hasFoundLimbs = false;
    
    private enum LegPos
    {
        Neutral,
        Left,
        Right,
        Forward,
        Backward
    }
    
    private GameObject rightFoot;
    private GameObject rightToe;
    private GameObject leftFoot;
    private GameObject leftToe;

    private GameObject rightWrist;
    private GameObject leftWrist;

    private LegPos rightLegPos = LegPos.Neutral;
    private LegPos leftLegPos = LegPos.Neutral;
    
    private bool handsClapping = false;
    
    private void HandleCaptury()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rightFoot = UserBodyInterface.GetLimb("RightFoot");
                rightToe = UserBodyInterface.GetLimb("RightToeBase_end");
                leftFoot = UserBodyInterface.GetLimb("LeftFoot");
                leftToe = UserBodyInterface.GetLimb("LeftToeBase_end");
                
                rightWrist = UserBodyInterface.GetLimb("RightHand");
                leftWrist = UserBodyInterface.GetLimb("LeftHand");
            }
            
            HandleFoot(rightFoot, rightToe, ref rightLegPos);
            HandleFoot(leftFoot, leftToe, ref leftLegPos);
            HandleClapping();
        }
    }

    private void HandleFoot(GameObject foot, GameObject toe, ref LegPos currentPos)
    {
        const float tolerance = 0.3f;
        
        var footPos = (foot.transform.position - toe.transform.position) / 2.0f;
        var flatPos = new Vector2(footPos.x, footPos.z);
        
        if (foot.transform.position.y > 0.1f) return;

        // Neutral
        if (currentPos != LegPos.Neutral)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Neutral;
            }
        }

        // Forward
        if (currentPos != LegPos.Forward)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && flatPos.y > tolerance)
            {
                currentPos = LegPos.Forward;
                SelectPrevious();
            }
        }

        // Backward
        if (currentPos != LegPos.Backward)
        {
            if (Mathf.Abs(flatPos.x) < tolerance && flatPos.y < -tolerance)
            {
                currentPos = LegPos.Backward;
                SelectNext();
            }
        }

        // Left
        if (currentPos != LegPos.Left)
        {
            if (flatPos.x < -tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Left;
                SelectPrevious();
            }
        }

        // Right
        if (currentPos != LegPos.Right)
        {
            if (flatPos.x > tolerance && Mathf.Abs(flatPos.y) < tolerance)
            {
                currentPos = LegPos.Right;
                SelectNext();
            }
        }
    }

    private void HandleClapping()
    {
        float handsSeparation = Vector3.Distance(rightWrist.transform.position, leftWrist.transform.position);

        if (handsClapping)
        {
            if (handsSeparation > 0.2f)
            {
                handsClapping = false;
            }
        }
        else
        {
            if (handsSeparation < 0.15f)
            {
                handsClapping = true;
                ActivateFocused();
            }
        }
    }
}
