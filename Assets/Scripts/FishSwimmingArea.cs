using System.Collections;
using UnityEngine;

/// <summary>
/// Populates a BoxCollider area with 3-5 fish that swim around to imitate a
/// fishing spot. Pairs with the FishingMinigame: when a bite starts one fish
/// swims up to the bobber and hooks itself to the line; on a successful catch
/// it reels up the line and is shown in front of the player; on an escape it
/// swims back into the area. Attach to the FishSwimmingArea object.
/// </summary>
public class FishSwimmingArea : MonoBehaviour
{
    [Header("Fish Pool")]
    // Species whose modelPrefab get spawned here; must match the minigame's pool
    [Tooltip("Fish species spawned in this area. Each needs a modelPrefab set.")]
    [SerializeField] private Fish[] fishPool = { };

    // Min/max fish alive in the area at once
    [Tooltip("Min/max fish swimming in the area at once.")]
    [SerializeField] private int minFish = 3;
    [SerializeField] private int maxFish = 5;

    [Header("Swimming")]
    // Normal wandering speed
    [Tooltip("Speed fish wander around the area.")]
    [SerializeField] private float swimSpeed = 1.5f;
    // How fast fish rotate toward their wander target
    [Tooltip("Turn rate (degrees/sec) while wandering.")]
    [SerializeField] private float turnSpeed = 90f;
    // Delay between picking a new wander point (min/max seconds)
    [Tooltip("Seconds between picking a new wander target (min, max).")]
    [SerializeField] private Vector2 wanderPointInterval = new Vector2(2f, 5f);

    [Header("Hook & Catch")]
    // Where the hooking fish swims to and attaches (auto-found by name "Bobber")
    [Tooltip("The bobber the hooked fish swims to and attaches to. Auto-found by name 'Bobber' if empty.")]
    [SerializeField] private Transform bobber;
    // Speed of a fish swimming toward the bobber once hooked
    [Tooltip("Speed the biting fish swims to the bobber once hooked/fighting (fast).")]
    [SerializeField] private float hookSwimSpeed = 6f;
    // Slow, cautious approach speed of a curious fish closing in on the bobber
    [Tooltip("Slow approach speed of the fish navigating to the bobber before the bite.")]
    [SerializeField] private float approachSpeed = 1.2f;
    // Seconds the caught fish takes to reel up the line to the camera
    [Tooltip("Seconds the catch animation takes to reel the fish up to the camera.")]
    [SerializeField] private float catchReelDuration = 1.5f;
    // Where the caught fish hovers relative to the camera while shown
    [Tooltip("Camera-space position the caught fish is shown at (x/y/z meters).")]
    [SerializeField] private Vector3 caughtShowOffset = new Vector3(0f, -0.1f, 0.9f);
    // Seconds the caught fish stays on screen before returning
    [Tooltip("Seconds the caught fish stays on screen (or until the result is confirmed).")]
    [SerializeField] private float caughtShowDuration = 4f;

    [Header("Bobber Cast")]
    // Seconds the bobber takes to fly from the rod tip into the water
    [Tooltip("Seconds the bobber takes to fly from the rod into the water.")]
    [SerializeField] private float castFlightDuration = 1.2f;
    // Height of the bobber's arc above the straight line from rod to landing point
    [Tooltip("Extra height (meters) of the bobber's cast arc.")]
    [SerializeField] private float castArcHeight = 1.5f;
    // Point where the bobber lands (auto-captured from the bobber's scene position)
    [Tooltip("Where the bobber lands in the water. Auto-captured from the bobber's scene position if empty.")]
    [SerializeField] private Transform castLandingPoint;
    // Rod tip the cast flies from (falls back to the rod, then the player camera)
    [Tooltip("Rod tip the cast flies from. Auto-found via the FishingRodHandler's rod if empty.")]
    [SerializeField] private Transform rodTip;
    // Bob amplitude while the bobber floats on the water
    [Tooltip("How far the bobber bobs up and down while floating after landing.")]
    [SerializeField] private float floatBobAmplitude = 0.05f;
    [Tooltip("Bobbing speed while the bobber floats.")]
    [SerializeField] private float floatBobSpeed = 1.5f;
    // Interest delay fallback when the fish species has no bite time set
    [Tooltip("Interest delay (seconds) fallback when the fish species' bite time is 0 (min, max).")]
    [SerializeField] private Vector2 fallbackInterestDelay = new Vector2(5f, 12f);

    private BoxCollider areaBounds;         // volume fish swim inside
    private FishingMinigame minigame;       // events drive the hook/catch sequence
    private System.Collections.Generic.List<SwimmingFish> fish =
        new System.Collections.Generic.List<SwimmingFish>();
    private SwimmingFish activeFish;        // fish currently hooked/displayed
    private Transform bobberHomeParent;     // what the bobber is parented to before the cast (e.g. the rod)
    private Vector3 bobberHomeLocalPos;     // bobber's original local pose, restored when the line comes back in
    private Quaternion bobberHomeLocalRot;
    private Vector3 bobberLandingPos;       // world position the bobber lands at
    private Coroutine castRoutine;          // running cast flight coroutine, if any
    private Coroutine floatRoutine;         // running floating-bob coroutine, if any
    private bool bobberVisible;             // true while the bobber is landed and floating

    private void Awake()
    {
        areaBounds = GetComponent<BoxCollider>();
        if (areaBounds == null)
        {
            Debug.LogWarning("[FishSwimmingArea] No BoxCollider found - fish have no swim volume.");
        }
    }

    private void Start()
    {
        if (bobber == null)
        {
            GameObject found = GameObject.Find("Bobber");
            if (found != null) bobber = found.transform;
            else Debug.LogWarning("[FishSwimmingArea] No bobber assigned or found by name 'Bobber' - hooked fish will attach to the area center.");
        }

        if (bobber != null)
        {
            // Remember the scene placement: it is both the landing spot and the
            // pose the bobber snaps back to on the rod when the line comes in.
            bobberHomeParent = bobber.parent;
            bobberHomeLocalPos = bobber.localPosition;
            bobberHomeLocalRot = bobber.localRotation;
            bobberLandingPos = castLandingPoint != null
                ? castLandingPoint.position
                : bobber.position;

            HideBobber(); // hidden until the player casts
        }

        minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame != null)
        {
            minigame.Started += OnMinigameStarted;
            minigame.CastRequested += OnCastRequested;
            minigame.CastCompleted += OnCastCompleted;
            minigame.BiteStarted += OnBiteStarted;
            minigame.FishCaught += OnFishCaught;
            minigame.FishEscaped += OnFishEscaped;
            minigame.Ended += OnMinigameEnded;
        }
        else
        {
            Debug.LogWarning("[FishSwimmingArea] No FishingMinigame found - fish will only wander.");
        }

        ResolveRodTip();
        SpawnFish();
    }

    /// <summary>Finds the rod tip the cast launches from: explicit override, a child named "Tip", or the rod from the FishingRodHandler.</summary>
    private void ResolveRodTip()
    {
        if (rodTip != null) return;

        FishingRodHandler handler = FindAnyObjectByType<FishingRodHandler>();
        Transform rod = handler != null ? handler.RodTransform : null;

        if (rod != null)
        {
            // Prefer a child explicitly named like a tip (highest child as fallback)
            Transform best = null;
            foreach (Transform child in rod.GetComponentsInChildren<Transform>())
            {
                if (child == rod) continue;
                if (child.name.ToLower().Contains("tip"))
                {
                    best = child;
                    break;
                }
            }
            if (best == null)
            {
                foreach (Transform child in rod)
                {
                    if (best == null || child.position.y > best.position.y)
                    {
                        best = child;
                    }
                }
            }

            rodTip = best != null ? best : rod;
        }
        else
        {
            // No rod anywhere: fall back to the player camera position
            rodTip = null;
        }
    }

    /// <summary>World position the cast launches from: rod tip, or camera if no rod was found.</summary>
    private Vector3 GetCastStartPos()
    {
        if (rodTip != null) return rodTip.position;

        Camera cam = Camera.main;
        if (cam != null)
        {
            return cam.transform.position + cam.transform.forward * 0.4f;
        }
        return bobber != null ? bobber.position : transform.position;
    }

    /// <summary>While the rod is out but not cast yet, keep the bobber attached to the rod tip as it moves.</summary>
    private void Update()
    {
        if (bobber == null || bobberVisible || castRoutine != null) return;
        if (!bobber.gameObject.activeSelf) return; // no session running

        bobber.position = GetCastStartPos();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Started -= OnMinigameStarted;
            minigame.CastRequested -= OnCastRequested;
            minigame.CastCompleted -= OnCastCompleted;
            minigame.BiteStarted -= OnBiteStarted;
            minigame.FishCaught -= OnFishCaught;
            minigame.FishEscaped -= OnFishEscaped;
            minigame.Ended -= OnMinigameEnded;
        }
    }

    /// <summary>Minigame begins with the rod in hand: show the bobber waiting on the rod tip.</summary>
    private void OnMinigameStarted()
    {
        if (bobber == null) return;
        ResetBobberToHome();
        bobber.gameObject.SetActive(true);
    }

    /// <summary>Cast input: launch the bobber flying from the rod tip to its landing spot.</summary>
    private void OnCastRequested()
    {
        if (bobber == null || castRoutine != null || bobberVisible) return;

        if (floatRoutine != null)
        {
            StopCoroutine(floatRoutine);
            floatRoutine = null;
        }

        castRoutine = StartCoroutine(CastFlightRoutine());
    }

    /// <summary>Cast animation finished; the bobber floats and a fish is sent over to become the eventual bite.</summary>
    private void OnCastCompleted()
    {
        if (bobber == null) return;
        if (castRoutine != null) return; // flight still going

        StartFloating();

        // The fish that will bite starts swimming now, so it is actively at the
        // bobber when "Fish on!" happens (its arrival triggers the bite).
        SendFishToBobber();
    }

    /// <summary>Picks a free wandering fish and sends it to the bobber (the fish's arrival counts as the bite).</summary>
    private void SendFishToBobber()
    {
        if (activeFish != null) return;

        SwimmingFish pick = null;
        for (int i = 0; i < fish.Count; i++)
        {
            if (fish[i] != null && fish[i].IsWandering)
            {
                pick = fish[i];
                break;
            }
        }
        if (pick == null) return;

        activeFish = pick;

        // Interest delay: the species' bite time, or a random fallback range
        float delay = pick.Species != null && pick.Species.biteTimeSeconds > 0f
            ? pick.Species.biteTimeSeconds
            : Random.Range(fallbackInterestDelay.x, fallbackInterestDelay.y);
        pick.SwimToBobber(delay);
    }

    /// <summary>Unparents the bobber and moves it along a simple arc from the rod tip into the water.</summary>
    private IEnumerator CastFlightRoutine()
    {
        if (bobberHomeParent != null && bobber.parent == bobberHomeParent)
        {
            bobber.SetParent(null, true); // world space for the flight
        }

        Vector3 start = GetCastStartPos();
        bobber.position = start; // snap to the rod tip so it visibly leaves from there
        Vector3 end = bobberLandingPos;
        float duration = Mathf.Max(0.1f, castFlightDuration);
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
        StartFloating();
    }

    /// <summary>Gentle up-down bobbing while the bobber waits in the water for a bite.</summary>
    private void StartFloating()
    {
        if (floatRoutine != null) StopCoroutine(floatRoutine);
        bobberVisible = true;
        floatRoutine = StartCoroutine(FloatRoutine());
    }

    private IEnumerator FloatRoutine()
    {
        float elapsed = 0f;
        while (bobberVisible)
        {
            elapsed += Time.deltaTime;
            bobber.position = bobberLandingPos +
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
        bobberVisible = false;
    }

    /// <summary>Hides the bobber (session not running).</summary>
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
        bobber.gameObject.SetActive(false);
    }

    /// <summary>Spawns a random number of fish (min to max) at random points in the bounds.</summary>
    private void SpawnFish()
    {
        if (fishPool == null || fishPool.Length == 0)
        {
            Debug.LogWarning("[FishSwimmingArea] Fish pool empty - assign Fish assets so fish can spawn.");
            return;
        }

        int count = Mathf.Max(0, Random.Range(minFish, maxFish + 1));
        for (int i = 0; i < count; i++)
        {
            SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
        }
    }

    /// <summary>Instantiates one fish model, wires its SwimmingFish behavior, and starts it wandering.</summary>
    private void SpawnOneFish(Fish species)
    {
        if (species == null || species.modelPrefab == null) return;

        GameObject go = Instantiate(species.modelPrefab, GetRandomPointInBounds(), Random.rotation);
        go.name = "SwimmingFish_" + species.fishName;

        SwimmingFish swim = go.GetComponent<SwimmingFish>();
        if (swim == null) swim = go.AddComponent<SwimmingFish>();
        swim.Init(this, species);
        swim.StartWandering();
        fish.Add(swim);
    }

    /// <summary>A random world point inside the swim volume.</summary>
    public Vector3 GetRandomPointInBounds()
    {
        if (areaBounds == null) return transform.position;

        Vector3 half = Vector3.Scale(areaBounds.size, transform.lossyScale) * 0.5f;
        half.x = Mathf.Max(0.1f, Mathf.Abs(half.x));
        half.y = Mathf.Max(0.1f, Mathf.Abs(half.y));
        half.z = Mathf.Max(0.1f, Mathf.Abs(half.z));
        Vector3 center = transform.TransformPoint(areaBounds.center);
        return center + new Vector3(
            Random.Range(-half.x, half.x),
            Random.Range(-half.y, half.y),
            Random.Range(-half.z, half.z));
    }

    public float SwimSpeed => swimSpeed;
    public float TurnSpeed => turnSpeed;
    public Vector2 WanderPointInterval => wanderPointInterval;
    public Transform Bobber => bobber;
    public float HookSwimSpeed => hookSwimSpeed;
    public float ApproachSpeed => approachSpeed;
    public float CatchReelDuration => catchReelDuration;
    public Vector3 CaughtShowOffset => caughtShowOffset;
    public float CaughtShowDuration => caughtShowDuration;

    /// <summary>Bite started by the minigame's own timer: if no fish is swimming yet, send one as a fallback.</summary>
    private void OnBiteStarted()
    {
        if (activeFish == null)
        {
            SendFishToBobber();
        }
    }

    /// <summary>
    /// Called by the fish when it reaches the bobber. The arrival IS the bite
    /// signal: trigger the minigame's "Fish on!" then attach it to the line.
    /// </summary>
    public void NotifyHooked(SwimmingFish fishRef)
    {
        if (fishRef == null || fishRef != activeFish) return;

        if (minigame != null)
        {
            // No-op if the minigame's own bite timer already fired, so it is safe
            // to call on every arrival.
            minigame.OnFishOnLine();
        }
        fishRef.HookToBobber();
    }

    /// <summary>Catch success: the fish reels up the line and is shown to the player.</summary>
    private void OnFishCaught(string fishName)
    {
        if (activeFish == null) return;
        activeFish.ReelUp();
    }

    /// <summary>Escape/cancel: the line is effectively pulled in - hide the bobber immediately and let the fish leave.</summary>
    private void OnFishEscaped()
    {
        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }
        ReleaseActiveFish();
    }

    /// <summary>Minigame over: pull the line in (bobber back on the rod, then hidden), release fish, respawn the caught one.</summary>
    private void OnMinigameEnded()
    {
        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }

        if (activeFish != null)
        {
            activeFish.StopShowing();
        }
        ReleaseActiveFish();
    }

    /// <summary>Detaches the active fish and sends it back to wander; respawns a replacement if a catch consumed it.</summary>
    private void ReleaseActiveFish()
    {
        if (activeFish == null) return;

        bool consumed = activeFish.WasCaught;
        activeFish.FleeBackToArea();
        activeFish = null;

        if (consumed)
        {
            // A caught fish is gone; top the area back up so it stays lively
            if (fishPool != null && fishPool.Length > 0)
            {
                SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
            }
        }
    }

    /// <summary>Called by a fish when it finishes being shown after a catch, so it stops being referenced.</summary>
    public void NotifyShownFinished(SwimmingFish fishRef)
    {
        if (fishRef == activeFish)
        {
            fishRef.FleeBackToArea();
            activeFish = null;
            if (fishPool != null && fishPool.Length > 0)
            {
                SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
            }
        }
    }
}