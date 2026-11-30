using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One thing Buddy says during a movement, and when. Edit these in the Inspector.</summary>
[Serializable]
public class InstructionCue
{
    [Min(0f)]
    [Tooltip("Seconds after the movement's instructions start. If the previous cue is still being spoken " +
             "at this time, this one waits for it to finish (Buddy never talks over himself).")]
    public float atSeconds = 0f;

    [TextArea(2, 6)]
    [Tooltip("What Buddy says. It also appears in the subtitle bar. Use {name} for Buddy's name.")]
    public string text = "";

    [Tooltip("Optional recording. If set it is played instead of generating speech (faster, free, and " +
             "the way to ship the final lines).")]
    public AudioClip audioClip;

    [Tooltip("Optional: switch the drawn animation to this frame (0 = first) when this cue starts. -1 leaves it alone.")]
    public int showFrame = -1;

    [Tooltip("Untick to skip this cue without deleting it.")]
    public bool enabled = true;
}

/// <summary>
/// THE INSTRUCTIONS FOR ONE MOVEMENT: the drawn animation and what Buddy says, with timing.
/// Create with: Create > Highland Coasts > Movement Instruction. There is one per movement (5 in the game).
///
/// Wording, timing and frame changes are all edited here, in the Inspector, so you can match the
/// words to the drawn animation without touching code.
/// </summary>
[CreateAssetMenu(fileName = "NewMovementInstruction", menuName = "Highland Coasts/Movement Instruction")]
public class MovementInstruction : ScriptableObject
{
    [Tooltip("Shown on the placeholder until drawn frames are added.")]
    public string movementName = "";

    [TextArea(1, 3)]
    [Tooltip("Notes for the team. Not spoken or shown.")]
    public string notes = "";

    [Header("Drawn animation (key poses)")]
    [Tooltip("The hand-drawn key poses, in order. Leave empty to show the placeholder.")]
    public Sprite[] frames = new Sprite[0];
    [Tooltip("Cycle through the frames automatically while the instructions play.")]
    public bool autoPlayFrames = true;
    [Min(0.1f)] public float secondsPerFrame = 1.0f;
    [Tooltip("Start over after the last frame. Untick to stop on it.")]
    public bool loopFrames = true;

    [Header("What Buddy says")]
    public List<InstructionCue> cues = new List<InstructionCue>();
}
