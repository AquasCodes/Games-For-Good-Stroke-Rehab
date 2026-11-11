using UnityEngine;

/// <summary>
/// Slowly turns the camera for the animated title-screen backdrop (the camera only needs to look around,
/// because the background is a panorama skybox). Put it on the TitleScene's Main Camera.
/// Visual only: it touches nothing else and uses unscaled time so it keeps moving if time is paused.
/// </summary>
public class TitleCameraPan : MonoBehaviour
{
    [Tooltip("Turning speed in degrees per second. 3-5 feels calm.")]
    public float degreesPerSecond = 4f;

    [Tooltip("Optional gentle up/down drift in degrees (0 = none).")]
    public float pitchSwayDegrees = 1.5f;

    [Tooltip("Seconds for one full up/down drift.")]
    public float pitchSwayPeriod = 24f;

    float _startPitch, _yaw;

    void Start()
    {
        var e = transform.eulerAngles;
        _startPitch = e.x > 180f ? e.x - 360f : e.x;
        _yaw = e.y;
    }

    void Update()
    {
        _yaw += degreesPerSecond * Time.unscaledDeltaTime;
        float sway = pitchSwayDegrees > 0f && pitchSwayPeriod > 0.01f
            ? Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / pitchSwayPeriod) * pitchSwayDegrees : 0f;
        transform.rotation = Quaternion.Euler(_startPitch + sway, _yaw, 0f);
    }
}
