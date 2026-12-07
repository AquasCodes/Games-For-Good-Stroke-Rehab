using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class CalibrationWalkthrough : MonoBehaviour
{
    [System.Serializable]
    sealed class Movement
    {
        public string name;
        public VideoClip demo;
        public VideoClip silhouette;
        public float[] keyPoses;
        public string instruction;
        public string formCue;
        public string praise;
        public Image row;
        public CanvasGroup rowOpacity;
        public Image badge;
        public Image check;
        public TMP_Text number;
    }

    enum Control { None, Clap, EndTake }

    [SerializeField] Movement[] movements;
    [SerializeField] VideoPlayer demo, silhouette;
    [SerializeField] RawImage demoImage, silhouetteImage;
    [SerializeField] Button start, pause, skip, restart, clap, endTake, autoPlay, clapCue;
    [SerializeField] TMP_Text status, pauseLabel, autoLabel, movementCount, movementName;
    [SerializeField] TMP_Text line, dialogueMoment, countdown, cueText, savedTitle;
    [SerializeField] TMP_Text clapPrompt;
    [SerializeField] TMP_Text clapLabel, endTakeLabel;
    [SerializeField] CanvasGroup cueGroup, reassurance, formCue, gotIt, savedCard, finishFade;
    [SerializeField] RectTransform clapIcon, arrow, activity, portrait;
    [SerializeField] GameObject liveTag, recordingTag, activityBar;
    [SerializeField] Image liveDot, recordingDot;
    [SerializeField] Image clapOutline, endTakeOutline;
    [SerializeField] Sprite ring, filledBadge;

    static readonly Color Bark = new(0.184f, 0.122f, 0.059f);
    static readonly Color Clay = new(0.827f, 0.404f, 0.082f);
    static readonly Color Leaf = new(0.486f, 0.584f, 0.180f);
    static readonly Color Sky = new(0.349f, 0.553f, 0.725f);

    const float KeyPoseHold = 0.5f;
    const float LoopGap = 0.5f;
    const float AttemptSpeed = 0.85f;

    Coroutine demoLoop, attempt;
    Control waitingFor;
    bool paused, auto, advance, skipDelay, attemptFinished, running;
    float clock, liveAmount, lineStarted, cueStarted, clapTime = -1, savedTime, stampTime;
    string fullLine = "Let's get your moves set up.";
    Vector2 silhouetteHome, cueHome, arrowHome, activityHome, portraitHome;

    void Awake()
    {
        silhouetteHome = silhouetteImage.rectTransform.anchoredPosition;
        cueHome = clapCue.GetComponent<RectTransform>().anchoredPosition;
        arrowHome = arrow.anchoredPosition;
        activityHome = activity.anchoredPosition;
        portraitHome = portrait.anchoredPosition;
        start.onClick.AddListener(Begin);
        restart.onClick.AddListener(Begin);
        pause.onClick.AddListener(TogglePause);
        skip.onClick.AddListener(Skip);
        clap.onClick.AddListener(Clap);
        clapCue.onClick.AddListener(Clap);
        endTake.onClick.AddListener(EndTake);
        autoPlay.onClick.AddListener(ToggleAuto);
        demo.errorReceived += VideoError;
        silhouette.errorReceived += VideoError;
        SetControls(Control.None);
        SetMovement(0, 0);
        lineStarted = -10;
        StartCoroutine(LoadMovement(movements[0]));
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame) Clap();
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) EndTake();
        }

        float dt = paused ? 0 : Time.unscaledDeltaTime;
        clock += dt;
        line.maxVisibleCharacters = (int)((clock - lineStarted) * 72) + 2;
        bool typing = line.maxVisibleCharacters < fullLine.Length;
        portrait.anchoredPosition = portraitHome + Vector2.up * (typing ? 1.5f * Wave(clock, 0.5f) : 0);

        Color tint = silhouetteImage.color;
        tint.a = Mathf.MoveTowards(tint.a, Mathf.Lerp(0.28f, 1, liveAmount), dt * 1.2f);
        silhouetteImage.color = tint;
        silhouetteImage.rectTransform.anchoredPosition = silhouetteHome +
            Vector2.right * (1 - liveAmount) * 5 * Wave(clock, 6.4f);
        liveDot.color = WithAlpha(Sky, Mathf.Lerp(1, 0.25f, Wave(clock, 2.4f)));
        recordingDot.color = WithAlpha(Clay, Mathf.Lerp(1, 0.25f, Wave(clock, 1.2f)));
        arrow.anchoredPosition = arrowHome + Vector2.up * 10 * Wave(clock, 1);
        activity.anchoredPosition = activityHome + Vector2.right * 273 * Wave(clock, 3.6f);

        if (cueGroup.gameObject.activeSelf)
        {
            float fade = Mathf.Clamp01((clock - cueStarted) / 0.6f);
            cueGroup.alpha = reassurance.alpha = fade;
            var rect = (RectTransform)clapCue.transform;
            rect.anchoredPosition = cueHome + Vector2.down * (10 * (1 - fade));
            rect.localScale = Vector3.one * (1 + 0.035f * Wave(Mathf.Max(0, clock - cueStarted - 0.6f), 2.4f));
            float pop = clapTime < 0 ? 0 : Wave(clock - clapTime, 0.4f);
            clapIcon.localScale = Vector3.one * (1 + 0.35f * pop);
            clapIcon.localRotation = Quaternion.Euler(0, 0, 8 * pop);
        }
        AnimateCard(gotIt, stampTime, 0.35f, 0.8f);
        AnimateCard(savedCard, savedTime, 0.5f, 0.9f);
    }

    void Begin()
    {
        StopAllCoroutines();
        demo.Stop();
        silhouette.Stop();
        demoLoop = attempt = null;
        paused = advance = skipDelay = attemptFinished = false;
        running = true;
        pauseLabel.text = "Pause";
        start.gameObject.SetActive(false);
        finishFade.gameObject.SetActive(false);
        ResetTake();
        StartCoroutine(Walkthrough());
    }

    IEnumerator Walkthrough()
    {
        for (int index = 0; index < movements.Length; index++)
        {
            Movement movement = movements[index];
            bool last = index == movements.Length - 1;
            SetMovement(index, index);
            status.text = movement.name + ": demo looping";
            yield return LoadMovement(movement);
            Say(index == 0 ? $"First up, {movement.name}. Watch me do it a couple of times." :
                $"Next, {movement.name}. Watch it through a couple of times.", "calib_demo_intro");
            demoLoop = StartCoroutine(LoopDemo(movement));
            yield return Delay(Mathf.Max(6, LengthWithHolds(movement) * 2 + 1), true);

            Say(movement.instruction + " Clap when you're ready and I'll count you in.", "calib_ready");
            yield return WaitForClap("Clap when you're ready");

            status.text = movement.name + ": countdown";
            Say("Here we go…", "calib_countdown");
            liveAmount = 1;
            yield return CountDown();

            status.text = movement.name + ": recording the whole movement";
            Say("Go ahead, nice and easy. Take it at your own pace.", "calib_recording");
            liveTag.SetActive(false);
            recordingTag.SetActive(true);
            activityBar.SetActive(true);
            SetControls(Control.EndTake);
            attemptFinished = false;
            attempt = StartCoroutine(PlayAttempt(movement));
            yield return WaitForEnd(movement);

            if (attempt != null) StopCoroutine(attempt);
            attempt = null;
            silhouette.Pause();
            SetControls(Control.None);
            formCue.gameObject.SetActive(false);
            recordingTag.SetActive(false);
            activityBar.SetActive(false);
            SetMovement(index, index + 1);
            status.text = movement.name + ": saved";
            Say(movement.praise, "calib_take_saved");
            stampTime = clock;
            gotIt.alpha = 0;
            gotIt.gameObject.SetActive(true);
            yield return Delay(1.5f, true);
            gotIt.gameObject.SetActive(false);
            liveAmount = 0;
            liveTag.SetActive(true);

            savedTitle.text = movement.name + " saved";
            savedTime = clock;
            savedCard.alpha = 0;
            savedCard.gameObject.SetActive(true);
            status.text = movement.name + ": complete";
            Say(last ? "That's everything. Your moves are all set." : $"Great work. That's {movement.name} done.",
                last ? "calib_all_done" : "calib_movement_done");
            yield return Delay(2.4f, true);
            yield return WaitForClap(last ? "Clap to head to the gondola" : "Clap for the next movement");
            savedCard.gameObject.SetActive(false);
            if (demoLoop != null) StopCoroutine(demoLoop);
            demoLoop = null;
            demo.Pause();
            yield return Delay(0.5f);
        }

        Say("Off we go. Next stop, the gondola!", "calib_exit");
        status.text = "Calibration complete";
        yield return Delay(2);
        finishFade.alpha = 0;
        finishFade.gameObject.SetActive(true);
        float started = clock;
        while (finishFade.alpha < 1)
        {
            finishFade.alpha = Mathf.Clamp01((clock - started) / 0.65f);
            yield return null;
        }
        running = false;
    }

    IEnumerator CountDown()
    {
        countdown.gameObject.SetActive(true);
        for (int number = 3; number > 0; number--)
        {
            countdown.text = number.ToString();
            float started = clock;
            while (clock - started < 0.8f && !skipDelay)
            {
                float t = (clock - started) / 0.8f;
                countdown.alpha = Mathf.Min(Mathf.Clamp01(t * 5), Mathf.Clamp01((1 - t) * 5));
                float size = Mathf.Lerp(1.35f, 1, Mathf.Clamp01(t * 5)) - Mathf.Max(0, t - 0.8f) * 0.4f;
                countdown.rectTransform.localScale = Vector3.one * size;
                yield return null;
            }
            skipDelay = false;
        }
        countdown.gameObject.SetActive(false);
    }

    IEnumerator LoadMovement(Movement movement)
    {
        Prepare(demo, demoImage, movement.demo);
        Prepare(silhouette, silhouetteImage, movement.silhouette);
        float deadline = Time.realtimeSinceStartup + 5;
        while ((!demo.isPrepared || !silhouette.isPrepared) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Prime(demo);
        Prime(silhouette);
        deadline = Time.realtimeSinceStartup + 2;
        while ((NeedsFirstFrame(demo) || NeedsFirstFrame(silhouette)) && Time.realtimeSinceStartup < deadline)
            yield return null;
        ShowFrame(demo, demoImage);
        ShowFrame(silhouette, silhouetteImage);
    }

    static void Prepare(VideoPlayer player, RawImage image, VideoClip clip)
    {
        image.enabled = false;
        player.Stop();
        player.clip = clip;
        player.playbackSpeed = 1;
        player.Prepare();
    }

    static void Prime(VideoPlayer player)
    {
        if (player.isPrepared) player.Play();
    }

    static bool NeedsFirstFrame(VideoPlayer player) => player.isPrepared && player.frame < 0;

    static void ShowFrame(VideoPlayer player, RawImage image)
    {
        if (!player.isPrepared || player.texture == null) return;
        player.Pause();
        image.texture = player.texture;
        image.enabled = true;
    }

    IEnumerator LoopDemo(Movement movement)
    {
        while (demo.isPrepared)
        {
            yield return Perform(demo, movement, 1);
            yield return Delay(LoopGap);
        }
    }

    IEnumerator PlayAttempt(Movement movement)
    {
        yield return Perform(silhouette, movement, AttemptSpeed);
        attemptFinished = true;
        if (!auto) status.text = "Facilitator: press Enter (or End take) when the player is done";
    }

    IEnumerator Perform(VideoPlayer player, Movement movement, float speed)
    {
        if (!player.isPrepared) yield break;
        player.playbackSpeed = speed;
        if (player.frame > 0)
        {
            player.frame = 0;
            float seekDeadline = Time.realtimeSinceStartup + 2;
            while (player.frame != 0 && Time.realtimeSinceStartup < seekDeadline)
                yield return null;
        }
        foreach (float pose in movement.keyPoses)
        {
            yield return PlayTo(player, pose, speed);
            yield return Delay(KeyPoseHold);
        }
        yield return PlayTo(player, player.length, speed);
    }

    IEnumerator PlayTo(VideoPlayer player, double target, float speed)
    {
        if (!player.isPrepared) yield break;
        double finalFrame = player.frameCount > 1 ? (player.frameCount - 1) / player.frameRate : player.length;
        target = System.Math.Min(target, finalFrame);
        float timeout = clock + (float)System.Math.Max(0, target - player.time) / speed + 2;
        bool playing = false;
        while (player.isPrepared && player.time < target - 0.025 && clock < timeout)
        {
            if (paused && playing)
            {
                player.Pause();
                playing = false;
            }
            else if (!paused && !playing)
            {
                player.Play();
                playing = true;
            }
            yield return null;
        }
        player.Pause();
    }

    IEnumerator WaitForClap(string prompt)
    {
        clapPrompt.text = prompt;
        cueStarted = clock;
        clapTime = -1;
        cueGroup.alpha = reassurance.alpha = 0;
        cueGroup.gameObject.SetActive(true);
        reassurance.gameObject.SetActive(true);
        SetControls(Control.Clap);
        status.text = "Your turn: press Space or click the clap cue";
        yield return new WaitUntil(() => advance || (auto && clock - cueStarted >= 3.2f));
        SetControls(Control.None);
        clapTime = clock;
        status.text = "Clap!";
        yield return Delay(0.8f, true);
        cueGroup.gameObject.SetActive(false);
        reassurance.gameObject.SetActive(false);
    }

    IEnumerator WaitForEnd(Movement movement)
    {
        float started = clock;
        float cueAt = LengthWithHolds(movement) / AttemptSpeed * 0.38f;
        bool showedCue = false;
        while (!advance && !(auto && attemptFinished && clock - started >= 2.5f))
        {
            float elapsed = clock - started;
            if (!showedCue && !string.IsNullOrEmpty(movement.formCue) && elapsed >= cueAt)
            {
                showedCue = true;
                cueText.text = movement.formCue;
                formCue.alpha = 0;
                formCue.gameObject.SetActive(true);
                Say("Almost! Reach a touch further for me.", "calib_form_cue");
            }
            if (formCue.gameObject.activeSelf)
            {
                float cueElapsed = elapsed - cueAt;
                formCue.alpha = Mathf.Clamp01(Mathf.Min(cueElapsed, 1.6f - cueElapsed) / 0.3f);
                if (cueElapsed >= 1.6f) formCue.gameObject.SetActive(false);
            }
            yield return null;
        }
    }

    IEnumerator Delay(float duration, bool skippable = false)
    {
        float until = clock + duration;
        while (clock < until && !(skippable && skipDelay)) yield return null;
        if (skippable) skipDelay = false;
    }

    void ResetTake()
    {
        SetControls(Control.None);
        liveAmount = 0;
        silhouetteImage.color = WithAlpha(Color.white, 0.28f);
        liveTag.SetActive(true);
        recordingTag.SetActive(false);
        activityBar.SetActive(false);
        countdown.gameObject.SetActive(false);
        cueGroup.gameObject.SetActive(false);
        reassurance.gameObject.SetActive(false);
        formCue.gameObject.SetActive(false);
        gotIt.gameObject.SetActive(false);
        savedCard.gameObject.SetActive(false);
    }

    void SetMovement(int current, int done)
    {
        movementCount.text = $"Movement {current + 1} of {movements.Length}";
        movementName.text = movements[current].name;
        for (int i = 0; i < movements.Length; i++)
        {
            Movement movement = movements[i];
            bool saved = i < done;
            bool selected = i == current && !saved;
            movement.rowOpacity.alpha = selected ? 1 : saved ? 0.85f : 0.5f;
            movement.row.color = WithAlpha(Color.white, selected ? 0.55f : 0);
            movement.badge.sprite = saved ? filledBadge : ring;
            movement.badge.color = saved ? Leaf : selected ? Clay : WithAlpha(Bark, 0.45f);
            movement.number.color = saved ? Color.white : selected ? Clay : Bark;
            movement.number.enabled = !saved;
            movement.check.enabled = saved;
        }
    }

    void SetControls(Control control)
    {
        waitingFor = control;
        advance = false;
        clap.interactable = clapCue.interactable = control == Control.Clap;
        endTake.interactable = control == Control.EndTake;
        StyleAction(clap.targetGraphic, clapOutline, clapLabel, control == Control.Clap, Clay);
        StyleAction(endTake.targetGraphic, endTakeOutline, endTakeLabel, control == Control.EndTake, Sky);
    }

    static void StyleAction(Graphic background, Image outline, TMP_Text label, bool ready, Color activeColor)
    {
        background.color = ready ? activeColor : new Color(0.937f, 0.902f, 0.827f);
        outline.color = ready ? activeColor : WithAlpha(Bark, 0.35f);
        label.color = ready ? Color.white : WithAlpha(Bark, 0.35f);
    }

    void Say(string words, string moment)
    {
        fullLine = words;
        line.text = words;
        line.maxVisibleCharacters = 2;
        dialogueMoment.text = "· " + moment;
        lineStarted = clock;
    }

    void TogglePause()
    {
        if (!running) return;
        paused = !paused;
        pauseLabel.text = paused ? "Play" : "Pause";
    }

    void ToggleAuto()
    {
        auto = !auto;
        autoLabel.text = auto ? "Auto-play: on" : "Auto-play: off";
    }

    void Skip()
    {
        if (!running) return;
        if (waitingFor == Control.None) skipDelay = true;
        else advance = true;
    }

    void Clap()
    {
        if (waitingFor == Control.Clap) advance = true;
    }

    void EndTake()
    {
        if (waitingFor == Control.EndTake) advance = true;
    }

    static float LengthWithHolds(Movement movement) => (float)movement.demo.length + movement.keyPoses.Length * KeyPoseHold;

    static void VideoError(VideoPlayer player, string message) => Debug.LogWarning($"{player.name}: {message}", player);

    static float Wave(float time, float period) => 0.5f - 0.5f * Mathf.Cos(time * 2 * Mathf.PI / period);

    static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    void AnimateCard(CanvasGroup group, float started, float duration, float from)
    {
        if (!group.gameObject.activeSelf) return;
        float t = Mathf.Clamp01((clock - started) / duration);
        group.alpha = t;
        float spring = 1 - Mathf.Pow(1 - t, 3) + 0.12f * Mathf.Sin(t * Mathf.PI);
        group.transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1, spring);
    }
}
