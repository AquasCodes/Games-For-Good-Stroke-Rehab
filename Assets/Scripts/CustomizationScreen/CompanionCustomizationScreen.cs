using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CompanionCustomizationScreen : MonoBehaviour
{
    [System.Serializable]
    sealed class Wheel
    {
        public Button previous;
        public Button next;
        public TMP_Text previousLabel;
        public TMP_Text currentLabel;
        public TMP_Text nextLabel;
        public TMP_Text detailLabel;
        public TMP_Text countLabel;
        public RectTransform centerContent;
        public CompanionScribble selectedInk;
        public Image[] dots;
        [System.NonSerialized] public Vector2 centerRest;
        [System.NonSerialized] public int direction;
        [System.NonSerialized] public float changedAt = -10f;
    }

    [System.Serializable]
    struct GreetingRecording
    {
        public string hometownId;
        public AudioClip clip;
    }

    [SerializeField] TextAsset personalities;
    [SerializeField] TextAsset hometowns;
    [SerializeField] TextAsset tones;
    [SerializeField] AudioSource previewAudio;
    [SerializeField] GreetingRecording[] greetingRecordings;
    [SerializeField] Wheel personalityWheel;
    [SerializeField] Wheel hometownWheel;
    [SerializeField] Button[] tonePips;
    [SerializeField] TMP_Text toneLabel;
    [SerializeField] TMP_Text companionName;
    [SerializeField] TMP_Text selectionSummary;
    [SerializeField] TMP_Text sample;
    [SerializeField] TMP_Text status;
    [SerializeField] Button hear;
    [SerializeField] Button back;
    [SerializeField] Button confirm;
    [SerializeField] string nextScene = "CaliberationScene2";
    [SerializeField] RectTransform sheet;
    [SerializeField] RectTransform bird;
    [SerializeField] RawImage portrait;
    [SerializeField] TMP_Text portraitCaption;
    [SerializeField] Texture2D[] portraits;
    [SerializeField] Button previousPortrait;
    [SerializeField] Button nextPortrait;
    [SerializeField] RectTransform bubble;
    [SerializeField] RectTransform previewFlow;
    [SerializeField] RawImage bubblePaper;
    [SerializeField] CanvasGroup[] sheetContents;

    /// <summary>
    /// Set by the gameplay HUD before it loads this scene additively on top of a running game. While set, the
    /// screen runs as an overlay: Sounds good! saves and closes it, Back discards and closes it, and neither
    /// leaves the current scene. The argument is true when the choices were saved.
    /// </summary>
    public static Action<bool> EditFinished;

    /// <summary>
    /// Set when returning here from calibration, so the screen opens on the player's current companion instead of
    /// the defaults. Cleared as soon as the screen opens.
    /// </summary>
    public static bool KeepChoices;

    static readonly Color Ink = new Color32(47, 31, 15, 255);

    static readonly string[] PersonalityDetails =
    {
        "Upbeat cheerleader", "Calm and patient", "Jokes around", "Wise and thoughtful",
        "Loves a challenge", "Chatty, tells tales"
    };
    static readonly AnimationCurve DropPosition = new(
        new Keyframe(0, 1.12f), new Keyframe(.55f, -.025f), new Keyframe(.72f, .01f),
        new Keyframe(.86f, -.004f), new Keyframe(1, 0));
    static readonly AnimationCurve DropAngle = new(
        new Keyframe(0, 3), new Keyframe(.55f, -1.4f), new Keyframe(.72f, .8f),
        new Keyframe(.86f, -.35f), new Keyframe(1, 0));

    List<CompanionCustomization.Option> personalityOptions;
    List<CompanionCustomization.Option> hometownOptions;
    List<CompanionCustomization.Option> toneOptions;
    int personalityIndex;
    int hometownIndex;
    int toneIndex;
    int portraitIndex;
    AudioClip selectedGreeting;
    Vector2 sheetRest;
    Vector2 birdRest;
    Vector2 previewRest;
    string measuredSample;
    float changedAt = -10f;
    int hopDirection = 1;
    bool loadingScene;
    bool overlay;

    CompanionCustomization.Option Personality => personalityOptions[personalityIndex];
    CompanionCustomization.Option Hometown => hometownOptions[hometownIndex];
    CompanionCustomization.Option Tone => toneOptions[toneIndex];

    void Awake()
    {
        overlay = EditFinished != null;
        if (overlay) PrepareOverlay();
        bool showCurrent = overlay || KeepChoices;
        KeepChoices = false;
        personalityOptions = CompanionCustomization.ReadOptions(personalities);
        hometownOptions = CompanionCustomization.ReadOptions(hometowns);
        toneOptions = CompanionCustomization.ReadOptions(tones);
        sheetRest = sheet.anchoredPosition;
        birdRest = bird.anchoredPosition;
        previewRest = previewFlow.anchoredPosition;
        personalityWheel.centerRest = personalityWheel.centerContent.anchoredPosition;
        hometownWheel.centerRest = hometownWheel.centerContent.anchoredPosition;
        back.onClick.AddListener(Back);
        confirm.onClick.AddListener(Confirm);
        hear.onClick.AddListener(Hear);
        previousPortrait.onClick.AddListener(() => StepPortrait(-1));
        nextPortrait.onClick.AddListener(() => StepPortrait(1));
        portraits = Array.FindAll(portraits ?? Array.Empty<Texture2D>(), texture => texture != null);
        previousPortrait.interactable = nextPortrait.interactable = portraits.Length > 1;
        if (portraits.Length > 0)
        {
            string startPortraitId = showCurrent ? CompanionCustomization.SelectedPortraitId : CompanionCustomization.DefaultPortraitId;
            portraitIndex = Array.FindIndex(portraits, texture => texture.name == startPortraitId);
            if (portraitIndex < 0)
                portraitIndex = Mathf.Max(0, Array.FindIndex(portraits, texture => texture.name == CompanionCustomization.DefaultPortraitId));
            RenderPortrait();
        }
        if (personalityOptions.Count != PersonalityDetails.Length || hometownOptions.Count == 0 ||
            toneOptions.Count != tonePips.Length)
        {
            status.text = "Companion options could not be loaded.";
            confirm.interactable = false;
            hear.interactable = false;
            return;
        }
        personalityWheel.previous.onClick.AddListener(() => Step(personalityWheel, ref personalityIndex, -1, personalityOptions.Count));
        personalityWheel.next.onClick.AddListener(() => Step(personalityWheel, ref personalityIndex, 1, personalityOptions.Count));
        hometownWheel.previous.onClick.AddListener(() => Step(hometownWheel, ref hometownIndex, -1, hometownOptions.Count));
        hometownWheel.next.onClick.AddListener(() => Step(hometownWheel, ref hometownIndex, 1, hometownOptions.Count));
        for (int i = 0; i < tonePips.Length; i++)
        {
            int chosen = i;
            tonePips[i].onClick.AddListener(() => SetTone(chosen));
        }
        // A new game (from the title) always starts on the defaults; editing mid-game or returning from
        // calibration shows the current companion.
        personalityIndex = FindOption(personalityOptions,
            showCurrent ? CompanionCustomization.SelectedPersonality : CompanionCustomization.DefaultPersonality, CompanionCustomization.DefaultPersonality);
        hometownIndex = FindOption(hometownOptions,
            showCurrent ? CompanionCustomization.SelectedHometown : CompanionCustomization.DefaultHometown, CompanionCustomization.DefaultHometown);
        toneIndex = FindOption(toneOptions,
            (showCurrent ? CompanionCustomization.SelectedTone : CompanionCustomization.DefaultTone).ToString(), CompanionCustomization.DefaultTone.ToString());
        status.text = "";
        Render();
        StartCoroutine(OpenSheet());
    }

    void Update()
    {
        float time = Time.unscaledTime;
        float t = Mathf.Clamp01((time - changedAt) / .5f);
        float bob = 5 - 5 * Mathf.Cos(time * 2f * Mathf.PI / 2.4f);
        float hop = t < .35f ? Mathf.Lerp(0, 34, t / .35f)
            : t < .7f ? Mathf.Lerp(34, -4, (t - .35f) / .35f) : Mathf.Lerp(-4, 0, (t - .7f) / .3f);
        bird.anchoredPosition = birdRest + Vector2.up * (bob + hop);
        bird.localRotation = Quaternion.Euler(0, 0, hopDirection * hop * 6f / 34f);
        bird.localScale = new Vector3(1, 1f + .06f * Mathf.Min(0, hop) / 4f, 1);
        float pop = Mathf.Clamp01((time - changedAt) / .4f);
        bubble.localScale = Vector3.one * Mathf.Lerp(.86f, 1f, 1 - (1 - pop) * (1 - pop));
        bubble.localRotation = Quaternion.Euler(0, 0, 2 * hopDirection * (1 - pop));
        if (sample.text != measuredSample)
        {
            measuredSample = sample.text;
            float height = Mathf.Max(126f, 77f + sample.preferredHeight);
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            previewFlow.anchoredPosition = previewRest + Vector2.down * (height - 156f);
            Texture texture = bubblePaper.texture;
            float fraction = Mathf.Clamp01(height / bubble.rect.width * texture.width / texture.height);
            bubblePaper.uvRect = new Rect(0, (1 - fraction) / 2f, 1, fraction);
        }
        MoveWheel(personalityWheel);
        MoveWheel(hometownWheel);
    }

    static int FindOption(List<CompanionCustomization.Option> list, string selectedId, string defaultId)
    {
        int index = list.FindIndex(option => option.Id == selectedId);
        return index >= 0 ? index : Mathf.Max(0, list.FindIndex(option => option.Id == defaultId));
    }

    void Step(Wheel wheel, ref int selected, int direction, int count)
    {
        if (loadingScene) return;
        selected = (selected + direction + count) % count;
        wheel.changedAt = Time.unscaledTime;
        wheel.direction = direction;
        wheel.selectedInk.Redraw();
        (direction < 0 ? wheel.previous : wheel.next).GetComponent<CompanionScribble>().PlayPress();
        SelectionChanged();
    }

    void SetTone(int index)
    {
        if (loadingScene || toneIndex == index) return;
        toneIndex = index;
        SelectionChanged();
    }

    void SelectionChanged()
    {
        StopPreview();
        changedAt = Time.unscaledTime;
        hopDirection = -hopDirection;
        status.text = "";
        Render();
    }

    void StepPortrait(int direction)
    {
        if (loadingScene || portraits.Length < 2) return;
        portraitIndex = (portraitIndex + direction + portraits.Length) % portraits.Length;
        RenderPortrait();
        (direction < 0 ? previousPortrait : nextPortrait).GetComponent<CompanionScribble>().PlayPress();
        changedAt = Time.unscaledTime;
        hopDirection = direction;
    }

    void RenderPortrait()
    {
        Texture2D selected = portraits[portraitIndex];
        portrait.texture = selected;
        portraitCaption.text = selected.name.Replace('_', ' ');
    }

    void Render()
    {
        DrawWheel(personalityWheel, personalityOptions, personalityIndex, PersonalityDetails[personalityIndex]);
        DrawWheel(hometownWheel, hometownOptions, hometownIndex, Hometown.Detail);
        for (int i = 0; i < tonePips.Length; i++)
            tonePips[i].GetComponent<CompanionScribble>().SetTone(i == toneIndex);
        int separator = Tone.Label.IndexOf('·');
        toneLabel.text = separator < 0 ? Tone.Label : Tone.Label.Substring(separator + 1).Trim();
        companionName.text = Hometown.CharacterName;
        selectionSummary.text = Personality.Label + " · " + Hometown.Label + " · " + toneLabel.text;
        sample.text = AvatarLive.FirstSentence(Hometown.Introduction);
        selectedGreeting = null;
        foreach (var recording in greetingRecordings)
        {
            if (recording.hometownId != Hometown.Id) continue;
            selectedGreeting = recording.clip;
            break;
        }
        hear.interactable = selectedGreeting != null;
        if (!hear.interactable)
            status.text = "This hometown has no greeting recording.";
    }

    static void DrawWheel(Wheel wheel, List<CompanionCustomization.Option> options, int index, string detail)
    {
        wheel.previousLabel.text = options[(index + options.Count - 1) % options.Count].Label;
        wheel.currentLabel.text = options[index].Label;
        wheel.detailLabel.text = detail;
        wheel.countLabel.text = (index + 1) + " of " + options.Count;
        wheel.nextLabel.text = options[(index + 1) % options.Count].Label;
        for (int i = 0; i < wheel.dots.Length; i++)
        {
            var dot = wheel.dots[i];
            dot.color = Ink;
            dot.rectTransform.localScale = Vector3.one * (i == index ? 1.35f : 1f);
            dot.transform.GetChild(0).gameObject.SetActive(i == index);
        }
    }

    static void MoveWheel(Wheel wheel)
    {
        float t = Mathf.Clamp01((Time.unscaledTime - wheel.changedAt) / .42f);
        float offset = wheel.direction * 70 * (1 - t) * (1 - t);
        wheel.centerContent.anchoredPosition = wheel.centerRest + Vector2.right * offset;
        wheel.centerContent.localRotation = Quaternion.Euler(0, 0, -offset * 6 / 70);
        wheel.centerContent.GetComponent<CanvasGroup>().alpha = t;
        Fade(wheel.previousLabel, t);
        Fade(wheel.nextLabel, t);
    }

    static void Fade(TMP_Text text, float opacity)
    {
        Color color = text.color;
        color.a = opacity;
        text.color = color;
    }

    void Back()
    {
        if (overlay) CloseOverlay(saved: false);
        else LoadScene("TitleScene", saveSelection: false);
    }

    void Confirm()
    {
        if (overlay) CloseOverlay(saved: true);
        else LoadScene(nextScene, saveSelection: true);
    }

    // Running on top of a game scene: draw above the game's UI and leave the game's camera, audio listener
    // and event system in charge.
    void PrepareOverlay()
    {
        Scene mine = gameObject.scene;
        foreach (GameObject root in mine.GetRootGameObjects())
        {
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                if (canvas.isRootCanvas) canvas.sortingOrder = 1000;
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
        }
        var systems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool gameHasOne = Array.Exists(systems, system => system.gameObject.scene != mine);
        if (!gameHasOne) return;
        foreach (var system in systems)
            if (system.gameObject.scene == mine) Destroy(system.gameObject);
    }

    void CloseOverlay(bool saved)
    {
        if (loadingScene) return;
        loadingScene = true;
        back.interactable = false;
        confirm.interactable = false;
        hear.interactable = false;
        previousPortrait.interactable = nextPortrait.interactable = false;
        StopPreview();
        if (saved) SaveSelection();
        Action<bool> finished = EditFinished;
        EditFinished = null;
        finished?.Invoke(saved);
        SceneManager.UnloadSceneAsync(gameObject.scene);
    }

    void SaveSelection()
    {
        string portraitId = portraits.Length > 0 ? portraits[portraitIndex].name : null;
        CompanionCustomization.SaveChoices(Personality.Id, Hometown.Id, int.Parse(Tone.Id), portraitId);
    }

    void LoadScene(string sceneName, bool saveSelection)
    {
        if (loadingScene) return;
        bool canContinue = saveSelection
            ? FastTravelManager.TravelWithLoadingScreen(sceneName)
            : Application.CanStreamedLevelBeLoaded(sceneName);
        if (!canContinue)
        {
            status.text = saveSelection ? "The next scene is unavailable." : "The title screen is unavailable.";
            return;
        }

        loadingScene = true;
        back.interactable = false;
        confirm.interactable = false;
        hear.interactable = false;
        previousPortrait.interactable = nextPortrait.interactable = false;
        StopPreview();
        if (saveSelection)
            SaveSelection();
        else
            SceneManager.LoadSceneAsync(sceneName);
    }

    IEnumerator OpenSheet()
    {
        sheet.gameObject.SetActive(true);
        float started = Time.unscaledTime;
        for (float elapsed = 0; elapsed < 1.57f; elapsed = Time.unscaledTime - started)
        {
            float t = Mathf.Clamp01(elapsed);
            sheet.anchoredPosition = sheetRest + Vector2.up * (DropPosition.Evaluate(t) * sheet.rect.height);
            sheet.localRotation = Quaternion.Euler(0, 0, DropAngle.Evaluate(t));
            for (int i = 0; i < sheetContents.Length; i++)
            {
                float progress = Mathf.Clamp01((elapsed - .55f - i * .13f) / .5f);
                sheetContents[i].alpha = progress;
                sheetContents[i].interactable = progress > .8f;
                sheetContents[i].blocksRaycasts = progress > .8f;
            }
            yield return null;
        }
        sheet.anchoredPosition = sheetRest;
        sheet.localRotation = Quaternion.identity;
        foreach (var content in sheetContents)
        {
            content.alpha = 1;
            content.interactable = true;
            content.blocksRaycasts = true;
        }
    }

    void Hear()
    {
        if (loadingScene) return;
        hear.GetComponent<CompanionScribble>().PlayPress();
        if (previewAudio.isPlaying)
        {
            StopPreview();
            return;
        }
        if (selectedGreeting == null) return;
        previewAudio.clip = selectedGreeting;
        previewAudio.Play();
    }

    void StopPreview()
    {
        if (previewAudio != null)
            previewAudio.Stop();
    }

    void OnDisable() => StopPreview();
}
