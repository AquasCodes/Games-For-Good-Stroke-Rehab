using System;

/// <summary>
/// Outcome of a single minigame session, shared by the minigames and any UI that
/// reads results. <c>CurrentResult</c> is null while idle.
/// </summary>
[Serializable]
public class MinigameResult
{
    /// <summary>True if the session's goal was reached (fish caught, summit reached).</summary>
    public bool succeeded;

    /// <summary>Optional subject name, e.g. the fish species.</summary>
    public string label;

    /// <summary>Session duration in seconds, when the minigame tracks it.</summary>
    public float durationSeconds;

    /// <summary>Mistake count, when the minigame tracks it.</summary>
    public int misses;

    /// <summary>Number of objects grabbed/collected, when relevant.</summary>
    public int objectsGrabbed;
}
