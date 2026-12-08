using UnityEngine;
using System;

/// <summary>
/// Enum that handles all of the possible Stats
/// </summary>
/// <remarks>
/// Unity saves enums as numbers, so every value is pinned. Never renumber or reuse a number:
/// add new stats at the end. 6 (DashDistance) and 8 (DashInvincibilityTime) were removed.
/// </remarks>
public enum Stat
{
    AttackDamage = 0,
    AttackRate = 1,
    ProjectileSpeed = 2,
    ProjectilePierce = 3,
    ProjectileLifespan = 4,
    MovementSpeed = 5,
    DashCooldown = 7,
    HeadshotMultiplier = 9,
    DamageTaken = 10,
    ParryWindow = 11,
    MaxHealth = 12
}

/// <summary>
/// Serializable class for a StatEntry, which holds fields for the Stat, its base value (usually 1), and the current value
/// after potion modifications have been applied.
/// </summary>
[Serializable]
public class StatEntry
{
    public Stat stat;
    public float baseValue = 1f;
    public float currentValue;

    [Tooltip("Lowest the combined potion multiplier can go (e.g. 0.5 = potions can at most halve this stat). Tarot cards ignore this.")]
    public float minPotionMultiplier = 0f;

    [Tooltip("Highest the combined potion multiplier can go (e.g. 2 = potions can at most double this stat). Tarot cards ignore this.")]
    public float maxPotionMultiplier = 100f;
}

/// <summary>
/// A stat change from a tarot card source. 
/// Used for tracking what modifiers have been applied so they can be removed later.
/// </summary>
public class StatModifier
{
    public Stat Stat;
    public Operation Operation;
    public float Value;
    public TarotCard TarotCard;   // which tarot card added it, so it can be removed later
}
