using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// RUNS DIALOGUE SEQUENCES. Lives on the AICompanion prefab next to AvatarBrain.
///
/// Plays one DialogueSequence at a time, line by line, and waits for each speaker to finish before
/// the next delay and line begin, so Buddy and the overhead announcer never overlap.
///   - Buddy lines   -> AvatarBrain.SayScripted (Buddy's voice, speech bubble, talking animation)
///   - Announcer lines -> OverheadAnnouncer (separate audio source, nothing of Buddy's is touched)
///
/// While a sequence runs, push-to-talk is locked. When it ends the lock is released, so normal
/// AI conversation works as before.
///
/// Start one from a DialogueTrigger, or from any UnityEvent (button, gameplay event) by calling
/// Play with a DialogueSequence asset.
/// </summary>
public class DialogueDirector : MonoBehaviour
{
    public enum BusyBehavior
    {
        [Tooltip("A second request while one is playing is dropped.")] Ignore,
        [Tooltip("A second request waits and plays after the current one.")] Queue
    }

    [Header("Wiring (leave empty to auto-find)")]
    public AvatarBrain brain;
    [Tooltip("The overhead speaker for this scene. Only needed if a sequence has Announcer lines.")]
    public OverheadAnnouncer announcer;

    [Header("Behaviour")]
    [Tooltip("Turns off the Avatar Kit's own spoken greeting, so it can't talk over a scripted introduction.")]
    public bool suppressAutoGreeting = true;
    [Tooltip("What to do if a sequence is requested while another is playing.")]
    public BusyBehavior ifBusy = BusyBehavior.Ignore;
    [Tooltip("How long to wait for Buddy to finish starting up before giving up.")]
    public float brainReadyTimeout = 30f;
    public bool logToConsole = true;

    [Header("Events")]
    public UnityEvent onSequenceStarted;
    public UnityEvent onSequenceFinished;

    public bool IsPlaying { get { return _current != null; } }
    public DialogueSequence Current { get { return _current; } }

    DialogueSequence _current;
    Coroutine _routine;
    readonly System.Collections.Generic.Queue<DialogueSequence> _queue = new System.Collections.Generic.Queue<DialogueSequence>();

    void Awake()
    {
        if (brain == null) brain = GetComponent<AvatarBrain>();
        // Awake runs before AvatarBrain.Start, so this takes effect in time.
        if (suppressAutoGreeting && brain != null) brain.greetOnStart = false;
    }

    /// <summary>True once Buddy has started up and can speak (or has failed to).</summary>
    public bool BrainSettled { get { return brain == null || brain.IsReady || brain.IsError; } }

    /// <summary>Plays a sequence. Returns false if it was ignored (already played, busy, or empty).
    /// Pass force = true to ignore the sequence's play-once policy.</summary>
    public bool Play(DialogueSequence sequence, bool force = false)
    {
        if (sequence == null) { Log("Play called with no sequence."); return false; }
        if (sequence.lines == null || sequence.lines.Count == 0) { Log("'" + sequence.Id + "' has no lines."); return false; }
        if (!force && DialogueState.HasPlayed(sequence)) { Log("'" + sequence.Id + "' already played (" + sequence.playPolicy + "); skipped."); return false; }

        if (IsPlaying)
        {
            if (ifBusy == BusyBehavior.Queue && sequence != _current && !_queue.Contains(sequence))
            {
                _queue.Enqueue(sequence);
                Log("Busy; queued '" + sequence.Id + "'.");
                return true;
            }
            Log("Busy with '" + _current.Id + "'; ignored '" + sequence.Id + "'.");
            return false;
        }

        DialogueState.MarkPlayed(sequence);    // mark now so a double trigger can't repeat it
        DialogueState.NoteStarted(sequence);
        _current = sequence;
        _routine = StartCoroutine(Run(sequence));
        return true;
    }

    /// <summary>For UnityEvents: plays a sequence, respecting its play-once policy.</summary>
    public void PlaySequence(DialogueSequence sequence) { Play(sequence, false); }

    /// <summary>Cuts off the current sequence and clears the queue. Buddy's line is stopped too.</summary>
    public void Stop()
    {
        _queue.Clear();
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        if (_current != null && brain != null)
        {
            var src = brain.GetComponent<AudioSource>();
            if (src != null && src.isPlaying) src.Stop();
        }
        if (announcer != null) announcer.StopNow();
        Release();
    }

    void OnDisable() { if (IsPlaying) Stop(); }

    IEnumerator Run(DialogueSequence seq)
    {
        Log("Starting '" + seq.Id + "'.");
        onSequenceStarted.Invoke();

        // 1. Wait for Buddy to finish starting (memory fold-in) so his first line isn't lost.
        if (brain != null && !BrainSettled)
        {
            float until = Time.time + brainReadyTimeout;
            while (!BrainSettled && Time.time < until) yield return null;
            if (!BrainSettled) Log("Buddy not ready after " + brainReadyTimeout + "s; continuing anyway.");
        }

        // 2. Don't start in the middle of a normal conversation turn.
        yield return WaitForBrainIdle(15f);
        if (brain != null) brain.ScriptedLock = true;

        // 3. The lines.
        for (int i = 0; i < seq.lines.Count; i++)
        {
            var line = seq.lines[i];
            if (line == null || !line.enabled) continue;
            if (string.IsNullOrWhiteSpace(line.text) && line.audioClip == null) continue;

            if (line.delayBefore > 0f) yield return new WaitForSeconds(line.delayBefore);

            string text = ResolveText(line.text);
            if (line.speaker == DialogueSpeaker.Buddy)
            {
                if (brain == null || brain.IsError)
                    Log("Skipping Buddy line " + (i + 1) + ": Buddy is unavailable.");
                else
                {
                    yield return WaitForBrainIdle(15f);
                    yield return brain.StartCoroutine(brain.SayScripted(text, line.audioClip));
                }
            }
            else
            {
                if (announcer == null) announcer = FindFirstObjectByType<OverheadAnnouncer>();
                if (announcer == null)
                    Log("Skipping Announcer line " + (i + 1) + ": no OverheadAnnouncer in this scene.");
                else
                    yield return announcer.StartCoroutine(announcer.Announce(text, line.audioClip));
            }

            if (line.delayAfter > 0f) yield return new WaitForSeconds(line.delayAfter);
        }

        Log("Finished '" + seq.Id + "'.");
        Release();
        onSequenceFinished.Invoke();

        if (_queue.Count > 0) Play(_queue.Dequeue(), false);
    }

    IEnumerator WaitForBrainIdle(float timeout)
    {
        if (brain == null) yield break;
        float until = Time.time + timeout;
        while (!brain.IsError && brain.CurrentState != AvatarBrain.State.Idle && Time.time < until)
            yield return null;
    }

    void Release()
    {
        if (brain != null) brain.ScriptedLock = false;
        _current = null;
        _routine = null;
    }

    string ResolveText(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string n = (brain != null && brain.persona != null && !string.IsNullOrEmpty(brain.persona.characterName))
                   ? brain.persona.characterName : "your guide";
        return text.Replace("{name}", n).Replace("{NAME}", n);
    }

    void Log(string msg) { if (logToConsole) Debug.Log("[Dialogue] " + msg, this); }
}
