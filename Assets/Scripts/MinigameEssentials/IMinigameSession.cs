using System;

/// <summary>
/// Common lifecycle contract for the playable minigames. Fishing and climbing
/// implement it, so input readers and triggers can depend on this instead of a
/// concrete type. The hub music garden uses its own sandbox lifecycle.
/// </summary>
public interface IMinigameSession
{
    /// <summary>True only while the session is accepting gameplay input.</summary>
    bool IsPlaying { get; }

    /// <summary>True during any active phase (preview/playing/result); false when idle.</summary>
    bool IsActiveSession { get; }

    /// <summary>Result of the last session, or null while idle.</summary>
    MinigameResult CurrentResult { get; }

    event Action Started;
    event Action Ended;

    void StartMinigame();
    void CancelMinigame();
}
