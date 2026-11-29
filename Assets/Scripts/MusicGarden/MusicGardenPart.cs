using System;
using UnityEngine;

/// <summary>
/// One selectable sound in the music garden palette. A part belongs to a row in
/// the bottom tray and can be placed on a flower pod. Audio is intentionally
/// optional for now; assign the stem clip when the song audio is ready.
/// </summary>
[Serializable]
public class MusicGardenPart
{
    [Tooltip("Name shown in the palette and when the part is placed.")]
    public string displayName = "Part";

    [Tooltip("Short label shown on the palette icon and the flower pod.")]
    public string shortName = "P";

    [Tooltip("Palette/pod tint for this part.")]
    public Color color = Color.white;

    [Tooltip("Song stem/layer for this part. Leave empty until the audio is added.")]
    public AudioClip clip;

    [Range(0f, 1f)]
    [Tooltip("Layer volume used once audio is wired up.")]
    public float volume = 1f;

    public string Label => string.IsNullOrEmpty(displayName) ? shortName : displayName;

    public string ShortLabel => string.IsNullOrEmpty(shortName) ? "?" : shortName;
}
