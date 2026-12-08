using UnityEngine;

/// <summary>
/// The Exploding Projectiles Tarot Card which is in the Swords (speed and precision) suit under the Attack category.
/// When equipped, this Tarot Card does the following behavior: 
/// - Projectiles explode on impact, dealing small bonus damage to all enemies in a small radius.
/// The goal of this tarot card is to have one projectile hit multiple enemies, aiding the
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

    private TarotContext _context;

    /// <summary>
    /// To apply tarot card, adds the new pierce modifier to the player's stats.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        _context = context;
        if (_context == null)
        {
            return;
        }

        if (_context.PlayerProjectilePrefab == null)
        {
            Debug.LogError("PlayerProjectilePrefab is null in TarotContext. Cannot apply Exploding Projectiles Tarot Card.");
            return;
        }

        if (_context.PlayerHomingProjectilePrefab == null)
        {
            Debug.LogError("PlayerHomingProjectilePrefab is null in TarotContext. Cannot apply Exploding Projectiles Tarot Card.");
            return;
        }

        _context.PlayerProjectilePrefab.GetComponent<BaseProjectileBehavior>().SetIsExplodingProjectile(true);
        _context.PlayerProjectilePrefab.GetComponent<BaseProjectileBehavior>().SetExplosionDamage(_explosionDamage);

        _context.PlayerHomingProjectilePrefab.GetComponent<HomingProjectileBehavior>().SetIsExplodingProjectile(true);
        _context.PlayerHomingProjectilePrefab.GetComponent<HomingProjectileBehavior>().SetExplosionDamage(_explosionDamage);
    }

    /// <summary>
    /// To remove tarot card, removes the new pierce modifier from the player's stats.
    /// </summary>
    public override void RemoveTarotCard()
    {
        if (_context == null)
        {
            return;
        }

        _context.PlayerProjectilePrefab.GetComponent<BaseProjectileBehavior>().SetIsExplodingProjectile(false);
        _context.PlayerHomingProjectilePrefab.GetComponent<HomingProjectileBehavior>().SetIsExplodingProjectile(false);
    }
}
