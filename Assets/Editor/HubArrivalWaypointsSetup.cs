#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Hub-only helper: gives the cable-car arrival walk a route of intermediate
/// nodes to pass through before its final end point. The waypoints are
/// assigned as a prefab-instance override, so the shared CableCar prefab and
/// the other scenes that use it keep their original single-destination walk.
/// </summary>
public static class HubArrivalWaypointsSetup
{
    private const string RouteRootName = "HubArrivalWaypoints";
    private const int DefaultNodeCount = 3;

    [MenuItem("Tools/Highland Coasts/Add Hub Arrival Waypoints")]
    public static void AddHubWaypoints()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[HubArrivalWaypointsSetup] Exit Play mode first.");
            return;
        }

        if (!TryGetHubContext(out ArrivalWalk arrivalWalk, out Transform spawnPoint, out Transform endPoint))
        {
            return;
        }

        GameObject routeRoot = GameObject.Find(RouteRootName);
        if (routeRoot == null)
        {
            routeRoot = new GameObject(RouteRootName);
            Undo.RegisterCreatedObjectUndo(routeRoot, "Create Hub Arrival Waypoints");
        }

        Vector3 start = spawnPoint != null ? spawnPoint.position : arrivalWalk.transform.position;
        Vector3 finish = endPoint.position;

        Transform[] nodes = new Transform[DefaultNodeCount];
        for (int i = 0; i < DefaultNodeCount; i++)
        {
            string nodeName = "HubWalkNode" + (i + 1);
            Transform node = routeRoot.transform.Find(nodeName);
            if (node == null)
            {
                GameObject go = new GameObject(nodeName);
                go.transform.SetParent(routeRoot.transform, false);
                Undo.RegisterCreatedObjectUndo(go, "Create Hub Arrival Waypoint");
                float t = (i + 1f) / (DefaultNodeCount + 1f);
                go.transform.position = Vector3.Lerp(start, finish, t);
                node = go.transform;
            }
            nodes[i] = node;
        }

        Undo.RecordObject(arrivalWalk, "Set Hub Arrival Waypoints");
        SerializedObject serializedWalk = new SerializedObject(arrivalWalk);
        SerializedProperty waypoints = serializedWalk.FindProperty("waypoints");
        waypoints.arraySize = nodes.Length;
        for (int i = 0; i < nodes.Length; i++)
        {
            waypoints.GetArrayElementAtIndex(i).objectReferenceValue = nodes[i];
        }
        serializedWalk.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(arrivalWalk);

        EditorSceneManager.MarkSceneDirty(arrivalWalk.gameObject.scene);
        Selection.activeGameObject = routeRoot;

        Debug.Log("[HubArrivalWaypointsSetup] Added " + nodes.Length +
                  " route nodes between the cable car and its end point. Move " + RouteRootName +
                  "'s children in the Hierarchy to shape the walk, then save HubScene. " +
                  "This only affects HubScene; the CableCar prefab and other scenes are unchanged.");
    }

    [MenuItem("Tools/Highland Coasts/Clear Hub Arrival Waypoints")]
    public static void ClearHubWaypoints()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[HubArrivalWaypointsSetup] Exit Play mode first.");
            return;
        }

        ArrivalWalk arrivalWalk = Object.FindAnyObjectByType<ArrivalWalk>(FindObjectsInactive.Include);
        if (arrivalWalk != null)
        {
            Undo.RecordObject(arrivalWalk, "Clear Hub Arrival Waypoints");
            SerializedObject serializedWalk = new SerializedObject(arrivalWalk);
            serializedWalk.FindProperty("waypoints").arraySize = 0;
            serializedWalk.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(arrivalWalk);
            EditorSceneManager.MarkSceneDirty(arrivalWalk.gameObject.scene);
        }

        GameObject routeRoot = GameObject.Find(RouteRootName);
        if (routeRoot != null)
        {
            Undo.DestroyObjectImmediate(routeRoot);
        }

        Debug.Log("[HubArrivalWaypointsSetup] Cleared the HubScene arrival route.");
    }

    private static bool TryGetHubContext(out ArrivalWalk arrivalWalk, out Transform spawnPoint, out Transform endPoint)
    {
        arrivalWalk = null;
        spawnPoint = null;
        endPoint = null;

        var activeScene = EditorSceneManager.GetActiveScene();
        if (!activeScene.IsValid() || activeScene.name != "HubScene")
        {
            Debug.LogWarning("[HubArrivalWaypointsSetup] Open the HubScene first. This change is hub-only by design.");
            return false;
        }

        arrivalWalk = Object.FindAnyObjectByType<ArrivalWalk>(FindObjectsInactive.Include);
        if (arrivalWalk == null)
        {
            Debug.LogWarning("[HubArrivalWaypointsSetup] No ArrivalWalk found in the active scene.");
            return false;
        }

        spawnPoint = FindTransform("SpawnPoint");
        endPoint = FindTransform("ArrivalWalkEnd");
        if (endPoint == null)
        {
            Debug.LogWarning("[HubArrivalWaypointsSetup] No ArrivalWalkEnd marker found in the active scene.");
            return false;
        }

        return true;
    }

    private static Transform FindTransform(string name)
    {
        Transform[] transforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].name == name) return transforms[i];
        }
        return null;
    }
}
#endif
