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

    private bool rIsCurled = false;


    private GameObject lShoulder;
    private GameObject lElbow;
    private GameObject lWrist;

    private bool lIsCurled = false;
    
    
    private GameObject rHip;
    private GameObject rFoot;
    private GameObject rKnee;

    private bool isRaisingRKnee = false;
    
    private GameObject lHip;
    private GameObject lFoot;
    private GameObject lKnee;

    private bool isRaisingLKnee = false;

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
                    OnLedgeStartedManual(1);
                }
            }
            else
            {
                if (isRaisingRKnee)
                {
                    isRaisingRKnee = false;
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            
            Vector3 lLegRaiseDir = (lKnee.transform.position - lHip.transform.position).normalized;
            float lLegDownDot = Vector3.Dot(lLegRaiseDir, Vector3.down);

            if (lLegDownDot < 0.75f && lKnee.transform.position.z > lHip.transform.position.z)
            {
                if (!isRaisingLKnee)
                {
                    isRaisingLKnee = true;
                    OnLedgeStartedManual(2);
                }
            }
            else
            {
                if (isRaisingLKnee)
                {
                    isRaisingLKnee = false;
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            
            ////// CURL CHECKING //////

            Vector3 rShoulderToElbow = (rElbow.transform.position - rShoulder.transform.position).normalized;
            Vector3 rElbowToWrist = (rWrist.transform.position - rElbow.transform.position).normalized;
            float rCurlAmount = -Vector3.Dot(rShoulderToElbow, rElbowToWrist);

            if (rIsCurled)
            {
                if (rCurlAmount < -0.4)
                {
                    rIsCurled = false;
                    OnLedgeCanceled(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (rCurlAmount > 0.65)
                {
                    rIsCurled = true;
                
                    OnStart(new InputAction.CallbackContext());
                    OnLedgeStartedManual(0);
                }
            }


            Vector3 lShoulderToElbow = (lElbow.transform.position - lShoulder.transform.position).normalized;
            Vector3 lElbowToWrist = (lWrist.transform.position - lElbow.transform.position).normalized;
            float lCurlAmount = -Vector3.Dot(lShoulderToElbow, lElbowToWrist);

            if (lIsCurled)
            {
                if (lCurlAmount < -0.4)
                {
                    lIsCurled = false;
                }
            }
            else
            {
                if (lCurlAmount > 0.65)
                {
                    lIsCurled = true;

                    OnStart(new InputAction.CallbackContext());
                    OnLedgeStarted(new InputAction.CallbackContext());
                }
            }
        }
    }
}