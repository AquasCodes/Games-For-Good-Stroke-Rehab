using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A single caught-fish entry for the inventory: which species (Fish asset)
/// plus the stats rolled/displayed for that specific catch.
/// </summary>
[Serializable]
public class CaughtFishEntry
{
    public Fish fish;
    public float weight;
    public float size;
    public Fish.Rarity rarity;

    public CaughtFishEntry(Fish fish, float weight, float size, Fish.Rarity rarity)
    {
        this.fish = fish;
        this.weight = weight;
        this.size = size;
        this.rarity = rarity;
    }

    public string DisplayName => fish != null ? fish.fishName : "Unknown Fish";
}