using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

[DefaultExecutionOrder(50)]
public sealed class CalibrationWalkthrough : MonoBehaviour
{
    [System.Serializable]
    sealed class Movement
    {
        public string posture;
        public VideoClip clip;
        public CanvasGroup rowOpacity;
        public Image row;
        public Image badge;
        public TMP_Text number;
        public TMP_Text label;
        public Image check;
    }

    [SerializeField] CalibrationManager calibration;
    [SerializeField] CalibrationSkeletonGraphic skeleton;
    [SerializeField] VideoPlayer demo;
    [SerializeField] RawImage demoImage;
    [SerializeField] TMP_Text demoMessage;
    [SerializeField] TMP_Text movementCount, movementName, posePrompt, posture, trackingLabel;
    [Tooltip("Short hint under the Left and Right buttons: what to do next, or why a pose was not recorded.")]
    [SerializeField] TMP_Text hint;
    [SerializeField] GameObject postureTag;
    [SerializeField] Image trackingDot;
    [SerializeField] Button skip;
    [SerializeField] Button back, previousStep, nextStep;
    [Tooltip("Shown while recording poses. Left and Right choose the player's own side; they do not record.")]
    [SerializeField] GameObject sideButtons;
    [SerializeField] Button leftSide, rightSide;
    [Tooltip("Records the current pose for the chosen side. Faded and off on steps that are only read, and until a side is chosen and a body is tracked.")]
    [SerializeField] Button record;
    [SerializeField] InputActionReference recordKey;
    [Header("Step indicator above the instructions")]
    [SerializeField] GameObject stepIndicator;
    [SerializeField] TMP_Text stepLabel;
    [Tooltip("One dot per step. Needs as many as the longest movement has.")]
    [SerializeField] Image[] stepDots;
    [SerializeField] Sprite ring, filledBadge;
    [SerializeField] Movement[] movements;

    static readonly Color Bark = new Color32(47, 31, 15, 255);
    static readonly Color Clay = new Color32(211, 103, 21, 255);
    static readonly Color Leaf = new Color32(124, 149, 46, 255);
    static readonly Color Sky = new Color32(89, 141, 185, 255);

    int activeMovement = -1;
    int step = -1;
    // Stays chosen for every following pose until the other side is picked.
    bool? patientRight;
    CanvasGroup recordOpacity;
    bool isPoseStep = true;
    bool wasTracking;
    bool leaving;
    bool stepDemoFrames;
    long lastDemoFrame;
    float lastDemoProgress;
    float nextDemoFrame;

    void Awake() => recordOpacity = record.gameObject.AddComponent<CanvasGroup>();

    void OnEnable()
    {
        calibration.ProgressChanged += ShowStep;
        demo.prepareCompleted += ShowDemo;
        demo.errorReceived += DemoFailed;
        skip.onClick.AddListener(SkipCalibration);
        back.onClick.AddListener(BackToCustomization);
        previousStep.onClick.AddListener(calibration.PreviousStep);
        nextStep.onClick.AddListener(calibration.NextStep);
        leftSide.onClick.AddListener(ChooseLeft);
        rightSide.onClick.AddListener(ChooseRight);
        record.onClick.AddListener(Record);
        recordKey.action.performed += OnRecordKey;
        for (int i = 0; i < movements.Length; i++)
            movements[i].label.text = CalibrationManager.GetMovementName(i);
        demoImage.enabled = false;
        RefreshTracking();
    }

    void OnDisable()
    {
        calibration.ProgressChanged -= ShowStep;
        demo.prepareCompleted -= ShowDemo;
        demo.errorReceived -= DemoFailed;
        skip.onClick.RemoveListener(SkipCalibration);
        back.onClick.RemoveListener(BackToCustomization);
        previousStep.onClick.RemoveListener(calibration.PreviousStep);
        nextStep.onClick.RemoveListener(calibration.NextStep);
        leftSide.onClick.RemoveListener(ChooseLeft);
        rightSide.onClick.RemoveListener(ChooseRight);
        record.onClick.RemoveListener(Record);
        recordKey.action.performed -= OnRecordKey;
        demo.Stop();
    }

    void LateUpdate()
    {
        if (leaving) return;
        if (wasTracking != skeleton.HasTracking)
            RefreshTracking();
        UpdateDemoPlayback();
    }

    void ShowStep(bool capture, int index)
    {
        isPoseStep = capture;
        step = index;
        int selected = -1;
        if (capture)
        {
            var (movement, pose, poseCount) = CalibrationManager.GetPoseProgress(index);
            selected = movement;
            ShowStepIndicator(index - pose, pose, poseCount);
        }
        stepIndicator.SetActive(capture && !calibration.IsResting);
        posePrompt.gameObject.SetActive(!capture);
        movementCount.text = capture ? $"Movement {selected + 1} of {movements.Length}" : "Calibration";
        movementName.text = capture ? CalibrationManager.GetMovementName(selected)
            : index == 4 ? "Ready to play" : "Choose movements";
        bool complete = !capture && index == 4;
        skip.gameObject.SetActive(!complete);
        if (complete && UserBodyInterface.GetInstance() is { } body)
            body.inputMode = calibration.ChosenMovementsCaptured
                ? UserBodyInterface.InputModes.Captury : UserBodyInterface.InputModes.MouseAndKeyboard;
        previousStep.gameObject.SetActive(calibration.CanGoToPreviousStep);
        nextStep.gameObject.SetActive(calibration.CanGoToNextStep);
        sideButtons.SetActive(capture);
        record.gameObject.SetActive(capture);
        postureTag.SetActive(capture);
        posture.gameObject.SetActive(capture);
        if (capture) posture.text = movements[selected].posture;

        for (int i = 0; i < movements.Length; i++)
            UpdateRow(movements[i], i != selected && calibration.IsMovementCaptured(i), i == selected);

        if (activeMovement != selected)
        {
            activeMovement = selected;
            PlayDemo(selected);
        }

        RefreshTracking();
    }

    void SkipCalibration()
    {
        if (!Leave("HubScene", "The hub is unavailable.")) return;
        if (UserBodyInterface.GetInstance() is { } body)
            body.inputMode = UserBodyInterface.InputModes.MouseAndKeyboard;
        ShowHint("Opening the hub…");
    }

    void BackToCustomization()
    {
        if (!Leave("CustomizationScene", "Customization is unavailable.")) return;
        CompanionCustomizationScreen.KeepChoices = true;
        ShowHint("Opening customization…");
    }

    bool Leave(string sceneName, string unavailable)
    {
        if (leaving || FastTravelManager.IsTransitioning) return false;
        if (!FastTravelManager.TravelToScene(sceneName))
        {
            ShowHint(unavailable, true);
            return false;
        }

        leaving = true;
        calibration.enabled = false;
        foreach (Button button in new[] { skip, back, previousStep, nextStep, leftSide, rightSide, record })
            button.interactable = false;
        return true;
    }

    void ChooseLeft() => ChooseSide(false);
    void ChooseRight() => ChooseSide(true);

    void ChooseSide(bool right)
    {
        patientRight = right;
        leftSide.GetComponent<CompanionScribble>().SetTone(!right);
        rightSide.GetComponent<CompanionScribble>().SetTone(right);
        RefreshHint();
    }

    void OnRecordKey(InputAction.CallbackContext _)
    {
        if (leaving || !isPoseStep) return;
        // When Record is off, Record() explains why under the side buttons.
        if (record.interactable) record.GetComponent<CompanionScribble>().PlayPress();
        Record();
    }

    void Record()
    {
        if (leaving || !isPoseStep) return;
        if (!calibration.CanRecordPose)
            ShowHint("Press the right arrow to continue", true);
        else if (patientRight is not { } right)
            ShowHint("Choose Left or Right first", true);
        else if (!calibration.CaptureSide(right))
            ShowHint("Can't record yet: no tracked body", true);
    }

    void RefreshHint()
    {
        bool canRecord = !leaving && isPoseStep && calibration.CanRecordPose && patientRight.HasValue && skeleton.HasTracking;
        record.interactable = canRecord;
        recordOpacity.alpha = canRecord ? 1 : .35f;
        ShowHint(!isPoseStep ? ""
            : !calibration.CanRecordPose ? "Press the right arrow when ready"
            : patientRight is not { } right ? "Choose the side to record"
            : !skeleton.HasTracking ? "Waiting for a tracked body"
            : $"Press Enter to record the {(right ? "right" : "left")} side");
    }

    void ShowHint(string message, bool problem = false)
    {
        hint.text = message;
        hint.color = problem ? Clay : Bark;
    }

    void ShowStepIndicator(int firstPose, int pose, int poseCount)
    {
        stepLabel.text = $"Step {pose + 1} of {poseCount}";
        for (int i = 0; i < stepDots.Length; i++)
        {
            stepDots[i].gameObject.SetActive(i < poseCount);
            if (i >= poseCount) continue;
            bool recorded = calibration.IsPoseCaptured(firstPose + i);
            stepDots[i].color = recorded ? Leaf : i == pose ? Clay : WithAlpha(Bark, .25f);
            stepDots[i].rectTransform.localScale = Vector3.one * (i == pose ? 1.3f : 1);
        }
    }

    void RefreshTracking()
    {
        wasTracking = skeleton.HasTracking;
        trackingLabel.text = wasTracking ? "Live" : "Waiting for Captury";
        trackingDot.color = wasTracking ? Sky : new Color32(130, 123, 113, 255);
        RefreshHint();
    }

    void PlayDemo(int index)
    {
        demo.Stop();
        demoImage.enabled = false;
        stepDemoFrames = false;
        demoMessage.gameObject.SetActive(true);
        if (index < 0)
        {
            bool all = true;
            for (int i = 0; i < movements.Length; i++) all &= calibration.IsMovementCaptured(i);
            demoMessage.text = all ? "All poses captured" : "Some poses were skipped";
            return;
        }

        demo.clip = movements[index].clip;
        demoMessage.text = demo.clip ? "Loading demo…" : "Follow your guide’s instructions";
        if (demo.clip) demo.Prepare();
    }

    void ShowDemo(VideoPlayer player)
    {
        if (activeMovement < 0 || player.clip != movements[activeMovement].clip || !player.isPrepared)
            return;

        demoImage.texture = player.texture;
        demoImage.enabled = true;
        demoMessage.gameObject.SetActive(false);
        lastDemoFrame = player.frame;
        lastDemoProgress = Time.unscaledTime;
        player.Play();
    }

    void UpdateDemoPlayback()
    {
        if (!demoImage.enabled || !demo.isPrepared || !demo.canStep || demo.frameRate <= 0) return;

        float now = Time.unscaledTime;
        if (!stepDemoFrames)
        {
            if (demo.frame != lastDemoFrame)
            {
                lastDemoFrame = demo.frame;
                lastDemoProgress = now;
            }

            // Some decoder sessions prepare and display a frame but never start their playback clock.
            if (now - lastDemoProgress < .5f) return;
            demo.Pause();
            stepDemoFrames = true;
            nextDemoFrame = now;
        }

        if (now < nextDemoFrame) return;
        nextDemoFrame = now + 1 / demo.frameRate;
        if (demo.frame < 0 || (ulong)demo.frame + 1 >= demo.frameCount)
            demo.frame = 0;
        else
            demo.StepForward();
    }

    void DemoFailed(VideoPlayer player, string message)
    {
        demoImage.enabled = false;
        demoMessage.gameObject.SetActive(true);
        demoMessage.text = "Demo unavailable.\nFollow your guide’s instructions.";
        Debug.LogWarning($"{player.name}: {message}", player);
    }

    void UpdateRow(Movement movement, bool captured, bool current)
    {
        movement.rowOpacity.alpha = current ? 1 : captured ? .85f : .5f;
        movement.row.color = new Color(1, 1, 1, current ? .55f : 0);
        movement.badge.sprite = captured ? filledBadge : ring;
        movement.badge.color = captured ? Leaf : current ? Clay : WithAlpha(Bark, .45f);
        movement.number.color = current ? Clay : Bark;
        movement.number.enabled = !captured;
        movement.check.enabled = captured;
    }

    static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}
