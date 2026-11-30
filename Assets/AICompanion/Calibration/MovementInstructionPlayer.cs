using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PLAYS ONE MOVEMENT'S INSTRUCTIONS: shows its drawn animation and runs its cues, each one spoken by Buddy
/// (voice and speech bubble) and shown in the subtitle bar. Starting a new one cuts off the old one cleanly.
///
/// Voice can be turned off ("Speak with voice" below, or the preview panel) to tune wording and timing for
/// free: the subtitle and bubble still show, timed by an estimate of reading time (or the audio clip's length).
/// If Buddy is unavailable (no API key, no microphone) it falls back to the same text-only behaviour.
/// </summary>
public class MovementInstructionPlayer : MonoBehaviour
{
    [Header("Buddy (leave empty to find the AvatarBrain in the scene)")]
    public AvatarBrain brain;

    [Header("Screen")]
    public TextMeshProUGUI subtitleText;
    [Tooltip("Where the drawn frames appear.")]
    public Image animationImage;
    [Tooltip("The 'animation placeholder' label. Hidden once real frames are shown.")]
    public GameObject placeholderLabel;
    public TextMeshProUGUI placeholderText;

    [Header("Behaviour")]
    [Tooltip("Untick to skip text-to-speech while tuning (subtitles and bubble still show). Clips on cues still do not play.")]
    public bool speakWithVoice = true;
    [Tooltip("How long to wait for Buddy to finish starting up before showing text only.")]
    public float brainWaitSeconds = 10f;
    [Tooltip("Reading speed used for timing when there is no audio: characters per second.")]
    public float readingCharsPerSecond = 14f;

    public MovementInstruction Current { get; private set; }
    public bool IsPlaying { get; private set; }

    Coroutine _routine, _flip, _speech;
    int _frameIndex;
    float _nextFrameAt;
    bool _locked;
    AvatarSpeechBubble _bubble;

    void Awake()
    {
        if (brain == null) brain = FindAnyObjectByType<AvatarBrain>(FindObjectsInactive.Include);
        if (brain != null) _bubble = brain.GetComponentInChildren<AvatarSpeechBubble>(true);
    }

    void OnDisable() { Stop(); }

    /// <summary>Starts a movement's instructions, cutting off any that are playing.</summary>
    public void Play(MovementInstruction instruction)
    {
        Stop();
        if (instruction == null) return;
        Current = instruction;
        if (subtitleText != null) subtitleText.text = "";
        _routine = StartCoroutine(Run(instruction));
    }

    public void Replay() { if (Current != null) Play(Current); }

    public void Stop()
    {
        if (_routine != null) StopCoroutine(_routine);
        if (_flip != null) StopCoroutine(_flip);
        _routine = null;
        _flip = null;
        StopSpeech();
        ReleaseLock();
        IsPlaying = false;
    }

    void StopSpeech()
    {
        if (_speech == null || brain == null) { _speech = null; return; }
        var src = brain.GetComponent<AudioSource>();
        // Audio already playing: stopping it lets the brain's own line routine finish and reset itself.
        // Still fetching speech: cancel that routine so the old line can never play late.
        if (src != null && src.isPlaying) src.Stop();
        else brain.StopCoroutine(_speech);
        _speech = null;
    }

    void ReleaseLock()
    {
        if (_locked && brain != null) brain.ScriptedLock = false;
        _locked = false;
    }

    IEnumerator Run(MovementInstruction ins)
    {
        IsPlaying = true;
        SetupAnimation(ins);

        var cues = new List<InstructionCue>();
        foreach (var c in ins.cues)
            if (c != null && c.enabled && (!string.IsNullOrWhiteSpace(c.text) || c.audioClip != null)) cues.Add(c);
        cues.Sort((a, b) => a.atSeconds.CompareTo(b.atSeconds));

        // Wait for Buddy to finish starting, so the first line is not lost.
        bool useVoice = speakWithVoice && brain != null;
        if (useVoice && !(brain.IsReady || brain.IsError))
        {
            float until = Time.time + brainWaitSeconds;
            while (!(brain.IsReady || brain.IsError) && Time.time < until) yield return null;
        }
        useVoice = useVoice && brain.IsReady && !brain.IsError;

        float t0 = Time.time;
        foreach (var cue in cues)
        {
            while (Time.time - t0 < cue.atSeconds) yield return null;

            if (cue.showFrame >= 0) ShowFrame(ins, cue.showFrame);
            string text = Resolve(cue.text);
            if (subtitleText != null) subtitleText.text = text;

            if (useVoice && !brain.IsError)
            {
                // Don't start in the middle of a normal conversation turn.
                float until = Time.time + 15f;
                while (brain.CurrentState != AvatarBrain.State.Idle && !brain.IsError && Time.time < until) yield return null;
                brain.ScriptedLock = true;
                _locked = true;
                _speech = brain.StartCoroutine(brain.SayScripted(text, cue.audioClip));
                yield return _speech;
                _speech = null;
                ReleaseLock();
            }
            else
            {
                float secs = cue.audioClip != null ? cue.audioClip.length
                           : Mathf.Clamp(text.Length / Mathf.Max(1f, readingCharsPerSecond), 2f, 15f);
                if (_bubble != null && text.Length > 0) _bubble.Show(text, secs);
                yield return new WaitForSeconds(secs);
            }
        }

        // The last subtitle stays up while the player does the movement.
        IsPlaying = false;
        _routine = null;
    }

    string Resolve(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string n = (brain != null && brain.persona != null && !string.IsNullOrEmpty(brain.persona.characterName))
                   ? brain.persona.characterName : "your guide";
        return text.Replace("{name}", n).Replace("{NAME}", n);
    }

    // ---------- Drawn animation ----------

    void SetupAnimation(MovementInstruction ins)
    {
        bool has = ins.frames != null && ins.frames.Length > 0 && ins.frames[0] != null;
        if (animationImage != null)
        {
            animationImage.enabled = has;
            if (has) animationImage.sprite = ins.frames[0];
        }
        if (placeholderLabel != null) placeholderLabel.SetActive(!has);
        if (!has && placeholderText != null) placeholderText.text = ins.movementName + "\n(animation placeholder)";

        _frameIndex = 0;
        _nextFrameAt = Time.time + ins.secondsPerFrame;
        if (has && ins.autoPlayFrames && ins.frames.Length > 1) _flip = StartCoroutine(Flipbook(ins));
    }

    IEnumerator Flipbook(MovementInstruction ins)
    {
        while (true)
        {
            if (Time.time >= _nextFrameAt)
            {
                int next = _frameIndex + 1;
                if (next >= ins.frames.Length)
                {
                    if (!ins.loopFrames) yield break;
                    next = 0;
                }
                ShowFrame(ins, next);
            }
            yield return null;
        }
    }

    void ShowFrame(MovementInstruction ins, int index)
    {
        if (ins.frames == null || ins.frames.Length == 0) return;
        _frameIndex = Mathf.Clamp(index, 0, ins.frames.Length - 1);
        _nextFrameAt = Time.time + ins.secondsPerFrame;
        if (animationImage != null && ins.frames[_frameIndex] != null) animationImage.sprite = ins.frames[_frameIndex];
    }
}
