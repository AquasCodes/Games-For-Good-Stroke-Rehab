using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Animation/event-driven fishing minigame state machine.
/// External systems (rod/bobber animations, motion controls) drive it via
/// OnCast / OnFishOnLine / OnCatchAttempt / OnConfirm, or subscribe to its
/// events (OnStarted, OnCastRequested, OnBiteStarted, OnFishCaught, OnFishEscaped, OnEnded).
/// No internal countdowns - the environment signals when a fish bites and leaves.
/// </summary>
public class FishingMinigame : MonoBehaviour
{
    private enum State
    {
        Idle,
        PromptStart,      // player in trigger, waiting for Start input
        WaitForCast,      // waiting for cast input
        Casting,          // cast animation playing
        WaitingForBite,   // bobber in water, waiting for OnFishOnLine signal
        FishOnLine,       // fish biting, waiting for catch attempt input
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

    [Header("Reel Press Requirements")]
    // Min seconds between counted reel presses (prevents rapid-fire spam)
    [Tooltip("Seconds required between counted reel presses (arm must come back down and up).")]
    [SerializeField] private float reelMinInterval = 0.25f;

    // Seconds a hooked fish breaks off if the player never starts reeling
    [Tooltip("Seconds after a fish bites before it breaks off if the player never starts reeling.")]
    [SerializeField] private float biteIdleBreakOff = 3f;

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

    private State state = State.Idle;       // current minigame phase (see enum above)
    private CanvasGroup textFader;          // fades the status text via alpha
    private bool fishCaught;                // last result: true if the fish was landed
    private string caughtFish;              // name of the last caught fish (null if escaped)
    private Fish currentFish;               // the hooked/just-landed fish, null while idle
    private int reelPressesRemaining;       // presses left to land the hooked fish
    private bool hasStartedReeling;         // whether the first press has been counted this bite
    private bool reelAwaitingRelease;       // waiting for reel release before counting the next press
    private float lastCountedReelTime = -999f; // time of the last counted press (reel interval check)
    private Coroutine castRoutine;          // running CastFallback coroutine, if any
    private Coroutine biteRoutine;          // running bite/idle/fight timer coroutine, if any
    private Coroutine resultRoutine;        // running ResultTimeout coroutine, if any
    private float resultEnteredAt;          // time the result screen appeared (confirm gate)
    private bool chargingCast;              // true while the hold-to-charge cast input is held
    private float chargeStart;              // unscaled time the cast input went down (charge start)
    private float lastCastPower = 0f;       // normalized power (0-1) of the last released cast
    private float startedAt;                // unscaled time StartMinigame ran (same-press cast gate)

    public bool IsPlaying => state != State.Idle;

    public event Action Started;
    /// <summary>Raised when the player releases the cast input; the 0-1 argument is the hold charge (cast distance).</summary>
    public event Action<float> CastRequested;
    /// <summary>Raised once when the cast animation finishes and the bobber lands; use for bobber/line visuals.</summary>
    public event Action CastCompleted;
    public event Action BiteStarted;
    public event Action<string> FishCaught;
    public event Action FishEscaped;
    public event Action Ended;

    public string CaughtFish => caughtFish;
    public bool LastFishCaught => fishCaught;
    /// <summary>The fish currently hooked (or just caught); null while idle. Use its modelPrefab/texture to update displays.</summary>
    public Fish CurrentFish => currentFish;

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
    }

    private void Start()
    {
        if (uiCanvas == null || uiText == null)
        {
            BuildDefaultUI();
        }
        HideUI();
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
        reelPressesRemaining = Mathf.Max(1, currentFish.requiredPresses);
        reelAwaitingRelease = false;
        hasStartedReeling = false;
        ShowText($"Fish on! A {currentFish.fishName} took the bait!\nReel it in! ({reelPressesRemaining})");
        BiteStarted?.Invoke();

        if (biteRoutine != null) StopCoroutine(biteRoutine);
        // 3s idle timeout until the player starts reeling; then the per-fish fight timer
        // (started on first press) governs landing it.
        biteRoutine = StartCoroutine(IdleBreakOffTimer());
    }

    /// <summary>Signal that the fish got away (e.g. bobber script decides, or catch window passed).</summary>
    /// <summary>Signal: the fish got away (bobber script or catch window passed). Resolves the catch as failed.</summary>
    public void OnFishEscaped()
    {
        if (state != State.FishOnLine && state != State.WaitingForBite) return;

        ResolveCatch(false);
    }

    /// <summary>Signal: cast animation finished (from animation event or fallback). Switches to waiting for the fish to attach to the bobber.</summary>
    public void OnCastComplete()
    {
        if (state != State.Casting) return;

        SetState(State.WaitingForBite);
        ShowText("Waiting for a fish...");
        CastRequested?.Invoke(lastCastPower);
        CastCompleted?.Invoke();

        // No bite timer here: the bite comes only from the swimming fish
        // attaching itself to the bobber (FishSwimmingArea -> NotifyHooked ->
        // OnFishOnLine). The wait lasts as long as the fish needs to arrive.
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

            if (!hasStartedReeling)
            {
                hasStartedReeling = true;
                // First press switches from the idle timeout to the per-fish fight timer.
                if (biteRoutine != null) StopCoroutine(biteRoutine);
                biteRoutine = StartCoroutine(FightTimer(Mathf.Max(1f, currentFish.fightTimeSeconds)));
            }

            reelPressesRemaining--;
            if (reelPressesRemaining > 0)
            {
                ShowText($"Reel it in! ({reelPressesRemaining})");
                return;
            }
            ResolveCatch(true);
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

        SetPlayerMovement(false);
        startedAt = Time.unscaledTime;
        ShowText("Hold [Cast] to charge your cast\nRelease to cast");
        SetState(State.WaitForCast);
        Started?.Invoke();
    }

    /// <summary>Cast input down: starts charging the cast in WaitForCast (ignored for a brief gate after Start shares the same key press).</summary>
    public void OnCastInput()
    {
        if (state != State.WaitForCast) return;
        // Start and Cast share a key; ignore the same press that started the session
        if (Time.unscaledTime - startedAt < 0.05f) return;

        chargingCast = true;
        chargeStart = Time.unscaledTime;
        SetupCastMeter();
        if (castMeter != null) castMeter.gameObject.SetActive(true);
        if (castMeter == null) ShowText("Charging cast... 0%");
    }

    /// <summary>Cast input released: if charging, computes the normalized hold power, fires CastRequested(power), and starts the fallback timer in case no animation signals OnCastComplete.</summary>
    public void OnCastRelease()
    {
        if (state != State.WaitForCast || !chargingCast) return;

        // Charge grows linearly to 1 at castMaxCharge and clamps while held longer
        float held = Time.unscaledTime - chargeStart;
        lastCastPower = Mathf.Clamp01(Mathf.Max(castMinPower, held / Mathf.Max(0.01f, castMaxCharge)));

        chargingCast = false;
        HideCastMeter();
        SetState(State.Casting);
        ShowText("Casting rod...");
        CastRequested?.Invoke(lastCastPower);

        if (castRoutine != null) StopCoroutine(castRoutine);
        castRoutine = StartCoroutine(CastFallback());
    }

    /// <summary>Per-frame charge update: keeps the meter fill and (fallback) % text in sync while the cast is being charged.</summary>
    private void Update()
    {
        if (!chargingCast) return;

        float power = Mathf.Clamp01((Time.unscaledTime - chargeStart) / Mathf.Max(0.01f, castMaxCharge));
        if (castMeter != null) castMeter.fillAmount = power;
        if (castMeter == null) ShowText($"Charging cast... {Mathf.RoundToInt(power * 100f)}%");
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

    /// <summary>Debug fallback: auto-completes the cast if nothing signals OnCastComplete within 2s.</summary>
    private IEnumerator CastFallback()
    {
        // If a bobber animation never signals OnCastComplete, auto-complete after 2 seconds (debug only).
        yield return new WaitForSeconds(2f);
        if (state == State.Casting)
        {
            OnCastComplete();
        }
        castRoutine = null;
    }

    /// <summary>
    /// Ends a bite attempt: stops both timers, fills result data (fishCaught,
    /// caughtFish, CurrentResult), shows caught/escape text, fires FishCaught or
    /// FishEscaped, and schedules the result timeout.
    /// </summary>
    private void ResolveCatch(bool caught, string escapeMessage = "Too early! Reeling cancelled...")
    {
        if (castRoutine != null)
        {
            StopCoroutine(castRoutine);
            castRoutine = null;
        }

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
            ShowText($"You caught a {caughtFish}!\nPress [Confirm] to continue");
            FishCaught?.Invoke(caughtFish);
        }
        else
        {
            ShowTextFading(escapeMessage);
            FishEscaped?.Invoke();
        }

        if (resultRoutine != null) StopCoroutine(resultRoutine);
        resultRoutine = StartCoroutine(ResultTimeout());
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
        if (resultRoutine != null)
        {
            StopCoroutine(resultRoutine);
            resultRoutine = null;
        }

        if (biteRoutine != null)
        {
            StopCoroutine(biteRoutine);
            biteRoutine = null;
        }

        SetState(State.Idle);
        CurrentResult = null;
        caughtFish = null;
        currentFish = null;
        reelAwaitingRelease = false;
        chargingCast = false;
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

    #region UI

    /// <summary>Configures the cast meter image as a bottom-to-top vertical fill once (safe to call each charge).</summary>
    private void SetupCastMeter()
    {
        if (castMeter == null) return;
        castMeter.type = Image.Type.Filled;
        castMeter.fillMethod = Image.FillMethod.Vertical;
        castMeter.fillOrigin = (int)Image.OriginVertical.Bottom;
        castMeter.fillAmount = 0f;
    }

    /// <summary>Hides the cast meter (if assigned). No-op otherwise.</summary>
    private void HideCastMeter()
    {
        if (castMeter != null) castMeter.gameObject.SetActive(false);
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
}