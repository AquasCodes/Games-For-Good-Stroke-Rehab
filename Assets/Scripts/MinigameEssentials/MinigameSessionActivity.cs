using UnityEngine;

/// <summary>
/// Global query for whether any minigame session is currently in an active phase.
/// Systems that should stand down during a minigame (such as the pause menu) can
/// check this without knowing which concrete minigame is running.
/// </summary>
public static class MinigameSessionActivity
{
    /// <summary>True while any <see cref="IMinigameSession"/> reports an active session.</summary>
    public static bool IsAnyActive()
    {
        MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IMinigameSession session && session.IsActiveSession)
            {
                return true;
            }
        }

        return false;
    }
}
