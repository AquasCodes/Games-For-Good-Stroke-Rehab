using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Session-wide store for completed minigame results, so UI (the pause-menu
/// scoreboard) doesn't depend on a specific minigame. Bounded so it can't grow
/// without limit. Cleared on domain reload.
/// </summary>
public static class MinigameResultsStore
{
    private const int MaxStoredResults = 20;

    private static readonly List<MinigameResult> results = new List<MinigameResult>();

    public static int Count => results.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        results.Clear();
    }

    /// <summary>Records a completed session. Oldest entries are dropped past the cap.</summary>
    public static void Add(MinigameResult result)
    {
        if (result == null) return;

        results.Add(result);

        int overflow = results.Count - MaxStoredResults;
        if (overflow > 0) results.RemoveRange(0, overflow);
    }

    public static void Clear()
    {
        results.Clear();
    }

    /// <summary>Formats the most recent results (newest first) for the scoreboard.</summary>
    public static string GetResultsText(int maxEntries = 10, string header = "CLIMB RECORDS")
    {
        StringBuilder sb = new StringBuilder();
        if (!string.IsNullOrEmpty(header)) sb.AppendLine("<b>" + header + "</b>");

        if (results.Count == 0)
        {
            sb.AppendLine("No completed climbs yet!");
            return sb.ToString();
        }

        int start = Mathf.Max(0, results.Count - Mathf.Max(1, maxEntries));
        for (int i = results.Count - 1; i >= start; i--)
        {
            MinigameResult r = results[i];
            sb.AppendLine($"#{results.Count - i} — {r.durationSeconds:0.0}s  ({r.misses} miss{(r.misses == 1 ? "" : "es")})");
        }

        return sb.ToString();
    }
}
