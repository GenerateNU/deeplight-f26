using System;
using UnityEngine;
/// <summary>
/// The Homing Projectiles Tarot Card which is in the Wands (offense) suit under the Attack category.
/// When equipped, this Tarot Card does the following behavior: 
/// - Pojectiles will lock onto an enemy and arc towards it after being shot.
/// - Homing is still reliant on aim, locking onto the nearest enemy to the projectile's original flight path.
/// - Homing arcs gradually, and can still miss if an enemy isn't within the player's line of sight.
/// The goal of this tarot card is to allow the player to focus more on dodging enemy attacks rather than
/// precisely aiming.
/// </summary>
[CreateAssetMenu(fileName = "TheHomingProjectiles", menuName = "Tarot/The Homing Projectiles")]
public class HomingProjectilesTarotCard : TarotCard
{
    public override string CardName
    {
        get
        {
            Debug.Log("The Homing Projectiles");
            return "The Homing Projectiles";
        }
    }

    public override string CardDescription
    {
        get
        {
            Debug.Log("Player-shot projectiles will lock onto a nearby enemy and arc towards them instead of flying straight.");
            return "Player-shot projectiles will lock onto a nearby enemy and arc towards them instead of flying straight.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            Debug.Log(CardRarity.Legendary);
            return CardRarity.Legendary;
        }
    }

    [SerializeField] private GameObject homingProjectilePrefab;

    private TarotContext context;
    private GameObject originalProjectilePrefab;

    /// <summary>
    /// To apply tarot card, switches the player's projectile prefab and records the original.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        if (homingProjectilePrefab == null)
        {
            Debug.Log("Homing projectile prefab cannot be null.")
            return;
        }

        if(context.Player.TryGetComponent<PlayerShootProjectile>(out PlayerShootProjectile psp))
        {
            originalProjectilePrefab = psp.GetPlayerProjectile();
            psp.SetPlayerProjectile(homingProjectilePrefab);
        }
    }

    /// <summary>
    /// To remove tarot card, resets the player projectile to what it was before this card was applied.
    /// </summary>
    public override void RemoveTarotCard()
    {
        if (originalProjectilePrefab == null)
        {
            Debug.Log("Original projectile prefab was not properly recorded.")
            return;
        }

        if(context.Player.TryGetComponent<PlayerShootProjectile>(out PlayerShootProjectile psp))
        {
            psp.SetPlayerProjectile(originalProjectilePrefab);
            originalProjectilePrefab = null;
        }
    }
}