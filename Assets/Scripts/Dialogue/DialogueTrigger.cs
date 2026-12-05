using System.Collections;
using UnityEngine;

/// <summary>
/// DECIDES WHEN A SEQUENCE PLAYS. Put one in a scene and pick the sequence.
///
///   On Scene Start      : plays when the scene loads, after Buddy has started up, then waits Start Delay.
///   After Arrival Walk  : like On Scene Start, but also waits until the scene's ArrivalWalk (the intro
///                         walk from the cable car) has finished.
///   After Arrival Waypoint: plays when the scene's ArrivalWalk reaches Arrival Waypoint Index, pausing the
///                         walk until the sequence finishes.
///   On Player Enter Zone: plays when the Player walks into the trigger collider on THIS GameObject
///                         (the collider must have "Is Trigger" ticked). Waits Delay On Play first.
///   Manual              : plays only when something calls Play(), for example a Button's OnClick, a
///                         UnityEvent, or a gameplay event adapter.
///
/// "Play After" (optional) holds this sequence back until another sequence has started and finished,
/// so two triggers can't play in the wrong order. Use several triggers per scene, each with its own sequence.
/// </summary>
public class DialogueTrigger : MonoBehaviour
{
    // Explicit values keep scenes saved with the earlier two-mode version working.
    public enum Mode { OnSceneStart = 0, Manual = 1, AfterArrivalWalk = 2, OnPlayerEnterZone = 3, AfterArrivalWaypoint = 4 }

    [Tooltip("The dialogue to play.")]
    public DialogueSequence sequence;

    public Mode trigger = Mode.OnSceneStart;

    [Min(0f)]
    [Tooltip("Seconds to wait AFTER Buddy has started up (and the arrival walk, if used) before the first line. " +
             "OnSceneStart and AfterArrivalWalk only.")]
    public float startDelay = 2f;

    [Min(0f)]
    [Tooltip("Seconds between the zone being entered / Play() being called and the sequence starting.")]
    public float delayOnPlay = 0f;

    [Min(0)]
    [Tooltip("Zero-based ArrivalWalk waypoint where this sequence plays. After Arrival Waypoint only.")]
    public int arrivalWaypointIndex = 0;

    [Tooltip("Optional. This trigger waits until that sequence has started and finished, then plays.")]
    public DialogueSequence playAfter;

    [Min(0f)]
    [Tooltip("Give up waiting for 'Play After' after this many seconds and play anyway (0 = wait forever).")]
    public float playAfterTimeout = 180f;

    [Tooltip("Tag of the object that counts as the player for On Player Enter Zone.")]
    public string playerTag = "Player";

    [Tooltip("Leave empty to find the DialogueDirector in the scene automatically.")]
    public DialogueDirector director;

    [Tooltip("Ignore the sequence's Play Policy and play every time.")]
    public bool ignorePlayPolicy = false;

    bool _pending;

    void Start()
    {
        if (director == null) director = FindAnyObjectByType<DialogueDirector>();
        if (director == null)
        {
            Debug.LogWarning("[Dialogue] No DialogueDirector in this scene. Add the AICompanion prefab (it has one).", this);
            return;
        }
        if (trigger == Mode.OnSceneStart) Request(startDelay, false);
        else if (trigger == Mode.AfterArrivalWalk) Request(startDelay, true);
    }

    void OnTriggerEnter(Collider other)
    {
        if (trigger != Mode.OnPlayerEnterZone) return;
        if (!string.IsNullOrEmpty(playerTag) && !other.CompareTag(playerTag)) return;
        Request(delayOnPlay, false);
    }

    /// <summary>Call from a UnityEvent: button OnClick, trigger zone, gameplay event, etc.</summary>
    [ContextMenu("Play Now")]
    public void Play() { Request(delayOnPlay, false); }

    /// <summary>Same as Play(), but always plays regardless of the sequence's Play Policy.</summary>
    public void PlayForced()
    {
        if (director == null) director = FindAnyObjectByType<DialogueDirector>();
        if (director != null && sequence != null) director.Play(sequence, true);
    }

    /// <summary>
    /// True when this trigger is set to play at the given ArrivalWalk waypoint and its
    /// sequence is still eligible to play. Used by ArrivalWalk to decide where to pause.
    /// </summary>
    public bool WantsWaypoint(int waypointIndex)
    {
        if (trigger != Mode.AfterArrivalWaypoint) return false;
        if (waypointIndex != arrivalWaypointIndex) return false;
        if (sequence == null) return false;
        if (!ignorePlayPolicy && DialogueState.HasPlayed(sequence)) return false;
        if (director == null) director = FindAnyObjectByType<DialogueDirector>();
        return director != null;
    }

    /// <summary>
    /// Plays this trigger's sequence and returns when it has fully finished, so the
    /// caller (ArrivalWalk) can hold the player at the waypoint until then.
    /// </summary>
    public IEnumerator PlayForWaypoint()
    {
        if (director == null) director = FindAnyObjectByType<DialogueDirector>();
        if (director == null || sequence == null) yield break;

        float readyUntil = Time.time + Mathf.Max(0f, director.brainReadyTimeout);
        while (!director.BrainSettled && Time.time < readyUntil) yield return null;

        if (delayOnPlay > 0f) yield return new WaitForSeconds(delayOnPlay);

        if (!director.Play(sequence, ignorePlayPolicy)) yield break;

        yield return null;
        while (director.IsPlaying) yield return null;
    }

    void Request(float delay, bool waitForArrival)
    {
        if (_pending || sequence == null) return;
        if (director == null) director = FindAnyObjectByType<DialogueDirector>();
        if (director == null) return;
        // Cheap early exit so a zone re-entry doesn't start a pointless wait.
        if (!ignorePlayPolicy && DialogueState.HasPlayed(sequence)) return;
        StartCoroutine(RequestRoutine(delay, waitForArrival));
    }

    IEnumerator RequestRoutine(float delay, bool waitForArrival)
    {
        _pending = true;
        try
        {
            while (!director.BrainSettled) yield return null;

            if (waitForArrival)
            {
                // Give ArrivalWalk.Start a couple of frames to begin, then wait for it to end.
                yield return null; yield return null;
                var arrival = FindAnyObjectByType<ArrivalWalk>();
                while (arrival != null && arrival.IsWalking) yield return null;
            }

            if (delay > 0f) yield return new WaitForSeconds(delay);

            if (playAfter != null)
            {
                float until = playAfterTimeout > 0f ? Time.time + playAfterTimeout : float.MaxValue;
                while (Time.time < until && !PrerequisiteDone()) yield return null;
            }

            director.Play(sequence, ignorePlayPolicy);
        }
        finally { _pending = false; }
    }

    bool PrerequisiteDone()
    {
        bool started = DialogueState.HasStarted(playAfter) || DialogueState.HasPlayed(playAfter);
        return started && director.Current != playAfter;
    }
}
