using System;
using System.IO;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AvatarBrain))]
public sealed class CompanionCustomization : MonoBehaviour
{
    const string PersonalityKey = "Companion.Personality";
    const string HometownKey = "Companion.Hometown";
    const string ToneKey = "Companion.Tone";

    public const string DefaultPersonality = "easygoing";
    public const string DefaultHometown = "the-backwoods";
    public const int DefaultTone = 2;

    const string CustomizationPlaceholder = "[CUSTOMIZATION]";
    const string OptionHeading = "## ";
    const string CharacterNameLabel = "**Character Name:**";
    const string AgentIdLabel = "**Agent ID:**";

    struct Option
    {
        public string Snippet;
        public string CharacterName;
        public string AgentId;
    }

    [SerializeField] TextAsset personalities;
    [SerializeField] TextAsset hometowns;
    [SerializeField] TextAsset tones;

    CharacterPersona runtimePersona;

    public static string SelectedPersonality => PlayerPrefs.GetString(PersonalityKey, DefaultPersonality);
    public static string SelectedHometown => PlayerPrefs.GetString(HometownKey, DefaultHometown);
    public static int SelectedTone => Mathf.Clamp(PlayerPrefs.GetInt(ToneKey, DefaultTone), 1, 5);

    // Call from the customization panel when the player confirms the three choices.
    public static void SaveChoices(string personalityId, string hometownId, int tone)
    {
        PlayerPrefs.SetString(PersonalityKey, personalityId);
        PlayerPrefs.SetString(HometownKey, hometownId);
        PlayerPrefs.SetInt(ToneKey, Mathf.Clamp(tone, 1, 5));
        PlayerPrefs.Save();
    }

    void Awake()
    {
        ApplySelection(SelectedPersonality, SelectedHometown, SelectedTone);
    }

    void ApplySelection(string personalityId, string hometownId, int toneLevel)
    {
        var brain = GetComponent<AvatarBrain>();
        if (brain.persona == null)
        {
            Debug.LogWarning("Companion customization needs a base Persona on AvatarBrain.", this);
            return;
        }

        runtimePersona = Instantiate(brain.persona);
        brain.persona = runtimePersona;

        if (!TryReadChoice(personalities, personalityId, DefaultPersonality, out var personality) ||
            !TryReadChoice(hometowns, hometownId, DefaultHometown, out var hometown) ||
            !TryReadChoice(tones, toneLevel.ToString(), DefaultTone.ToString(), out var tone))
        {
            runtimePersona.systemPrompt = runtimePersona.systemPrompt.Replace(CustomizationPlaceholder, string.Empty);
            Debug.LogWarning("Companion customization could not find a default option in its Markdown files.", this);
            return;
        }

        if (!string.IsNullOrWhiteSpace(hometown.CharacterName))
            runtimePersona.characterName = hometown.CharacterName;
        string customization = "YOUR VOICE (chosen by the player)\n" +
            "Personality: " + personality.Snippet + "\n" +
            "Where you're from: " + hometown.Snippet + "\n" +
            "Tone: " + tone.Snippet + "\n\n" +
            "These settings shape your delivery. The Isles are home and the hometown describes your family roots. " +
            "Blend all three settings into one consistent voice. Follow safety, spoken-reply rules, and coaching " +
            "before tone, then personality, then hometown. Keep instructions clear. Drop jokes and hometown flavor " +
            "when safety or clarity needs it. Use at most one hometown expression per reply and often use none. " +
            "Use normal spelling and let the spoken voice carry the accent.";
        string basePrompt = runtimePersona.systemPrompt;
        runtimePersona.systemPrompt = basePrompt.IndexOf(CustomizationPlaceholder, StringComparison.Ordinal) >= 0
            ? basePrompt.Replace(CustomizationPlaceholder, customization)
            : basePrompt + "\n\n" + customization;

        var live = brain.live != null ? brain.live : GetComponent<AvatarLive>();
        if (brain.talkEngine == AvatarBrain.TalkEngine.Live && live != null &&
            live.provider == AvatarLive.Provider.ElevenLabsAgent && !string.IsNullOrWhiteSpace(hometown.AgentId))
            live.elevenLabsAgentId = hometown.AgentId;
    }

    static bool TryReadChoice(TextAsset catalog, string selectedId, string defaultId, out Option option)
    {
        return TryReadOption(catalog, selectedId, out option) ||
            (selectedId != defaultId && TryReadOption(catalog, defaultId, out option));
    }

    static bool TryReadOption(TextAsset catalog, string id, out Option option)
    {
        option = default;
        if (catalog == null || string.IsNullOrWhiteSpace(id))
            return false;

        using var reader = new StringReader(catalog.text);
        string headerPrefix = OptionHeading + id + " | ";
        var text = new StringBuilder();
        bool inOption = false;

        for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
        {
            if (line.StartsWith(OptionHeading, StringComparison.Ordinal))
            {
                if (inOption)
                    break;

                inOption = line.StartsWith(headerPrefix, StringComparison.Ordinal);
            }
            else if (inOption)
            {
                if (line.StartsWith(AgentIdLabel, StringComparison.Ordinal))
                    option.AgentId = line.Substring(AgentIdLabel.Length).Trim();
                else if (line.StartsWith(CharacterNameLabel, StringComparison.Ordinal))
                    option.CharacterName = line.Substring(CharacterNameLabel.Length).Trim();
                else
                    text.AppendLine(line);
            }
        }

        option.Snippet = text.ToString().Trim();
        return option.Snippet.Length > 0;
    }

    void OnDestroy()
    {
        if (runtimePersona != null)
            Destroy(runtimePersona);
    }
}
