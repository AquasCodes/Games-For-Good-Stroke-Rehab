using UnityEngine;

/// <summary>
/// Guarantees each scene has exactly one AudioListener so per-scene background
/// music can play. Scenes without a serialized camera/listener (the playable
/// scenes build their setup at runtime) get one attached to Camera.main, with a
/// fallback standalone listener GameObject when no camera exists. Scenes that
/// already serialize an AudioListener (e.g. CalibrationScene) are left alone.
/// </summary>
internal static class SceneAudioListenerBootstrapper
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureListener()
    {
        if (Object.FindAnyObjectByType<AudioListener>() != null) return; // scene already has one

        GameObject listenerGo = new GameObject("SceneAudioListener");
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            listenerGo.transform.SetParent(mainCam.transform, false); // listener follows the camera
        }
        listenerGo.AddComponent<AudioListener>();
        Debug.Log("[SceneAudioListener] Added an AudioListener" +
                  (mainCam != null ? $" to camera '{mainCam.name}'" : "") + " (none in scene).");
    }
}