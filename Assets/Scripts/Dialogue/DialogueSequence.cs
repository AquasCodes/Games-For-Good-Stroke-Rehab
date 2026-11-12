using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Who says a line. Buddy uses the Avatar Kit (voice, speech bubble, talking animation).
/// Announcer uses a separate AudioSource and never touches Buddy.</summary>
public enum DialogueSpeaker { Buddy, Announcer }

/// <summary>One line in a sequence. Edit these in the Inspector.</summary>
[Serializable]
public class DialogueLine
{
    [Tooltip("Buddy = spoken by the companion (TTS + speech bubble + talking animation). " +
             "Announcer = the overhead speaker (its own audio source; no bubble, no animation).")]
    public DialogueSpeaker speaker = DialogueSpeaker.Buddy;

    [TextArea(2, 8)]
    [Tooltip("What is said. Use {name} for Buddy's name (taken from the Persona).")]
    public string text = "";

    [Tooltip("Optional. If set, this recording is played instead of generating speech. " +
             "Required for the Announcer until announcer TTS exists.")]
    public AudioClip audioClip;

    [Min(0f)]
    [Tooltip("Seconds of silence before this line starts.")]
    public float delayBefore = 0.3f;

    [Min(0f)]
    [Tooltip("Seconds of silence after this line finishes, before the next one.")]
    public float delayAfter = 0.5f;

    [Tooltip("Untick to skip this line without deleting it (handy for placeholders).")]
    public bool enabled = true;
}

/// <summary>
/// A reusable scripted conversation. Create with: Create > Highland Coasts > Dialogue Sequence.
/// Lines can be added, removed and reordered (drag the handle) in the Inspector.
/// Play one with a DialogueTrigger (or call DialogueDirector.Play from a UnityEvent).
/// </summary>
[CreateAssetMenu(fileName = "NewDialogueSequence", menuName = "Highland Coasts/Dialogue Sequence")]
public class DialogueSequence : ScriptableObject
{
    public enum PlayPolicy
    {
        [Tooltip("Plays every time it is triggered.")] Always,
        [Tooltip("Plays once each time the game is launched. Recommended for user testing.")] OncePerSession,
        [Tooltip("Plays once ever on this machine (saved in PlayerPrefs). Use Tools > Highland Coasts > Reset Dialogue Flags to clear.")] OnceEver
    }

    [Tooltip("Unique name used to remember that this played. Leave empty to use the asset name.")]
    public string id = "";

    [TextArea(1, 3)]
    [Tooltip("Notes for the team. Not spoken.")]
    public string description = "";

    [Tooltip("Prevents the same sequence repeating when its scene is entered again.")]
    public PlayPolicy playPolicy = PlayPolicy.OncePerSession;

    public List<DialogueLine> lines = new List<DialogueLine>();

    public string Id { get { return string.IsNullOrEmpty(id) ? name : id; } }
}
