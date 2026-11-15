using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class CalibrationManager : MonoBehaviour
{
    private enum CalibrationState
    {
        PoseCalibration,
        PoseSelection
    }
    
    private CalibrationState state = CalibrationState.PoseCalibration;
    
    [SerializeField] private InputActionAsset inputActions;
    private InputAction confirmAction;
    
    [SerializeField] private TextMeshProUGUI actionText;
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

    private void Awake()
    {
        InputActionMap map = inputActions.FindActionMap("Calibration", true);
        confirmAction = map.FindAction("Confirm");
    }

    private void OnEnable()
    {
        confirmAction.performed += OnConfirm;
        inputActions.Enable();
    }

    private void Start()
    {
        UpdateText();
    }
    
    private void OnConfirm(InputAction.CallbackContext _)
    {
        poseCalibrationIndex++;
        if (poseCalibrationIndex >= actionNames.Length)
        {
            poseCalibrationIndex = 0;
            state = CalibrationState.PoseSelection;
        }
        UpdateText();
    }

    private void UpdateText()
    {
        switch (state)
        {
            case CalibrationState.PoseCalibration:
                actionText.text = "Pose Name: " + actionNames[poseCalibrationIndex];
                descriptionText.text = actionDescriptions[poseCalibrationIndex];
                
                actionText.enabled = true;
                descriptionText.enabled = true;
                
                break;
            case CalibrationState.PoseSelection:
                // actionText.enabled = false;
                // descriptionText.enabled = false;
                
                break;
        }
    }
}
