using UnityEngine;

/// <summary>
/// Data definition for a fish species. Create one asset per fish via
/// Assets > Create > Fish, then reference them in FishingMinigame.fishPool.
/// </summary>
[CreateAssetMenu(fileName = "NewFish", menuName = "Fish")]
public class Fish : ScriptableObject
{
    [Header("Identity")]
    public string fishName = "Trout";

    [Tooltip("Model prefab spawned/shown when this fish is hooked or displayed.")]
    public GameObject modelPrefab;

    [Tooltip("Optional material override applied to the model's renderers (preferred over texture; " +
             "gives each fish its own shader/normal-map/tint settings).")]
    public Material materialOverride;

    [Tooltip("Optional texture override applied to the model's renderers. Ignored if materialOverride is set.")]
    public Texture texture;

    [Tooltip("Swim/struggle animation clip played while the fish is hooked on the line. " +
             "Leave empty when the modelPrefab animates itself.")]
    public AnimationClip swimClip;

    [Header("Behavior")]
    [Tooltip("Seconds after cast completes before this fish typically bites.")]
    public float biteTimeSeconds = 10f;

    [Tooltip("Seconds the player has to reel it in once it bites.")]
    [Min(1f)] public float fightTimeSeconds = 5f;

    [Tooltip("Reel presses needed to land it (one press = one arm lift).")]
    [Min(1)] public int requiredPresses = 6;

    [Header("Inventory Display")]
    [Tooltip("Icon shown in the inventory grid and detail pane.")]
    public Sprite icon;

    [Tooltip("Default weight (kg) shown in the inventory for this fish.")]
    public float weight = 1f;

    [Tooltip("Default size (cm) shown in the inventory for this fish.")]
    public float size = 30f;

    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

    [Tooltip("Cosmetic rarity tier shown in the inventory.")]
    public Rarity rarity = Rarity.Common;
}