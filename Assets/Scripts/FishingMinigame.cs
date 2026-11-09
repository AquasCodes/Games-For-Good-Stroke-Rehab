using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Event-driven fishing minigame state machine.
/// External systems (rod/bobber visuals, motion controls) drive it via
/// OnCastInput/OnCastRelease / OnFishOnLine / OnCatchAttempt / OnConfirm, or
/// subscribe to its events (OnStarted, OnCastRequested, OnBiteStarted,
/// OnFishCaught, OnFishEscaped, OnEnded).
/// Flow: hold-to-charge cast -> bobber flight into the water -> waiting for a
/// fish to bite -> reel fight -> result. No internal countdowns - the
/// environment signals when a fish bites and leaves.
/// </summary>
public class FishingMinigame : MonoBehaviour
{
    private enum State
    {
        Idle,
        PromptStart,      // player in trigger, waiting for Start input
        WaitForCast,      // waiting for the cast input to be held
        BobberInFlight,   // cast released: bobber flying to the water until OnBobberLanded
        WaitingForBite,   // bobber in water, waiting for OnFishOnLine signal
        FishOnLine,       // fish biting, waiting for catch attempt input
        FishTravelling,   // fish landed: reeling up the line until it reaches the rod tip
        Result            // showing caught/ran-away result, waiting for confirm
    }

    [Header("Cast Charging")]
    // Seconds of holding the cast input to reach full (max-distance) charge
    [Tooltip("Seconds of holding the cast input to reach a full-power (max distance) cast.")]
    [SerializeField] private float castMaxCharge = 1.5f;
    // Minimum cast power when the input is released instantly (0-1)
    [Tooltip("Minimum cast power (0-1) when the input is released instantly.")]
    [SerializeField] private float castMinPower = 0.1f;
    // Casting meter image filled bottom-to-top while charging (Casting_Meter sprite)
    [Tooltip("Meter image filled bottom-to-top while charging the cast (Casting_Meter sprite).")]
    [SerializeField] private Image castMeter;
    // Empty meter frame shown behind/around the filled cast meter (Casting_Meter_Empty sprite)
    [Tooltip("Empty meter frame (Casting_Meter_Empty sprite) shown behind the filled meter; shown and hidden with it.")]
    [SerializeField] private Image castMeterBackground;

    [Header("Bobber")]
    // The fishing bobber (auto-found via the rod handler or scene "Bobber" object)
    [Tooltip("The fishing bobber. Prefer the FishingRodHandler's bobber reference, parented under the rod in the scene; auto-found if empty.")]
    [SerializeField] private Transform bobber;
    // How far the bobber bobs up and down while floating after landing
    [Tooltip("How far the bobber bobs up and down while floating after landing.")]
    [SerializeField] private float floatBobAmplitude = 0.05f;
    [Tooltip("Bobbing speed while the bobber floats.")]
    [SerializeField] private float floatBobSpeed = 1.5f;

    [Header("Bobber Cast")]
    // Seconds the bobber takes to fly from the rod tip into the water
    [Tooltip("Seconds the bobber takes to fly from the rod into the water.")]
    [SerializeField] private float castFlightDuration = 1.2f;
    // Height of the bobber's arc above the straight line from rod to landing point
    [Tooltip("Extra height (meters) of the bobber's cast arc.")]
    [SerializeField] private float castArcHeight = 1.5f;
    // Legacy full-power landing point; fallback direction/height reference
    [Tooltip("Legacy full-power landing point. With aim-based casting this is only used as a fallback direction/height reference when no camera is found.")]
    [SerializeField] private Transform castLandingPoint;
    // Aim the cast where the player faces instead of a fixed landing point
    [Tooltip("Aim the cast along the player's facing direction instead of a fixed landing point.")]
    [SerializeField] private bool aimBasedCast = true;
    // Distance (meters) of an instant (minimum-power) cast, measured along the cast direction
    [Tooltip("Distance (meters) of a minimum-power cast, measured along the cast direction.")]
    [SerializeField] private float minCastDistance = 3f;
    // Optional max cast distance; 0 = auto from how far the cast ray stays inside the swim area
    [Tooltip("Fixed max cast distance (meters). 0 = auto: the cast goes as far as it can while landing inside the swim area.")]
    [SerializeField] private float maxCastDistance = 0f;
    // Padding kept between the landing point and the swim area's edge
    [Tooltip("Padding (meters) kept between the landing point and the edge of the swim area.")]
    [SerializeField] private float areaEdgePadding = 0.5f;
    // True: find the water surface via a downward raycast at the landing point
    [Tooltip("When on, the landing height is found by raycasting straight down at the landing point onto the layers below (the water). Fallback: the bobber's scene placement height.")]
    [SerializeField] private bool raycastWaterSurface = true;
    // Layers the water-surface downwards raycast can hit
    [Tooltip("Layers the landing-point downwards raycast can hit (should include the water).")]
    [SerializeField] private LayerMask waterSurfaceLayers = ~0;
    // Height offset applied after the surface hit (e.g. for small models half-buried)
    [Tooltip("Height offset (meters) applied on top of the detected water surface.")]
    [SerializeField] private float waterSurfaceOffset = 0f;
    // Rod tip the cast flies from (auto-found via the rod handler if empty)
    [Tooltip("Rod tip the cast flies from. Auto-found via the FishingRodHandler's rod if empty (or a child named 'Tip').")]
    [SerializeField] private Transform rodTip;

    [Header("Fishing Line")]
    // Line connecting the rod tip to the bobber (auto-built black line if empty)
    [Tooltip("Line renderer connecting the rod tip to the top of the bobber. Auto-built if empty.")]
    [SerializeField] private LineRenderer fishingLine;
    // Thickness of the auto-built line
    [Tooltip("Thickness (meters) of the auto-built fishing line.")]
    [SerializeField] private float lineWidth = 0.01f;
    // Color of the auto-built line
    [Tooltip("Color of the auto-built fishing line.")]
    [SerializeField] private Color lineColor = Color.black;

    [Header("Fishing Line Anchors")]
    // How the line attaches to the bobber: top of its rendered model, or a custom offset
    [Tooltip("Bobber anchor: the top of the bobber's rendered model, or a custom offset on the bobber.")]
    [SerializeField] private LineBobberAnchor bobberAnchor = LineBobberAnchor.TopOfModel;
    // Custom anchor offset on the bobber (bobber-local space)
    [Tooltip("Custom bobber anchor offset (bobber-local space; used when anchor = Custom Offset).")]
    [SerializeField] private Vector3 bobberAnchorOffset = Vector3.zero;
    // Anchor offset on the rod tip (rod-tip-local space)
    [Tooltip("Rod anchor offset (rod-tip-local space). Shift where the line leaves the rod, e.g. down its reel seat.")]
    [SerializeField] private Vector3 rodTipAnchorOffset = Vector3.zero;

    /// <summary>How the fishing line attaches to the bobber's model.</summary>
    public enum LineBobberAnchor
    {
        TopOfModel,   // the top of the bobber's rendered bounds (default)
        BobberCenter, // the bobber's transform position
        CustomOffset  // a custom bobber-local offset point
    }

    [Header("Debug")]
    [Tooltip("Prints cast start, power, and landing distances to the Console for tuning.")]
    [SerializeField] private bool debugCasting = false;

    // Seconds after a released cast before the session self-resumes if nothing reports the bobber landing
    [Tooltip("Seconds after the cast is released before the session auto-resumes if nothing signals the bobber landing (safety fallback).")]
    [SerializeField] private float bobberFlightFallback = 3f;

    [Header("Reel Press Requirements")]
    // Min seconds between counted reel presses (prevents rapid-fire spam)
    [Tooltip("Seconds required between counted reel presses (arm must come back down and up).")]
    [SerializeField] private float reelMinInterval = 0.25f;

    // Seconds a hooked fish breaks off if the player never starts reeling
    [Tooltip("Seconds after a fish bites before it breaks off if the player never starts reeling.")]
    [SerializeField] private float biteIdleBreakOff = 3f;

    [Header("Too-Early Reel Back")]
    // Seconds the bobber takes to visibly reel back to the rod tip on a too-early reel
    [Tooltip("Seconds the bobber takes to visibly reel back to the rod tip when reeling too early.")]
    [SerializeField] private float reelBackDuration = 0.6f;

    // Safety cap on the caught fish's travel up the line before the confirmation shows anyway
    [Tooltip("Safety cap (seconds): how long the caught fish may travel up the line before the confirmation shows anyway.")]
    [SerializeField] private float caughtArrivalFallback = 8f;

    [Header("Bite Timing (debug, until Fish script exists)")]
    // Fallback min seconds before a bite, when a pool fish has no bite time
    [Tooltip("Min seconds after cast completes before a fish bites.")]
    [SerializeField] private float biteMinWait = 5f;
    // Fallback max seconds before a bite, when a pool fish has no bite time
    [Tooltip("Max seconds after cast completes before a fish bites.")]
    [SerializeField] private float biteMaxWait = 15f;
    [Header("Fish Pool")]
    // Species available at this spot; one is picked uniformly when a bite starts
    [Tooltip("Fish species available here; one is picked uniformly when a bite starts. Create assets via Assets > Create > Fish.")]
    [SerializeField] private Fish[] fishPool = { };

    // When the pool is empty, fish are generated at runtime with random stats
    [Tooltip("When the pool is empty, fish are generated at runtime with randomized stats instead.")]
    [SerializeField] private bool generateFishIfPoolEmpty = true;

    [Header("UI")]
    // Canvas showing the status text (auto-built if empty)
    [SerializeField] private GameObject uiCanvas;
    // Text label showing prompts/results (auto-built if empty)
    [SerializeField] private Text uiText;

    [Header("Result Text Fade")]
    // Seconds the result text takes to fade in
    [Tooltip("Seconds the result text takes to fade in.")]
    [SerializeField] private float resultFadeIn = 0.8f;
    // Seconds the result stays up before auto-confirming
    [Tooltip("Seconds after fade-in completes before the result times out / confirms itself.")]
    [SerializeField] private float resultHold = 3f;
    // Window after the result appears in which confirms are ignored (stops reel+confirm double-presses)
    [SerializeField] private float confirmGateTime = 0.4f;

    [Header("Sound Effects")]
    // Per-phase SFX - assign clips in the Inspector on the FishingMinigame component
    [Tooltip("Played when the cast input goes down and charging begins.")]
    [SerializeField] private AudioClip castChargeSfx;
    [Tooltip("Played when the cast is released and the bobber flies out.")]
    [SerializeField] private AudioClip castReleaseSfx;
    [Tooltip("Played when the bobber hits the water (between cast release and the waiting phase).")]
    [SerializeField] private AudioClip bobberSplashSfx;
    [Tooltip("Looped while the bobber floats and the minigame waits for a fish to bite.")]
    [SerializeField] private AudioClip waitingSfx;
    [Tooltip("Played once when a fish bites (fish on the line).")]
    [SerializeField] private AudioClip biteSfx;
    [Tooltip("Played on every counted reel press during the fight.")]
    [SerializeField] private AudioClip reelSfx;
    [Tooltip("Played when the catch is landed and the fish travels up the line.")]
    [SerializeField] private AudioClip landSfx;
    [Tooltip("Played when the result/confirmation screen appears.")]
    [SerializeField] private AudioClip confirmSfx;
    [Tooltip("Volume of all fishing SFX (0-1).")]
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    [Header("Tutorial")]
    [Tooltip("Show the walkthrough on the first-ever fishing session, then never again (tracked in PlayerPrefs).")]
    [SerializeField] private bool tutorialOnFirstPlay = true;

    [Tooltip("PlayerPrefs key that records that the fishing tutorial was completed.")]
    [SerializeField] private string tutorialPrefsKey = "FishingTutorialCompleted";

    [Tooltip("Force the tutorial on every session (debug/testing).")]
    [SerializeField] private bool forceTutorial = false;

    [Tooltip("Reel presses needed in the tutorial (overrides the fish's own requiredPresses).")]
    [Min(1)] [SerializeField] private int tutorialRequiredPresses = 4;

    [Header("Tutorial Text")]
    [TextArea] [SerializeField] private string tutorialStartText =
        "Tutorial: Hold this position to charge your cast. Watch the meter, then stop to cast.";
    [TextArea] [SerializeField] private string tutorialCastText =
        "Nice cast! Now wait for a fish to bite the bobber. Do not reel yet.";
    [TextArea] [SerializeField] private string tutorialBiteText =
        "A fish is on! Reel it in by lifting your arm. There is no timer in this tutorial, so take your time.";
    [TextArea] [SerializeField] private string tutorialReelText = "Keep reeling";
    [TextArea] [SerializeField] private string tutorialCaughtText =
        "Great job! Now let the fish be reeled up to you.";
    [TextArea] [SerializeField] private string tutorialCompleteText =
        "Tutorial complete! You're ready to fish on your own.\nPress [Confirm] to continue.";

    private bool tutorialActive;        // true while the walkthrough session runs

    private AudioSource sfxSource;      // shared 2D source for one-shot SFX
    private AudioSource waitingSource;  // dedicated source for the looped waiting clip

    private State state = State.Idle;       // current minigame phase (see enum above)
    private CanvasGroup textFader;          // fades the status text via alpha
    private bool fishCaught;                // last result: true if the fish was landed
    private string caughtFish;              // name of the last caught fish (null if escaped)
    private Fish currentFish;               // the hooked/just-landed fish, null while idle
    private int reelPressesRemaining;       // presses left to land the hooked fish
    private bool hasStartedReeling;         // whether the first press has been counted this bite
    private bool reelAwaitingRelease;       // waiting for reel release before counting the next press
    private float lastCountedReelTime = -999f; // time of the last counted press (reel interval check)
    private Coroutine biteRoutine;          // running bite/idle/fight timer coroutine, if any
    private Coroutine flightRoutine;        // running bobber-flight fallback timer, if any
    private Coroutine resultRoutine;        // running ResultTimeout coroutine, if any
    private Coroutine arrivalRoutine;       // running caught-fish travel timer coroutine, if any
    private float resultEnteredAt;          // time the result screen appeared (confirm gate)
    private bool chargingCast;              // true while the hold-to-charge cast input is held
    private float chargeStart;              // unscaled time the cast input went down (charge start)
    private float lastCastPower = 0f;       // normalized power (0-1) of the last released cast
    private float startedAt;                // unscaled time StartMinigame ran (same-press cast gate)
    private FishSwimmingArea swimmingArea;  // fish area resolved once (active fish feeds the fishing line)
    private Transform bobberHomeParent;     // what the bobber is parented to before the cast (e.g. the rod)
    private Vector3 bobberHomeLocalPos;     // bobber's original local pose, restored when the line comes in
    private Quaternion bobberHomeLocalRot;
    private Vector3 bobberHomeLocalScale;   // original local scale, restored so re-parenting never compounds
    private Vector3 bobberLandingPos;       // legacy full-power landing reference (fallback direction/height)
    private Vector3 bobberFloatPos;         // world position of THIS cast's landing (bobber bobs around it)
    private Coroutine castRoutine;          // running cast flight coroutine, if any
    private Coroutine floatRoutine;         // running floating-bob coroutine, if any
    private Coroutine reelBackRoutine;      // running too-early bobber pull-back coroutine, if any
    private Coroutine tipRefreshRoutine;    // delayed rod tip re-pick after rod pickup, if any
    private bool bobberVisible;             // true while the bobber is landed and floating
    private Rigidbody[] bobberBodies;       // physics bodies on the bobber (disabled: ALL bobber motion is script-driven)
    private Vector3 lastBobberWrite;        // where the tip-hold last placed the bobber (external-motion watchdog)
    private bool hasLastBobberWrite;
    private Transform rodRoot;              // the rod object itself (for live tip refresh)
    private Vector3 rodEndLocalA;           // cached mesh end (rod-local space) for live tip re-pick
    private Vector3 rodEndLocalB;           // cached mesh end (rod-local space) for live tip re-pick
    private bool hasRodMeshEnds;            // whether rodEndLocalA/B are valid
    private bool hasAuthoredRodTip;         // tip comes from the rig/Inspector; never overwrite it

    public bool IsPlaying => state != State.Idle;

    /// <summary>True while the first-time walkthrough session is running.</summary>
    public bool IsTutorial => tutorialActive;

    public event Action Started;
    /// <summary>Raised when the cast input goes down and charge begins (for cast motion popups).</summary>
    public event Action CastChargeStarted;
    /// <summary>Raised per counted reel press (for pull-up motion popups).</summary>
    public event Action ReelPerformed;
    /// <summary>Raised when the player releases the cast input; the 0-1 argument is the hold charge (cast distance).</summary>
    public event Action<float> CastRequested;
    /// <summary>Raised once when the bobber lands in the water (OnBobberLanded); use for bobber/line visuals.</summary>
    public event Action CastCompleted;
    public event Action BiteStarted;
    public event Action<string> FishCaught;
    public event Action FishEscaped;
    /// <summary>Raised when the catch confirmation appears (the caught fish reached the rod tip).</summary>
    public event Action ResultShown;
    public event Action Ended;

    public string CaughtFish => caughtFish;
    public bool LastFishCaught => fishCaught;
    /// <summary>The fish currently hooked (or just caught); null while idle. Use its modelPrefab/texture to update displays.</summary>
    public Fish CurrentFish => currentFish;

    /// <summary>The fishing bobber owned by this minigame; used by FishSwimmingArea for seek/hook targets.</summary>
    public Transform Bobber => bobber;
    /// <summary>The rod tip transform the cast flies from / caught fish dangles from; null when no rod was found.</summary>
    public Transform RodTip => rodTip;

    /// <summary>Result data for UI/reader consumption; null while idle.</summary>
    public ResultData CurrentResult { get; private set; }

    public class ResultData
    {
        public bool fishCaught;
        public string fishName;
    }

    private void Awake()
    {
        EnsureTextFader();
        HideCastMeter();
        HideUI();

        ResolveBobber();
    }

    private void Start()
    {
        if (uiCanvas == null || uiText == null)
        {
            BuildDefaultUI();
        }
        HideUI();

        swimmingArea = FindAnyObjectByType<FishSwimmingArea>();
        ResolveRodTip();
        BuildFishingLine();
        HideBobber(); // hidden until the player starts the minigame
    }

    /// <summary>
    /// Resolves the bobber: prefer the one registered on the FishingRodHandler
    /// (parent it under the rod in the scene), then any scene object named
    /// "Bobber". Runs in Awake so the swim area can find it immediately.
    /// </summary>
    private void ResolveBobber()
    {
        if (bobber != null) return;

        FishingRodHandler rodHandler = FindAnyObjectByType<FishingRodHandler>();
        if (rodHandler != null && rodHandler.BobberTransform != null) bobber = rodHandler.BobberTransform;
        if (bobber == null)
        {
            GameObject found = GameObject.Find("Bobber");
            if (found != null) bobber = found.transform;
            else Debug.LogWarning("[FishingMinigame] No bobber assigned or found by name 'Bobber' - casts are disabled.");
        }
    }

    #region Public API - drive the minigame from animations / external systems

    /// <summary>Signal: a fish is on the line (from bite timer or bobber script). Picks the fish, shows the reel prompt, starts the idle break-off timer.</summary>
    public void OnFishOnLine()
    {
        if (state != State.WaitingForBite) return;

        if (currentFish == null)
        {
            // External bite signal with no fish pre-picked (e.g. fish attached to the bobber); pick now.
            currentFish = PickFish();
            if (currentFish == null)
            {
                Debug.LogWarning("[FishingMinigame] No fish pool and generation disabled - bite ignored.");
                return;
            }
        }

        SetState(State.FishOnLine);
        reelPressesRemaining = Mathf.Max(1, tutorialActive ? tutorialRequiredPresses : currentFish.requiredPresses);
        reelAwaitingRelease = false;
        hasStartedReeling = false;
        ShowText(tutorialActive
            ? tutorialBiteText
            : $"Fish on! A {currentFish.fishName} took the bait!\nReel it in! ({reelPressesRemaining})");
        PlaySfx(biteSfx); // bite: the fish just took the bait
        StopWaitingSfx(); // no longer waiting once the fish is on
        BiteStarted?.Invoke();

        if (biteRoutine != null) StopCoroutine(biteRoutine);
        biteRoutine = null;
        // The tutorial fish never breaks off: no idle timeout, it waits for the player.
        if (!tutorialActive)
        {
            // 3s idle timeout until the player starts reeling; then the per-fish
            // fight timer (started on first press) governs landing it.
            biteRoutine = StartCoroutine(IdleBreakOffTimer());
        }
    }

    /// <summary>Signal that the fish got away (e.g. bobber script decides, or catch window passed).</summary>
    /// <summary>Signal: the fish got away (bobber script or catch window passed). Resolves the catch as failed.</summary>
    public void OnFishEscaped()
    {
        if (tutorialActive) return; // tutorial is a guaranteed catch

        if (state != State.FishOnLine && state != State.WaitingForBite) return;

        ResolveCatch(false);
    }

    /// <summary>Signal: the bobber hit the water (FishSwimmingArea flight done). Switches to waiting for the fish to attach to the bobber.</summary>
    public void OnBobberLanded()
    {
        if (state != State.BobberInFlight) return;

        if (flightRoutine != null)
        {
            StopCoroutine(flightRoutine);
            flightRoutine = null;
        }

        SetState(State.WaitingForBite);
        if (tutorialActive) ShowText(tutorialCastText);
        else HideUI(); // normal play: no "waiting for a fish" prompt
        PlaySfx(bobberSplashSfx); // bobber just hit the water, right before the waiting phase
        PlayWaitingSfx(); // looped waiting ambience until the fish bites or the session ends
        CastCompleted?.Invoke();

        // No bite timer here: the bite comes only from the swimming fish
        // attaching itself to the bobber (FishSwimmingArea -> NotifyHooked ->
        // OnFishOnLine). The wait lasts as long as the fish needs to arrive.
    }

    /// <summary>Safety fallback: auto-advances to WaitingForBite if the landing is never signaled.</summary>
    private IEnumerator BobberFlightFallback()
    {
        yield return new WaitForSeconds(bobberFlightFallback);
        flightRoutine = null;
        if (state == State.BobberInFlight)
        {
            OnBobberLanded();
        }
    }

    /// <summary>Picks a random fish from the pool; generates a random one at runtime when generateFishIfPoolEmpty and the pool is empty.</summary>
    private Fish PickFish()
    {
        if (fishPool != null && fishPool.Length > 0)
        {
            return fishPool[UnityEngine.Random.Range(0, fishPool.Length)];
        }

        if (generateFishIfPoolEmpty)
        {
            return GenerateRandomFish();
        }

        return null;
    }

    /// <summary>Runtime random-fish generator; tweak stat ranges here. Replaced by pool fish once a pool is configured.</summary>
    private Fish GenerateRandomFish()
    {
        Fish fish = ScriptableObject.CreateInstance<Fish>();
        fish.fishName = $"Mystery Fish #{UnityEngine.Random.Range(100, 1000)}";
        fish.biteTimeSeconds = UnityEngine.Random.Range(biteMinWait, biteMaxWait);
        fish.fightTimeSeconds = UnityEngine.Random.Range(4f, 6f);
        fish.requiredPresses = UnityEngine.Random.Range(6, 11);
        return fish;
    }

    /// <summary>Timer that breaks off the hooked fish if the player never starts reeling within biteIdleBreakOff seconds.</summary>
    private IEnumerator IdleBreakOffTimer()
    {
        yield return new WaitForSeconds(biteIdleBreakOff);
        biteRoutine = null;
        if (state == State.FishOnLine && !hasStartedReeling)
        {
            ResolveCatch(false, $"The {currentFish?.fishName ?? "fish"} broke off the line...");
        }
    }

    /// <summary>Per-fish fight timer started on the first reel press; breaks off the fish if it isn't landed in time.</summary>
    private IEnumerator FightTimer(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        biteRoutine = null;
        if (state == State.FishOnLine)
        {
            ResolveCatch(false, $"The {currentFish?.fishName ?? "fish"} broke off the line...");
        }
    }

    /// <summary>Reports that the reel input was released, allowing the next press to count (prevents holds counting as multiple).</summary>
    public void OnReelRelease()
    {
        reelAwaitingRelease = false;
    }

    /// <summary>
    /// A reel/detection press while a fish is on the line. Counts one press
    /// (decrementing requiredPresses) after debounce checks; on the first valid
    /// press starts the FightTimer; lands the fish at zero remaining presses.
    /// </summary>
    public void OnCatchAttempt()
    {
        if (state == State.FishOnLine)
        {
            // Ignore held/auto-repeated inputs: require release between presses
            // and a minimum spacing so each press represents one full arm lift.
            if (reelAwaitingRelease) return;
            if (Time.unscaledTime - lastCountedReelTime < reelMinInterval) return;

            reelAwaitingRelease = true;
            lastCountedReelTime = Time.unscaledTime;
            PlaySfx(reelSfx); // one pump/reel SFX per counted press
            ReelPerformed?.Invoke();

            if (!hasStartedReeling)
            {
                hasStartedReeling = true;
                // First press switches from the idle timeout to the per-fish fight timer.
                // The tutorial has no fight timer, so the fish waits for the player.
                if (!tutorialActive)
                {
                    if (biteRoutine != null) StopCoroutine(biteRoutine);
                    biteRoutine = StartCoroutine(FightTimer(Mathf.Max(1f, currentFish.fightTimeSeconds)));
                }
            }

            reelPressesRemaining--;
            if (reelPressesRemaining > 0)
            {
                ShowText(tutorialActive
                    ? $"{tutorialReelText} ({reelPressesRemaining} left)"
                    : $"Reel it in! ({reelPressesRemaining})");
                return;
            }
            LandCatch();
        }
    }

    /// <summary>Confirm/dismiss the result screen (gated briefly after it appears so reel presses don't double-trigger).</summary>
    public void OnConfirm()
    {
        if (state != State.Result) return;

        // Reel and Confirm can be bound to the same key; ignore confirms
        // that arrive immediately after the result screen appears.
        if (Time.unscaledTime - resultEnteredAt < confirmGateTime) return;

        EndMinigame();
    }

    /// <summary>
    /// Force-ends the minigame from any active state (e.g. the player walked out of
    /// the trigger area). Fires Ended so external systems (rod, movement) reset.
    /// Silently ignored while Idle or when a result is already showing.
    /// </summary>
    public void CancelMinigame()
    {
        if (state == State.Idle || state == State.Result) return;

        EndMinigame();
    }

    #endregion

    #region Input wiring (call these from FishingInputReader, UI buttons, or tests)

    /// <summary>Starts the session: disables player movement, prompts for the hold-to-charge cast, moves to WaitForCast. Fires Started so the trigger equips the rod.</summary>
    public void StartMinigame()
    {
        if (IsPlaying) return;

        tutorialActive = forceTutorial || (tutorialOnFirstPlay && PlayerPrefs.GetInt(tutorialPrefsKey, 0) == 0);

        SetPlayerMovement(false);
        startedAt = Time.unscaledTime;
        ShowText(tutorialActive ? tutorialStartText : "hold this position to charge, and stop to cast");
        SetState(State.WaitForCast);

        PrepareBobberForSession();
        Started?.Invoke();
    }

    /// <summary>
    /// Session start: captures the bobber's home pose (for restore), disables
    /// physics on it, re-picks the rod tip one frame after the rod is picked up,
    /// and shows the bobber waiting at its home position.
    /// </summary>
    private void PrepareBobberForSession()
    {
        if (bobber == null) return;

        if (bobberHomeParent == null)
        {
            // Capture once (first session): the pose the bobber returns to and
            // the height that acts as the legacy water-surface fallback
            bobberHomeParent = bobber.parent;
            bobberHomeLocalPos = bobber.localPosition;
            bobberHomeLocalRot = bobber.localRotation;
            bobberHomeLocalScale = bobber.localScale;
            bobberLandingPos = castLandingPoint != null ? castLandingPoint.position : bobber.position;
        }

        DisableBobberPhysics();
        ResetBobberToHome();

        // Re-pick the rod tip next frame, when the rod is confirmed in the
        // player's hands (PickUp runs on the same Started event - order varies).
        if (tipRefreshRoutine != null) StopCoroutine(tipRefreshRoutine);
        tipRefreshRoutine = StartCoroutine(RefreshTipNextFrame());

        // Shown by RefreshTipNextFrame once the rod is held and the tip is live,
        // so the bobber never flashes at its old scene position.
        bobber.gameObject.SetActive(false);
    }

    /// <summary>Cast input down: starts charging the cast in WaitForCast (ignored for a brief gate after Start shares the same key press).</summary>
    public void OnCastInput()
    {
        if (state != State.WaitForCast) return;
        // Start and Cast share a key; ignore the same press that started the session
        if (Time.unscaledTime - startedAt < 0.05f) return;
        // Ignore repeat presses while a charge is already running, so another
        // input source cannot reset chargeStart and shorten the cast.
        if (chargingCast) return;

        chargingCast = true;
        chargeStart = Time.unscaledTime;
        PlaySfx(castChargeSfx); // cast start: charge begins
        CastChargeStarted?.Invoke();
        SetupCastMeter();
        if (castMeter != null) castMeter.gameObject.SetActive(true);
        if (castMeterBackground != null) castMeterBackground.gameObject.SetActive(true);
    }

    /// <summary>Cast input released: if charging, computes the normalized hold power, fires CastRequested(power), and enters the bobber-flight state until the bobber lands.</summary>
    public void OnCastRelease()
    {
        if (state != State.WaitForCast || !chargingCast) return;

        // Charge grows linearly to 1 at castMaxCharge and clamps while held longer
        float held = Time.unscaledTime - chargeStart;
        lastCastPower = Mathf.Clamp01(Mathf.Max(castMinPower, held / Mathf.Max(0.01f, castMaxCharge)));

        chargingCast = false;
        HideCastMeter();
        SetState(State.BobberInFlight);
        PlaySfx(castReleaseSfx); // whoosh as the bobber flies out
        CastRequested?.Invoke(lastCastPower);
        StartCastFlight(lastCastPower);

        // Safety: if the bobber never lands, auto-resume after the fallback time
        if (flightRoutine != null) StopCoroutine(flightRoutine);
        flightRoutine = StartCoroutine(BobberFlightFallback());

        // No separate "casting rod" phase: the charge WAS the cast. The session
        // moves on to WaitingForBite when FishSwimmingArea reports the bobber hit
        // the water via OnBobberLanded().
    }

    /// <summary>Per-frame update: charging meter, and holding the bobber at the rod tip pre-cast.</summary>
    private void Update()
    {
        if (chargingCast)
        {
            float power = Mathf.Clamp01((Time.unscaledTime - chargeStart) / Mathf.Max(0.01f, castMaxCharge));
            if (castMeter != null) castMeter.fillAmount = power;
        }

        HoldBobberOnRod();
    }

    /// <summary>New frame: stretch the fishing line between the rod and the bobber/fish.</summary>
    private void LateUpdate()
    {
        LateAssertPreCastHold();
        UpdateFishingLine();
    }

    /// <summary>
    /// Final word each frame (runs after every other writer - physics, animators,
    /// tracking drivers): while the uncast bobber should hang on the rod tip,
    /// snap it back there so nothing can drag it away/down between writes.
    /// </summary>
    private void LateAssertPreCastHold()
    {
        if (bobber == null || bobberVisible || castRoutine != null) return;
        if (!bobber.gameObject.activeSelf) return;
        if (rodTip == null) return;          // Update's hold keeps retrying the tip resolution

        // Always sit on the (animated) rod tip until the cast, even when the
        // bobber is parented under the rod: the rig animates a Tip bone, not
        // the rod root, so parenting alone does not track the charge pose.
        bobber.position = rodTip.position;
    }

    /// <summary>While the rod is out but not cast yet, keep the bobber at its launch point as it moves.</summary>
    private void HoldBobberOnRod()
    {
        if (bobber == null || bobberVisible || castRoutine != null) return;
        if (!bobber.gameObject.activeSelf)
        {
            hasLastBobberWrite = false;
            return;
        }

        // Rod tip not resolvable yet: retry the resolution (the rod handler may
        // only have finished finding its rod by now) but do NOT move the bobber
        // to a guessed position - leave it exactly where it is.
        if (rodTip == null)
        {
            ResolveRodTip();
            if (rodTip == null)
            {
                hasLastBobberWrite = false;
                return;
            }
        }

        // Track the animated tip every frame, whether or not the bobber is
        // parented under the rod (the rig animates a Tip bone, not the root).
        lastBobberWrite = rodTip.position;
        bobber.position = lastBobberWrite;
        hasLastBobberWrite = true;
    }

    /// <summary>
    /// Reel input routing: counts as an attempt when a fish is on the line,
    /// or cancels the whole session as "too early" while still waiting on a bite.
    /// </summary>
    public void OnReelInput()
    {
        if (state == State.FishOnLine)
        {
            OnCatchAttempt();
        }
        else if (state == State.WaitingForBite)
        {
            if (tutorialActive)
            {
                // Guaranteed tutorial: ignore early reels instead of cancelling.
                ShowText(tutorialCastText);
                return;
            }

            // Reeling too early - cancel the minigame
            if (biteRoutine != null)
            {
                StopCoroutine(biteRoutine);
                biteRoutine = null;
            }

            SetState(State.Result);
            resultEnteredAt = Time.unscaledTime;
            fishCaught = false;
            caughtFish = null;
            CurrentResult = new ResultData { fishCaught = false, fishName = null };

            // Visibly pull the bobber back to the rod tip while the text shows
            StartBobberReelBack();

            ShowTextFading("Too early! Reeling cancelled...");
            FishEscaped?.Invoke();

            if (resultRoutine != null) StopCoroutine(resultRoutine);
            resultRoutine = StartCoroutine(ResultTimeout());
        }
    }

    /// <summary>Convenience passthrough to OnConfirm; bound by FishingInputReader.</summary>
    public void OnConfirmInput()
    {
        OnConfirm();
    }

    #endregion

    #region Bobber & fishing line visuals

    /// <summary>Starts the cast flight: unparents the bobber and arcs it to the charge-scaled landing point.</summary>
    private void StartCastFlight(float power)
    {
        if (bobber == null) return;
        if (castRoutine != null || bobberVisible) return;

        // Re-pick the rod tip now that the rod is held (first resolution may have
        // been too early in scene load order to find the handler's rod)
        if (rodTip == null) ResolveRodTip();
        RefreshRodTipToFarEnd(); // pin the launch to the true (far-from-camera) tip of the held rod

        // Guarantees "thrown from where it visibly sits": when not riding the
        // rod by parenting, snap it onto the tip marker first, then launch from
        // its own (now correct) position.
        if (rodTip != null)
        {
            bobber.position = rodTip.position;
        }

        if (debugCasting)
        {
            string tipName = rodTip != null ? rodTip.name : "none";
            Vector3 tipPos = rodTip != null ? rodTip.position : Vector3.zero;
            string parented = BobberIsParentedToRod() ? "yes" : "no";
            Debug.Log($"[FishingMinigame] Launch: bobberAt={bobber.position:F2} rodTip={tipName} tipAt={tipPos:F2} parented={parented}");
        }

        if (floatRoutine != null)
        {
            StopCoroutine(floatRoutine);
            floatRoutine = null;
        }

        castRoutine = StartCoroutine(CastFlightRoutine(power));
    }

    /// <summary>Unparents the bobber and moves it along a simple arc into the water.</summary>
    private IEnumerator CastFlightRoutine(float power)
    {
        // The launch point is EXACTLY where the bobber visibly sits at release:
        // HoldBobberOnRod/riding keeps it at the rod tip, so the flight always
        // leaves from there - never from some independently-resolved spot.
        Vector3 start = bobber != null ? bobber.position : transform.position;

        if (bobberHomeParent != null && bobber.parent == bobberHomeParent)
        {
            bobber.SetParent(null, true); // world space for the flight
        }

        bobber.position = start; // snap to the launch point so it visibly leaves from there

        // Direction: aim along the player's facing (camera forward, flattened);
        // fall back to the rod-tip direction when no player camera is found
        Vector3 dir = (bobberLandingPos - start);
        Camera playerCam = GetPlayerCamera();
        if (aimBasedCast && playerCam != null)
        {
            Vector3 facing = playerCam.transform.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude >= 0.01f) dir = facing;
        }
        dir.y = 0f;
        dir = dir.sqrMagnitude >= 0.01f ? dir.normalized : (bobberLandingPos - start).normalized;

        // Distance is measured from the PLAYER, not the moving rod tip, so the
        // charged range stays consistent no matter how the rig/animation poses
        // the rod. The bobber still launches from the tip; only the target is
        // player-relative.
        Vector3 origin = GetCastDistanceOrigin(start);

        // Max distance: how far the cast ray can travel and still land inside
        // the swim area (auto-scales with the area's size), unless overridden
        float maxDist = maxCastDistance > 0f
            ? maxCastDistance
            : GetMaxCastDistance(origin, dir);

        // Charge scales the landing distance between the minimum and the max
        float landingDist = Mathf.Lerp(Mathf.Min(minCastDistance, maxDist), maxDist, power);

        // Never aim behind the launch point: at very low charge the rod tip can
        // already be farther than the requested distance, so keep the bobber
        // moving forward instead of flying backward into the player.
        float launchForward = Mathf.Max(0f, Vector3.Dot(start - origin, dir));
        landingDist = Mathf.Max(landingDist, launchForward + 0.1f);

        Vector3 end = origin + dir * landingDist;
        end.y = GetLandingHeight(end); // land on the actual water surface

        // Longer casts take longer in the air so the charge difference reads clearly
        float distRatio = maxDist > 0.01f ? Mathf.Clamp01(landingDist / maxDist) : 0f;
        float duration = Mathf.Max(0.1f, castFlightDuration * Mathf.Lerp(0.5f, 1f, distRatio));
        if (debugCasting)
        {
            Debug.Log($"[FishingMinigame] Cast: power={power:F2} start={start:F2} dir={dir:F2} dist={landingDist:F2}m max={maxDist:F2}m end={end:F2}");
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 pos = Vector3.Lerp(start, end, t);
            pos.y += Mathf.Sin(Mathf.PI * t) * castArcHeight;
            bobber.position = pos;
            bobber.rotation = Quaternion.Euler(0f, 0f, elapsed * 720f); // tumble through the air

            // Snap the landing pose if the minigame already moved on
            if (t >= 1f) break;
            yield return null;
        }

        bobber.position = end;
        bobber.rotation = Quaternion.identity;
        castRoutine = null;

        // Where this cast actually touched the water: the bobber bobs here and
        // hooked fish swim to this spot.
        bobberFloatPos = end;
        StartFloating();

        // The bobber has hit the water: move on to "Waiting for a fish..." and
        // send the fish that will bite over now (its arrival is the bite).
        OnBobberLanded();
        if (swimmingArea != null) swimmingArea.NotifyBobberLanded();
    }

    /// <summary>
    /// Landing height for a cast at world XZ "point": raycasts straight down
    /// onto waterSurfaceLayers (the water) when enabled; falls back to the
    /// bobber's scene placement height when the ray finds nothing.
    /// </summary>
    private float GetLandingHeight(Vector3 point)
    {
        if (raycastWaterSurface)
        {
            Vector3 top = point;
            FishSwimmingArea area = swimmingArea;
            BoxCollider boundsCol = area != null ? area.GetComponent<BoxCollider>() : null;
            if (boundsCol != null)
            {
                Vector3 center = area.AreaCenterWorld;
                Vector3 half = Vector3.Scale(boundsCol.size, area.transform.lossyScale) * 0.5f;
                top.y = center.y + Mathf.Abs(half.y) + 1f; // start just above the swim volume
            }
            else
            {
                top.y += 5f;
            }

            if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, 100f, waterSurfaceLayers, QueryTriggerInteraction.Collide))
            {
                return hit.point.y + waterSurfaceOffset;
            }
        }
        return bobberLandingPos.y + waterSurfaceOffset;
    }

    /// <summary>
    /// The player's camera: MainCamera first, then any camera under the Player tag.
    /// Camera.main fails when the camera isn't tagged "MainCamera", which used to
    /// silently disable aim-based casting.
    /// </summary>
    private Camera GetPlayerCamera()
    {
        if (Camera.main != null) return Camera.main;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Camera cam = player.GetComponentInChildren<Camera>();
            if (cam != null) return cam;
        }
        return null;
    }

    /// <summary>
    /// How far a horizontal cast ray from the rod tip can travel and still come
    /// down inside the swim area: the ray's exit distance from the area's world
    /// volume, minus the edge padding. Returns the fallback (distance to the
    /// legacy landing point) when no area exists or the ray misses it.
    /// </summary>
    private float GetMaxCastDistance(Vector3 start, Vector3 dir)
    {
        float fallback = (bobberLandingPos - start).magnitude;
        FishSwimmingArea area = swimmingArea;
        if (area == null) return fallback;

        BoxCollider areaBounds = area.GetComponent<BoxCollider>();
        if (areaBounds == null) return fallback;

        // World-space volume of the swim area
        Vector3 half = Vector3.Scale(areaBounds.size, area.transform.lossyScale) * 0.5f;
        Vector3 min = area.transform.TransformPoint(areaBounds.center) - half;
        Vector3 max = area.transform.TransformPoint(areaBounds.center) + half;

        // Slab method over the X and Z axes only: the landing height is the water
        // surface, so only the horizontal path needs to stay inside the area.
        float tExit = float.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            if (i == 1) continue; // skip Y

            float o = start[i], d = dir[i], lo = min[i], hi = max[i];
            if (Mathf.Abs(d) < 0.0001f)
            {
                if (o < lo || o > hi) return fallback; // pointing out of the area footprint
                continue;
            }
            float inverse = 1f / d;
            float tNear = (lo - o) * inverse;
            float tFar = (hi - o) * inverse;
            if (tNear > tFar)
            {
                float temp = tNear;
                tNear = tFar;
                tFar = temp;
            }
            if (tFar < tExit) tExit = tFar;
        }

        if (tExit <= 0f || float.IsInfinity(tExit)) return fallback;
        return Mathf.Max(0.1f, tExit - areaEdgePadding);
    }

    /// <summary>True when the bobber is parented somewhere under the rod's hierarchy (rides the rod on its own).</summary>
    private bool BobberIsParentedToRod()
    {
        return bobber != null && rodRoot != null && bobber.IsChildOf(rodRoot);
    }

    /// <summary>
    /// Stops physics from fighting the scripted bobber motion. The bobber's
    /// position is fully driven by this script (rod-tip hold, cast flight arc,
    /// water bobbing), so any Rigidbody on it is made kinematic.
    /// </summary>
    private void DisableBobberPhysics()
    {
        if (bobber == null) return;

        bobberBodies = bobber.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bobberBodies.Length; i++)
        {
            if (bobberBodies[i] == null || bobberBodies[i].isKinematic) continue;
            bobberBodies[i].isKinematic = true; // useGravity is ignored once kinematic
        }
    }

    /// <summary>Gentle up-down bobbing while the bobber waits in the water for a bite.</summary>
    private void StartFloating()
    {
        if (floatRoutine != null) StopCoroutine(floatRoutine);
        bobberVisible = true;
        floatRoutine = StartCoroutine(FloatRoutine());
    }

    /// <summary>
    /// Too-early reel: stops the bobbing and reels the bobber back from the water
    /// to the rod tip over reelBackDuration, then hides it (the line follows).
    /// </summary>
    private void StartBobberReelBack()
    {
        if (bobber == null || !bobber.gameObject.activeSelf) return;

        if (floatRoutine != null) StopCoroutine(floatRoutine); // freeze the bobbing during the pull
        floatRoutine = null;

        if (reelBackRoutine != null) StopCoroutine(reelBackRoutine);
        reelBackRoutine = StartCoroutine(BobberReelBackRoutine());
    }

    private IEnumerator BobberReelBackRoutine()
    {
        Vector3 from = bobber.position;

        float elapsed = 0f;
        while (elapsed < reelBackDuration &&
               bobber != null && bobber.gameObject.activeSelf &&
               state == State.Result)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, reelBackDuration));
            // Ease-in: the reel starts slow and accelerates into the rod tip
            bobber.position = Vector3.Lerp(from, GetCastStartPos(), Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        reelBackRoutine = null;
        HideBobber();
    }

    private IEnumerator FloatRoutine()
    {
        float elapsed = 0f;
        while (bobberVisible)
        {
            elapsed += Time.deltaTime;
            // Bob around the spot where this cast actually landed
            bobber.position = bobberFloatPos +
                new Vector3(
                    Mathf.Sin(elapsed * floatBobSpeed) * floatBobAmplitude,
                    Mathf.Sin(elapsed * floatBobSpeed * 2f) * floatBobAmplitude,
                    Mathf.Cos(elapsed * floatBobSpeed) * floatBobAmplitude);
            yield return null;
        }
        floatRoutine = null;
    }

    /// <summary>Returns the bobber to its rod pose from the scene setup.</summary>
    private void ResetBobberToHome()
    {
        if (bobberHomeParent != null)
        {
            bobber.SetParent(bobberHomeParent, false);
            bobber.localPosition = bobberHomeLocalPos;
            bobber.localRotation = bobberHomeLocalRot;
        }
        else
        {
            bobber.position = bobberLandingPos;
            bobber.rotation = Quaternion.identity;
        }
        // Restore the original scale on every reset. Without this, each cast bakes
        // the rod/camera world scale into the bobber's localScale and compounds it
        // (the rod rides a non-uniformly scaled camera), making it grow/flatten.
        bobber.localScale = bobberHomeLocalScale;
        bobberVisible = false;
    }

    /// <summary>Hides the bobber (session not running, catch/escape pulled the line in).</summary>
    private void HideBobber()
    {
        if (bobber == null) return;
        bobberVisible = false;
        if (castRoutine != null)
        {
            StopCoroutine(castRoutine);
            castRoutine = null;
        }
        if (floatRoutine != null)
        {
            StopCoroutine(floatRoutine);
            floatRoutine = null;
        }
        if (tipRefreshRoutine != null)
        {
            StopCoroutine(tipRefreshRoutine);
            tipRefreshRoutine = null;
        }
        bobber.gameObject.SetActive(false);
    }

    /// <summary>
    /// Finds the rod tip the cast launches from: explicit override, a child
    /// named "Tip", or the end of the rod's mesh, auto-marked with a child
    /// transform for later reuse.
    /// </summary>
    private void ResolveRodTip()
    {
        // Resolve the rod root first, even when a tip is assigned in the Inspector
        FishingRodHandler handler = FindAnyObjectByType<FishingRodHandler>();
        Transform rod = handler != null ? handler.RodTransform : null;
        if (rod == null)
        {
            rodTip = null; // fallback: casts use the camera front instead
            return;
        }
        rodRoot = rod;

        // An explicit Inspector override is authoritative; never move it
        if (rodTip != null)
        {
            hasAuthoredRodTip = true;
            return;
        }

        // Cache both mesh end points (used only for the no-authored-tip fallback)
        if (TryGetRodMeshEnds(rod, out rodEndLocalA, out rodEndLocalB))
        {
            hasRodMeshEnds = true;
        }

        // Prefer an authored tip node/bone from the rig (exact "Tip" first, then
        // any name containing "tip"). Rigged rods animate this bone, so it must
        // stay the tip marker; RefreshRodTipToFarEnd will not replace it.
        Transform namedTip = null;
        Transform looseTip = null;
        foreach (Transform child in rod.GetComponentsInChildren<Transform>(true))
        {
            if (child == rod) continue;
            string childName = child.name.ToLowerInvariant();
            if (childName == "tip")
            {
                namedTip = child;
                break;
            }
            if (looseTip == null && childName.Contains("tip")) looseTip = child;
        }
        if (namedTip != null || looseTip != null)
        {
            rodTip = namedTip != null ? namedTip : looseTip;
            hasAuthoredRodTip = true;
            return;
        }

        // No authored tip: create a marker at the rod mesh end farthest in front
        // of the camera (the handle is the end nearest the player).
        if (hasRodMeshEnds)
        {
            Vector3 worldA = rod.TransformPoint(rodEndLocalA);
            Vector3 worldB = rod.TransformPoint(rodEndLocalB);
            Vector3 best = PickTipEnd(worldA, worldB, GetPlayerCamera());

            GameObject tipGo = new GameObject("Tip");
            tipGo.transform.SetParent(rod, false);
            tipGo.transform.localPosition = rod.InverseTransformPoint(best);
            rodTip = tipGo.transform;
            hasAuthoredRodTip = false;
        }
        else
        {
            // Fallback: highest child of the rod (better than the pivot for most rods)
            Transform best = null;
            foreach (Transform child in rod)
            {
                if (best == null || child.position.y > best.position.y)
                {
                    best = child;
                }
            }
            rodTip = best != null ? best : rod;
            hasAuthoredRodTip = false;
        }
    }

    /// <summary>
    /// Picks the rod end that is farthest IN FRONT of the camera (largest depth
    /// along the view direction), which is the tip while the rod is held. Using
    /// view depth instead of 3D distance avoids picking the butt behind the player.
    /// </summary>
    private Vector3 PickTipEnd(Vector3 endA, Vector3 endB, Camera cam)
    {
        if (cam == null) return endA;
        Vector3 camPos = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        return Vector3.Dot(endA - camPos, forward) >= Vector3.Dot(endB - camPos, forward) ? endA : endB;
    }

    /// <summary>
    /// Finds the rod mesh's two end points (rod-local space) along its longest
    /// axis. Uses the UNION of every renderer's mesh in the rod hierarchy, so
    /// child parts (reel, guides) can never masquerade as the rod's length.
    /// Returns false when no mesh is available.
    /// </summary>
    private bool TryGetRodMeshEnds(Transform rod, out Vector3 endALocal, out Vector3 endBLocal)
    {
        endALocal = Vector3.zero;
        endBLocal = Vector3.zero;

        // Union of every renderer mesh, all expressed in the rod root's local space
        bool any = false;
        Vector3 localMin = Vector3.zero;
        Vector3 localMax = Vector3.zero;
        Renderer[] renderers = rod.GetComponentsInChildren<Renderer>();
        foreach (Renderer rend in renderers)
        {
            Mesh mesh = null;
            MeshFilter mf = rend.GetComponent<MeshFilter>();
            if (mf != null) mesh = mf.sharedMesh;
            SkinnedMeshRenderer smr = rend as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null) mesh = smr.sharedMesh;
            if (mesh == null) continue;

            Transform meshT = rend.transform;
            Bounds meshBounds = mesh.bounds;
            for (int i = 0; i < 8; i++) // every corner, scaled/rotated into rod space
            {
                Vector3 corner = meshBounds.center;
                corner.x += ((i & 1) == 0 ? -1f : 1f) * meshBounds.extents.x;
                corner.y += ((i & 2) == 0 ? -1f : 1f) * meshBounds.extents.y;
                corner.z += ((i & 4) == 0 ? -1f : 1f) * meshBounds.extents.z;
                Vector3 rodLocal = rod.InverseTransformPoint(meshT.TransformPoint(corner));
                if (!any)
                {
                    localMin = localMax = rodLocal;
                    any = true;
                }
                else
                {
                    localMin = Vector3.Min(localMin, rodLocal);
                    localMax = Vector3.Max(localMax, rodLocal);
                }
            }
        }
        if (!any) return false;

        // Longest axis of the combined rod extent (rod-local space) = its length
        Vector3 size = localMax - localMin;
        Vector3 center = (localMin + localMax) * 0.5f;
        int axis = 0;
        if (size.y >= size.x && size.y >= size.z) axis = 1;
        else if (size.z >= size.x && size.z >= size.y) axis = 2;

        endALocal = center;
        endALocal[axis] += size[axis] * 0.5f;
        endBLocal = center;
        endBLocal[axis] -= size[axis] * 0.5f;
        return true;
    }

    /// <summary>
    /// Re-picks the tip marker to the rod mesh end FARTHEST from the camera
    /// right now, so the cast launches from and the fish dangles from the
    /// correct (far) end of the rod while it is being held.
    /// </summary>
    public void RefreshRodTipToFarEnd()
    {
        // An authored tip (Inspector override or a "Tip" bone in the rig) is
        // authoritative and may be animated, so never replace or move it.
        if (hasAuthoredRodTip && rodTip != null) return;

        if (rodRoot == null)
        {
            ResolveRodTip();
            if (rodRoot == null) return;
            if (hasAuthoredRodTip && rodTip != null) return;
        }

        Camera cam = GetPlayerCamera();
        if (cam == null) return;

        // Exact mesh end points cached once; the "tip" is the end farthest in
        // front of the camera (the handle is nearest the player while holding
        // it), which is correct regardless of how the rod model's axes are
        // authored. Falls back to the world AABB far corner when no mesh was found.
        Vector3 best;
        if (hasRodMeshEnds)
        {
            Vector3 worldA = rodRoot.TransformPoint(rodEndLocalA);
            Vector3 worldB = rodRoot.TransformPoint(rodEndLocalB);
            best = PickTipEnd(worldA, worldB, cam);
        }
        else
        {
            // Fallback: world-AABB far corner over the UNION of every renderer
            // in the rod (a single child's bounds can sit below the player)
            Bounds b = default;
            bool any = false;
            foreach (Renderer rend in rodRoot.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = rend.bounds; any = true; }
                else b.Encapsulate(rend.bounds);
            }
            if (!any) return;
            best = b.center;
            float bestDepth = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center;
                corner.x += ((i & 1) == 0 ? -1f : 1f) * b.extents.x;
                corner.y += ((i & 2) == 0 ? -1f : 1f) * b.extents.y;
                corner.z += ((i & 4) == 0 ? -1f : 1f) * b.extents.z;
                float depth = Vector3.Dot(corner - cam.transform.position, cam.transform.forward);
                if (depth > bestDepth)
                {
                    bestDepth = depth;
                    best = corner;
                }
            }
        }

        // Ensure the tip marker is a child of the rod (create it if the rod
        // itself was used as the tip), then move it to the far end.
        if (rodTip == null || rodTip == rodRoot || rodTip.parent != rodRoot)
        {
            GameObject tipGo = new GameObject("Tip");
            tipGo.transform.SetParent(rodRoot, false);
            rodTip = tipGo.transform;
        }
        rodTip.position = best;
    }

    /// <summary>Re-picks the rod tip one frame after the session starts, then shows the bobber at the live tip.</summary>
    private IEnumerator RefreshTipNextFrame()
    {
        yield return null;
        RefreshRodTipToFarEnd();

        // The rod is held now (PickUp ran on the Started event): put the bobber
        // at the live/animatable tip and only then show it.
        if (bobber != null && !bobberVisible && state != State.Idle)
        {
            bobber.position = GetCastStartPos();
            bobber.gameObject.SetActive(true);
        }

        tipRefreshRoutine = null;
    }

    /// <summary>World position the cast launches from: the rod-parented bobber's own placed position, then the rod tip. The bobber is never glued to the camera.</summary>
    private Vector3 GetCastStartPos()
    {
        // A parented bobber launches from the live (animated) tip when we have it.
        if (bobber != null && !bobberVisible && BobberIsParentedToRod())
            return rodTip != null ? rodTip.position : bobber.position;

        // Otherwise use the tip marker: parented to the rod, set in rod-LOCAL
        // space so it stays on the rod's true tip in any held pose.
        if (rodTip != null) return rodTip.position;

        // No resolved tip yet: keep the bobber exactly where it is (its scene
        // placement) instead of guessing. Holds still; nothing drifts or fights.
        return bobber != null ? bobber.position : transform.position;
    }

    /// <summary>
    /// Origin used to measure cast range: the player's position (horizontal),
    /// so min/maxCastDistance stay stable even as the animated rod tip moves.
    /// Falls back to the launch point when no player is found.
    /// </summary>
    private Vector3 GetCastDistanceOrigin(Vector3 launchPoint)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return launchPoint;

        Vector3 origin = player.transform.position;
        origin.y = launchPoint.y; // only the horizontal distance matters for the cast
        return origin;
    }

    /// <summary>
    /// Builds the fishing line renderer (rod tip -> bobber/fish) when none is
    /// assigned: 2-point world-space line, black, with the configured width.
    /// </summary>
    private void BuildFishingLine()
    {
        if (fishingLine != null) return;

        GameObject go = new GameObject("FishingLine");
        go.transform.SetParent(transform, false);
        fishingLine = go.AddComponent<LineRenderer>();
        fishingLine.positionCount = 2;
        fishingLine.startWidth = lineWidth;
        fishingLine.endWidth = lineWidth;
        fishingLine.startColor = lineColor;
        fishingLine.endColor = lineColor;
        fishingLine.numCapVertices = 2;
        fishingLine.useWorldSpace = true;
        fishingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fishingLine.receiveShadows = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            Material material = new Material(shader) { color = lineColor };
            fishingLine.material = material;
        }
        fishingLine.enabled = false; // shown only while the bobber/fish is out
    }

    /// <summary>
    /// Keeps the fishing line stretched between the rod tip and the bobber's top
    /// (or, once the bobber is pulled in, the mouth of the fish on the line as it
    /// travels up and dangles from the rod). Visible while either is out.
    /// </summary>
    private void UpdateFishingLine()
    {
        if (fishingLine == null) return;

        bool bobberOut = bobber != null && bobber.gameObject.activeSelf;
        SwimmingFish activeFish = swimmingArea != null ? swimmingArea.ActiveFish : null;
        bool fishOnLine = state != State.Result && activeFish != null && activeFish.IsOnLine;
        bool show = bobberOut || fishOnLine;
        if (fishingLine.enabled != show) fishingLine.enabled = show;
        if (!show) return;

        // Lower endpoint: the bobber's top while it is out; otherwise the
        // hooked/caught fish's mouth (its bite contact point)
        Vector3 lower;
        if (bobberOut)
        {
            switch (bobberAnchor)
            {
                case LineBobberAnchor.BobberCenter:
                    lower = bobber.position;
                    break;
                case LineBobberAnchor.CustomOffset:
                    lower = bobber.TransformPoint(bobberAnchorOffset);
                    break;
                default: // TopOfModel
                    lower = bobber.position;
                    Renderer bobberRend = bobber.GetComponentInChildren<Renderer>();
                    if (bobberRend != null)
                    {
                        lower.y = bobberRend.bounds.max.y;
                    }
                    break;
            }
        }
        else if (!activeFish.TryGetMouthPoint(out lower))
        {
            // No renderer: fall back to the fish's center
            lower = activeFish.transform.position;
        }

        // Upper endpoint on the rod: tip marker (offset in the tip's local space
        // so it slides down/up along the rod you point the offset), or the cast start
        Vector3 tipPos = rodTip != null ? rodTip.position : GetCastStartPos();
        if (rodTip != null)
        {
            tipPos = rodTip.TransformPoint(rodTipAnchorOffset);
        }

        fishingLine.SetPosition(0, tipPos);
        fishingLine.SetPosition(1, lower);
    }

    #endregion

    /// <summary>
    /// Ends a bite attempt as an ESCAPE: stops timers, fills result data,
    /// shows the escape text, fires FishEscaped, and schedules the result timeout.
    /// </summary>
    private void ResolveCatch(bool caught, string escapeMessage = "Too early! Reeling cancelled...")
    {
        if (biteRoutine != null)
        {
            StopCoroutine(biteRoutine);
            biteRoutine = null;
        }

        fishCaught = caught;
        caughtFish = caught && currentFish != null ? currentFish.fishName : null;
        CurrentResult = new ResultData { fishCaught = caught, fishName = caughtFish };

        SetState(State.Result);
        resultEnteredAt = Time.unscaledTime;
        if (caught)
        {
            // Successful catches take the two-step path (see LandCatch / OnCaughtFishArrived)
            HideBobber();
            ShowCatchResult();
        }
        else
        {
            HideBobber();
            ShowTextFading(escapeMessage);
            FishEscaped?.Invoke();
        }

        if (resultRoutine != null) StopCoroutine(resultRoutine);
        resultRoutine = StartCoroutine(ResultTimeout());
    }

    /// <summary>The fish was landed with the final reel press: begin the caught fish's travel up the line to the rod tip.</summary>
    private void LandCatch()
    {
        if (biteRoutine != null)
        {
            StopCoroutine(biteRoutine);
            biteRoutine = null;
        }

        fishCaught = true;
        caughtFish = currentFish != null ? currentFish.fishName : "fish";
        CurrentResult = new ResultData { fishCaught = true, fishName = caughtFish };

        // The fish now swims up the line; the confirmation appears when it arrives
        SetState(State.FishTravelling);
        if (tutorialActive) ShowText(tutorialCaughtText);
        else HideUI(); // normal play: no "you reeled in the..." prompt
        PlaySfx(landSfx); // fish landed: reeling it up the line
        HideBobber(); // line pulled in; the fishing line now follows the fish's mouth

        // Safety: if the fish never reports arrival, show the confirmation anyway
        if (arrivalRoutine != null) StopCoroutine(arrivalRoutine);
        arrivalRoutine = StartCoroutine(CaughtArrivalFallback());

        // FishSwimmingArea hides the bobber and starts the fish's travel on this event
        FishCaught?.Invoke(caughtFish);
    }

    /// <summary>Signal: the caught fish reached the rod tip (SwimmingFish). Now show the catch confirmation.</summary>
    public void OnCaughtFishArrived()
    {
        if (state != State.FishTravelling) return;

        if (arrivalRoutine != null)
        {
            StopCoroutine(arrivalRoutine);
            arrivalRoutine = null;
        }

        ShowCatchResult();
    }

    /// <summary>Enters the Result state with the caught-fish confirmation and schedules the result timeout.</summary>
    private void ShowCatchResult()
    {
        SetState(State.Result);
        resultEnteredAt = Time.unscaledTime;
        ShowText(tutorialActive
            ? tutorialCompleteText
            : $"You caught a {caughtFish}!\nPress [Confirm] to continue");
        PlaySfx(confirmSfx); // confirmation jingle
        ResultShown?.Invoke();

        if (resultRoutine != null)
        {
            StopCoroutine(resultRoutine);
            resultRoutine = null;
        }

        if (tutorialActive)
        {
            // The tutorial waits for Confirm; it never auto-times-out.
            MarkTutorialComplete();
        }
        else
        {
            resultRoutine = StartCoroutine(ResultTimeout());
        }
    }

    /// <summary>Safety fallback: shows the confirmation even if the fish never reports arrival.</summary>
    private IEnumerator CaughtArrivalFallback()
    {
        yield return new WaitForSeconds(caughtArrivalFallback);
        arrivalRoutine = null;
        if (state == State.FishTravelling)
        {
            ShowCatchResult();
        }
    }

    /// <summary>Auto-confirms the result after fade-in + hold time; the session ends by itself if the player ignores it.</summary>
    private IEnumerator ResultTimeout()
    {
        yield return new WaitForSeconds(resultFadeIn + resultHold);
        if (state == State.Result)
        {
            EndMinigame();
        }
        resultRoutine = null;
    }

    /// <summary>
    /// Tears down the session: stops all timers, resets state/data to Idle,
    /// re-enables player movement via PlayerController, hides the UI, fires
    /// Ended (FishingTrigger puts the rod back on this event).
    /// </summary>
    private void EndMinigame()
    {
        StopWaitingSfx(); // looping waiting sound must not outlive the session

        if (resultRoutine != null)
        {
            StopCoroutine(resultRoutine);
            resultRoutine = null;
        }

        if (arrivalRoutine != null)
        {
            StopCoroutine(arrivalRoutine);
            arrivalRoutine = null;
        }

        if (biteRoutine != null)
        {
            StopCoroutine(biteRoutine);
            biteRoutine = null;
        }

        if (reelBackRoutine != null)
        {
            StopCoroutine(reelBackRoutine);
            reelBackRoutine = null;
        }

        if (flightRoutine != null)
        {
            StopCoroutine(flightRoutine);
            flightRoutine = null;
        }

        SetState(State.Idle);
        tutorialActive = false;
        CurrentResult = null;
        caughtFish = null;
        currentFish = null;
        reelAwaitingRelease = false;
        chargingCast = false;
        HideBobber();
        HideCastMeter();
        SetPlayerMovement(true);
        HideUI();
        Ended?.Invoke();
    }

    /// <summary>Enables/disables movement input while the session runs; used by StartMinigame and EndMinigame.</summary>
    private void SetPlayerMovement(bool enabled)
    {
        PlayerController player = PlayerController.Instance;
        if (player != null) player.InputEnabled = enabled;
    }

    /// <summary>Sets the current state machine state; single place to change it for future side-effects/debugging.</summary>
    private void SetState(State newState)
    {
        state = newState;
    }

    /// <summary>Records tutorial completion so future sessions only show the motion refreshers.</summary>
    private void MarkTutorialComplete()
    {
        if (string.IsNullOrEmpty(tutorialPrefsKey)) return;

        PlayerPrefs.SetInt(tutorialPrefsKey, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Clears the saved tutorial flag so the walkthrough plays again (Editor testing helper).</summary>
    [ContextMenu("Reset Fishing Tutorial")]
    private void ResetFishingTutorial()
    {
        if (!string.IsNullOrEmpty(tutorialPrefsKey)) PlayerPrefs.DeleteKey(tutorialPrefsKey);
        PlayerPrefs.Save();
        Debug.Log("[FishingMinigame] Fishing tutorial reset - it will play again next session.");
    }

    /// <summary>Marks the tutorial complete so the next session skips straight to normal play (Editor testing helper).</summary>
    [ContextMenu("Skip Fishing Tutorial")]
    private void SkipFishingTutorial()
    {
        MarkTutorialComplete();
        Debug.Log("[FishingMinigame] Fishing tutorial marked complete - it will be skipped next session.");
    }

    #region UI

    /// <summary>Configures the cast meter image as a bottom-to-top vertical fill once (safe to call each charge).</summary>
    private void SetupCastMeter()
    {
        if (castMeter == null) return;
        // Draw order: the empty frame renders beneath, the filled meter on top
        // with fillAmount revealing only the charged bottom portion.
        if (castMeterBackground != null &&
            castMeter.transform.GetSiblingIndex() < castMeterBackground.transform.GetSiblingIndex())
        {
            castMeter.transform.SetSiblingIndex(castMeterBackground.transform.GetSiblingIndex());
        }
        castMeter.type = Image.Type.Filled;
        castMeter.fillMethod = Image.FillMethod.Vertical;
        castMeter.fillOrigin = (int)Image.OriginVertical.Bottom;
        castMeter.fillAmount = 0f;
    }

    /// <summary>Hides the cast meter (if assigned). No-op otherwise.</summary>
    private void HideCastMeter()
    {
        if (castMeter != null) castMeter.gameObject.SetActive(false);
        if (castMeterBackground != null) castMeterBackground.gameObject.SetActive(false);
    }

    /// <summary>Shows the status canvas with the message at full opacity (instant, for prompts).</summary>
    private void ShowText(string message)
    {
        if (uiCanvas != null) uiCanvas.SetActive(true);
        if (textFader != null) textFader.alpha = 1f;
        if (uiText != null) uiText.text = message;
    }

    /// <summary>Shows the message with a fade-in via the FadeIn component (results/escapes), over resultFadeIn seconds.</summary>
    private void ShowTextFading(string message)
    {
        if (uiCanvas != null) uiCanvas.SetActive(true);
        if (uiText != null) uiText.text = message;
        if (textFader == null) return;

        textFader.alpha = 0f;
        FadeIn fadeIn = uiText.GetComponent<FadeIn>();
        if (fadeIn == null) fadeIn = uiText.gameObject.AddComponent<FadeIn>();
        fadeIn.Begin(resultFadeIn);
    }

    /// <summary>Deactivates the status canvas between sessions.</summary>
    private void HideUI()
    {
        if (uiCanvas != null) uiCanvas.SetActive(false);
    }

    /// <summary>Ensures the status text has a CanvasGroup used to fade it; used by ShowText/ShowTextFading.</summary>
    private void EnsureTextFader()
    {
        if (uiText != null && textFader == null)
        {
            textFader = uiText.GetComponent<CanvasGroup>();
            if (textFader == null) textFader = uiText.gameObject.AddComponent<CanvasGroup>();
        }
    }

    /// <summary>Builds a fallback status canvas and text at runtime when none are assigned in the Inspector.</summary>
    private void BuildDefaultUI()
    {
        if (uiCanvas == null)
        {
            GameObject canvasGo = new GameObject("FishingMinigameUI");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            uiCanvas = canvasGo;
        }

        if (uiText == null)
        {
            GameObject textGo = new GameObject("FishingStatusText");
            textGo.transform.SetParent(uiCanvas.transform, false);
            uiText = textGo.AddComponent<Text>();
            uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiText.fontSize = 32;
            uiText.alignment = TextAnchor.LowerCenter;
            uiText.color = Color.white;

            RectTransform rt = uiText.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(800f, 120f);
            rt.anchoredPosition = new Vector2(0f, 60f);

            Outline outline = textGo.AddComponent<Outline>();
            outline.effectColor = Color.black;
        }

        EnsureTextFader();
    }

    #endregion

    #region Sound FX helpers

    /// <summary>Lazily builds the shared 2D SFX source (one-shot playback).</summary>
    private AudioSource SfxSource()
    {
        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f; // 2D: audible regardless of listener/camera placement
        }
        return sfxSource;
    }

    /// <summary>Plays a one-shot SFX (no-op when the clip slot is empty).</summary>
    private void PlaySfx(AudioClip clip)
    {
        if (clip == null) return;
        SfxSource().PlayOneShot(clip, sfxVolume);
    }

    /// <summary>Starts the looped waiting sound (no-op when the clip slot is empty or already playing it).</summary>
    private void PlayWaitingSfx()
    {
        if (waitingSfx == null) return;
        if (waitingSource == null)
        {
            waitingSource = gameObject.AddComponent<AudioSource>();
            waitingSource.playOnAwake = false;
            waitingSource.loop = true;
            waitingSource.spatialBlend = 0f;
        }
        if (waitingSource.clip == waitingSfx && waitingSource.isPlaying) return;
        waitingSource.clip = waitingSfx;
        waitingSource.volume = sfxVolume;
        waitingSource.Play();
    }

    /// <summary>Stops (and clears) the looped waiting sound.</summary>
    private void StopWaitingSfx()
    {
        if (waitingSource == null || !waitingSource.isPlaying) return;
        waitingSource.Stop();
        waitingSource.clip = null;
    }

    #endregion
}