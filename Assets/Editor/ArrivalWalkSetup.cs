#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Optional helper: creates/positions an "ArrivalWalkEnd" marker in the active
/// scene (defaults to the fishing trigger). Drag it into the ArrivalWalk
/// component's End Point, or keep the name for the auto-find fallback.
/// </summary>
public static class ArrivalWalkSetup
{
    [MenuItem("Tools/G4G/Create Arrival Walk End Marker")]
    public static void CreateEndMarker()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[ArrivalWalkSetup] Exit Play mode first.");
            return;
        }

        GameObject markers = GameObject.Find("ArrivalWalkMarkers");
        if (markers == null)
        {
            markers = new GameObject("ArrivalWalkMarkers");
            Undo.RegisterCreatedObjectUndo(markers, "Create Arrival Walk Markers");
        }

        Transform end = markers.transform.Find("ArrivalWalkEnd");
        if (end == null)
        {
            GameObject go = new GameObject("ArrivalWalkEnd");
            go.transform.SetParent(markers.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "Create Arrival Walk End");
            end = go.transform;
        }

        FishingTrigger trigger = Object.FindAnyObjectByType<FishingTrigger>(FindObjectsInactive.Include);
        if (trigger != null)
        {
            end.SetPositionAndRotation(trigger.transform.position, trigger.transform.rotation);
        }

        EditorSceneManager.MarkSceneDirty(end.gameObject.scene);
        Selection.activeGameObject = end.gameObject;

        Debug.Log("[ArrivalWalkSetup] End marker ready. Drag it into ArrivalWalk's End Point (or keep the name 'ArrivalWalkEnd'), then adjust it on the dock.");
    }
}
#endif
