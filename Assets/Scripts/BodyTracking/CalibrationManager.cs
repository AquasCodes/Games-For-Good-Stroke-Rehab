using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class CalibrationManager : MonoBehaviour
{
    private enum CalibrationState
    {
        PoseCalibration,
        PoseSelection
    }
    
    private CalibrationState state = CalibrationState.PoseCalibration;
    
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private bool useExerciseListWording;
    [SerializeField] private bool useHubFade;
    [Tooltip("ON: Left/Right Arrow go to the previous/next step and the side is chosen with on-screen buttons (CaptureSide). " +
             "OFF: Left/Right Arrow record the pose for that side and B goes back.")]
    [SerializeField] private bool arrowKeysChangeStep;
    private InputActionMap inputMap;
    private InputAction confirmAction;
    private InputAction confirmLeftAction;
    private InputAction confirmRightAction;
    private InputAction uiUpAction;
    private InputAction uiDownAction;
    private InputAction backAction;
    
    [SerializeField] private TextMeshProUGUI actionText;
    [SerializeField] private TextMeshProUGUI confirmText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    
    private int poseCalibrationIndex = 0;

    private static readonly string[] OriginalMovementNames =
    {
        "Elbow Extension", "Side Arm Raise", "Back Knee Bend", "Leg Sweep", "Leg Sweep Seated"
    };

    private static readonly string[] OriginalPoseInstructions =
    {
        "Bend your forearm towards your chest while keeping your elbow pointed down.",
        "Extend your arm forward in front of you in a reaching motion as far as you can.",
        "Stand with both legs planted down, and both arms at your side facing down.",
        "Keep your arm in a straight line, and raise it upwards to point to your side.",
        "Stand with your legs pointing straight down next to each other.",
        "Bend your knee backward as far as you can so that your foot is behind you. Keep your thigh pointing straight down.",
        "Stand with your legs pointing straight down next to each other.",
        "Keep your leg straight, and raise it to point out in front of you.",
        "Keep your leg straight, and rotate your leg to point to the side.",
        "Sit in the chair, and plant both legs on the ground in front of you.",
        "Bend your knee forwards so that your foot is pointing in front of you in the air.",
        "With your leg still in the air, rotate it to the side."
    };
    
    // Movement order follows Assets/Knowledge/RehabMovements.md.
    // Movement wording follows MovementsList_1205_Final. Each cue ends at the pose captured by the keyboard.
    private static readonly (string Name, string[] Poses)[] Movements =
    {
        ("Elbow extension/ arm reach", new[]
        {
            "Start with your elbow bent, forearm against your chest, and palm facing your body. Keep your torso stable.",
            "Extend your hand out in a grasping motion, reaching within the prescribed comfortable range. Keep your torso stable and avoid leaning forward or shrugging."
        }),
        ("Side Arm Raise with Elbow Extended", new[]
        {
            "Start with your arm at your side and your elbow extended. Keep your torso upright without leaning or shrugging.",
            "Move your arm outward to the side while keeping your elbow extended. Avoid shrugging or leaning. Stay within the clinician-selected range, no higher than shoulder level."
        }),
        ("Single Leg Stance with Soft Knee", new[]
        {
            "Use the rails for support. Keep your standing heel down, toes pointing forward, and hips level. Keep a slight bend in the standing knee.",
            "With rail support, lift one foot by bending your knee to bring your heel behind you. Keep your hip and trunk straight and your standing knee slightly bent."
        }),
        ("Front-to-Side Leg Sweep", new[]
        {
            "With assistance or support, stand with your feet down, toes pointing forward, trunk upright, and pelvis level.",
            "With assistance or support, lift your leg slightly forward with your knee straight and your toes pointing up and forward. Keep your foot low.",
            "Sweep your leg out to your side. Keep your toes pointing forward, your knee straight, your trunk upright, and your pelvis level."
        }),
        ("Seated Knee extension with Hip Abduction", new[]
        {
            "Sit with both feet on the ground and keep your pelvis stable.",
            "While seated, lift your foot off the ground and slowly straighten your knee in front of you within the prescribed comfortable range.",
            "Move your leg outward within the prescribed comfortable range. Keep your pelvis stable and prevent your thigh from drifting inward."
        })
    };

    // Shown on its own screen before each movement, in the same order. Recording there saves the movement's starting pose.
    // Elbow extension starts bent: the games count a repetition when the arm goes from bent to straight.
    private static readonly string[] RestPrompts =
    {
        "Let's get ready. Stand comfortably, with your elbow bent and your hand resting near your chest.",
        "Lower your arm and relax. Return to your normal standing position.",
        "Lower your arm and relax. Stand comfortably, with both feet on the floor.",
        "Lower your leg and relax. Return to your normal standing position, with both feet on the floor.",
        "Lower your leg and relax. When you feel steady, sit down with both feet flat on the floor."
    };

    // These orders are consumed by the minigame input readers.
    private static readonly int[] upperBodyMovements = { 0, 1 };
    private static readonly int[] lowerBodyMovements = { 2, 3, 4 };

    public static int PoseCount { get; } = Movements.Sum(movement => movement.Poses.Length);
    public static string GetMovementName(int movement) => Movements[movement].Name;
    private string GetDisplayMovementName(int movement) =>
        useExerciseListWording ? GetMovementName(movement) : OriginalMovementNames[movement];

    public static (int Movement, int Pose, int PoseCount) GetPoseProgress(int poseIndex)
    {
        for (int movement = 0; movement < Movements.Length; movement++)
        {
            int count = Movements[movement].Poses.Length;
            if (poseIndex < count) return (movement, poseIndex, count);
            poseIndex -= count;
        }

        throw new System.ArgumentOutOfRangeException(nameof(poseIndex));
    }

    private int selectedExcersiseIndex = 0;

    private const int FinalSelectionStep = 4;
    private readonly bool[] capturedPoses = new bool[PoseCount];

    /// <summary>True on the rest screen before a movement. The pose index is already that movement's first pose.</summary>
    public bool IsResting { get; private set; }

    /// <summary>
    /// With rest screens, the starting pose is recorded while resting and every furthest reach on its own step.
    /// The first step is only there to read. Without rest screens, every step records.
    /// </summary>
    public bool CanRecordPose => state == CalibrationState.PoseCalibration &&
                                 (!arrowKeysChangeStep || IsResting || GetPoseProgress(poseCalibrationIndex).Pose > 0);

    public bool CanGoToPreviousStep => state == CalibrationState.PoseSelection || poseCalibrationIndex > 0 ||
                                       (arrowKeysChangeStep && !IsResting);
    public bool CanGoToNextStep => state == CalibrationState.PoseCalibration || poseCalibrationIndex < FinalSelectionStep;

    /// <summary>True when this pose (0-11) was recorded, not just stepped past.</summary>
    public bool IsPoseCaptured(int poseIndex) => capturedPoses[poseIndex];

    /// <summary>True when every pose of this movement was recorded, not just stepped past.</summary>
    public bool IsMovementCaptured(int movement)
    {
        int first = 0;
        for (int i = 0; i < movement; i++) first += Movements[i].Poses.Length;
        return capturedPoses.Skip(first).Take(Movements[movement].Poses.Length).All(captured => captured);
    }

    /// <summary>True when the movements chosen for the minigames were all recorded, so body tracking can drive them.</summary>
    public bool ChosenMovementsCaptured =>
        IsMovementCaptured(upperBodyMovements[FishingMovementUpperBody]) &&
        IsMovementCaptured(lowerBodyMovements[FishingMovementLowerBody]) &&
        IsMovementCaptured(upperBodyMovements[RockClimbingMovementUpperBody]) &&
        IsMovementCaptured(lowerBodyMovements[RockClimbingMovementLowerBody]);

    /// <summary>
    /// Raised every time the calibration screen changes (including once at start).
    /// (true, poseIndex) while recording poses (0-11); (false, selectionIndex) while choosing movements (0-4).
    /// Used by the AI companion to start the instructions for each movement. Read-only: nothing here changes behaviour.
    /// </summary>
    public static event System.Action<bool, int> StepChanged;
    public event System.Action<bool, int> ProgressChanged;

    private void Awake()
    {
        IsResting = arrowKeysChangeStep;
        inputMap = inputActions.FindActionMap("Calibration", true);
        confirmAction = inputMap.FindAction("Confirm", true);
        confirmLeftAction = inputMap.FindAction("ConfirmLeft", true);
        confirmRightAction = inputMap.FindAction("ConfirmRight", true);
        uiUpAction = inputMap.FindAction("UIUp", true);
        uiDownAction = inputMap.FindAction("UIDown", true);
        backAction = inputMap.FindAction("Back", true);
    }

    private void OnEnable()
    {
        confirmAction.performed += OnConfirm;
        confirmLeftAction.performed += OnLeftConfirm;
        confirmRightAction.performed += OnRightConfirm;
        uiUpAction.performed += OnUIUp;
        uiDownAction.performed += OnUIDown;
        backAction.performed += OnBack;
        inputMap.Enable();
    }

    private void OnDisable()
    {
        confirmAction.performed -= OnConfirm;
        confirmLeftAction.performed -= OnLeftConfirm;
        confirmRightAction.performed -= OnRightConfirm;
        uiUpAction.performed -= OnUIUp;
        uiDownAction.performed -= OnUIDown;
        backAction.performed -= OnBack;
        inputMap.Disable();
    }

    private void Start()
    {
        UpdateText();
    }
    
    private GameObject rightTopLeg;
    private GameObject rightKnee;
    private GameObject rightFoot;

    private GameObject rightShoulder;
    private GameObject rightElbow;
    private GameObject rightWrist;
    
    private GameObject leftTopLeg;
    private GameObject leftKnee;
    private GameObject leftFoot;
    
    private GameObject leftShoulder;
    private GameObject leftElbow;
    private GameObject leftWrist;

    // 0
    public static bool Step0IsRight;
    
    public static Vector3 Step0RightLegStandingStraightDir;
    public static Vector3 Step0LeftLegStandingStraightDir;
    
    // 1
    public static bool Step1IsRight;
    
    public static Vector3 Step1RightThighStraightDir;
    public static Vector3 Step1RightLowerLegBentDir;
    public static float Step1RightLegBendAmount; 
    
    public static Vector3 Step1LeftThighStraightDir;
    public static Vector3 Step1LeftLowerLegBentDir;
    public static float Step1LeftLegBendAmount; 
    
    // 2
    public static bool Step2IsRight;
    
    public static Vector3 Step2RightLegStandingStraightDir;
    public static Vector3 Step2LeftLegStandingStraightDir;
    
    // 3
    public static bool Step3IsRight;
    
    public static Vector3 Step3RightLegForwardExtDir;
    public static Vector3 Step3LeftLegForwardExtDir;
    
    // 4
    public static bool Step4IsRight;
    
    public static Vector3 Step4RightLegSideExtDir;
    public static Vector3 Step4LeftLegSideExtDir;
    
    // 5
    public static bool Step5IsRight;
    
    public static Vector3 Step5RightTopArmDir;
    public static Vector3 Step5RightForeArmDir;
    public static float Step5RightArmBendAmount;
    
    public static Vector3 Step5LeftTopArmDir;
    public static Vector3 Step5LeftForeArmDir;
    public static float Step5LeftArmBendAmount;
    
    // 6
    public static bool Step6IsRight;
    
    public static Vector3 Step6RightTopArmDir;
    public static Vector3 Step6RightForeArmDir;
    public static float Step6RightArmBendAmount;
    
    public static Vector3 Step6LeftTopArmDir;
    public static Vector3 Step6LeftForeArmDir;
    public static float Step6LeftArmBendAmount;
    
    // 7
    public static bool Step7IsRight;
    
    public static Vector3 Step7RightThighSitDir;
    public static Vector3 Step7RightLowerLegSitDir;
    
    public static Vector3 Step7LeftThighSitDir;
    public static Vector3 Step7LeftLowerLegSitDir;
    
    // 8
    public static bool Step8IsRight;
    
    public static Vector3 Step8RightLegForwardExtDir;
    public static Vector3 Step8LeftLegForwardExtDir;
    
    // 9
    public static bool Step9IsRight;
    
    public static Vector3 Step9RightLegSideExtDir;
    public static Vector3 Step9LeftLegSideExtDir;
    
    // 10
    public static bool Step10IsRight;
    
    public static Vector3 Step10RightArmDownDir;
    public static Vector3 Step10LeftArmDownDir;
    
    // 11
    public static bool Step11IsRight;
    
    public static Vector3 Step11RightArmSideDir;
    public static Vector3 Step11LeftArmSideDir;

    // Fishing movements selection
    public static int FishingMovementUpperBody;
    public static int FishingMovementLowerBody;
    
    // Rock climbing movements selection
    public static int RockClimbingMovementUpperBody;
    public static int RockClimbingMovementLowerBody;
    
    private void OnLeftConfirm(InputAction.CallbackContext _)
    {
        if (arrowKeysChangeStep) PreviousStep();
        else CaptureSide(patientRight: true); // flipped because the camera's left is the player's right
    }
    
    private void OnRightConfirm(InputAction.CallbackContext _)
    {
        if (arrowKeysChangeStep) NextStep();
        else CaptureSide(patientRight: false); // flipped because the camera's right is the player's left
    }

    /// <summary>
    /// Records the current pose for the patient's own right or left side and moves on.
    /// Returns false when this screen does not record, or when there is no tracked body.
    /// </summary>
    public bool CaptureSide(bool patientRight)
    {
        return ActionConfirm(isRight: patientRight);
    }

    private bool ActionConfirm(bool isRight)
    {
        if (CanRecordPose)
        {
            if (!TryGetLimbs())
            {
                Debug.Log("Couldn't register movement: waiting for tracked limb data.");
                return false;
            }

            // Record pose data (W CODE)
            // The minigames read these fields by name, so the StepN names stay fixed and do not follow the pose order.
            switch (poseCalibrationIndex)
            {
                case 0:
                    Step5IsRight = isRight;
                    
                    Step5RightTopArmDir = (rightElbow.transform.position - rightShoulder.transform.position).normalized;
                    Step5RightForeArmDir = (rightWrist.transform.position - rightElbow.transform.position).normalized;
                    Step5RightArmBendAmount = Vector3.Dot(Step5RightTopArmDir, Step5RightForeArmDir);
                    
                    Step5LeftTopArmDir = (leftElbow.transform.position - leftShoulder.transform.position).normalized;
                    Step5LeftForeArmDir = (leftWrist.transform.position - leftElbow.transform.position).normalized;
                    Step5LeftArmBendAmount = Vector3.Dot(Step5LeftTopArmDir, Step5LeftForeArmDir);
                    break;
                case 1:
                    Step6IsRight = isRight;
                    
                    Step6RightTopArmDir = (rightElbow.transform.position - rightShoulder.transform.position).normalized;
                    Step6RightForeArmDir = (rightWrist.transform.position - rightElbow.transform.position).normalized;
                    Step6RightArmBendAmount = Vector3.Dot(Step6RightTopArmDir, Step6RightForeArmDir);
                    
                    Step6LeftTopArmDir = (leftElbow.transform.position - leftShoulder.transform.position).normalized;
                    Step6LeftForeArmDir = (leftWrist.transform.position - leftElbow.transform.position).normalized;
                    Step6LeftArmBendAmount = Vector3.Dot(Step6LeftTopArmDir, Step6LeftForeArmDir);
                    break;
                case 2:
                    Step10IsRight = isRight;
                    
                    Step10RightArmDownDir = (rightWrist.transform.position - rightShoulder.transform.position).normalized;
                    Step10LeftArmDownDir = (leftWrist.transform.position - leftShoulder.transform.position).normalized;
                    break;
                case 3:
                    Step11IsRight = isRight;
                    
                    Step11RightArmSideDir = (rightWrist.transform.position - rightShoulder.transform.position).normalized;
                    Step11LeftArmSideDir = (leftWrist.transform.position - leftShoulder.transform.position).normalized;
                    break;
                case 4:
                    Step0IsRight = isRight;
                    
                    Step0RightLegStandingStraightDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step0LeftLegStandingStraightDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 5:
                    Step1IsRight = isRight;
                    
                    Step1RightThighStraightDir = (rightKnee.transform.position - rightTopLeg.transform.position).normalized;
                    Step1RightLowerLegBentDir = (rightFoot.transform.position - rightKnee.transform.position).normalized;
                    Step1RightLegBendAmount = Vector3.Dot(Step1RightThighStraightDir, Step1RightLowerLegBentDir);
                    
                    Step1LeftThighStraightDir = (leftKnee.transform.position - leftTopLeg.transform.position).normalized;
                    Step1LeftLowerLegBentDir = (leftFoot.transform.position - leftKnee.transform.position).normalized;
                    Step1LeftLegBendAmount = Vector3.Dot(Step1LeftThighStraightDir, Step1LeftLowerLegBentDir);
                    break;
                case 6:
                    Step2IsRight = isRight;
                    
                    Step2RightLegStandingStraightDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step2LeftLegStandingStraightDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 7:
                    Step3IsRight = isRight;
                    
                    Step3RightLegForwardExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step3LeftLegForwardExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 8:
                    Step4IsRight = isRight;
                    
                    Step4RightLegSideExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step4LeftLegSideExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 9:
                    Step7IsRight = isRight;
                    
                    Step7RightThighSitDir = (rightKnee.transform.position - rightTopLeg.transform.position).normalized;
                    Step7RightLowerLegSitDir = (rightFoot.transform.position - rightKnee.transform.position).normalized;
                    
                    Step7LeftThighSitDir = (leftKnee.transform.position - leftTopLeg.transform.position).normalized;
                    Step7LeftLowerLegSitDir = (leftFoot.transform.position - leftKnee.transform.position).normalized;
                    break;
                case 10:
                    Step8IsRight = isRight;
                    
                    Step8RightLegForwardExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step8LeftLegForwardExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 11:
                    Step9IsRight = isRight;
                    
                    Step9RightLegSideExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step9LeftLegSideExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                default:
                    Debug.Log("Something went wrong...");
                    break;
            }
            
            capturedPoses[poseCalibrationIndex] = true;
            NextStep();
            return true;
        }

        return false;
    }

    private void AdvancePose()
    {
        poseCalibrationIndex++;
        if (poseCalibrationIndex >= PoseCount)
        {
            poseCalibrationIndex = 0;
            state = CalibrationState.PoseSelection;
        }
        else
        {
            IsResting = arrowKeysChangeStep && GetPoseProgress(poseCalibrationIndex).Pose == 0;
        }

        UpdateText();
    }

    /// <summary>Moves on without recording. While choosing movements, this keeps the highlighted one.</summary>
    public void NextStep()
    {
        if (!CanGoToNextStep) return;
        if (IsResting)
        {
            IsResting = false;
            UpdateText();
        }
        else if (state == CalibrationState.PoseCalibration) AdvancePose();
        else ChooseMovement();
    }

    private bool TryGetLimbs()
    {
        var body = UserBodyInterface.GetBodyObject();
        if (!body || !body.activeInHierarchy) return false;

        rightTopLeg = UserBodyInterface.GetLimb("RightUpLeg");
        rightKnee = UserBodyInterface.GetLimb("RightLeg");
        rightFoot = UserBodyInterface.GetLimb("RightFoot");
        rightShoulder = UserBodyInterface.GetLimb("RightArm");
        rightElbow = UserBodyInterface.GetLimb("RightForeArm");
        rightWrist = UserBodyInterface.GetLimb("RightHand");

        leftTopLeg = UserBodyInterface.GetLimb("LeftUpLeg");
        leftKnee = UserBodyInterface.GetLimb("LeftLeg");
        leftFoot = UserBodyInterface.GetLimb("LeftFoot");
        leftShoulder = UserBodyInterface.GetLimb("LeftArm");
        leftElbow = UserBodyInterface.GetLimb("LeftForeArm");
        leftWrist = UserBodyInterface.GetLimb("LeftHand");

        return rightTopLeg && rightKnee && rightFoot && rightShoulder && rightElbow && rightWrist &&
               leftTopLeg && leftKnee && leftFoot && leftShoulder && leftElbow && leftWrist;
    }
    
    private void OnConfirm(InputAction.CallbackContext _)
    {
        if (state == CalibrationState.PoseSelection)
        {
            if (poseCalibrationIndex == FinalSelectionStep)
            {
                if (!useHubFade)
                {
                    poseCalibrationIndex = 999;
                    SceneManager.LoadScene("HubScene");
                }
                else if (!FastTravelManager.IsTransitioning && FastTravelManager.TravelToScene("HubScene"))
                {
                    inputMap.Disable();
                }
                return;
            }

            ChooseMovement();
        }
    }

    private void ChooseMovement()
    {
        switch (poseCalibrationIndex)
        {
            case 0:
                FishingMovementUpperBody = selectedExcersiseIndex;
                break;
            case 1:
                FishingMovementLowerBody = selectedExcersiseIndex;
                break;
            case 2:
                RockClimbingMovementUpperBody = selectedExcersiseIndex;
                break;
            case 3:
                RockClimbingMovementLowerBody = selectedExcersiseIndex;
                break;
        }
        
        poseCalibrationIndex++;
        selectedExcersiseIndex = 0;
        UpdateText();
    }

    private void OnUIUp(InputAction.CallbackContext _)
    {
        if (state == CalibrationState.PoseSelection)
        {
            selectedExcersiseIndex--;
            if (selectedExcersiseIndex < 0) selectedExcersiseIndex = 0;
            UpdateText();
        }
    }
    
    private void OnUIDown(InputAction.CallbackContext _)
    {
        if (state == CalibrationState.PoseSelection)
        {
            selectedExcersiseIndex++;
            int currentListLength = poseCalibrationIndex switch
            {
                0 or 2 => upperBodyMovements.Length,
                1 or 3 => lowerBodyMovements.Length,
                _ => 0
            };
            if (selectedExcersiseIndex > currentListLength - 1) selectedExcersiseIndex = currentListLength - 1;
            UpdateText();
        }
    }

    private void OnBack(InputAction.CallbackContext _)
    {
        if (!arrowKeysChangeStep) PreviousStep();
    }

    public void PreviousStep()
    {
        if (!CanGoToPreviousStep) return;
        if (arrowKeysChangeStep && !IsResting && state == CalibrationState.PoseCalibration &&
            GetPoseProgress(poseCalibrationIndex).Pose == 0)
        {
            IsResting = true;
            UpdateText();
            return;
        }

        IsResting = false;
        poseCalibrationIndex--;
        if (poseCalibrationIndex < 0)
        {
            if (state == CalibrationState.PoseSelection)
            {
                state = CalibrationState.PoseCalibration;
                poseCalibrationIndex = PoseCount - 1;
            }
            else
            {
                poseCalibrationIndex = 0;
            }
        }
        selectedExcersiseIndex = 0;
        
        UpdateText();
    }
    
    private void UpdateText()
    {
        switch (state)
        {
            case CalibrationState.PoseCalibration:
                var (movement, pose, count) = GetPoseProgress(poseCalibrationIndex);
                string poseName = $"{GetDisplayMovementName(movement)} ({pose + 1}/{count})";
                actionText.text = useExerciseListWording ? poseName : "Pose Name: " + poseName;
                descriptionText.text = IsResting ? RestPrompts[movement]
                    : useExerciseListWording ? Movements[movement].Poses[pose]
                    : OriginalPoseInstructions[poseCalibrationIndex];
                confirmText.text = arrowKeysChangeStep ? "" : "Press 'Left Arrow' or 'Right Arrow' to select a side";
                
                break;
            case CalibrationState.PoseSelection:
                if (poseCalibrationIndex != FinalSelectionStep) {
                    confirmText.text = "Press 'Down Arrow' or 'Up Arrow' to select an exercise, and 'Space' to confirm";

                    string excersiseType = poseCalibrationIndex switch
                    {
                        0 or 2 => "upper body",
                        1 or 3 => "lower body",
                        _ => "none"
                    };

                    string minigameName = poseCalibrationIndex switch
                    {
                        0 or 1 => "fishing",
                        2 or 3 => "rock climbing",
                        _ => "none"
                    };

                    // The walkthrough shows this above the choices, where it has to fit on one line.
                    actionText.text = arrowKeysChangeStep
                        ? $"{(excersiseType == "upper body" ? "Arm" : "Leg")} movement for {minigameName}"
                        : "Select " + excersiseType + " movement for " + minigameName;

                    int[] choices = excersiseType == "upper body" ? upperBodyMovements : lowerBodyMovements;
                    // One colour per game, dark enough to stay readable on the paper.
                    string gameColor = minigameName == "fishing" ? "#2A5F8A" : "#8A5F00";
                    descriptionText.text = string.Join("\n", choices.Select((choice, index) =>
                    {
                        string movementName = GetDisplayMovementName(choice);
                        if (index != selectedExcersiseIndex) return movementName;
                        return arrowKeysChangeStep ? $"<color={gameColor}>> {movementName}</color>" : "> " + movementName;
                    }));
                }
                else if (arrowKeysChangeStep && !ChosenMovementsCaptured)
                {
                    actionText.text = "Some chosen movements were not recorded.";
                    confirmText.text = "Press 'Space' to start with mouse and keyboard";
                    descriptionText.text = "";
                }
                else
                {
                    actionText.text = "All actions calibrated!";
                    confirmText.text = "Press 'Space' to start the game";
                    descriptionText.text = "";
                }

                break;
        }

        bool isPoseStep = state == CalibrationState.PoseCalibration;
        StepChanged?.Invoke(isPoseStep, poseCalibrationIndex);
        ProgressChanged?.Invoke(isPoseStep, poseCalibrationIndex);
    }
}
