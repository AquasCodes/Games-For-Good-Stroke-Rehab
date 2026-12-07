using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the FishingControls action map and forwards button presses to FishingMinigame.
/// Replace bindings with motion-control gestures here (or via rebinding) later.
/// </summary>
public class FishingInputReader : MonoBehaviour
{
    // The FishingControls input asset containing the "Fishing" action map
    [Header("Asset")]
    [SerializeField] private InputActionAsset inputActions;

    // FishingTrigger that receives the Start action; others resolve a FishingMinigame
    // via the trigger or by scene search
    [Header("Target")]
    [Tooltip("Optional: FishingTrigger that receives the Start action. " +
             "Other actions resolve a FishingMinigame via the trigger or by scene search.")]
    [SerializeField] private FishingTrigger trigger;

    // Prints each action to the console when enabled (debugging)
    [Header("Debug")]
    [SerializeField] private bool logActions;

    // The "Fishing" map's four actions, found in Awake
    private InputAction startAction, castAction, reelAction, confirmAction;
    // Input routing target; resolved once via ResolveMinigame and reused
    private FishingMinigame cachedMinigame;

    /// <summary>Finds the "Fishing" action map and the Start/Cast/Reel/Confirm actions once.</summary>
    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogWarning($"{name}: no InputActionAsset assigned on FishingInputReader.");
            enabled = false;
            return;
        }

        InputActionMap map = inputActions.FindActionMap("Fishing", true);
        startAction = map.FindAction("Start", true);
        castAction = map.FindAction("Cast", true);
        reelAction = map.FindAction("Reel", true);
        confirmAction = map.FindAction("Confirm", true);
    }

    /// <summary>Enables the Fishing map and hooks the action callbacks for this reader's lifetime.</summary>
    private void OnEnable()
    {
        if (startAction == null) return;

        startAction.performed += OnStart;
        castAction.performed += OnCast;
        castAction.canceled += OnCastRelease;
        reelAction.performed += OnReel;
        reelAction.canceled += OnReelRelease;
        confirmAction.performed += OnConfirm;

        inputActions.Enable();
    }

    /// <summary>Unhooks callbacks and disables the Fishing map so nothing fires while inactive.</summary>
    private void OnDisable()
    {
        if (startAction == null) return;

        startAction.performed -= OnStart;
        castAction.performed -= OnCast;
        castAction.canceled -= OnCastRelease;
        reelAction.performed -= OnReel;
        reelAction.canceled -= OnReelRelease;
        confirmAction.performed -= OnConfirm;

        inputActions.Disable();
    }

    /// <summary>
    /// "Start" action ([E]): starts the minigame only if a trigger was resolved
    /// and the player is inside it.
    /// </summary>
    private void OnStart(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Start");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame == null || minigame.IsPlaying) return;

        FishingTrigger t = trigger;
        if (t == null) t = FindAnyObjectByType<FishingTrigger>();

        if (t != null && t.PlayerInside)
        {
            minigame.StartMinigame();
        }
    }

    /// <summary>"Cast" action held: starts charging the cast while in WaitForCast state.</summary>
    private void OnCast(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Cast down");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnCastInput();
    }

    /// <summary>"Cast" action released: casts the charged line via the minigame (only if charging was underway).</summary>
    private void OnCastRelease(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Cast release");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null) minigame.OnCastRelease();
    }

    /// <summary>"Reel" action (button down): counts a reel attempt / cancelled-early reel via the minigame.</summary>
    private void OnReel(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Reel");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnReelInput();
    }

    /// <summary>"Reel" action released: lets the minigame accept the next press.</summary>
    private void OnReelRelease(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Reel release");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null) minigame.OnReelRelease();
    }

    /// <summary>"Confirm" action: confirms/dismisses the result screen via the minigame.</summary>
    private void OnConfirm(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[FishingInput] Confirm");

        FishingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnConfirmInput();
    }

    /// <summary>
    /// Returns the minigame to route inputs to: first via FishingTrigger.Minigame
    /// (cached after the first successful lookup), then a scene-wide search.
    /// </summary>
    private FishingMinigame ResolveMinigame()
    {
        if (cachedMinigame != null) return cachedMinigame;
        if (trigger != null) cachedMinigame = trigger.Minigame;
        if (cachedMinigame == null) cachedMinigame = FindAnyObjectByType<FishingMinigame>();
        return cachedMinigame;
    }

    private bool hasFoundLimbs = false;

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

    private bool isElbowExtended = false;
    private bool isArmDown = true;

    private bool legBent = false;
    private int legSweepStep = 0;
    private int seatedLegSweepStep = 0;
    
    // Captury implementation
    private void Update()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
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
            }


            if (CalibrationManager.FishingMovementUpperBody == 0)
            {
                // Elbow extension
                GameObject shoulder = CalibrationManager.Step5IsRight ? rightShoulder : leftShoulder;
                GameObject elbow = CalibrationManager.Step5IsRight ? rightElbow : leftElbow;
                GameObject wrist = CalibrationManager.Step5IsRight ? rightWrist : leftWrist;
                        
                Vector3 TopArmDir = (elbow.transform.position - shoulder.transform.position).normalized;
                Vector3 ForeArmDir = (wrist.transform.position - elbow.transform.position).normalized;
                float ArmBendAmount = Vector3.Dot(TopArmDir, ForeArmDir);

                float bentAmount = CalibrationManager.Step5IsRight
                    ? CalibrationManager.Step5RightArmBendAmount
                    : CalibrationManager.Step5LeftArmBendAmount;
                    
                float unbentAmount = CalibrationManager.Step5IsRight
                    ? CalibrationManager.Step6RightArmBendAmount
                    : CalibrationManager.Step6LeftArmBendAmount;
                    
                if (!isElbowExtended)
                {
                    if (ArmBendAmount > unbentAmount * 0.95f)
                    {
                        isElbowExtended = true;
                        // Debug.Log("arm extend");
                        
                        OnStart(new InputAction.CallbackContext());
                        OnReel(new InputAction.CallbackContext());
                        OnReelRelease(new InputAction.CallbackContext());
                        OnConfirm(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (ArmBendAmount < bentAmount * 0.95f)
                    {
                        isElbowExtended = false;
                        // Debug.Log("arm unextend");
                    }
                }
            } else if (CalibrationManager.FishingMovementUpperBody == 1)
            {
                // Side arm raise
                GameObject shoulder = CalibrationManager.Step10IsRight ? rightShoulder : leftShoulder;
                GameObject elbow = CalibrationManager.Step10IsRight ? rightElbow : leftElbow;
                GameObject wrist = CalibrationManager.Step10IsRight ? rightWrist : leftWrist;
                
                Vector3 armDir = (wrist.transform.position - shoulder.transform.position).normalized;
                
                Vector3 tgtArmDownDir = CalibrationManager.Step10IsRight
                    ? CalibrationManager.Step10RightArmDownDir
                    : CalibrationManager.Step10LeftArmDownDir;
                
                Vector3 tgtArmSideDir = CalibrationManager.Step10IsRight
                    ? CalibrationManager.Step11RightArmSideDir
                    : CalibrationManager.Step11LeftArmSideDir;

                if (!isArmDown)
                {
                    if (Vector3.Dot(armDir, tgtArmDownDir) > 0.95f)
                    {
                        isArmDown = true;
                        // Debug.Log("arm down");
                        
                        OnStart(new InputAction.CallbackContext());
                        OnReel(new InputAction.CallbackContext());
                        OnReelRelease(new InputAction.CallbackContext());
                        OnConfirm(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (Vector3.Dot(armDir, tgtArmSideDir) > 0.95f)
                    {
                        isArmDown = false;
                        // Debug.Log("arm side");
                    }
                }
            }

            if (CalibrationManager.FishingMovementLowerBody == 0)
            {
                // Back knee bend
                GameObject topLeg = CalibrationManager.Step0IsRight ? rightTopLeg : leftTopLeg;
                GameObject knee = CalibrationManager.Step0IsRight ? rightKnee : leftKnee;
                GameObject foot = CalibrationManager.Step0IsRight ? rightFoot : leftFoot;
                
                Vector3 legDir = (foot.transform.position - topLeg.transform.position).normalized;
                
                Vector3 thighDir = (knee.transform.position - topLeg.transform.position).normalized;
                Vector3 lowerLegDir = (foot.transform.position - knee.transform.position).normalized;
                float legBendAmount = Vector3.Dot(thighDir, legDir);
                
                Vector3 legStandingStraightDir = CalibrationManager.Step0IsRight
                    ? CalibrationManager.Step0RightLegStandingStraightDir
                    : CalibrationManager.Step0LeftLegStandingStraightDir;
                
                Vector3 tgtThighDir = CalibrationManager.Step0IsRight
                    ? CalibrationManager.Step1RightThighStraightDir
                    : CalibrationManager.Step1LeftThighStraightDir;
                
                Vector3 tgtLowerLegDir = CalibrationManager.Step0IsRight
                    ? CalibrationManager.Step1RightLowerLegBentDir
                    : CalibrationManager.Step1LeftLowerLegBentDir;

                float tgtLegBendAmount = CalibrationManager.Step0IsRight
                    ? CalibrationManager.Step1RightLegBendAmount
                    : CalibrationManager.Step1LeftLegBendAmount;
                
                if (legBent)
                {
                    if (Vector3.Dot(legDir, legStandingStraightDir) > 0.95f)
                    {
                        legBent = false;
                        // Debug.Log("leg straight");
                        
                        OnCastRelease(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (legBendAmount > tgtLegBendAmount * 0.95f &&
                        Vector3.Dot(thighDir, tgtThighDir) > 0.95f &&
                        Vector3.Dot(lowerLegDir, tgtLowerLegDir) > 0.95f)
                    {
                        legBent = true;
                        // Debug.Log("leg bent");
                        
                        OnCast(new InputAction.CallbackContext());
                    }
                }
            }
            else if (CalibrationManager.FishingMovementLowerBody == 1)
            {
                // Leg Sweep
                GameObject topLeg = CalibrationManager.Step2IsRight ? rightTopLeg : leftTopLeg;
                GameObject knee = CalibrationManager.Step2IsRight ? rightKnee : leftKnee;
                GameObject foot = CalibrationManager.Step2IsRight ? rightFoot : leftFoot;
                
                Vector3 legDir = (foot.transform.position - topLeg.transform.position).normalized;

                Vector3 tgtLegDownDir = CalibrationManager.Step2IsRight
                    ? CalibrationManager.Step2RightLegStandingStraightDir
                    : CalibrationManager.Step2LeftLegStandingStraightDir;
                
                Vector3 tgtLegForwardDir = CalibrationManager.Step2IsRight
                    ? CalibrationManager.Step3RightLegForwardExtDir
                    : CalibrationManager.Step3LeftLegForwardExtDir;
                
                Vector3 tgtLegSideDir = CalibrationManager.Step2IsRight
                    ? CalibrationManager.Step4RightLegSideExtDir
                    : CalibrationManager.Step4LeftLegSideExtDir;

                switch (legSweepStep)
                {
                    case 0:
                        // Down
                        if (Vector3.Dot(legDir, tgtLegForwardDir) > 0.95f)
                        {
                            legSweepStep++;
                            // Debug.Log("leg sweep forward");
                        }
                        break;
                    case 1:
                        // Forward
                        if (Vector3.Dot(legDir, tgtLegSideDir) > 0.95f)
                        {
                            legSweepStep++;
                            // Debug.Log("leg sweep side");
                            
                            OnCast(new InputAction.CallbackContext());
                        }
                        break;
                    case 2:
                        // Side
                        if (Vector3.Dot(legDir, tgtLegDownDir) > 0.95f)
                        {
                            legSweepStep = 0;
                            // Debug.Log("leg sweep down");
                            
                            OnCastRelease(new InputAction.CallbackContext());
                        }
                        break;
                }
            }
            else if (CalibrationManager.FishingMovementLowerBody == 2)
            {
                // Leg Sweep Seated
                GameObject topLeg = CalibrationManager.Step7IsRight ? rightTopLeg : leftTopLeg;
                GameObject knee = CalibrationManager.Step7IsRight ? rightKnee : leftKnee;
                GameObject foot = CalibrationManager.Step7IsRight ? rightFoot : leftFoot;
                
                Vector3 legDir = (foot.transform.position - topLeg.transform.position).normalized;
                Vector3 thighDir = (knee.transform.position - topLeg.transform.position).normalized;
                Vector3 lowerLegDir = (foot.transform.position - knee.transform.position).normalized;
                
                Vector3 tgtThighSitDir = CalibrationManager.Step7IsRight
                    ? CalibrationManager.Step7RightThighSitDir
                    : CalibrationManager.Step7LeftThighSitDir;
                
                Vector3 tgtLowerLegSitDir = CalibrationManager.Step7IsRight
                    ? CalibrationManager.Step7RightLowerLegSitDir
                    : CalibrationManager.Step7LeftLowerLegSitDir;
                
                Vector3 tgtLegForwardDir = CalibrationManager.Step7IsRight
                    ? CalibrationManager.Step8RightLegForwardExtDir
                    : CalibrationManager.Step8LeftLegForwardExtDir;
                
                Vector3 tgtLegSideDir = CalibrationManager.Step7IsRight
                    ? CalibrationManager.Step9RightLegSideExtDir
                    : CalibrationManager.Step9LeftLegSideExtDir;
                
                switch (seatedLegSweepStep)
                {
                    case 0:
                        // Down
                        if (Vector3.Dot(legDir, tgtLegForwardDir) > 0.95f)
                        {
                            seatedLegSweepStep++;
                            // Debug.Log("seated leg sweep forward");
                        }
                        break;
                    case 1:
                        // Forward
                        if (Vector3.Dot(legDir, tgtLegSideDir) > 0.95f)
                        {
                            seatedLegSweepStep++;
                            // Debug.Log("seated leg sweep side");
                            
                            OnCast(new InputAction.CallbackContext());
                        }
                        break;
                    case 2:
                        // Side
                        if (Vector3.Dot(thighDir, tgtThighSitDir) > 0.95f &&
                            Vector3.Dot(lowerLegDir, tgtLowerLegSitDir) > 0.95f)
                        {
                            seatedLegSweepStep = 0;
                            // Debug.Log("seated leg sweep down");
                            
                            OnCastRelease(new InputAction.CallbackContext());
                        }
                        break;
                }
            }
        }
    }
}
