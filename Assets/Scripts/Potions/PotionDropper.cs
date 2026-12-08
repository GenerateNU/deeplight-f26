using UnityEngine;

/// <summary>
/// Spawns potions on event
/// </summary>
/// <remarks>
/// Not used in the game loop right now (potions only come from room item spawns). Kept for
/// testing with TempDebugPotionSpawner and in case something should drop potions later.
/// </remarks>
public class PotionDropper : MonoBehaviour
{
    [SerializeField] private RngStreamsConfig rngConfig;
    [SerializeField, Range(0f, 1f)] private float chanceOfDrop = 0.15f;
    [SerializeField] private PotionPickup pickupPrefab;

    /// <summary>
    /// Anything destructible or killable that should drop a potion calls this method when destroyed
    /// </summary>
    public void OnDeath()
    {
        if (rngConfig == null)
        {
            Debug.LogWarning("PotionDropper is missing an RngStreamsConfig, no potion dropped.", this);
            return;
        }

        if (rngConfig.Get(RngStreamsConfig.RngStreamType.Loot).Chance(chanceOfDrop))
        {
            Drop();
        }
    }

    /// <summary>
    /// Spawns a pickup for a random potion with a random rarity at this object's position.
    /// Rarity weights live on the AllPotions asset.
    /// </summary>
    public void Drop()
    {
        if (pickupPrefab == null)
        {
            Debug.LogWarning("PotionDropper needs a pickup prefab.", this);
            return;
        }

        if (!AllPotions.Instance.TryRollRandomPotion(out Potion randomPotion, out Rarity rarity))
        {
            return;
        }

        PotionPickup pickup = Instantiate(pickupPrefab, transform.position, Quaternion.identity);
        pickup.Initialize(randomPotion.GetStat(), rarity, randomPotion.GetOperation());
    }
}
