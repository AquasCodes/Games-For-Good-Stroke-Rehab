using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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

    [SerializeField] TextAsset personalities;
    [SerializeField] TextAsset hometowns;
    [SerializeField] TextAsset tones;
    [SerializeField] AvatarLive preview;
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
    [SerializeField] Button reopen;
    [SerializeField] RectTransform sheet;
    [SerializeField] RectTransform bird;
    [SerializeField] RectTransform bubble;
    [SerializeField] RectTransform previewFlow;
    [SerializeField] RawImage bubblePaper;
    [SerializeField] CanvasGroup[] sheetContents;

    static readonly Color Ink = new Color32(47, 31, 15, 255);

    static readonly string[] PersonalityDetails =
    {
        "Upbeat cheerleader", "Calm and patient", "Jokes around", "Wise and thoughtful",
        "Loves a challenge", "Chatty, tells tales"
    };
    static readonly string[] PersonalityLines =
    {
        "You’re a natural!", "No rush at all.", "Even the fish are impressed.", "Slow waters run deep, as they say.",
        "Let’s see that steady hold again!", "Reminds me of my first cast on this island…"
    };
    static readonly string[] HometownGreetings = { "Och,", "Crikey,", "Well I’ll be,", "Arr,", "I say,", "Duuude," };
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
    Coroutine playback;
    Coroutine sheetTransition;
    Vector2 sheetRest;
    Vector2 birdRest;
    Vector2 previewRest;
    string measuredSample;
    float changedAt = -10f;
    int hopDirection = 1;
    bool stamping;

    CompanionCustomization.Option Personality => personalityOptions[personalityIndex];
    CompanionCustomization.Option Hometown => hometownOptions[hometownIndex];
    CompanionCustomization.Option Tone => toneOptions[toneIndex];

    void Awake()
    {
        personalityOptions = CompanionCustomization.ReadOptions(personalities);
        hometownOptions = CompanionCustomization.ReadOptions(hometowns);
        toneOptions = CompanionCustomization.ReadOptions(tones);
        sheetRest = sheet.anchoredPosition;
        birdRest = bird.anchoredPosition;
        previewRest = previewFlow.anchoredPosition;
        personalityWheel.centerRest = personalityWheel.centerContent.anchoredPosition;
        hometownWheel.centerRest = hometownWheel.centerContent.anchoredPosition;
        reopen.onClick.AddListener(Open);
        back.onClick.AddListener(Back);
        confirm.onClick.AddListener(Confirm);
        hear.onClick.AddListener(Hear);
        if (personalityOptions.Count != PersonalityDetails.Length || hometownOptions.Count != HometownGreetings.Length ||
            toneOptions.Count != tonePips.Length)
        {
            status.text = "Companion options could not be loaded.";
            confirm.interactable = false;
            hear.interactable = false;
            back.interactable = false;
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
        sheet.gameObject.SetActive(false);
        Open();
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

    void LoadSaved()
    {
        personalityIndex = Find(personalityOptions, CompanionCustomization.SelectedPersonality, CompanionCustomization.DefaultPersonality);
        hometownIndex = Find(hometownOptions, CompanionCustomization.SelectedHometown, CompanionCustomization.DefaultHometown);
        toneIndex = Find(toneOptions, CompanionCustomization.SelectedTone.ToString(), CompanionCustomization.DefaultTone.ToString());
        Render();
    }

    static int Find(List<CompanionCustomization.Option> list, string id, string fallback)
    {
        int index = list.FindIndex(option => option.Id == id);
        return index >= 0 ? index : Mathf.Max(0, list.FindIndex(option => option.Id == fallback));
    }

    void Step(Wheel wheel, ref int selected, int direction, int count)
    {
        if (stamping) return;
        selected = (selected + direction + count) % count;
        wheel.changedAt = Time.unscaledTime;
        wheel.direction = direction;
        wheel.selectedInk.Redraw();
        (direction < 0 ? wheel.previous : wheel.next).GetComponent<CompanionScribble>().PlayPress();
        SelectionChanged();
    }

    void SetTone(int index)
    {
        if (stamping || toneIndex == index) return;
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
        string cue = toneIndex < 2 ? "take your time, friend, nice and easy."
            : toneIndex == 2 ? "good. Steady now, lift a touch higher when you’re ready."
            : "arm’s dropping. Lift it. Hold.";
        sample.text = HometownGreetings[hometownIndex] + " " + cue + " " + PersonalityLines[personalityIndex];
        hear.interactable = !string.IsNullOrWhiteSpace(Hometown.AgentId);
        if (!hear.interactable)
            status.text = "This hometown has no ElevenLabs agent configured.";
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

    void Open()
    {
        status.text = "";
        LoadSaved();
        MoveSheet(true);
    }

    void Back()
    {
        if (stamping) return;
        StopPreview();
        status.text = "";
        LoadSaved();
        MoveSheet(false);
    }

    void Confirm()
    {
        if (stamping) return;
        StopPreview();
        CompanionCustomization.SaveChoices(Personality.Id, Hometown.Id, int.Parse(Tone.Id));
        StartCoroutine(Stamp());
    }

    IEnumerator Stamp()
    {
        stamping = true;
        confirm.GetComponent<CompanionScribble>().PlayPress();
        yield return new WaitForSecondsRealtime(.52f);
        MoveSheet(false);
        stamping = false;
    }

    void MoveSheet(bool open)
    {
        if (sheetTransition != null)
            StopCoroutine(sheetTransition);
        bool wasVisible = sheet.gameObject.activeSelf;
        reopen.gameObject.SetActive(!open);
        sheet.gameObject.SetActive(true);
        if (open && !wasVisible)
        {
            sheet.anchoredPosition = sheetRest + Vector2.up * sheet.rect.height * 1.12f;
            sheet.localRotation = Quaternion.Euler(0, 0, 3);
        }
        sheetTransition = StartCoroutine(AnimateSheet(open));
    }

    IEnumerator AnimateSheet(bool open)
    {
        Vector2 start = sheet.anchoredPosition;
        Vector2 hidden = sheetRest + Vector2.up * sheet.rect.height * 1.12f;
        Vector2 target = open ? sheetRest : hidden;
        float initialHeight = (start.y - sheetRest.y) / sheet.rect.height;
        float initialAngle = Mathf.DeltaAngle(0, sheet.localEulerAngles.z);
        float duration = open ? 1f : .55f;
        float total = open ? 1.57f : duration;
        float started = Time.unscaledTime;
        for (float elapsed = 0; elapsed < total; elapsed = Time.unscaledTime - started)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float rise = Mathf.InverseLerp(.25f, 1f, t);
            float y = open ? DropPosition.Evaluate(t) + (initialHeight - 1.12f) * (1 - t)
                : Mathf.Lerp(initialHeight, 1.12f, rise * rise) - .015f * Mathf.Sin(t * Mathf.PI);
            float angle = open ? DropAngle.Evaluate(t) + (initialAngle - 3f) * (1 - t)
                : Mathf.Lerp(initialAngle, 2f, rise * rise) - .6f * Mathf.Sin(t * Mathf.PI);
            sheet.anchoredPosition = sheetRest + Vector2.up * (y * sheet.rect.height);
            sheet.localRotation = Quaternion.Euler(0, 0, angle);
            if (open)
                for (int i = 0; i < sheetContents.Length; i++)
                {
                    float progress = Mathf.Clamp01((elapsed - .55f - i * .13f) / .5f);
                    sheetContents[i].alpha = progress;
                    sheetContents[i].interactable = progress > .8f;
                    sheetContents[i].blocksRaycasts = progress > .8f;
                }
            yield return null;
        }
        sheet.anchoredPosition = target;
        sheet.localRotation = Quaternion.Euler(0, 0, open ? 0 : 2);
        if (open)
            foreach (var content in sheetContents)
            {
                content.alpha = 1;
                content.interactable = true;
                content.blocksRaycasts = true;
            }
        sheet.gameObject.SetActive(open);
        sheetTransition = null;
    }

    void Hear()
    {
        hear.GetComponent<CompanionScribble>().PlayPress();
        if (playback != null)
        {
            StopPreview();
            status.text = "";
            return;
        }
        playback = StartCoroutine(PlaySample());
    }

    IEnumerator PlaySample()
    {
        status.text = "Connecting to your companion…";
        yield return null;
        preview.elevenLabsAgentId = Hometown.AgentId;
        preview.sendPersonaToAgent = false;
        string error = null;
        string reply = null;
        preview.OnAgentResponse = text => reply = text;
        preview.OnClosed = reason => error = reason;
        yield return preview.Connect(null, null, message => error = message);

        if (preview.Connected)
        {
            preview.SendText("Give a short in-game voice sample as " + Hometown.CharacterName + ".\n" +
                CompanionCustomization.DescribeStyle(Personality, Hometown, Tone) +
                "\nIntroduce yourself and give one brief cue to keep a movement steady. Use at most two short sentences.");
            status.text = "Waiting for the sample…";
            float deadline = Time.realtimeSinceStartup + 25f;
            float lastAudio = 0;
            while (preview.Connected && Time.realtimeSinceStartup < deadline)
            {
                if (!string.IsNullOrWhiteSpace(reply))
                    sample.text = reply;
                if (preview.SheIsSpeaking)
                {
                    lastAudio = Time.realtimeSinceStartup;
                    status.text = "Playing sample. Select Hear again to stop.";
                }
                else if (lastAudio > 0 && Time.realtimeSinceStartup - lastAudio > 1f)
                    break;
                yield return null;
            }
            if (lastAudio == 0 && error == null)
                error = "No audio came back from the agent.";
        }

        StopConnection();
        playback = null;
        if (error != null)
        {
            status.text = "Could not play the sample. Check the agent and Worker settings, then retry.";
            Debug.LogWarning("Companion preview: " + error, this);
        }
        else
            status.text = "";
    }

    void StopPreview()
    {
        if (playback == null)
            return;
        StopCoroutine(playback);
        playback = null;
        StopConnection();
    }

    void StopConnection()
    {
        preview.OnAgentResponse = null;
        preview.OnClosed = null;
        preview.Disconnect();
    }

    void OnDisable() => StopPreview();
}
