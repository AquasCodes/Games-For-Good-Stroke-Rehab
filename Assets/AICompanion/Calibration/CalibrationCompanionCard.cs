using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the player's chosen companion (portrait and name) on the calibration screen.
/// Nothing chosen this session = the default HoneyGuide companion.
/// </summary>
public sealed class CalibrationCompanionCard : MonoBehaviour
{
    [SerializeField] RawImage portraitImage;
    [SerializeField] TMP_Text nameLabel;
    [Tooltip("The heading above the demo video: 'Watch <name>'.")]
    [SerializeField] TMP_Text demoHeading;
    [SerializeField] Texture2D[] portraits;
    [SerializeField] TextAsset hometowns;

    void Awake()
    {
        portraitImage.texture = CompanionCustomization.FindSelectedPortrait(portraits);

        string companionName = CompanionCustomization.SelectedCharacterName(hometowns);
        if (string.IsNullOrWhiteSpace(companionName)) return;
        nameLabel.text = companionName;
        demoHeading.text = "Watch " + companionName;
    }
}
