using System.Collections;
using UnityEngine;

/// <summary>
/// Swimming/fight behavior for one spawned fish: wanders inside the area's box,
/// swims to the bobber and hooks on during a bite, reels up the line when the
/// catch succeeds, and flees back into the area on escapes. Driven by
/// FishSwimmingArea which owns the fish.
/// </summary>
[DisallowMultipleComponent]
public class SwimmingFish : MonoBehaviour
{
    private enum State
    {
        Spawning,     // not yet initialized
        Wander,       // swimming random points inside the bounds
        Curious,      // interested in the bobber: wanders near it until the beeline countdown hits the buffer
        SeekBobber,   // biting: swimming straight toward the bobber
        Hooked,       // attached to the bobber/line
        Reeling,      // being reeled up the line to the camera
        Shown,        // hovering at the rod tip after being caught
    }

    private State state = State.Spawning;
    private FishSwimmingArea area;        // owner (controls speeds, bounds, events)
    private Fish species;                 // data asset (name, etc.)
    private Vector3 wanderTarget;         // current point to swim to while wandering
    private float nextWanderPick;         // time to pick a new wander target
    private bool wasCaught;               // consumed by a successful catch
    private Coroutine phaseRoutine;       // running seek/reel/show coroutine
    private Transform hookParent;         // the bobber/rod-tip anchor the fish tracks while attached
    private Quaternion hookRotationBase;  // world-space facing when attached (bobber/rod tip)
    private float danglePhase;            // accumulated time for the dangle wiggle
    private float interestTimer;          // seconds left until the curious fish commits to the bobber
    private bool hookAnimPlaying;         // swim/struggle animation is running (hooked/caught phases)

    // How close the fish must get to the bobber to count as hooked
    private const float hookAttachDistance = 0.5f;
    // Pendulum swing and struggle wiggle (degrees) while hooked
    private const float hookSwingDegrees = 12f;
    private const float hookWiggleDegrees = 6f;
    // World-space offset moving the fish so its mouth sits exactly on the anchor (rod tip/bobber)
    private Vector3 mouthOffset = Vector3.zero;
    // Travel speed of a caught fish being reeled toward the rod tip
    private const float reelTravelSpeed = 4f;
    // Seconds before the beeline during which the fish swims straight to the bobber
    private const float interestBuffer = 2f;

    public bool IsWandering => state == State.Wander;
    public bool WasCaught => wasCaught;
    public bool IsShown => state == State.Shown;
    public bool IsOnLine => state == State.Hooked || state == State.Reeling || state == State.Shown;
    public Fish Species => species;

    /// <summary>
    /// World position of the fish's mouth tip (far end of the rendered body along
    /// its forward axis) - the contact point where it bites the bobber/lure.
    /// </summary>
    public bool TryGetMouthPoint(out Vector3 mouthPoint)
    {
        mouthPoint = transform.position;
        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend == null) return false;

        Bounds b = rend.bounds;
        Vector3 fwd = transform.forward;
        float halfLength = Mathf.Abs(b.extents.x * fwd.x) +
                           Mathf.Abs(b.extents.y * fwd.y) +
                           Mathf.Abs(b.extents.z * fwd.z);
        mouthPoint = b.center + fwd * halfLength;
        return true;
    }

    /// <summary>Wires up the fish with its area and species; must be called before any behavior starts.</summary>
    public void Init(FishSwimmingArea owner, Fish fishSpecies)
    {
        area = owner;
        species = fishSpecies;
        PickNewWanderTarget();
        FaceTarget(wanderTarget);
    }

    /// <summary>Switches to random wandering inside the swim volume.</summary>
    public void StartWandering()
    {
        state = State.Wander;
        nextWanderPick = Time.time;
    }

    private void Update()
    {
        if (state == State.Wander) // Flee is unused as a state; kept simple
        {
            WanderStep();
        }
        else if (state == State.Curious)
        {
            // Keeps wandering near the bobber; commits to the beeline once
            // the interest time runs down to the buffer.
            interestTimer -= Time.deltaTime;
            if (interestTimer <= interestBuffer)
            {
                StartBeeline();
            }
            else
            {
                WanderStep();
            }
        }
    }

    /// <summary>One frame of wandering: steer toward the current target, pick a new one on arrival or timeout.</summary>
    private void WanderStep()
    {
        Vector3 toTarget = wanderTarget - transform.position;
        float step = area.SwimSpeed * Time.deltaTime;

        FaceTarget(wanderTarget);
        transform.position += transform.forward * step;

        if (toTarget.sqrMagnitude < step * step || Time.time > nextWanderPick)
        {
            PickNewWanderTarget();
            if (Random.value < 0.5f) nextWanderPick = Time.time + Random.Range(area.WanderPointInterval.x, area.WanderPointInterval.y);
            else nextWanderPick = Time.time + Random.Range(area.WanderPointInterval.x * 0.5f, area.WanderPointInterval.y * 0.5f);
        }
    }

    /// <summary>Picks a new random point inside the bounds (biased near the bobber while curious) and the wait until the fish chooses again.</summary>
    private void PickNewWanderTarget()
    {
        if (state == State.Curious && area.Bobber != null && Random.value < 0.6f)
        {
            // Circle around the bobber so the interest reads visually
            Vector3 around = Random.insideUnitSphere * 1.5f;
            around.y = Mathf.Clamp(around.y, -0.5f, 0.5f);
            wanderTarget = area.Bobber.position + around;
        }
        else
        {
            wanderTarget = area.GetRandomPointInBounds();
        }
        nextWanderPick = Time.time + Random.Range(area.WanderPointInterval.x, area.WanderPointInterval.y);
    }

    /// <summary>
    /// The fish "notices" the bobber and starts a countdown of interestDelay
    /// seconds wandering nearby; when interestBuffer seconds remain it swims
    /// straight to the bobber, and its arrival counts as the bite.
    /// </summary>
    public void SwimToBobber(float interestDelay)
    {
        if (interestDelay <= interestBuffer)
        {
            StartBeeline();
            return;
        }

        if (phaseRoutine != null)
        {
            StopCoroutine(phaseRoutine);
            phaseRoutine = null;
        }
        state = State.Curious;
        interestTimer = interestDelay;
        PickNewWanderTarget();
    }

    /// <summary>Straight swim to the bobber (the bite).</summary>
    private void StartBeeline()
    {
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        state = State.SeekBobber;
        phaseRoutine = StartCoroutine(SeekBobberRoutine());
    }

    /// <summary>Coroutines handle the seek; Update's SeekStep is bypassed while the routine runs.</summary>
    private IEnumerator SeekBobberRoutine()
    {
        Transform bobber = area.Bobber;
        Vector3 target = bobber != null ? bobber.position : area.GetRandomPointInBounds();

        float elapsed = 0f;
        float timeout = 6f; // safety: always arrive even if the bobber moves
        float arriveSqr = hookAttachDistance * hookAttachDistance;
        while (elapsed < timeout)
        {
            if (bobber != null) target = bobber.position;
            Vector3 toTarget = target - transform.position;
            float distance = toTarget.magnitude;

            // Slow, cautious approach: base approach speed, easing off even more
            // in the last stretch so it noses up to the bobber gently.
            float speed = area.ApproachSpeed * Mathf.Clamp(distance / 2f, 0.4f, 1f);
            float step = speed * Time.deltaTime;

            FaceTarget(target, 2f);
            transform.position += transform.forward * step;

            // Snap on contact (distance-based, so the bobbing bobber can't cause orbiting)
            if (toTarget.sqrMagnitude <= arriveSqr + step * step)
            {
                break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        phaseRoutine = null;
        if (state == State.SeekBobber)
        {
            area.NotifyHooked(this);
        }
    }

    /// <summary>
    /// Attaches to an anchor WITHOUT parenting: parenting to the rod would let
    /// its non-uniform hierarchy scale warp the fish. Instead the fish stays in
    /// world space and tracks the anchor each frame in the dangle routine.
    /// </summary>
    private void AttachToAnchor(Transform anchor)
    {
        // Make sure we are not parented to anything (bobber/rod) that could warp us
        if (transform.parent != null)
        {
            transform.SetParent(null, true);
        }
        hookParent = anchor;

        Vector3 outward = transform.position - anchor.position;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.01f)
        {
            outward = transform.forward;
            outward.y = 0f;
        }
        hookRotationBase = Quaternion.LookRotation(outward.normalized, Vector3.up);

        ComputeMouthOffset();
    }

    /// <summary>
    /// Measures how far the fish's mouth tip lies from its pivot along its
    /// forward axis (using the model bounds) and stores the world offset that
    /// places the mouth precisely on the anchor during the dangle.
    /// </summary>
    private void ComputeMouthOffset()
    {
        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend == null)
        {
            mouthOffset = Vector3.zero;
            return;
        }

        Bounds b = rend.bounds;
        Vector3 fwd = transform.forward;
        // Extent of the bounds along the fish's forward axis (half the body length)
        float halfLength = Mathf.Abs(b.extents.x * fwd.x) +
                           Mathf.Abs(b.extents.y * fwd.y) +
                           Mathf.Abs(b.extents.z * fwd.z);
        Vector3 mouthPos = b.center + fwd * halfLength;

        // Offset to apply each frame so fish position + offset puts the mouth at the anchor
        mouthOffset = transform.position - mouthPos;
    }

    /// <summary>Attaches to the bobber; the fish hangs just under it, like a hooked fish on a line.</summary>
    public void HookToBobber()
    {
        state = State.Hooked;
        danglePhase = 0f;
        AttachToAnchor(area.Bobber);
        PlayHookAnim();
        StartDangle();
    }

    /// <summary>
    /// Plays the species' swim/struggle clip on loop while the fish is on the
    /// line. Only runs when the model has no Animator of its own and the Fish
    /// asset has a swimClip assigned: builds a generic Avatar plus a runtime
    /// controller (editor only; see note at SetHookAnim).
    /// </summary>
    private void PlayHookAnim()
    {
        if (hookAnimPlaying || species == null || species.swimClip == null) return;

        if (GetComponentInChildren<Animator>() != null ||
            GetComponentInChildren<Animation>() != null)
        {
            // Model animates itself; nothing to drive here.
            return;
        }

#if UNITY_EDITOR
        Animator animator = GetComponent<Animator>();
        if (animator == null) animator = gameObject.AddComponent<Animator>();
        animator.avatar = AvatarBuilder.BuildGenericAvatar(gameObject, "");

        var controller = new UnityEditor.Animations.AnimatorController();
        controller.AddLayer("Swim");
        UnityEditor.Animations.AnimatorState animState = controller.layers[0].stateMachine.AddState("Swim");
        animState.motion = species.swimClip;

        animator.runtimeAnimatorController = controller;
        animator.Play(animState.nameHash);
        hookAnimPlaying = true;
#else
        Debug.LogWarning("[SwimmingFish] Runtime-built hook animation is editor-only; assign the model an AnimatorController before building.");
#endif
    }

    /// <summary>Stops the hook animation once the fish is back to normal swimming.</summary>
    private void StopHookAnim()
    {
        if (!hookAnimPlaying) return;
        hookAnimPlaying = false;

        Animator animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.enabled = false;
        }
    }

    /// <summary>Pendulum swing below the anchor so it looks hooked, not circling.</summary>
    private void StartDangle()
    {
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        phaseRoutine = StartCoroutine(DangleRoutine());
    }

    private IEnumerator DangleRoutine()
    {
        while (state == State.Hooked || state == State.Shown)
        {
            danglePhase += Time.deltaTime;
            if (hookParent != null)
            {
                // World-space tracking: keep the fish's mouth exactly on the
                // anchor and swing like a pendulum, plus a small body struggle.
                // (No parenting, so no hierarchy scale can warp the fish.)
                float swing = Mathf.Sin(danglePhase * 2.2f) * hookSwingDegrees;
                transform.position = hookParent.position + mouthOffset;
                transform.rotation = hookRotationBase *
                    Quaternion.Euler(0f, Mathf.Sin(danglePhase * 3.1f) * hookWiggleDegrees, swing);
            }
            yield return null;
        }
        phaseRoutine = null;
    }

    /// <summary>Catch success: unhook and reel up the line to be shown in front of the player.</summary>
    public void ReelUp()
    {
        wasCaught = true;
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        state = State.Reeling;

        // Aim at the far end of the rod FIRST, so the fish travels to the
        // correct end rather than the stale scene-load marker position.
        area.RefreshRodTipToFarEnd();

        // Unparent so the fish moves in world space up the line
        transform.SetParent(null, true);

        phaseRoutine = StartCoroutine(ReelUpRoutine());
    }

    /// <summary>
    /// The fish is caught and travels along the line to the rod tip with the
    /// same steady movement it used to bite, then dangles from the tip.
    /// </summary>
    private IEnumerator ReelUpRoutine()
    {
        Transform tip = area.RodTip;
        Camera cam = Camera.main;
        if (tip == null && cam == null)
        {
            ShowFinish();
            yield break;
        }

        // March toward the rod tip (or camera front as fallback), like the bite
        // approach. Speed is distance-based so it always arrives inside the
        // result window, then stays dangling until the minigame ends.
        while (state == State.Reeling)
        {
            Vector3 target = tip != null
                ? tip.position
                : cam.transform.TransformPoint(area.CaughtShowOffset);
            Vector3 toTarget = target - transform.position;
            float distance = toTarget.magnitude;

            // Lock straight onto the tip (no slerp turning at speed - that arcs
            // the fish into an orbit around the tip instead of a straight run).
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }
            float speed = Mathf.Max(reelTravelSpeed, distance / 1.5f);
            float step = Mathf.Min(speed * Time.deltaTime, distance); // never overshoot the tip
            transform.position += transform.forward * step;

            if (distance <= hookAttachDistance)
            {
                break;
            }
            yield return null;
        }

        ShowFinish();
    }

    /// <summary>
    /// The fish has arrived: it dangles from the rod tip (pendulum) for the
    /// display duration, then is reported back to the area.
    /// </summary>
    private void ShowFinish()
    {
        state = State.Shown;

        // Report arrival so the minigame can show the catch confirmation
        area.OnCaughtFishArrived(this);

        if (area.RodTip != null)
        {
            // Move the tip marker to the rod's far end (live, away from the camera)
            area.RefreshRodTipToFarEnd();
            AttachToAnchor(area.RodTip);

            // Caught look: the fish hangs VERTICALLY from the rod tip, flipped
            // 180 so the mouth points at the rod (held by the lip), not the tail.
            Vector3 outward = transform.position - hookParent.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = transform.forward;
            outward.y = 0f;
            hookRotationBase = Quaternion.LookRotation(Vector3.down, outward.normalized) *
                Quaternion.Euler(0f, 180f, 0f);

            danglePhase = 0f;
            StartDangle();
        }

        phaseRoutine = StartCoroutine(ShownRoutine());
    }

    private IEnumerator ShownRoutine()
    {
        // Hang at the rod tip until the result screen closes (player confirm or
        // the result timeout ends the minigame - signaled via IsSessionOver).
        while (state == State.Shown && !area.IsSessionOver)
        {
            yield return null;
        }
        phaseRoutine = null;
        if (state == State.Shown)
        {
            area.NotifyShownFinished(this);
        }
    }

    /// <summary>Signal from the area: the result screen closed - stop being shown and go back to swimming.</summary>
    public void StopShowing()
    {
        if (state == State.Shown)
        {
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            phaseRoutine = null;
            state = State.Spawning;
            StopHookAnim();
        }
    }

    /// <summary>Escape/cancel: detach (if hooked) and swim back into the area.</summary>
    public void FleeBackToArea()
    {
        if (phaseRoutine != null)
        {
            StopCoroutine(phaseRoutine);
            phaseRoutine = null;
        }

        if (hookParent != null && transform.parent == hookParent)
        {
            transform.SetParent(null, true);
        }
        hookParent = null;
        gameObject.SetActive(true); // may have been hidden under the bobber; ensure visible
        StopHookAnim();

        state = State.Wander;
        PickNewWanderTarget();
        FaceTarget(wanderTarget);

        // Pick a point on the far side so it visibly swims away from the bobber
        wanderTarget = area.GetRandomPointInBounds();
        Vector3 away = transform.position - (area.Bobber != null
            ? area.Bobber.position
            : area.transform.position);
        away.y = 0f;
        if (away.sqrMagnitude > 0.01f)
        {
            wanderTarget += away.normalized * 0.5f;
        }
    }

    /// <summary>Turns smoothly toward the target position; factor scales turn rate (2 = double).</summary>
    private void FaceTarget(Vector3 target, float speedFactor = 1f)
    {
        Vector3 dir = target - transform.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
        float t = Mathf.Clamp01(area.TurnSpeed * speedFactor * Time.deltaTime / 60f);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, t);
    }

    /// <summary>Small rotational wiggle so the fish looks alive while being carried/shown.</summary>
    private void Wiggle(float phase, float degrees)
    {
        transform.rotation *= Quaternion.Euler(0f, Mathf.Sin(phase) * degrees * 0.15f, Mathf.Sin(phase * 2f) * degrees);
    }
}
