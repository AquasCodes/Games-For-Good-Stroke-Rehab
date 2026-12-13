using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Reads the ClimbingControls action map and forwards button presses to ClimbingMinigame.
/// Replace the number-key bindings with motion-control gestures here (or via
/// rebinding) later, same as FishingInputReader.
/// </summary>
public class ClimbingInputReader : MonoBehaviour
{
    // The ClimbingControls input asset containing the "Climbing" action map
    [Header("Asset")] [SerializeField] private InputActionAsset inputActions;

    // ClimbingTrigger that receives the Start action; ledge inputs resolve a
    // ClimbingMinigame via the trigger or by scene search
    [Header("Target")]
    [Tooltip("Optional: ClimbingTrigger that receives the Start action. " +
             "Ledge actions resolve a ClimbingMinigame via the trigger or by scene search.")]
    [SerializeField]
    private ClimbingTrigger trigger;

    // Prints each action to the console when enabled (debugging)
    [Header("Debug")] [SerializeField] private bool logActions;

    // The "Climbing" map's five actions, found in Awake
    private InputAction startAction;

    private InputAction[] laneActions;

    // Input routing target; resolved once via ResolveMinigame and reused
    private ClimbingMinigame cachedMinigame;

    /// <summary>Finds the "Climbing" action map and the Start/Ledge1-4 actions once.</summary>
    private void Awake()
    {
        if (inputActions == null)
        {
            Debug.LogWarning($"{name}: no InputActionAsset assigned on ClimbingInputReader.");
            enabled = false;
            return;
        }

        InputActionMap map = inputActions.FindActionMap("Climbing", true);
        startAction = map.FindAction("Start", true);
        laneActions = new[]
        {
            map.FindAction("Ledge1", true),
            map.FindAction("Ledge2", true),
            map.FindAction("Ledge3", true),
            map.FindAction("Ledge4", true)
        };
    }

    /// <summary>Enables the Climbing map and hooks the action callbacks for this reader's lifetime.
    /// Lane actions count only on a fresh press edge: "started" counts it, and the
    /// reader re-arms on "canceled" (release) so release events never register.</summary>
    private void OnEnable()
    {
        if (startAction == null) return;

        startAction.performed += OnStart;
        foreach (InputAction ledge in laneActions)
        {
            ledge.started += OnLedgeStarted;
            ledge.canceled += OnLedgeCanceled;
        }

        inputActions.Enable();
    }

    /// <summary>Unhooks callbacks and disables the Climbing map so nothing fires while inactive.</summary>
    private void OnDisable()
    {
        if (startAction == null) return;

        startAction.performed -= OnStart;
        foreach (InputAction ledge in laneActions)
        {
            ledge.started -= OnLedgeStarted;
            ledge.canceled -= OnLedgeCanceled;
        }

        inputActions.Disable();
    }

    /// <summary>
    /// "Start" action ([E]): starts the minigame only if a trigger was resolved
    /// and the player is inside it.
    /// </summary>
    private void OnStart(InputAction.CallbackContext _)
    {
        if (logActions) Debug.Log("[ClimbingInput] Start");

        ClimbingMinigame minigame = ResolveMinigame();
        if (minigame == null || minigame.IsPlaying) return;

        ClimbingTrigger t = trigger;
        if (t == null) t = FindAnyObjectByType<ClimbingTrigger>();

        if (t == null)
        {
            Debug.LogWarning("[ClimbingInput] No ClimbingTrigger found in the scene.");
            return;
        }

        if (!t.PlayerInside)
        {
            Debug.LogWarning("[ClimbingInput] Start ignored: player is not inside the trigger zone.");
            return;
        }

        minigame.StartMinigame();
    }

    /// <summary>True between a lane press and its release; blocks release/repeat events from counting.</summary>
    private bool laneAwaitingRelease;

    /// <summary>Lane action press edge: counts the lane once, then blocks until the key is released.</summary>
    private void OnLedgeStarted(InputAction.CallbackContext ctx)
    {
        OnLedgeStartedManual(System.Array.IndexOf(laneActions, ctx.action));
    }

    private void OnLedgeStartedManual(int idx)
    {
        Debug.Log(idx);
        
        if (laneAwaitingRelease) return;
        laneAwaitingRelease = true;

        int lane = idx;

        if (logActions) Debug.Log($"[ClimbingInput] {idx}");

        ClimbingMinigame minigame = ResolveMinigame();
        if (minigame != null && minigame.IsPlaying) minigame.OnLaneInput(lane);
    }

    /// <summary>Lane action release edge: re-arms so the next press counts.</summary>
    private void OnLedgeCanceled(InputAction.CallbackContext _)
    {
        laneAwaitingRelease = false;
    }

    /// <summary>
    /// Returns the minigame to route inputs to: first via ClimbingTrigger.Minigame
    /// (cached after the first successful lookup), then a scene-wide search.
    /// </summary>
    private ClimbingMinigame ResolveMinigame()
    {
        if (cachedMinigame != null) return cachedMinigame;
        if (trigger != null) cachedMinigame = trigger.Minigame;
        if (cachedMinigame == null) cachedMinigame = FindAnyObjectByType<ClimbingMinigame>();
        return cachedMinigame;
    }

    private bool hasFoundLimbs = false;

    /// <summary>Lower-body gestures grab the first lane (lane 1).</summary>
    private int LowerBodyLane => 0;

    /// <summary>
    /// Upper-body gestures grab the first lane of the second half. For two lanes
    /// that is lane 2 (index 1); for four lanes it is lane 3 (index 2).
    /// </summary>
    private int UpperBodyLane
    {
        get
        {
            ClimbingMinigame minigame = ResolveMinigame();
            int laneCount = minigame != null ? minigame.LaneCount : 2;
            return Mathf.Clamp(laneCount / 2, 0, laneCount - 1);
        }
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

    private bool isElbowExtended = false;
    private bool isArmDown = true;

    private bool legBent = false;
    private int legSweepStep = 0;
    private int seatedLegSweepStep = 0;
    
    // Captury implementation
    private void Update()
    {
        var body = UserBodyInterface.GetBodyObject();
        var mg = ResolveMinigame();
        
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


            if (CalibrationManager.RockClimbingMovementUpperBody == 0)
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
                        
                        OnStart(new InputAction.CallbackContext());

                        // if (mg && mg.laneOrder[mg.currentLedge] == UpperBodyLane)
                        // {
                        OnLedgeStartedManual(UpperBodyLane);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                        // } 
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
            } else if (CalibrationManager.RockClimbingMovementUpperBody == 1)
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
                    }
                }
                else
                {
                    if (Vector3.Dot(armDir, tgtArmSideDir) > 0.95f)
                    {
                        isArmDown = false;
                        // Debug.Log("arm side");
                        
                        OnStart(new InputAction.CallbackContext());
                        
                        // if (mg && mg.laneOrder[mg.currentLedge] == UpperBodyLane)
                        // {
                        OnLedgeStartedManual(UpperBodyLane);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                        // } 
                    }
                }
            }

            if (CalibrationManager.RockClimbingMovementLowerBody == 0)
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
                        
                        // if (mg && mg.laneOrder[mg.currentLedge] == LowerBodyLane)
                        // {
                        OnLedgeStartedManual(LowerBodyLane);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                        // } 
                    }
                }
            }
            else if (CalibrationManager.RockClimbingMovementLowerBody == 1)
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
                            
                            // if (mg && mg.laneOrder[mg.currentLedge] == LowerBodyLane)
                            // {
                            OnLedgeStartedManual(LowerBodyLane);
                            OnLedgeCanceled(new InputAction.CallbackContext());
                            // } 
                        }
                        break;
                    case 2:
                        // Side
                        if (Vector3.Dot(legDir, tgtLegDownDir) > 0.95f)
                        {
                            legSweepStep = 0;
                            // Debug.Log("leg sweep down");
                        }
                        break;
                }
            }
            else if (CalibrationManager.RockClimbingMovementLowerBody == 2)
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
                            
                            // if (mg && mg.laneOrder[mg.currentLedge] == LowerBodyLane)
                            // {
                            OnLedgeStartedManual(LowerBodyLane);
                            OnLedgeCanceled(new InputAction.CallbackContext());
                            // } 
                        }
                        break;
                    case 2:
                        // Side
                        if (Vector3.Dot(thighDir, tgtThighSitDir) > 0.95f &&
                            Vector3.Dot(lowerLegDir, tgtLowerLegSitDir) > 0.95f)
                        {
                            seatedLegSweepStep = 0;
                            // Debug.Log("seated leg sweep down");
                        }
                        break;
                }
            }
        }
    }
}