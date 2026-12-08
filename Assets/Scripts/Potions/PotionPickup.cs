using UnityEngine;

/// <summary>
/// Script for all potion pickups, applies potion effects to player
/// </summary>
/// <remarks>
/// With randomizeOnSpawn on (the default), the pickup rolls a random potion and rarity from
/// AllPotions when it spawns, so room item spawns can place it as is. Turn it off to hand-place a
/// specific potion using the stat/rarity/operation fields, which must match an AllPotions entry.
/// </remarks>
public class PotionPickup : MonoBehaviour
{
    [Tooltip("Roll a random potion and rarity from AllPotions on spawn, ignoring the fields below.")]
    [SerializeField] private bool randomizeOnSpawn = true;

    [SerializeField] private Stat stat;
    [SerializeField] private Rarity rarity;
    [SerializeField] private Operation operation;

    [Tooltip("Optional. Colours the potion by stat and rarity. Found on this object if left empty.")]
    [SerializeField] private PotionVisual potionVisual;

    private bool initialized;
    private bool consumed;

    /// <summary>
    /// The stat this pickup changes
    /// </summary>
    public Stat Stat => stat;

    /// <summary>
    /// The rarity of this pickup's potion
    /// </summary>
    public Rarity Rarity => rarity;

    /// <summary>
    /// Configures which potion this pickup grants. Call right after spawning.
    /// </summary>
    public void Initialize(Stat stat, Rarity rarity, Operation operation)
    {
        this.stat = stat;
        this.rarity = rarity;
        this.operation = operation;
        initialized = true;
        ApplyVisual();
    }

    /// <summary>
    /// Rolls a random potion if nothing configured this pickup, then colours it
    /// </summary>
    private void Start()
    {
        if (initialized)
        {
            return;
        }

        if (randomizeOnSpawn && AllPotions.Instance != null
            && AllPotions.Instance.TryRollRandomPotion(out Potion definition, out Rarity rolledRarity))
        {
            Initialize(definition.GetStat(), rolledRarity, definition.GetOperation());
            return;
        }

        initialized = true;
        ApplyVisual();
    }

    /// <summary>
    /// Updates the potion's colours to match its stat and rarity
    /// </summary>
    private void ApplyVisual()
    {
        if (potionVisual == null)
        {
            potionVisual = GetComponent<PotionVisual>();
        }

        if (potionVisual != null)
        {
            potionVisual.Apply(stat, rarity);
        }
    }

    /// <summary>
    /// If collision is from the player, adds the potion to the player's stathandler and destroys it
    /// </summary>
    /// <param name="other"> collider that collides with potion </param>
    private void OnTriggerEnter(Collider other)
    {
        // Destroy waits until the end of the frame, so a second player collider could grant it twice
        if (consumed || !other.CompareTag("Player"))
        {
            return;
        }

        StatHandler handler = other.GetComponentInParent<StatHandler>();
        if (handler == null)
        {
            return;
        }

        Potion potion = AllPotions.Instance.CreatePotion(stat, rarity, operation);
        if (potion == null)
        {
            Debug.LogWarning($"No potion definition for {stat}/{operation}.", this);
            return;
        }

        consumed = true;
        handler.AddPotionToList(potion);
        AudioManager.Instance?.PlayPotionPickup();
        Destroy(gameObject);
    }
}
