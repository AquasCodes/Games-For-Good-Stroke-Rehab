using UnityEngine;

/// <summary>
/// Per-source gain stage for the music garden parts. AudioSource.volume is clamped
/// to 1 by Unity, so this small DSP filter applies the part's inspector volume on
/// the audio thread, letting stems be boosted up to (and beyond) 2x.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MusicGardenGain : MonoBehaviour
{
    public float gain = 1f;

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float g = gain;
        if (Mathf.Approximately(g, 1f)) return;

        for (int i = 0; i < data.Length; i++)
        {
            data[i] *= g;
        }
    }
}
