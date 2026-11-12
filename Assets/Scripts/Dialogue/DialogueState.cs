using System.Collections.Generic;
using UnityEngine;

/// <summary>Remembers which sequences have already played, so scenes can be re-entered
/// without repeating the introduction.</summary>
public static class DialogueState
{
    const string PrefsPrefix = "HC_Dialogue_";
    static readonly HashSet<string> _session = new HashSet<string>();

    // Static fields survive Play sessions when "Reload Domain" is disabled in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnLaunch() { _session.Clear(); _started.Clear(); }

    // Sequences that have STARTED at least once this launch, whatever their play policy.
    // DialogueTrigger.playAfter uses this to run one sequence after another.
    static readonly HashSet<string> _started = new HashSet<string>();
    public static void NoteStarted(DialogueSequence seq) { if (seq != null) _started.Add(seq.Id); }
    public static bool HasStarted(DialogueSequence seq) { return seq != null && _started.Contains(seq.Id); }

    public static bool HasPlayed(DialogueSequence seq)
    {
        if (seq == null) return false;
        switch (seq.playPolicy)
        {
            case DialogueSequence.PlayPolicy.OncePerSession: return _session.Contains(seq.Id);
            case DialogueSequence.PlayPolicy.OnceEver: return PlayerPrefs.GetInt(PrefsPrefix + seq.Id, 0) == 1;
            default: return false;
        }
    }

    public static void MarkPlayed(DialogueSequence seq)
    {
        if (seq == null) return;
        switch (seq.playPolicy)
        {
            case DialogueSequence.PlayPolicy.OncePerSession: _session.Add(seq.Id); break;
            case DialogueSequence.PlayPolicy.OnceEver:
                PlayerPrefs.SetInt(PrefsPrefix + seq.Id, 1);
                PlayerPrefs.Save();
                break;
        }
    }

    public static void ClearPlayed(DialogueSequence seq)
    {
        if (seq == null) return;
        _session.Remove(seq.Id);
        PlayerPrefs.DeleteKey(PrefsPrefix + seq.Id);
    }
}
