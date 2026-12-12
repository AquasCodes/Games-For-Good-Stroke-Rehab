using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CompanionCustomization : MonoBehaviour
{
    public const string DefaultPersonality = "easygoing";
    public const string DefaultHometown = "the-backwoods";
    public const int DefaultTone = 3;
    public const string DefaultPortraitId = "Honeyguide_Guide";

    const string CustomizationPlaceholder = "[CUSTOMIZATION]";
    const string OptionHeading = "## ";
    const string CharacterNameLabel = "**Character Name:**";
    const string AgentIdLabel = "**Agent ID:**";
    const string IntroductionLabel = "**Introduction:**";

    internal struct Option
    {
        public string Id;
        public string Label;
        public string Detail;
        public string Snippet;
        public string CharacterName;
        public string AgentId;
        public string Introduction;
    }

    [SerializeField] TextAsset personalities;
    [SerializeField] TextAsset hometowns;
    [SerializeField] TextAsset tones;

    [Header("Look (chosen with the portrait)")]
    [SerializeField] Material honeyguideMaterial;
    [SerializeField] Material pigeonMaterial;
    [SerializeField] Material ravenMaterial;
    [Tooltip("Renderers to recolour. Empty = every renderer under the companion's AvatarBrain.")]
    [SerializeField] Renderer[] bodyRenderers;

    CharacterPersona runtimePersona;

    // The player's choices, kept in memory for this play session only: they carry through every scene, and each
    // new session starts on the defaults, whichever scene it starts in.
    public static string SelectedPersonality { get; private set; } = DefaultPersonality;
    public static string SelectedHometown { get; private set; } = DefaultHometown;
    public static int SelectedTone { get; private set; } = DefaultTone;
    public static string SelectedPortraitId { get; private set; } = DefaultPortraitId;

    // Also covers the editor when it enters Play mode without reloading scripts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetChoices() =>
        SaveChoices(DefaultPersonality, DefaultHometown, DefaultTone, DefaultPortraitId);

    public static void SaveChoices(string personalityId, string hometownId, int tone, string portraitId = null)
    {
        SelectedPersonality = personalityId;
        SelectedHometown = hometownId;
        SelectedTone = Mathf.Clamp(tone, 1, 5);
        if (!string.IsNullOrEmpty(portraitId))
            SelectedPortraitId = portraitId;
    }

    /// <summary>The saved portrait, or the default HoneyGuide one when nothing (or something unknown) is saved.</summary>
    public static Texture2D FindSelectedPortrait(Texture2D[] portraits)
    {
        string id = SelectedPortraitId;
        Texture2D match = Array.Find(portraits, texture => texture != null && texture.name == id);
        return match != null ? match
            : Array.Find(portraits, texture => texture != null && texture.name == DefaultPortraitId);
    }

    /// <summary>The companion's name, which comes from the saved (or default) hometown.</summary>
    public static string SelectedCharacterName(TextAsset hometowns) =>
        TryReadChoice(hometowns, SelectedHometown, DefaultHometown, out var hometown) ? hometown.CharacterName : null;

    // Lives on a child object of the companion (or on the companion itself), so look the avatar up through parents.
    AvatarBrain Brain => GetComponentInParent<AvatarBrain>(true);

    void Awake()
    {
        ApplyLook(SelectedPortraitId);
        ApplySelection(SelectedPersonality, SelectedHometown, SelectedTone);
    }

    // The portrait names its bird (Honeyguide_*, Pigeon_*, Raven_*); the companion wears that bird's material.
    Material MaterialFor(string portraitId)
    {
        string family = portraitId.Split('_')[0];
        if (family.Equals("Honeyguide", StringComparison.OrdinalIgnoreCase)) return honeyguideMaterial;
        if (family.Equals("Raven", StringComparison.OrdinalIgnoreCase)) return ravenMaterial;
        return pigeonMaterial;
    }

    void ApplyLook(string portraitId)
    {
        Material chosen = MaterialFor(portraitId);
        if (chosen == null) return;
        var brain = Brain;
        Renderer[] renderers = bodyRenderers != null && bodyRenderers.Length > 0
            ? bodyRenderers
            : (brain != null ? brain.GetComponentsInChildren<Renderer>(true) : GetComponentsInChildren<Renderer>(true));
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == chosen || (materials[i] != honeyguideMaterial &&
                    materials[i] != pigeonMaterial && materials[i] != ravenMaterial)) continue;
                materials[i] = chosen;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
    }

    void ApplySelection(string personalityId, string hometownId, int toneLevel)
    {
        var brain = Brain;
        if (brain == null || brain.persona == null)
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
        runtimePersona.systemPrompt = BuildPrompt(runtimePersona.systemPrompt, personality, hometown, tone);

        var live = brain.live != null ? brain.live : brain.GetComponent<AvatarLive>();
        if (brain.talkEngine == AvatarBrain.TalkEngine.Live && live != null &&
            live.provider == AvatarLive.Provider.ElevenLabsAgent && !string.IsNullOrWhiteSpace(hometown.AgentId))
            live.elevenLabsAgentId = hometown.AgentId;
    }

    internal static string BuildPrompt(string basePrompt, Option personality, Option hometown, Option tone)
    {
        string customization = "YOUR VOICE (chosen by the player)\n" +
            DescribeStyle(personality, hometown, tone) + "\n\n" +
            "These settings shape your delivery. The Isles are home and the hometown describes your family roots. " +
            "Blend all three settings into one consistent voice. Follow safety, spoken-reply rules, and coaching " +
            "before tone, then personality, then hometown. Keep instructions clear. Drop jokes and hometown flavor " +
            "when safety or clarity needs it. Use at most one hometown expression per reply and often use none. " +
            "Use normal spelling and let the spoken voice carry the accent.";
        return basePrompt.IndexOf(CustomizationPlaceholder, StringComparison.Ordinal) >= 0
            ? basePrompt.Replace(CustomizationPlaceholder, customization)
            : basePrompt + "\n\n" + customization;
    }

    internal static string DescribeStyle(Option personality, Option hometown, Option tone)
    {
        return "Personality: " + personality.Snippet + "\n" +
            "Where you're from: " + hometown.Snippet + "\n" +
            "Tone: " + tone.Snippet;
    }

    static bool TryReadChoice(TextAsset catalog, string selectedId, string defaultId, out Option option)
    {
        var options = ReadOptions(catalog);
        int index = options.FindIndex(candidate => candidate.Id == selectedId);
        if (index < 0)
            index = options.FindIndex(candidate => candidate.Id == defaultId);
        option = index >= 0 ? options[index] : default;
        return index >= 0;
    }

    internal static List<Option> ReadOptions(TextAsset catalog)
    {
        var options = new List<Option>();
        if (catalog == null)
            return options;

        using var reader = new StringReader(catalog.text);
        var text = new StringBuilder();
        Option option = default;

        void FinishOption()
        {
            option.Snippet = text.ToString().Trim();
            if (!string.IsNullOrEmpty(option.Id) && option.Snippet.Length > 0)
                options.Add(option);
            text.Clear();
        }

        for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
        {
            if (line.StartsWith(OptionHeading, StringComparison.Ordinal))
            {
                FinishOption();
                option = default;
                int split = line.IndexOf(" | ", StringComparison.Ordinal);
                if (split > OptionHeading.Length)
                {
                    option.Id = line.Substring(OptionHeading.Length, split - OptionHeading.Length);
                    string display = line.Substring(split + 3);
                    int detail = display.IndexOf(" | ", StringComparison.Ordinal);
                    option.Label = detail < 0 ? display : display.Substring(0, detail);
                    option.Detail = detail < 0 ? "" : display.Substring(detail + 3);
                }
            }
            else if (!string.IsNullOrEmpty(option.Id))
            {
                if (line.StartsWith(AgentIdLabel, StringComparison.Ordinal))
                    option.AgentId = line.Substring(AgentIdLabel.Length).Trim();
                else if (line.StartsWith(CharacterNameLabel, StringComparison.Ordinal))
                    option.CharacterName = line.Substring(CharacterNameLabel.Length).Trim();
                else if (line.StartsWith(IntroductionLabel, StringComparison.Ordinal))
                    option.Introduction = line.Substring(IntroductionLabel.Length).Trim();
                else
                    text.AppendLine(line);
            }
        }

        FinishOption();
        return options;
    }

    void OnDestroy()
    {
        if (runtimePersona != null)
            Destroy(runtimePersona);
    }
}
