using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PLAYS ONE MOVEMENT'S INSTRUCTIONS: shows its drawn animation and runs its cues in the subtitle bar.
/// Starting a new one cuts off the old one cleanly.
///
/// Text only for now: the companion's voice was removed while the dialogue system is rebuilt on Avatar Kit 2.
/// Cue timing uses the audio clip's length when a cue has one, otherwise an estimate of reading time.
/// </summary>
public class MovementInstructionPlayer : MonoBehaviour
{
    [Header("Screen")]
    public TextMeshProUGUI subtitleText;
    [Tooltip("Where the drawn frames appear.")]
    public Image animationImage;
    [Tooltip("The 'animation placeholder' label. Hidden once real frames are shown.")]
    public GameObject placeholderLabel;
    public TextMeshProUGUI placeholderText;

    [Header("Behaviour")]
    [Tooltip("Replaces {name} in cue text.")]
    public string companionName = "Buddy";
    [Tooltip("Reading speed used for timing when there is no audio: characters per second.")]
    public float readingCharsPerSecond = 14f;

    public MovementInstruction Current { get; private set; }
    public bool IsPlaying { get; private set; }

    Coroutine _routine, _flip;
    int _frameIndex;
    float _nextFrameAt;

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
        IsPlaying = false;
    }

    IEnumerator Run(MovementInstruction ins)
    {
        IsPlaying = true;
        SetupAnimation(ins);

        var cues = new List<InstructionCue>();
        foreach (var c in ins.cues)
            if (c != null && c.enabled && (!string.IsNullOrWhiteSpace(c.text) || c.audioClip != null)) cues.Add(c);
        cues.Sort((a, b) => a.atSeconds.CompareTo(b.atSeconds));

        float t0 = Time.time;
        foreach (var cue in cues)
        {
            while (Time.time - t0 < cue.atSeconds) yield return null;

            if (cue.showFrame >= 0) ShowFrame(ins, cue.showFrame);
            string text = Resolve(cue.text);
            if (subtitleText != null) subtitleText.text = text;

            float secs = cue.audioClip != null ? cue.audioClip.length
                       : Mathf.Clamp(text.Length / Mathf.Max(1f, readingCharsPerSecond), 2f, 15f);
            yield return new WaitForSeconds(secs);
        }

        // The last subtitle stays up while the player does the movement.
        IsPlaying = false;
        _routine = null;
    }

    string Resolve(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string n = string.IsNullOrEmpty(companionName) ? "your guide" : companionName;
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
