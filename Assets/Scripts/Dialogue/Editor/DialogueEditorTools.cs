using UnityEditor;
using UnityEngine;

/// <summary>Editor helper: clears the "already played" flags saved by the Once Ever policy.</summary>
public static class DialogueEditorTools
{
    [MenuItem("Tools/Highland Coasts/Reset Dialogue Flags")]
    static void ResetFlags()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:DialogueSequence"))
        {
            var seq = AssetDatabase.LoadAssetAtPath<DialogueSequence>(AssetDatabase.GUIDToAssetPath(guid));
            if (seq == null) continue;
            DialogueState.ClearPlayed(seq);
            n++;
        }
        PlayerPrefs.Save();
        Debug.Log("[Dialogue] Cleared played-flags for " + n + " sequence(s).");
    }
}
