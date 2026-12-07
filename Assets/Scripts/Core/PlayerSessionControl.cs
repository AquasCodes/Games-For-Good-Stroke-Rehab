using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Single authority for "does the player currently have control?".
/// Player control is three globals - PlayerController.InputEnabled, MouseLook.enabled
/// and the cursor lock/visibility - which were previously toggled by every menu and
/// minigame in slightly different ways, causing them to fight each other.
///
/// Owners (a menu, a minigame, a cutscene) request a capability with
/// <see cref="HoldControl"/> and give it back with <see cref="ReleaseControl"/>.
/// Player control is enabled only when no owner holds it, so overlapping systems
/// (e.g. pausing while the music garden is open) compose instead of stomping.
///
/// The PlayerController and its primary MouseLook are cached, so callers never need
/// a per-frame GetComponentInChildren.
/// </summary>
public static class PlayerSessionControl
{
    [System.Flags]
    public enum Control
    {
        None = 0,
        /// <summary>PlayerController.InputEnabled = false.</summary>
        Movement = 1,
        /// <summary>All MouseLook components under the player = false.</summary>
        Look = 2,
        /// <summary>Cursor unlocked and visible (for menus/pointers).</summary>
        Cursor = 4
    }

    private static readonly HashSet<object> movementHolders = new HashSet<object>();
    private static readonly HashSet<object> lookHolders = new HashSet<object>();
    private static readonly HashSet<object> cursorHolders = new HashSet<object>();

    private static PlayerController cachedPlayer;
    private static MouseLook cachedLook;

    /// <summary>The cached primary MouseLook of the current player, or null.</summary>
    public static MouseLook Look
    {
        get { EnsurePlayer(); return cachedLook; }
    }

    /// <summary>The cached PlayerController instance, or null.</summary>
    public static PlayerController Player
    {
        get { EnsurePlayer(); return cachedPlayer; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        movementHolders.Clear();
        lookHolders.Clear();
        cursorHolders.Clear();
        cachedPlayer = null;
        cachedLook = null;
    }

    /// <summary>Requests that the given capabilities stay disabled until released.</summary>
    public static void HoldControl(object owner, Control holds)
    {
        if (owner == null || holds == Control.None) return;
        EnsurePlayer();

        if ((holds & Control.Movement) != 0) movementHolders.Add(owner);
        if ((holds & Control.Look) != 0) lookHolders.Add(owner);
        if ((holds & Control.Cursor) != 0) cursorHolders.Add(owner);

        Apply();
    }

    /// <summary>Gives back capabilities previously requested with <see cref="HoldControl"/>.</summary>
    public static void ReleaseControl(object owner, Control holds)
    {
        if (owner == null) return;
        EnsurePlayer();

        bool releasedMovement = (holds & Control.Movement) != 0 && movementHolders.Remove(owner);
        if ((holds & Control.Look) != 0) lookHolders.Remove(owner);
        if ((holds & Control.Cursor) != 0) cursorHolders.Remove(owner);

        Apply();

        if (releasedMovement && movementHolders.Count == 0 && Player != null)
        {
            Player.ResetVerticalVelocity();
        }
    }

    /// <summary>Releases every capability this owner holds (safe to call when it holds none).</summary>
    public static void ReleaseAll(object owner)
    {
        if (owner == null) return;
        EnsurePlayer();

        bool releasedMovement = movementHolders.Remove(owner);
        lookHolders.Remove(owner);
        cursorHolders.Remove(owner);

        Apply();

        if (releasedMovement && movementHolders.Count == 0 && Player != null)
        {
            Player.ResetVerticalVelocity();
        }
    }

    public static void SyncLook()
    {
        EnsurePlayer();
        if (cachedLook != null) cachedLook.SyncLookFromTransform();
    }

    public static void ResetPitch()
    {
        EnsurePlayer();
        if (cachedLook != null) cachedLook.ResetPitch();
    }

    public static void SetPitchOffset(float degrees)
    {
        EnsurePlayer();
        if (cachedLook != null) cachedLook.SetPitchOffset(degrees);
    }

    /// <summary>Applies the composed state: control is enabled only when nobody holds it.</summary>
    private static void Apply()
    {
        EnsurePlayer();

        if (cachedPlayer != null)
        {
            cachedPlayer.InputEnabled = movementHolders.Count == 0;
        }

        SetAllLooksEnabled(lookHolders.Count == 0);

        bool cursorLocked = cursorHolders.Count == 0;
        Cursor.lockState = cursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !cursorLocked;
    }

    private static void SetAllLooksEnabled(bool enabled)
    {
        if (cachedPlayer == null) return;

        MouseLook[] looks = cachedPlayer.GetComponentsInChildren<MouseLook>(true);
        for (int i = 0; i < looks.Length; i++)
        {
            MouseLook look = looks[i];
            if (look == null) continue;

            // Sync once when handing control back so the view doesn't snap.
            if (enabled && !look.enabled) look.SyncLookFromTransform();
            look.enabled = enabled;
        }
    }

    /// <summary>Resolves and caches the player + MouseLook; resets ownership on player change.</summary>
    private static void EnsurePlayer()
    {
        PlayerController player = PlayerController.Instance;
        if (player == cachedPlayer) return;

        cachedPlayer = player;
        cachedLook = player != null ? player.GetComponentInChildren<MouseLook>(true) : null;

        // A different player means the previous session's owners are gone.
        movementHolders.Clear();
        lookHolders.Clear();
        cursorHolders.Clear();
    }
}
