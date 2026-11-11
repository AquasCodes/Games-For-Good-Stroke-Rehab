using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// THE OVERHEAD SPEAKER. A separate voice from Buddy: it has its own AudioSource and its own voice
/// settings, and it never touches Buddy's brain, speech bubble, voice or animation.
///
/// Put this on an empty GameObject in a scene (for example over the dock) with an AudioSource next to
/// it. Set the AudioSource's Spatial Blend to 0 for an announcement that is equally loud everywhere,
/// or 1 for one that comes from that spot.
///
/// WHAT IT SAYS, in this order:
///   1. If the dialogue line has an AudioClip, that recording is played.
///   2. Otherwise, if Provider is not "None", the line's text is spoken with text-to-speech:
///        ElevenLabs  - uses the Voice ID and settings below (the key comes from elevenlabs_key.txt,
///                      the same file Buddy uses; no key is stored here).
///        OpenAI      - uses the OpenAI voice below (key from avatar_key.txt).
///      If ElevenLabs is chosen but isn't set up (no Voice ID / no key / request fails), it can fall
///      back to the OpenAI voice so the announcement is never silent.
///   3. If neither works, the text is shown as a subtitle for roughly the time it takes to read.
/// A subtitle bar is shown whenever the announcer speaks.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class OverheadAnnouncer : MonoBehaviour
{
    public enum TtsProvider { None, ElevenLabs, OpenAI }

    [Tooltip("Leave empty to use the AudioSource on this object.")]
    public AudioSource source;

    [Range(0f, 1f)] public float volume = 1f;

    [Header("Text-to-speech (used when a line has no AudioClip)")]
    [Tooltip("None = recordings only (lines without a clip show a subtitle).")]
    public TtsProvider provider = TtsProvider.ElevenLabs;

    [Header("ElevenLabs voice (independent of Buddy's voice)")]
    [Tooltip("elevenlabs.io -> Voices -> click the voice -> copy its ID (about 20 characters). " +
             "Use a different voice from Buddy's so the two sound clearly different.")]
    public string elevenLabsVoiceId = "";
    [Tooltip("eleven_multilingual_v2 = best quality. eleven_flash_v2_5 = much faster, a little less natural.")]
    public string elevenLabsModel = "eleven_multilingual_v2";
    [Tooltip("Off = use the settings saved on the voice in ElevenLabs (recommended).")]
    public bool customVoiceSettings = false;
    [Range(0f, 1f)]
    [Tooltip("Lower = more expressive and varied. Higher = steadier, flatter.")]
    public float stability = 0.5f;
    [Range(0f, 1f)]
    [Tooltip("How closely to stick to the original voice.")]
    public float similarity = 0.75f;

    [Header("OpenAI voice (used when Provider = OpenAI, or as the fallback)")]
    public AvatarVoice.OpenAIVoice openAIVoice = AvatarVoice.OpenAIVoice.onyx;
    public string openAIModel = "gpt-4o-mini-tts";
    [TextArea(2, 3)] public string openAIDirection = "Speak like a clear, friendly public-address announcer.";
    [Tooltip("If ElevenLabs can't be used (no Voice ID, no key, or an error), use the OpenAI voice instead.")]
    public bool fallbackToOpenAI = true;

    [Header("Subtitle")]
    public bool showSubtitle = true;
    public string speakerLabel = "Announcement";
    public int subtitleFontSize = 22;

    [Header("When there is no sound at all")]
    [Tooltip("The subtitle is shown for roughly (characters / this) seconds.")]
    public float charactersPerSecond = 14f;

    string _subtitle = "";
    GUIStyle _style;
    readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();

    public bool IsAnnouncing { get; private set; }

    void Awake()
    {
        if (source == null) source = GetComponent<AudioSource>();
        if (source != null) { source.playOnAwake = false; source.loop = false; }
    }

    /// <summary>Speaks one announcement and finishes when it is over.</summary>
    public IEnumerator Announce(string text, AudioClip clip)
    {
        IsAnnouncing = true;
        text = text ?? "";
        try
        {
            AudioClip toPlay = clip;
            if (toPlay == null && provider != TtsProvider.None && text.Trim().Length > 0)
            {
                var gen = Generate(text);
                yield return StartCoroutine(gen);
                toPlay = _generated;
                _generated = null;
            }

            _subtitle = text;
            if (toPlay != null && source != null)
            {
                source.clip = toPlay;
                source.volume = volume;
                source.Play();
                float guard = Time.time + toPlay.length + 3f;
                yield return null;
                while (source != null && source.isPlaying && Time.time < guard) yield return null;
            }
            else
            {
                float secs = Mathf.Clamp(text.Length / Mathf.Max(1f, charactersPerSecond), 2f, 40f);
                Debug.LogWarning("[Dialogue] Announcer has no audio for this line (no clip and text-to-speech " +
                                 "unavailable). Showing the subtitle only for " + secs.ToString("0.0") + "s.", this);
                yield return new WaitForSeconds(secs);
            }
        }
        finally
        {
            IsAnnouncing = false;
            _subtitle = "";
        }
    }

    AudioClip _generated;

    /// <summary>Makes speech for the text. Result lands in _generated (null on failure). Cached per voice+text.</summary>
    IEnumerator Generate(string text)
    {
        _generated = null;
        string key = provider + "|" + elevenLabsVoiceId + "|" + openAIVoice + "|" + text;
        AudioClip cached;
        if (_cache.TryGetValue(key, out cached) && cached != null) { _generated = cached; yield break; }

        AudioClip clip = null;
        string err = null;

        if (provider == TtsProvider.ElevenLabs)
        {
            err = ElevenLabsProblem();
            if (err == null)
            {
                yield return StartCoroutine(AvatarVoiceAPI.SpeakElevenLabs(text, elevenLabsVoiceId.Trim(), elevenLabsModel,
                    customVoiceSettings, stability, similarity, c => clip = c, e => err = e));
            }
            if (clip == null)
            {
                Debug.LogWarning("[Dialogue] Announcer ElevenLabs unavailable: " + err +
                                 (fallbackToOpenAI ? "\nUsing the OpenAI fallback voice." : ""), this);
            }
        }

        if (clip == null && (provider == TtsProvider.OpenAI || (provider == TtsProvider.ElevenLabs && fallbackToOpenAI)))
        {
            if (!AvatarVoiceAPI.HasKey)
                Debug.LogWarning("[Dialogue] Announcer OpenAI voice unavailable: no avatar_key.txt.", this);
            else
            {
                string err2 = null;
                yield return StartCoroutine(AvatarVoiceAPI.SpeakOpenAI(text, openAIVoice.ToString(), openAIModel,
                    openAIDirection, c => clip = c, e => err2 = e));
                if (clip == null) Debug.LogWarning("[Dialogue] Announcer OpenAI voice failed: " + err2, this);
            }
        }

        if (clip != null) _cache[key] = clip;
        _generated = clip;
    }

    /// <summary>What is missing for ElevenLabs, in plain words, or null if ready.</summary>
    string ElevenLabsProblem()
    {
        string id = (elevenLabsVoiceId ?? "").Trim();
        if (id.Length == 0)
            return "the Announcer's ElevenLabs Voice ID box is empty (OverheadAnnouncer component).";
        if (id.Length > 30)
            return "that Voice ID is " + id.Length + " characters. Use the voice ID from My Voices (about 20 characters), not a Voice Library sharing ID.";
        if (!AvatarVoiceAPI.HasElevenLabsKey)
            return "no ElevenLabs key file. Create elevenlabs_key.txt at: " + AvatarVoiceAPI.ElevenLabsKeyPath;
        return null;
    }

    public void StopNow()
    {
        StopAllCoroutines();
        if (source != null && source.isPlaying) source.Stop();
        IsAnnouncing = false;
        _subtitle = "";
    }

    void OnDisable() { StopNow(); }

    void OnGUI()
    {
        if (!showSubtitle || string.IsNullOrEmpty(_subtitle)) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.box)
            {
                wordWrap = true, fontSize = subtitleFontSize, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(18, 18, 12, 12)
            };
            _style.normal.textColor = Color.white;
        }
        float w = Mathf.Min(Screen.width - 48f, 900f);
        string content = (string.IsNullOrEmpty(speakerLabel) ? "" : "[" + speakerLabel + "]  ") + _subtitle;
        float h = _style.CalcHeight(new GUIContent(content), w - 36f) + 4f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, 60f, w, h), content, _style);
    }
}
