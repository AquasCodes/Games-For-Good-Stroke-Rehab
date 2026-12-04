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

    [Tooltip("Flower model/prefab spawned for this part. Falls back to the garden's Bloom Template when empty.")]
    public GameObject bloomPrefab;

    [Tooltip("Vertical offset for this part's flower when spawned. Positive lifts it up, negative lowers it.")]
    public float spawnHeightOffset = 0f;

    [Tooltip("Song stem/layer for this part. Leave empty until the audio is added.")]
    public AudioClip clip;

    [Range(0f, 2f)]
    [Tooltip("Layer volume. Values above 1 boost the stem; 2 is roughly twice as loud.")]
    public float volume = 1f;

    [Tooltip("Scale multiplier the plant starts at when placed (its sprout size). 0.33 = one third size.")]
    [Min(0f)]
    public float growStartScale = 0.33f;

    [Tooltip("Scale multiplier the plant grows to. 1 = the template's original full size.")]
    [Min(0f)]
    public float growEndScale = 1f;

    [Tooltip("Seconds for the plant to grow from the start scale to the end scale.")]
    [Min(0f)]
    public float growDuration = 1.5f;

    public string Label => string.IsNullOrEmpty(displayName) ? shortName : displayName;

    public string ShortLabel => string.IsNullOrEmpty(shortName) ? "?" : shortName;
}
