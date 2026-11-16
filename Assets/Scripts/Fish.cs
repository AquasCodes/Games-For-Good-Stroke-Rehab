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

    [Tooltip("AnimatorController with a Swim state used while hooked. Required for player builds; " +
             "the runtime editor-only controller builder is no longer used.")]
    public RuntimeAnimatorController swimController;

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

    [Header("Weight Range (lbs)")]
    [Tooltip("Minimum weight (lbs) a caught fish of this species can roll.")]
    [Min(0f)] public float minWeight = 1f;

    [Tooltip("Maximum weight (lbs) a caught fish of this species can roll.")]
    [Min(0f)] public float maxWeight = 5f;

    [Header("Size Range (inches)")]
    [Tooltip("Minimum size (inches) a caught fish of this species can roll.")]
    [Min(0f)] public float minSize = 10f;

    [Tooltip("Maximum size (inches) a caught fish of this species can roll.")]
    [Min(0f)] public float maxSize = 20f;

    /// <summary>Rolls this catch's weight (lbs) uniformly inside the species' weight range.</summary>
    public float RollWeight()
    {
        float lo = Mathf.Min(minWeight, maxWeight);
        float hi = Mathf.Max(minWeight, maxWeight);
        return Random.Range(lo, hi);
    }

    /// <summary>Rolls this catch's size (inches) uniformly inside the species' size range.</summary>
    public float RollSize()
    {
        float lo = Mathf.Min(minSize, maxSize);
        float hi = Mathf.Max(minSize, maxSize);
        return Random.Range(lo, hi);
    }

    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

    [Tooltip("Cosmetic rarity tier shown in the inventory.")]
    public Rarity rarity = Rarity.Common;
}