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
        Shown,        // hovering in front of the player after being caught
        CatchAwaiting // caught and waiting for the result screen to close
    }

    private State state = State.Spawning;
    private FishSwimmingArea area;        // owner (controls speeds, bounds, events)
    private Fish species;                 // data asset (name, etc.)
    private Vector3 wanderTarget;         // current point to swim to while wandering
    private float nextWanderPick;         // time to pick a new wander target
    private bool wasCaught;               // consumed by a successful catch
    private Coroutine phaseRoutine;       // running seek/reel/show coroutine
    private Transform visual;             // the model root that gets wiggled
    private Quaternion hookParentRot;     // bobber-relative rotation while hooked
    private Transform hookParent;
    private float danglePhase;            // accumulated time for the dangle wiggle
    private float interestTimer;          // seconds left until the curious fish commits to the bobber

    // How close the fish must get to the bobber to count as hooked
    private const float hookAttachDistance = 0.5f;
    // How far below the bobber the hooked fish hangs
    private const float hookAttachDepth = 0.25f;
    // Pendulum swing and struggle wiggle (degrees) while hooked
    private const float hookSwingDegrees = 12f;
    private const float hookWiggleDegrees = 6f;
    // Seconds before the beeline during which the fish swims straight to the bobber
    private const float interestBuffer = 2f;

    public bool IsWandering => state == State.Wander;
    public bool WasCaught => wasCaught;
    public Fish Species => species;

    /// <summary>Wires up the fish with its area and species; must be called before any behavior starts.</summary>
    public void Init(FishSwimmingArea owner, Fish fishSpecies)
    {
        area = owner;
        species = fishSpecies;
        visual = transform; // the model is the root object spawned from the prefab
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

    /// <summary>Attaches to the bobber; the fish hangs just under it, like a hooked fish on a line.</summary>
    public void HookToBobber()
    {
        state = State.Hooked;
        hookParent = area.Bobber;
        danglePhase = 0f;
        if (hookParent != null)
        {
            transform.SetParent(hookParent, true);
            // Hang below the bobber, facing outward horizontally
            transform.localPosition = new Vector3(0f, -hookAttachDepth, 0f);
            Vector3 outward = transform.position - hookParent.position;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
            {
                outward = transform.forward; // keep current heading if dead center
                outward.y = 0f;
            }
            hookParentRot = Quaternion.Inverse(hookParent.rotation) * Quaternion.LookRotation(outward.normalized, Vector3.up);
        }
        StartDangle();
    }

    /// <summary>Pendulum swing below the bobber so it looks hooked, not circling.</summary>
    private void StartDangle()
    {
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        phaseRoutine = StartCoroutine(DangleRoutine());
    }

    private IEnumerator DangleRoutine()
    {
        while (state == State.Hooked)
        {
            danglePhase += Time.deltaTime;
            if (hookParent != null)
            {
                // Swing like a pendulum from the line, plus a small body struggle
                float swing = Mathf.Sin(danglePhase * 2.2f) * hookSwingDegrees;
                transform.localPosition = new Vector3(0f, -hookAttachDepth, 0f);
                transform.localRotation = hookParentRot * Quaternion.Euler(0f, Mathf.Sin(danglePhase * 3.1f) * hookWiggleDegrees, swing);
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

        // Unparent so the fish moves in world space up the line
        transform.SetParent(null, true);

        phaseRoutine = StartCoroutine(ReelUpRoutine());
    }

    /// <summary>Moves the fish from the bobber to a hover point in front of the camera, then holds it there.</summary>
    private IEnumerator ReelUpRoutine()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            ShowFinish();
            yield break;
        }

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        float duration = Mathf.Max(0.1f, area.CatchReelDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);

            Vector3 showPoint = cam.transform.TransformPoint(area.CaughtShowOffset);
            transform.position = Vector3.Lerp(startPos, showPoint, t);

            // Face the camera as it arrives so the player sees what they caught
            Quaternion faceCam = Quaternion.LookRotation(
                (cam.transform.position - transform.position).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(startRot, faceCam, t);

            Wiggle(elapsed * 8f, 20f);
            yield return null;
        }

        ShowFinish();
    }

    /// <summary>Holds the caught fish in front of the camera (camera-space) then reports done.</summary>
    private void ShowFinish()
    {
        state = State.Shown;
        if (phaseRoutine != null) StopCoroutine(phaseRoutine);
        phaseRoutine = StartCoroutine(ShownRoutine());
    }

    private IEnumerator ShownRoutine()
    {
        Camera cam = Camera.main;
        float elapsed = 0f;
        while (elapsed < area.CaughtShowDuration)
        {
            elapsed += Time.deltaTime;
            if (cam != null)
            {
                transform.position = cam.transform.TransformPoint(area.CaughtShowOffset);
                Quaternion faceCam = Quaternion.LookRotation(
                    (cam.transform.position - transform.position).normalized, Vector3.up);
                transform.rotation = faceCam;
                Wiggle(elapsed * 8f, 20f); // little celebratory wiggle
            }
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
        if (state == State.Shown || state == State.CatchAwaiting)
        {
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            phaseRoutine = null;
            state = State.Spawning;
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
