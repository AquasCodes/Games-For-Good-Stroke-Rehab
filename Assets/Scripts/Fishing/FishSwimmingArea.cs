using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Populates a BoxCollider area with fish that swim around to imitate a fishing
/// spot. Manages ONLY fish: population, species, and swim/bite behavior.
/// The bobber, cast flight, water-surface detection, fishing line, and rod tip
/// all live in FishingMinigame; this area reads them via delegated properties
/// (Bobber, RodTip) so the fish can seek/hook/reel without owning them.
/// Attach to the FishSwimmingArea object (needs a BoxCollider as the swim volume).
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
    // Speed of a fish swimming toward the bobber once hooked
    [Tooltip("Speed the biting fish swims to the bobber once hooked/fighting (fast).")]
    [SerializeField] private float hookSwimSpeed = 6f;
    // Slow, cautious approach speed of a curious fish closing in on the bobber
    [Tooltip("Slow approach speed of the fish navigating to the bobber before the bite.")]
    [SerializeField] private float approachSpeed = 1.2f;
    // Where the caught fish hovers relative to the camera while shown
    [Tooltip("Camera-space position the caught fish is shown at (x/y/z meters; camera fallback only).")]
    [SerializeField] private Vector3 caughtShowOffset = new Vector3(0f, -0.1f, 0.9f);
    // Interest delay fallback when the fish species has no bite time set
    [Tooltip("Interest delay (seconds) fallback when the fish species' bite time is 0 (min, max).")]
    [SerializeField] private Vector2 fallbackInterestDelay = new Vector2(5f, 12f);

    private BoxCollider areaBounds;         // volume fish swim inside
    private FishingMinigame minigame;       // owns the bobber/cast visuals; events drive the hook/catch sequence
    private List<SwimmingFish> fish = new List<SwimmingFish>();
    private SwimmingFish activeFish;        // fish currently hooked/displayed
    private bool sessionOver;               // true once the minigame has ended (confirm/timeout/cancel)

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
        minigame = FindAnyObjectByType<FishingMinigame>();
        if (minigame != null)
        {
            minigame.BiteStarted += OnBiteStarted;
            minigame.FishCaught += OnFishCaught;
            minigame.FishEscaped += OnFishEscaped;
            minigame.Ended += OnMinigameEnded;
        }
        else
        {
            Debug.LogWarning("[FishSwimmingArea] No FishingMinigame found - fish will only wander.");
        }

        SpawnFish();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.BiteStarted -= OnBiteStarted;
            minigame.FishCaught -= OnFishCaught;
            minigame.FishEscaped -= OnFishEscaped;
            minigame.Ended -= OnMinigameEnded;
        }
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

    /// <summary>Called by the minigame when the bobber lands in the water: send the fish that will bite over now.</summary>
    public void NotifyBobberLanded()
    {
        SendFishToBobber();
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
        ApplySpeciesLook(go, species);

        SwimmingFish swim = go.GetComponent<SwimmingFish>();
        if (swim == null) swim = go.AddComponent<SwimmingFish>();
        swim.Init(this, species);
        swim.StartWandering();
        fish.Add(swim);
    }

    /// <summary>Applies the species' material/texture overrides to every renderer on the spawned model.</summary>
    private static void ApplySpeciesLook(GameObject go, Fish species)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer rend in renderers)
        {
            var mats = rend.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (species.materialOverride != null)
                {
                    mats[i] = species.materialOverride;
                }
                else if (species.texture != null && mats[i] != null)
                {
                    mats[i] = new Material(mats[i]) { mainTexture = species.texture };
                }
            }
            rend.sharedMaterials = mats;
        }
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
    public float HookSwimSpeed => hookSwimSpeed;
    public float ApproachSpeed => approachSpeed;
    /// <summary>Camera-space offset used by the fish's fallback display point when no rod exists.</summary>
    public Vector3 CaughtShowOffset => caughtShowOffset;

    /// <summary>The bobber fish swim to and hook onto; owned by FishingMinigame.</summary>
    public Transform Bobber => minigame != null ? minigame.Bobber : null;
    /// <summary>The rod tip transform the caught fish travels to; owned by FishingMinigame.</summary>
    public Transform RodTip => minigame != null ? minigame.RodTip : null;
    /// <summary>Delegates to FishingMinigame: re-picks the rod's tip marker at its far (held) end.</summary>
    public void RefreshRodTipToFarEnd()
    {
        if (minigame != null) minigame.RefreshRodTipToFarEnd();
    }
    /// <summary>The fish currently hooked/travelling/being shown; null otherwise (used by the minigame's fishing line).</summary>
    public SwimmingFish ActiveFish => activeFish;

    /// <summary>World-space center of the swim volume; used to auto-aim the player towards the water.</summary>
    public Vector3 AreaCenterWorld
    {
        get
        {
            if (areaBounds == null) return transform.position;
            return transform.TransformPoint(areaBounds.center);
        }
    }

    /// <summary>True once the minigame ended - the caught fish may release itself.</summary>
    public bool IsSessionOver => sessionOver;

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

    /// <summary>Catch success: the bobber is already pulled in (minigame) - send the fish up to the rod tip.</summary>
    private void OnFishCaught(string fishName)
    {
        if (activeFish == null) return;

        sessionOver = false;
        activeFish.ReelUp();
    }

    /// <summary>Escape/cancel: the line is pulled in - let the fish leave.</summary>
    private void OnFishEscaped()
    {
        ReleaseActiveFish();
    }

    /// <summary>
    /// Minigame over (confirm, result timeout, or cancel). A caught fish is
    /// allowed to finish travelling and dangles at the rod tip until this point,
    /// then is consumed; escaped fish flee as usual.
    /// </summary>
    private void OnMinigameEnded()
    {
        sessionOver = true;

        if (activeFish != null)
        {
            if (activeFish.WasCaught)
            {
                // Already displayed: consume now. Still traveling: let it arrive;
                // its display routine sees sessionOver and releases itself.
                if (activeFish.IsShown)
                {
                    ConsumeCaughtFish();
                    activeFish = null;
                }
            }
            else
            {
                activeFish.StopShowing();
                ReleaseActiveFish();
            }
        }
    }

    /// <summary>Detaches the active fish; a caught fish is destroyed+replaced, an escaped one swims back.</summary>
    private void ReleaseActiveFish()
    {
        if (activeFish == null) return;

        if (activeFish.WasCaught)
        {
            ConsumeCaughtFish();
        }
        else
        {
            activeFish.FleeBackToArea();
        }
        activeFish = null;
    }

    /// <summary>Removes the caught fish from the area (destroyed) and spawns a fresh one to keep the count up.</summary>
    private void ConsumeCaughtFish()
    {
        fish.Remove(activeFish);
        Destroy(activeFish.gameObject);

        if (fishPool != null && fishPool.Length > 0)
        {
            SpawnOneFish(fishPool[Random.Range(0, fishPool.Length)]);
        }
    }

    /// <summary>Called by a fish when it finishes being shown after a catch - it is consumed and replaced.</summary>
    public void NotifyShownFinished(SwimmingFish fishRef)
    {
        if (fishRef == activeFish)
        {
            ConsumeCaughtFish();
            activeFish = null;
        }
    }

    /// <summary>Called by the caught fish when it reaches the rod tip: the minigame shows the catch confirmation.</summary>
    public void OnCaughtFishArrived(SwimmingFish fishRef)
    {
        if (fishRef == null || fishRef != activeFish) return;
        if (minigame != null) minigame.OnCaughtFishArrived();
    }
}