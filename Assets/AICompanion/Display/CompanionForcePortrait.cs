using UnityEngine;

/// <summary>
/// Put this in any scene (Calibration, Fishing, Rock Climbing) where Buddy must stay in Portrait Mode.
/// While this component is enabled, the 3D model is hidden and Q is ignored. When the scene unloads, the
/// request is released and the player's own choice (Scene or Portrait) comes back.
/// </summary>
public class CompanionForcePortrait : MonoBehaviour
{
    bool _pushed;

    void OnEnable()
    {
        if (_pushed) return;
        _pushed = true;
        CompanionDisplayMode.PushForce();
    }

    void OnDisable()
    {
        if (!_pushed) return;
        _pushed = false;
        CompanionDisplayMode.PopForce();
    }
}
