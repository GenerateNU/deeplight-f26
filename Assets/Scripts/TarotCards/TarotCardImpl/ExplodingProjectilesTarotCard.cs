using UnityEngine;

/// <summary>
/// The Exploding Projectiles Tarot Card which is in the Swords (speed and precision) suit under the Attack category.
/// When equipped, this Tarot Card does the following behavior: 
/// - Projectiles explode on impact, dealing small bonus damage to all enemies in a small radius.
/// The goal of this tarot card is to let one projectile damage multiple enemies, helping the player deal with groups.
/// </summary>
[CreateAssetMenu(fileName = "TheExplodingProjectiles", menuName = "Tarot/The Exploding Projectiles")]
public class ExplodingProjectilesTarotCard : TarotCard
{
    public override string CardName
    {
        get
        {
            return "The Exploding Projectiles";
        }
    }

    public override string CardDescription
    {
        get
        {
            return "Player's projectiles explode on impact, dealing small bonus damage to all enemies in a small radius.";

        }
    }

    public override CardRarity Rarity
    {
        get
        {
            return CardRarity.Rare;
        }
    }

    [SerializeField] private int _explosionDamage = 5;

    /// <summary>
    /// To apply tarot card, sets the explosion damage and turns on exploding for all player projectiles.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        // Shared run-time state, so projectiles already in the object pool explode too.
        BaseProjectileBehavior.SetPlayerExplosionDamage(_explosionDamage);
        BaseProjectileBehavior.SetPlayerProjectilesExplode(true);
    }

    /// <summary>
    /// To remove tarot card, turns off exploding for all player projectiles.
    /// </summary>
    public override void RemoveTarotCard()
    {
        BaseProjectileBehavior.SetPlayerProjectilesExplode(false);
    }
}
