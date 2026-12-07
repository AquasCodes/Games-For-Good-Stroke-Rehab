using UnityEngine;

/// <summary>
/// Single place for resolving the player's first-person camera.
/// Prefers the MouseLook under the PlayerController, then Camera.main, then a
/// camera under the Player tag. No caching: callers that need to cache can.
/// </summary>
public static class PlayerCamera
{
    /// <summary>Returns the player camera, or null when none can be found.</summary>
    public static Camera Get()
    {
        return TryGet(out Camera camera) ? camera : null;
    }

    /// <summary>Returns the player camera transform, or null when none can be found.</summary>
    public static Transform GetTransform()
    {
        return TryGetTransform(out Transform camera) ? camera : null;
    }

    /// <summary>Resolves the player camera component.</summary>
    public static bool TryGet(out Camera camera)
    {
        camera = null;

        if (TryGetMouseLook(out MouseLook look))
        {
            camera = look.GetComponent<Camera>();
            if (camera == null) camera = look.GetComponentInChildren<Camera>();
            if (camera != null) return true;
        }

        camera = Camera.main;
        if (camera != null) return true;

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null)
        {
            camera = tagged.GetComponentInChildren<Camera>();
            if (camera != null) return true;
        }

        return false;
    }

    /// <summary>Resolves the player camera transform.</summary>
    public static bool TryGetTransform(out Transform camera)
    {
        camera = null;

        if (TryGetMouseLook(out MouseLook look))
        {
            camera = look.transform;
            return true;
        }

        if (Camera.main != null)
        {
            camera = Camera.main.transform;
            return true;
        }

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null)
        {
            Camera cam = tagged.GetComponentInChildren<Camera>();
            if (cam != null)
            {
                camera = cam.transform;
                return true;
            }
        }

        return false;
    }

    /// <summary>Resolves the player's MouseLook component used for camera control.</summary>
    public static bool TryGetMouseLook(out MouseLook look)
    {
        PlayerController player = PlayerController.Instance;
        if (player != null)
        {
            look = player.GetComponentInChildren<MouseLook>();
            if (look != null) return true;
        }

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        look = tagged != null ? tagged.GetComponentInChildren<MouseLook>() : null;
        return look != null;
    }
}
