using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Asset holding every possible potion definition. Lives in Resources so it can be
/// reached from anywhere, and persists across scenes because it's an asset.
/// </summary>
[CreateAssetMenu(fileName = "AllPotions", menuName = "Potions/All Potions")]
public class AllPotions : ScriptableObject
{
    private static AllPotions instance;

    public static AllPotions Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<AllPotions>("AllPotions");
                if (instance == null)
                {
                    Debug.LogError("No AllPotions asset found at Resources/AllPotions.");
                }
            }
            return instance;
        }
    }

    [Header("All Potions")]
    [SerializeField] private List<Potion> allPotions = new List<Potion>();

    [Header("Random Rolls")]
    [Tooltip("Stream used to pick random potions and rarities (the Loot stream).")]
    [SerializeField] private RngStreamsConfig rngStreamsConfig;

    [Tooltip("Relative chance of each rarity, in enum order: Common, Rare, UltraRare, Mythic.")]
    [SerializeField] private float[] rarityWeights = { 70f, 20f, 8f, 2f };

    /// <summary>
    /// Returns allPotions list
    /// </summary>
    public List<Potion> GetAllPotions() => allPotions;

    /// <summary>
    /// Picks a random potion definition (each equally likely) and a weighted random rarity.
    /// Used by room spawns and PotionDropper so every random potion rolls the same way.
    /// </summary>
    /// <param name="definition"> The picked shared definition. Do not roll or mutate it. </param>
    /// <param name="rarity"> The rolled rarity </param>
    /// <returns> False if there are no potions or no RngStreamsConfig </returns>
    public bool TryRollRandomPotion(out Potion definition, out Rarity rarity)
    {
        definition = null;
        rarity = Rarity.Common;

        if (allPotions.Count == 0)
        {
            Debug.LogWarning("AllPotions has no potions to roll.", this);
            return false;
        }

        if (rngStreamsConfig == null)
        {
            Debug.LogWarning("AllPotions is missing an RngStreamsConfig, no potion rolled.", this);
            return false;
        }

        RngStream loot = rngStreamsConfig.Get(RngStreamsConfig.RngStreamType.Loot);
        definition = allPotions[loot.Range(0, allPotions.Count)];
        rarity = RollRarity(loot);
        return true;
    }

    /// <summary>
    /// Picks a rarity using rarityWeights, indexed by the Rarity enum
    /// </summary>
    private Rarity RollRarity(RngStream loot)
    {
        float total = 0f;
        foreach (float weight in rarityWeights)
        {
            total += weight;
        }

        float roll = loot.Value() * total;
        for (int i = 0; i < rarityWeights.Length; i++)
        {
            roll -= rarityWeights[i];
            if (roll < 0f)
            {
                return (Rarity)i;
            }
        }

        return Rarity.Common;
    }

    /// <summary>
    /// Finds the matching potion definition, or null if there isn't one.
    /// The returned object is the shared definition — do not roll or mutate it.
    /// </summary>
    public Potion GetPotionFromList(Stat stat, Operation operation)
    {
        foreach (Potion potion in allPotions)
        {
            if (potion.GetStat() == stat
                && potion.GetOperation() == operation)
            {
                return potion;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the matching definition and returns a fresh rolled copy ready to be granted.
    /// </summary>
    public Potion CreatePotion(Stat stat, Rarity rarity, Operation operation)
    {
        Potion definition = GetPotionFromList(stat, operation);
        return definition != null ? definition.CreateRolledInstance(rarity) : null;
    }
}
