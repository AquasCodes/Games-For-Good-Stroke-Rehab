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
    
    private string[] actionNames =
    {
        "Back Knee Bend (1/2)",     // Leg down
        "Back Knee Bend (2/2)",     // Leg back
        "Leg Sweep (1/3)",          // Leg down
        "Leg Sweep (2/3)",          // Leg forward
        "Leg Sweep (3/3)",          // Leg right
        "Elbow Extension (1/2)",    // Elbow back
        "Elbow Extension (2/2)",    // Elbow forward
        "Leg Sweep Seated (1/3)",   // Leg down
        "Leg Sweep Seated (2/3)",   // Leg forward
        "Leg Sweep Seated (3/3)",   // Leg right
        "Side Arm Raise (1/2)",     // Arm Low
        "Side Arm Raise (2/2)",     // Arm High
    };

    private string[] actionDescriptions =
    {
        "Stand with your legs pointing straight down next to each other.",
        "Bend your knee backward as far as you can so that your foot is behind you. Keep your thigh pointing straight down.",
        "Stand with your legs pointing straight down next to each other.",
        "Keep your leg straight, and raise it to point out in front of you.",
        "Keep your leg straight, and rotate your leg to point to the side.",
        "Bend your forearm towards your chest while keeping your elbow pointed down.",
        "Extend your arm forward in front of you in a reaching motion as far as you can.",
        "Sit in the chair, and plant both legs on the ground in front of you.",
        "Bend your knee forwards so that your foot is pointing in front of you in the air.",
        "With your leg still in the air, rotate it to the side.",
        "Stand with both legs planted down, and both arms at your side facing down.",
        "Keep your arm in a straight line, and raise it upwards to point to your side."
    };

    private string[] upperBodyMovements =
    {
        "Elbow Extension",
        "Side Arm Raise"
    };

    private string[] lowerBodyMovements =
    {
        "Back Knee Bend",
        "Leg Sweep",
        "Leg Sweep Seated"
    };

    private int selectedExcersiseIndex = 0;

    /// <summary>
    /// Raised every time the calibration screen changes (including once at start).
    /// (true, poseIndex) while recording poses (0-11); (false, selectionIndex) while choosing movements (0-4).
    /// Used by the AI companion to start the instructions for each movement. Read-only: nothing here changes behaviour.
    /// </summary>
    public static event System.Action<bool, int> StepChanged;
    public event System.Action<bool, int> ProgressChanged;

    private void Awake()
    {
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
        ActionConfirm(!false); // flipped because the camera's left is the player's right
    }
    
    private void OnRightConfirm(InputAction.CallbackContext _)
    {
        ActionConfirm(!true); // flipped because the camera's right is the player's left
    }

    private void ActionConfirm(bool isRight)
    {
        if (state == CalibrationState.PoseCalibration)
        {
            if (!TryGetLimbs())
            {
                Debug.Log("Couldn't register movement: waiting for tracked limb data.");
                return;
            }

            // Record pose data (W CODE)
            switch (poseCalibrationIndex)
            {
                case 0:
                    Step0IsRight = isRight;
                    
                    Step0RightLegStandingStraightDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step0LeftLegStandingStraightDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 1:
                    Step1IsRight = isRight;
                    
                    Step1RightThighStraightDir = (rightKnee.transform.position - rightTopLeg.transform.position).normalized;
                    Step1RightLowerLegBentDir = (rightFoot.transform.position - rightKnee.transform.position).normalized;
                    Step1RightLegBendAmount = Vector3.Dot(Step1RightThighStraightDir, Step1RightLowerLegBentDir);
                    
                    Step1LeftThighStraightDir = (leftKnee.transform.position - leftTopLeg.transform.position).normalized;
                    Step1LeftLowerLegBentDir = (leftFoot.transform.position - leftKnee.transform.position).normalized;
                    Step1LeftLegBendAmount = Vector3.Dot(Step1LeftThighStraightDir, Step1LeftLowerLegBentDir);
                    break;
                case 2:
                    Step2IsRight = isRight;
                    
                    Step2RightLegStandingStraightDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step2LeftLegStandingStraightDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 3:
                    Step3IsRight = isRight;
                    
                    Step3RightLegForwardExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step3LeftLegForwardExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 4:
                    Step4IsRight = isRight;
                    
                    Step4RightLegSideExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step4LeftLegSideExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 5:
                    Step5IsRight = isRight;
                    
                    Step5RightTopArmDir = (rightElbow.transform.position - rightShoulder.transform.position).normalized;
                    Step5RightForeArmDir = (rightWrist.transform.position - rightElbow.transform.position).normalized;
                    Step5RightArmBendAmount = Vector3.Dot(Step5RightTopArmDir, Step5RightForeArmDir);
                    
                    Step5LeftTopArmDir = (leftElbow.transform.position - leftShoulder.transform.position).normalized;
                    Step5LeftForeArmDir = (leftWrist.transform.position - leftElbow.transform.position).normalized;
                    Step5LeftArmBendAmount = Vector3.Dot(Step5LeftTopArmDir, Step5LeftForeArmDir);
                    break;
                case 6:
                    Step6IsRight = isRight;
                    
                    Step6RightTopArmDir = (rightElbow.transform.position - rightShoulder.transform.position).normalized;
                    Step6RightForeArmDir = (rightWrist.transform.position - rightElbow.transform.position).normalized;
                    Step6RightArmBendAmount = Vector3.Dot(Step6RightTopArmDir, Step6RightForeArmDir);
                    
                    Step6LeftTopArmDir = (leftElbow.transform.position - leftShoulder.transform.position).normalized;
                    Step6LeftForeArmDir = (leftWrist.transform.position - leftElbow.transform.position).normalized;
                    Step6LeftArmBendAmount = Vector3.Dot(Step6LeftTopArmDir, Step6LeftForeArmDir);
                    break;
                case 7:
                    Step7IsRight = isRight;
                    
                    Step7RightThighSitDir = (rightKnee.transform.position - rightTopLeg.transform.position).normalized;
                    Step7RightLowerLegSitDir = (rightFoot.transform.position - rightKnee.transform.position).normalized;
                    
                    Step7LeftThighSitDir = (leftKnee.transform.position - leftTopLeg.transform.position).normalized;
                    Step7LeftLowerLegSitDir = (leftFoot.transform.position - leftKnee.transform.position).normalized;
                    break;
                case 8:
                    Step8IsRight = isRight;
                    
                    Step8RightLegForwardExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step8LeftLegForwardExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 9:
                    Step9IsRight = isRight;
                    
                    Step9RightLegSideExtDir = (rightFoot.transform.position - rightTopLeg.transform.position).normalized;
                    Step9LeftLegSideExtDir = (leftFoot.transform.position - leftTopLeg.transform.position).normalized;
                    break;
                case 10:
                    Step10IsRight = isRight;
                    
                    Step10RightArmDownDir = (rightWrist.transform.position - rightShoulder.transform.position).normalized;
                    Step10LeftArmDownDir = (leftWrist.transform.position - leftShoulder.transform.position).normalized;
                    break;
                case 11:
                    Step11IsRight = isRight;
                    
                    Step11RightArmSideDir = (rightWrist.transform.position - rightShoulder.transform.position).normalized;
                    Step11LeftArmSideDir = (leftWrist.transform.position - leftShoulder.transform.position).normalized;
                    break;
                default:
                    Debug.Log("Something went wrong...");
                    break;
            }
            
            poseCalibrationIndex++;
            if (poseCalibrationIndex >= actionNames.Length)
            {
                poseCalibrationIndex = 0;
                state = CalibrationState.PoseSelection;
            }

            UpdateText();
        }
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
            if (poseCalibrationIndex == 5)
            {
                poseCalibrationIndex = 999;
                SceneManager.LoadScene("HubScene");
            }
            else
            {
                UpdateText();
            }
        }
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
        poseCalibrationIndex--;
        if (poseCalibrationIndex < 0)
        {
            if (state == CalibrationState.PoseSelection)
            {
                state = CalibrationState.PoseCalibration;
                poseCalibrationIndex = 11;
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
                actionText.text = "Pose Name: " + actionNames[poseCalibrationIndex];
                descriptionText.text = actionDescriptions[poseCalibrationIndex];
                confirmText.text = "Press 'Left Arrow' or 'Right Arrow' to select a side";
                
                break;
            case CalibrationState.PoseSelection:
                if (poseCalibrationIndex != 4) {
                    confirmText.text = "Press 'Down Arrow' or 'Up Arrow' to select an excersise, and 'Space' to confirm";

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

                    actionText.text = "Select " + excersiseType + " movement for " + minigameName;

                    string descTxt = "";
                    string[] movementsList = { };
                    if (excersiseType == "upper body")
                    {
                        movementsList = upperBodyMovements;
                    }
                    else if (excersiseType == "lower body")
                    {
                        movementsList = lowerBodyMovements;
                    }

                    for (int i = 0; i < movementsList.Length; i++)
                    {
                        if (i == selectedExcersiseIndex) descTxt += "> ";
                        descTxt += movementsList[i];
                        if (i != movementsList.Length - 1) descTxt += "\n";
                    }

                    descriptionText.text = descTxt;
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
