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

    [Header("Reel Press Requirements")]
    [Tooltip("Seconds required between counted reel presses (arm must come back down and up).")]
    [SerializeField] private float reelMinInterval = 0.25f;

    [Tooltip("Seconds after a fish bites before it breaks off if the player never starts reeling.")]
    [SerializeField] private float biteIdleBreakOff = 3f;

    [Header("Bite Timing (debug, until Fish script exists)")]
    [Tooltip("Min seconds after cast completes before a fish bites.")]
    [SerializeField] private float biteMinWait = 5f;
    [Tooltip("Max seconds after cast completes before a fish bites.")]
    [SerializeField] private float biteMaxWait = 15f;
    [Header("Fish Pool")]
    [Tooltip("Fish species available here; one is picked uniformly when a bite starts. Create assets via Assets > Create > Fish.")]
    [SerializeField] private Fish[] fishPool = { };

    [Tooltip("When the pool is empty, fish are generated at runtime with randomized stats instead.")]
    [SerializeField] private bool generateFishIfPoolEmpty = true;

    [Header("UI")]
    [SerializeField] private GameObject uiCanvas;
    [SerializeField] private Text uiText;

    [Header("Result Text Fade")]
    [Tooltip("Seconds the result text takes to fade in.")]
    [SerializeField] private float resultFadeIn = 0.8f;
    [Tooltip("Seconds after fade-in completes before the result times out / confirms itself.")]
    [SerializeField] private float resultHold = 3f;
    [Tooltip("Confirms within this many seconds of the result appearing are ignored (prevents one key press triggering reel + confirm).")]
    [SerializeField] private float confirmGateTime = 0.4f;

    private State state = State.Idle;
    private CanvasGroup textFader;
    private bool fishCaught;
    private string caughtFish;
    private Fish currentFish;
    private int reelPressesRemaining;
    private bool hasStartedReeling;
    private bool reelAwaitingRelease;
    private float lastCountedReelTime = -999f;
    private Coroutine castRoutine;
    private Coroutine biteRoutine;
    private Coroutine resultRoutine;
    private float resultEnteredAt;

    public bool IsPlaying => state != State.Idle;

    public event Action Started;
    public event Action CastRequested;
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

    /// <summary>Signal to the minigame that a fish is on the line (triggered by bobber animation/timeout script).</summary>
    public void OnFishOnLine()
    {
        if (state != State.WaitingForBite) return;

        if (currentFish == null)
        {
            // External bite signal with no fish pre-picked (e.g. called outside BiteTimer); pick now.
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
    public void OnFishEscaped()
    {
        if (state != State.FishOnLine && state != State.WaitingForBite) return;

        ResolveCatch(false);
    }

    /// <summary>Signal that the cast animation finished; minigame now waits for a bite.</summary>
    public void OnCastComplete()
    {
        if (state != State.Casting) return;

        SetState(State.WaitingForBite);
        ShowText("Waiting for a fish...");
        CastRequested?.Invoke();

        if (biteRoutine != null) StopCoroutine(biteRoutine);
        biteRoutine = StartCoroutine(BiteTimer());
    }

    private IEnumerator BiteTimer()
    {
        Fish fish = PickFish();
        // Use the fish's own bite time when available (it is the "time to get on the hook");
        // fall back to min/max waits so a generic pool without per-fish times still behaves.
        float wait = fish != null && fish.biteTimeSeconds > 0f
            ? fish.biteTimeSeconds
            : UnityEngine.Random.Range(biteMinWait, biteMaxWait);
        yield return new WaitForSeconds(wait);
        biteRoutine = null;
        if (state == State.WaitingForBite)
        {
            currentFish = fish;
            OnFishOnLine();
        }
    }

    /// <summary>Picks the fish that bites: uniformly from the pool, or generates a random one.</summary>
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

    /// <summary>Runtime random fish generation hook - customize stat ranges here or replace later.</summary>
    private Fish GenerateRandomFish()
    {
        Fish fish = ScriptableObject.CreateInstance<Fish>();
        fish.fishName = $"Mystery Fish #{UnityEngine.Random.Range(100, 1000)}";
        fish.biteTimeSeconds = UnityEngine.Random.Range(biteMinWait, biteMaxWait);
        fish.fightTimeSeconds = UnityEngine.Random.Range(4f, 6f);
        fish.requiredPresses = UnityEngine.Random.Range(6, 11);
        return fish;
    }

    private IEnumerator IdleBreakOffTimer()
    {
        yield return new WaitForSeconds(biteIdleBreakOff);
        biteRoutine = null;
        if (state == State.FishOnLine && !hasStartedReeling)
        {
            ResolveCatch(false, $"The {currentFish?.fishName ?? "fish"} broke off the line...");
        }
    }

    private IEnumerator FightTimer(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        biteRoutine = null;
        if (state == State.FishOnLine)
        {
            ResolveCatch(false, $"The {currentFish?.fishName ?? "fish"} broke off the line...");
        }
    }

    /// <summary>The player released the reel input (needed between presses so holding doesn't count).</summary>
    public void OnReelRelease()
    {
        reelAwaitingRelease = false;
    }

    /// <summary>The player performed the catch action while a fish was on the line.</summary>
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

    /// <summary>The player confirmed / dismissed the result.</summary>
    public void OnConfirm()
    {
        if (state != State.Result) return;

        // Reel and Confirm can be bound to the same key; ignore confirms
        // that arrive immediately after the result screen appears.
        if (Time.unscaledTime - resultEnteredAt < confirmGateTime) return;

        EndMinigame();
    }

    /// <summary>
    /// Force-ends the minigame from any state (e.g. the player walked out of
    /// the trigger area). Fires Ended so external systems (rod, movement) reset.
    /// </summary>
    public void CancelMinigame()
    {
        if (state == State.Idle || state == State.Result) return;

        EndMinigame();
    }

    #endregion

    #region Input wiring (call these from FishingInputReader, UI buttons, or tests)

    public void StartMinigame()
    {
        if (IsPlaying) return;

        SetPlayerMovement(false);
        ShowText("Press [Cast] to cast the rod");
        SetState(State.WaitForCast);
        Started?.Invoke();
    }

    public void OnCastInput()
    {
        if (state != State.WaitForCast) return;

        SetState(State.Casting);
        ShowText("Casting rod...");
        CastRequested?.Invoke();

        if (castRoutine != null) StopCoroutine(castRoutine);
        castRoutine = StartCoroutine(CastFallback());
    }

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

    public void OnConfirmInput()
    {
        OnConfirm();
    }

    #endregion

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

    private IEnumerator ResultTimeout()
    {
        yield return new WaitForSeconds(resultFadeIn + resultHold);
        if (state == State.Result)
        {
            EndMinigame();
        }
        resultRoutine = null;
    }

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
        SetPlayerMovement(true);
        HideUI();
        Ended?.Invoke();
    }

    private void SetPlayerMovement(bool enabled)
    {
        PlayerController player = PlayerController.Instance;
        if (player != null) player.InputEnabled = enabled;
    }

    private void SetState(State newState)
    {
        state = newState;
    }

    #region UI

    private void ShowText(string message)
    {
        if (uiCanvas != null) uiCanvas.SetActive(true);
        if (textFader != null) textFader.alpha = 1f;
        if (uiText != null) uiText.text = message;
    }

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

    private void HideUI()
    {
        if (uiCanvas != null) uiCanvas.SetActive(false);
    }

    private void EnsureTextFader()
    {
        if (uiText != null && textFader == null)
        {
            textFader = uiText.GetComponent<CanvasGroup>();
            if (textFader == null) textFader = uiText.gameObject.AddComponent<CanvasGroup>();
        }
    }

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