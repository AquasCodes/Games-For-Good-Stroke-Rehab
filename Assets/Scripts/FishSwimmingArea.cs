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
    // Where the caught fish hovers relative to the camera while shown
    [Tooltip("Camera-space position the caught fish is shown at (x/y/z meters; camera fallback only).")]
    [SerializeField] private Vector3 caughtShowOffset = new Vector3(0f, -0.1f, 0.9f);

    [Header("Bobber Cast")]
    // Seconds the bobber takes to fly from the rod tip into the water
    [Tooltip("Seconds the bobber takes to fly from the rod into the water.")]
    [SerializeField] private float castFlightDuration = 1.2f;
    // Height of the bobber's arc above the straight line from rod to landing point
    [Tooltip("Extra height (meters) of the bobber's cast arc.")]
    [SerializeField] private float castArcHeight = 1.5f;
    // Point where the bobber lands (auto-captured from the bobber's scene position)
    [Tooltip("Where the bobber lands at a full-power cast. Auto-captured from the bobber's scene position if empty.")]
    [SerializeField] private Transform castLandingPoint;
    // Distance (meters) of an instant (minimum-power) cast, measured along the line to the landing point
    [Tooltip("Distance (meters) of a minimum-power cast, measured along the line to the landing point.")]
    [SerializeField] private float minCastDistance = 3f;
    // Rod tip the cast flies from (falls back to the rod, then the player camera)
    [Tooltip("Rod tip the cast flies from. Auto-found via the FishingRodHandler's rod if empty.")]
    [SerializeField] private Transform rodTip;

    private Transform rodRoot;              // the rod object itself (for live tip refresh)
    private Vector3 rodEndLocalA;           // cached mesh end (rod-local space) for live tip re-pick
    private Vector3 rodEndLocalB;           // cached mesh end (rod-local space) for live tip re-pick
    private bool hasRodMeshEnds;            // whether rodEndLocalA/B are valid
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
    private Vector3 bobberLandingPos;       // world position the bobber lands at (full-power cast)
    private float castPower = 1f;           // normalized charge (0-1) of the cast in flight (0 = short, 1 = landing point)
    private Coroutine castRoutine;          // running cast flight coroutine, if any
    private Coroutine floatRoutine;         // running floating-bob coroutine, if any
    private bool bobberVisible;             // true while the bobber is landed and floating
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

    /// <summary>
    /// Finds the rod tip the cast launches from: explicit override, a child
    /// named "Tip", or the end of the rod's mesh (farthest from the player),
    /// auto-marked with a child transform for later reuse.
    /// </summary>
    private void ResolveRodTip()
    {
        if (rodTip != null) return;

        FishingRodHandler handler = FindAnyObjectByType<FishingRodHandler>();
        Transform rod = handler != null ? handler.RodTransform : null;
        if (rod == null)
        {
            rodTip = null; // fallback: casts use the camera front instead
            return;
        }
        rodRoot = rod;

        // Cache both mesh end points (used at catch time to re-pick the far end)
        if (TryGetRodMeshEnds(rod, out rodEndLocalA, out rodEndLocalB))
        {
            hasRodMeshEnds = true;
        }

        // Prefer a child explicitly named like a tip (set up in the model)
        foreach (Transform child in rod.GetComponentsInChildren<Transform>(true))
        {
            if (child != rod && child.name.ToLower().Contains("tip"))
            {
                rodTip = child;
                return;
            }
        }

        // No named tip: resolve the rod mesh's two end points once, cache them,
        // and create a marker child at the end farthest from the player. The
        // cached ends also let RefreshRodTipToFarEnd re-pick correctly at
        // catch time (the marker alone can't be flipped).
        if (hasRodMeshEnds)
        {
            // Tip = the mesh end highest in the rod's LOCAL Y direction, so the
            // result is stable no matter how the rod is held or where you look.
            Vector3 localTip = rodEndLocalA.y >= rodEndLocalB.y ? rodEndLocalA : rodEndLocalB;

            GameObject tipGo = new GameObject("Tip");
            tipGo.transform.SetParent(rod, false);
            tipGo.transform.localPosition = localTip;
            rodTip = tipGo.transform;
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
        }
    }

    /// <summary>
    /// Finds the rod mesh's two end points (rod-local space) along its longest
    /// axis. Returns false when no mesh is available.
    /// </summary>
    private bool TryGetRodMeshEnds(Transform rod, out Vector3 endALocal, out Vector3 endBLocal)
    {
        endALocal = Vector3.zero;
        endBLocal = Vector3.zero;

        Renderer rend = rod.GetComponentInChildren<Renderer>();
        if (rend == null) return false;

        Mesh mesh = null;
        MeshFilter mf = rend.GetComponent<MeshFilter>();
        if (mf != null) mesh = mf.sharedMesh;
        SkinnedMeshRenderer smr = rend as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null) mesh = smr.sharedMesh;
        if (mesh == null) return false;

        // Longest axis of the rod mesh (local space) = its length
        Bounds meshBounds = mesh.bounds;
        Vector3 size = meshBounds.size;
        int axis = 0;
        if (size.y >= size.x && size.y >= size.z) axis = 1;
        else if (size.z >= size.x && size.z >= size.y) axis = 2;

        // Both ends of that axis, in the mesh transform's local space
        Vector3 endA = meshBounds.center;
        Vector3 endB = meshBounds.center;
        endA[axis] += meshBounds.extents[axis];
        endB[axis] -= meshBounds.extents[axis];

        // Convert to the rod root's local space so we can re-evaluate later
        Transform meshT = rend.transform;
        endALocal = rod.InverseTransformPoint(meshT.TransformPoint(endA));
        endBLocal = rod.InverseTransformPoint(meshT.TransformPoint(endB));
        return true;
    }

    /// <summary>
    /// Called at catch time: moves the tip marker to the rod mesh end FARTHEST
    /// from the camera right now (using the cached exact mesh end points), so
    /// the caught fish always lands on the far end of the rod.
    /// </summary>
    public void RefreshRodTipToFarEnd()
    {
        if (rodRoot == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        // Exact mesh end points cached at start; the "tip" is the end highest
        // in the rod's local Y direction (stable while held). Falls back to the
        // world AABB far corner when no mesh was found.
        Vector3 best;
        if (hasRodMeshEnds)
        {
            Vector3 localTip = rodEndLocalA.y >= rodEndLocalB.y ? rodEndLocalA : rodEndLocalB;
            best = rodRoot.TransformPoint(localTip);
        }
        else
        {
            Renderer rend = rodRoot.GetComponentInChildren<Renderer>();
            if (rend == null) return;

            Bounds b = rend.bounds;
            best = b.center;
            float bestSqr = -1f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center;
                corner.x += ((i & 1) == 0 ? -1f : 1f) * b.extents.x;
                corner.y += ((i & 2) == 0 ? -1f : 1f) * b.extents.y;
                corner.z += ((i & 4) == 0 ? -1f : 1f) * b.extents.z;
                float d = (corner - cam.transform.position).sqrMagnitude;
                if (d > bestSqr)
                {
                    bestSqr = d;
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
        sessionOver = false;
        if (bobber == null) return;
        ResetBobberToHome();
        bobber.gameObject.SetActive(true);
    }

    /// <summary>Cast input released: launch the bobber flying from the rod tip to a spot scaled by the hold charge (0 = shortest, 1 = landing point).</summary>
    private void OnCastRequested(float power)
    {
        if (bobber == null || castRoutine != null || bobberVisible) return;

        castPower = Mathf.Clamp01(power);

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

        // Charge scales the landing distance between the minimum and the scene landing point
        Vector3 toLanding = bobberLandingPos - start;
        float maxDist = Mathf.Max(0.1f, toLanding.magnitude);
        float dist = Mathf.Lerp(Mathf.Min(minCastDistance, maxDist), maxDist, castPower);
        Vector3 end = maxDist > 0.1f ? start + toLanding / maxDist * dist : bobberLandingPos;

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
    public Transform Bobber => bobber;
    public float HookSwimSpeed => hookSwimSpeed;
    public float ApproachSpeed => approachSpeed;
    /// <summary>The rod tip transform the caught fish travels to; null when no rod was found.</summary>
    public Transform RodTip => rodTip;
    /// <summary>Camera-space offset used by the fish's fallback display point when no rod exists.</summary>
    public Vector3 CaughtShowOffset => caughtShowOffset;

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

    /// <summary>Catch success: hide the bobber (line pulled in) and send the fish up to the rod tip.</summary>
    private void OnFishCaught(string fishName)
    {
        if (activeFish == null) return;

        sessionOver = false;
        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }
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

    /// <summary>
    /// Minigame over (confirm, result timeout, or cancel): hide the bobber. A
    /// caught fish is allowed to finish travelling and dangles at the rod tip
    /// until this point, then is consumed; escaped fish flee as usual.
    /// </summary>
    private void OnMinigameEnded()
    {
        sessionOver = true;

        if (bobber != null)
        {
            ResetBobberToHome();
            bobber.gameObject.SetActive(false);
        }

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
}
