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
    
    
    private int rLegRollStep = 0;
    private int lLegRollStep = 0;
    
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
                    OnCast(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (isRaisingRKnee)
                {
                    isRaisingRKnee = false;
                    OnCastRelease(new InputAction.CallbackContext());
                }
            }
            
            Vector3 lLegRaiseDir = (lKnee.transform.position - lHip.transform.position).normalized;
            float lLegDownDot = Vector3.Dot(lLegRaiseDir, Vector3.down);

            if (lLegDownDot < 0.75f && lKnee.transform.position.z > lHip.transform.position.z)
            {
                if (!isRaisingLKnee)
                {
                    isRaisingLKnee = true;
                    OnCast(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (isRaisingLKnee)
                {
                    isRaisingLKnee = false;
                    OnCastRelease(new InputAction.CallbackContext());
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
                    OnReelRelease(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (rCurlAmount > 0.65)
                {
                    rIsCurled = true;
                    
                    OnStart(new InputAction.CallbackContext());
                    OnReel(new InputAction.CallbackContext());
                    OnConfirm(new InputAction.CallbackContext());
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
                    OnReelRelease(new InputAction.CallbackContext());
                }
            }
            else
            {
                if (lCurlAmount > 0.65)
                {
                    lIsCurled = true;
                    
                    OnStart(new InputAction.CallbackContext());
                    OnReel(new InputAction.CallbackContext());
                    OnConfirm(new InputAction.CallbackContext());
                }
            }
            
            
            // ////// LEG ROLL CHECKING //////
            //
            // Vector3 rLegDir = (rFoot.transform.position - rHip.transform.position).normalized;
            // switch (rLegRollStep)
            // {
            //     case 0:
            //         Vector3 targetDirStep0 = new Vector3(0f, -0.8f, 0.6f).normalized;
            //         if (Vector3.Dot(rLegDir, targetDirStep0) > 0.9f)
            //         {
            //             rLegRollStep++;
            //         }
            //         break;
            //     
            //     case 1:
            //         Vector3 targetDirStep1 = new Vector3(0.5f, -0.75f, 0.3f).normalized;
            //         if (Vector3.Dot(rLegDir, targetDirStep1) > 0.9f)
            //         {
            //             rLegRollStep++;
            //         }
            //         break;
            //     
            //     case 2:
            //         if (Vector3.Dot(rLegDir, Vector3.down) > 0.9f)
            //         {
            //             rLegRollStep = 0;
            //             Debug.Log("Reel");
            //             OnReel(new InputAction.CallbackContext());
            //         }
            //         break;
            // }
            //
            // Vector3 lLegDir = (lFoot.transform.position - lHip.transform.position).normalized;
            // switch (lLegRollStep)
            // {
            //     case 0:
            //         Vector3 targetDirStep0 = new Vector3(0f, -0.8f, 0.6f).normalized;
            //         if (Vector3.Dot(lLegDir, targetDirStep0) > 0.9f)
            //         {
            //             lLegRollStep++;
            //         }
            //         break;
            //     
            //     case 1:
            //         Vector3 targetDirStep1 = new Vector3(-0.5f, -0.75f, 0.3f).normalized;
            //         if (Vector3.Dot(lLegDir, targetDirStep1) > 0.9f)
            //         {
            //             lLegRollStep++;
            //         }
            //         break;
            //     
            //     case 2:
            //         if (Vector3.Dot(lLegDir, Vector3.down) > 0.9f)
            //         {
            //             lLegRollStep = 0;
            //             Debug.Log("Reel");
            //             OnReel(new InputAction.CallbackContext());
            //         }
            //         break;
            // }
        }
    }
}
