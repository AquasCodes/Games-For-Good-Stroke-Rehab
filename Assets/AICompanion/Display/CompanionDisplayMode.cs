using System;
using UnityEngine;

/// <summary>How Buddy is shown: in the 3D scene, or as the on-screen portrait only.</summary>
public enum CompanionDisplay { Scene, Portrait }

/// <summary>
/// SHARED DISPLAY-MODE STATE for the AI companion. Static, so it survives scene loads.
///
///   Preferred : what the player chose with Q (Scene by default).
///   Forced    : scenes that need the screen (Calibration, minigames) hold a "force portrait" request.
///               While any is held the effective mode is Portrait, and Q does nothing.
///   Effective : what is actually shown. When the last force is released the preferred mode comes back,
///               which is how "restore Scene Mode afterward" works with no extra bookkeeping.
///
/// The portrait itself is always visible; the mode only decides whether the 3D model is.
/// </summary>
public static class CompanionDisplayMode
{
    public static CompanionDisplay Preferred { get; private set; } = CompanionDisplay.Scene;
    public static bool IsForced { get { return _forceCount > 0; } }
    public static CompanionDisplay Effective { get { return IsForced ? CompanionDisplay.Portrait : Preferred; } }

    /// <summary>Raised whenever the effective mode changes.</summary>
    public static event Action Changed;

    static int _forceCount;

    // Keeps the state clean when Domain Reload is switched off in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        Preferred = CompanionDisplay.Scene;
        _forceCount = 0;
        Changed = null;
    }

    /// <summary>Flips the preferred mode. Returns false (and does nothing) while portrait is forced.</summary>
    public static bool Toggle()
    {
        if (IsForced) return false;
        SetPreferred(Preferred == CompanionDisplay.Scene ? CompanionDisplay.Portrait : CompanionDisplay.Scene);
        return true;
    }

    public static void SetPreferred(CompanionDisplay mode)
    {
        var before = Effective;
        Preferred = mode;
        if (Effective != before && Changed != null) Changed();
    }

    /// <summary>Ask for Portrait Mode (Calibration, minigames). Pair every call with PopForce.</summary>
    public static void PushForce()
    {
        var before = Effective;
        _forceCount++;
        if (Effective != before && Changed != null) Changed();
    }

    public static void PopForce()
    {
        var before = Effective;
        _forceCount = Mathf.Max(0, _forceCount - 1);
        if (Effective != before && Changed != null) Changed();
    }
}
