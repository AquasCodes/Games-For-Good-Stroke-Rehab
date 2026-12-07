using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Proximity trigger for the hub flower-bed music garden. Enter/exit, prompt and event
/// wiring live in the base; this adds the keyboard start (E) and the reopen lock so the
/// confirm press on Done can't bounce straight back into the garden.
/// </summary>
public class MusicGardenTrigger : MinigameTriggerBase
{
    [SerializeField] private MusicGardenMinigame minigame;
    [SerializeField] private GameObject promptPanel;

    // Set when the garden closes so the same E press that closed it cannot
    // immediately reopen it; cleared once the key is released on a later frame.
    private bool ignoreStartUntilRelease;
    private int ignoreStartFrame = -1;

    protected override GameObject PromptPanel => promptPanel;

    /// <summary>Editor-time wiring used by the MusicGarden scene builder.</summary>
    public void Configure(MusicGardenMinigame owner, GameObject prompt)
    {
        minigame = owner;
        promptPanel = prompt;
    }

    private void Start()
    {
        if (minigame == null) minigame = FindAnyObjectByType<MusicGardenMinigame>();

        BindSession(minigame);
        HidePrompt();
    }

    private void Update()
    {
        // Clear the reopen lock on a later frame once E is released. The frame check
        // also covers a press+release that happens within the closing frame.
        if (ignoreStartUntilRelease && Time.frameCount != ignoreStartFrame
                                    && Keyboard.current != null && !Keyboard.current.eKey.isPressed)
        {
            ignoreStartUntilRelease = false;
        }

        if (!playerInside) return;
        if (minigame == null || minigame.IsPlaying) return;
        if (ignoreStartUntilRelease) return;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            minigame.StartGarden();
        }

        HandleCaptury();
    }

    protected override void OnSessionStarted()
    {
        ignoreStartUntilRelease = false;
        base.OnSessionStarted();
    }

    protected override void OnSessionEnded()
    {
        // Require the E key to be released before the trigger can reopen the garden,
        // so the confirm press on Done does not bounce straight back in.
        ignoreStartUntilRelease = true;
        ignoreStartFrame = Time.frameCount;
        base.OnSessionEnded();
    }

    private bool hasFoundLimbs = false;

    private GameObject rightShoulder;
    private GameObject rightElbow;
    private GameObject rightWrist;

    private GameObject leftShoulder;
    private GameObject leftElbow;
    private GameObject leftWrist;

    private bool isElbowExtended = false;
    private bool isArmDown = true;

    // Captury implementation
    private void HandleCaptury()
    {
        var body = UserBodyInterface.GetBodyObject();

        if (body)
        {
            if (!hasFoundLimbs)
            {
                rightShoulder = UserBodyInterface.GetLimb("RightArm");
                rightElbow = UserBodyInterface.GetLimb("RightForeArm");
                rightWrist = UserBodyInterface.GetLimb("RightHand");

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

                        minigame.StartGarden();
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
            }
            else if (CalibrationManager.FishingMovementUpperBody == 1)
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

                        minigame.StartGarden();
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
        }
    }
}
