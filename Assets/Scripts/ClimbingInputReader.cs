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

    private GameObject rShoulder;
    private GameObject rElbow;
    private GameObject rWrist;

    private bool rIsExtended = false;


    private GameObject lShoulder;
    private GameObject lElbow;
    private GameObject lWrist;

    private bool lIsExtended = false;
    
    
    private GameObject rHip;
    private GameObject rFoot;
    private GameObject rKnee;

    private bool isRaisingRKnee = false;
    
    private GameObject lHip;
    private GameObject lFoot;
    private GameObject lKnee;

    private bool isRaisingLKnee = false;

    private int rArmSweepStep = 0;
    private int lArmSweepStep = 0;

    private bool rLegBackBent = false;
    private bool lLegBackBent = false;

    private bool rSideArmRaised = false;
    private bool lSideArmRaised = false;
    
    // Captury implementation
    private void Update()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rShoulder = UserBodyInterface.GetLimb("RightArm");
                rElbow = UserBodyInterface.GetLimb("RightForeArm");
                rWrist = UserBodyInterface.GetLimb("RightHand");
                
                lShoulder = UserBodyInterface.GetLimb("LeftArm");
                lElbow = UserBodyInterface.GetLimb("LeftForeArm");
                lWrist = UserBodyInterface.GetLimb("LeftHand");
                
                rHip = UserBodyInterface.GetLimb("RightUpLeg");
                rFoot = UserBodyInterface.GetLimb("RightFoot");
                rKnee = UserBodyInterface.GetLimb("RightLeg");
                
                lHip = UserBodyInterface.GetLimb("LeftUpLeg");
                lFoot = UserBodyInterface.GetLimb("LeftFoot");
                lKnee = UserBodyInterface.GetLimb("LeftLeg");
            }
            
            ////// KNEE RAISE CHECKING //////
            
            Vector3 rLegRaiseDir = (rKnee.transform.position - rHip.transform.position).normalized;
            float rLegDownDot = Vector3.Dot(rLegRaiseDir, Vector3.down);

            if (rLegDownDot < 0.75f && rKnee.transform.position.z > rHip.transform.position.z)
            {
                if (!isRaisingRKnee)
                {
                    isRaisingRKnee = true;
                    OnLedgeStartedManual(0);
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (isRaisingRKnee)
                {
                    isRaisingRKnee = false;
                }
            }
            
            Vector3 lLegRaiseDir = (lKnee.transform.position - lHip.transform.position).normalized;
            float lLegDownDot = Vector3.Dot(lLegRaiseDir, Vector3.down);

            if (lLegDownDot < 0.75f && lKnee.transform.position.z > lHip.transform.position.z)
            {
                if (!isRaisingLKnee)
                {
                    isRaisingLKnee = true;
                    OnLedgeStartedManual(0);
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (isRaisingLKnee)
                {
                    isRaisingLKnee = false;
                }
            }
            
            ////// ELBOW EXT. CHECKING //////

            Vector3 rShoulderToElbow = (rElbow.transform.position - rShoulder.transform.position).normalized;
            Vector3 rElbowToWrist = (rWrist.transform.position - rElbow.transform.position).normalized;
            float rExtensionAmount = Vector3.Dot(rShoulderToElbow, rElbowToWrist);
            
            
            if (rIsExtended)
            {
                if (rExtensionAmount < 0.6)
                {
                    rIsExtended = false;
                }
            }
            else
            {
                if (rExtensionAmount > 0.85)
                {
                    rIsExtended = true;
                    OnStart(new InputAction.CallbackContext());
                    OnLedgeStartedManual(1);
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }


            Vector3 lShoulderToElbow = (lElbow.transform.position - lShoulder.transform.position).normalized;
            Vector3 lElbowToWrist = (lWrist.transform.position - lElbow.transform.position).normalized;
            float lExtensionAmount = Vector3.Dot(lShoulderToElbow, lElbowToWrist);

            if (lIsExtended)
            {
                if (lExtensionAmount < 0.6)
                {
                    lIsExtended = false;
                }
            }
            else
            {
                if (lExtensionAmount > 0.85)
                {
                    lIsExtended = true;
                    OnStart(new InputAction.CallbackContext());
                    OnLedgeStartedManual(1);
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            
            
            // ////// ARM SWEEP CHECKING //////
            //
            // Vector3 rArmDir = (rWrist.transform.position - rShoulder.transform.position).normalized;
            // switch (rArmSweepStep)
            // {
            //     case 0:
            //         if (Vector3.Dot(rArmDir, Vector3.forward) > 0.75f)
            //         {
            //             rArmSweepStep++;
            //         }
            //         break;
            //     case 1:
            //         if (Vector3.Dot(rArmDir, Vector3.right) > 0.75f)
            //         {
            //             rArmSweepStep++;
            //         }
            //         break;
            //     case 2:
            //         if (Vector3.Dot(rArmDir, Vector3.down) > 0.8f)
            //         {
            //             rArmSweepStep = 0;
            //             OnLedgeStartedManual(2);
            //             OnLedgeCanceled(new InputAction.CallbackContext());
            //         }
            //         break;
            //     default:
            //         Debug.Log("This code should be unreachable. If you see this, something is very wrong!");
            //         break;
            // }
            //
            //
            // Vector3 lArmDir = (lWrist.transform.position - lShoulder.transform.position).normalized;
            // switch (lArmSweepStep)
            // {
            //     case 0:
            //         if (Vector3.Dot(lArmDir, Vector3.forward) > 0.75f)
            //         {
            //             lArmSweepStep++;
            //         }
            //         break;
            //     case 1:
            //         if (Vector3.Dot(lArmDir, Vector3.left) > 0.75f)
            //         {
            //             lArmSweepStep++;
            //         }
            //         break;
            //     case 2:
            //         if (Vector3.Dot(lArmDir, Vector3.down) > 0.8f)
            //         {
            //             lArmSweepStep = 0;
            //             OnLedgeStartedManual(2);
            //             OnLedgeCanceled(new InputAction.CallbackContext());
            //         }
            //         break;
            //     default:
            //         Debug.Log("This code should be unreachable. If you see this, something is very wrong!");
            //         break;
            // }
            
            
            ////// LEG STANCE CHECKING //////
            
            Vector3 rHipToKneeDir = (rKnee.transform.position - rHip.transform.position).normalized;
            Vector3 rKneeToFootDir = (rFoot.transform.position - rKnee.transform.position).normalized;
            if (Vector3.Dot(rHipToKneeDir, Vector3.down) > 0.8f)
            {
                if (!rLegBackBent)
                {
                    if (Vector3.Dot(rKneeToFootDir, Vector3.down) < 0.7f && rKnee.transform.position.z > rFoot.transform.position.z)
                    {
                        rLegBackBent = true;
                        Debug.Log("Right");
                        OnLedgeStartedManual(2);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (Vector3.Dot(rKneeToFootDir, Vector3.down) > 0.8f)
                    {
                        rLegBackBent = false;
                    }
                }
            }
            
            
            Vector3 lHipToKneeDir = (lKnee.transform.position - lHip.transform.position).normalized;
            Vector3 lKneeToFootDir = (lFoot.transform.position - lKnee.transform.position).normalized;
            if (Vector3.Dot(lHipToKneeDir, Vector3.down) > 0.8f)
            {
                if (!lLegBackBent)
                {
                    if (Vector3.Dot(lKneeToFootDir, Vector3.down) < 0.7f && lKnee.transform.position.z > lFoot.transform.position.z)
                    {
                        lLegBackBent = true;
                        Debug.Log("Left");
                        OnLedgeStartedManual(2);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (Vector3.Dot(lKneeToFootDir, Vector3.down) > 0.8f)
                    {
                        lLegBackBent = false;
                    }
                }
            }
            
            
            ////// SIDE ARM RAISES //////
            
            Vector3 rShoulderToWristDir = (rWrist.transform.position - rShoulder.transform.position).normalized;
            if (Mathf.Abs(rShoulderToWristDir.z) < 0.4f)
            {
                if (!rSideArmRaised)
                {
                    if (rShoulderToWristDir.y > -0.3f)
                    {
                        rSideArmRaised = true;
                        OnLedgeStartedManual(3);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (rShoulderToWristDir.y < -0.6f)
                    {
                        rSideArmRaised = false;
                    }
                }
            }
            
            
            Vector3 lShoulderToWristDir = (lWrist.transform.position - lShoulder.transform.position).normalized;
            if (Mathf.Abs(lShoulderToWristDir.z) < 0.4f)
            {
                if (!lSideArmRaised)
                {
                    if (lShoulderToWristDir.y > -0.3f)
                    {
                        lSideArmRaised = true;
                        OnLedgeStartedManual(3);
                        OnLedgeCanceled(new InputAction.CallbackContext());
                    }
                }
                else
                {
                    if (lShoulderToWristDir.y < -0.6f)
                    {
                        lSideArmRaised = false;
                    }
                }
            }
        }
    }
}