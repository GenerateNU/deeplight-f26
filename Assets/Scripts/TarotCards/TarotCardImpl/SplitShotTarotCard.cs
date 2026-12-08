using UnityEngine;

/// <summary>
/// The Split Shot Tarot Card which is in the Wands (offense) suit under the Attack category.
/// When equipped, this Tarot Card does the following behavior:    
/// Every third projectile splits into 3 smaller projectiles on firing
/// Smaller projectiles are the 2 sides and deal 50% of normal projectile damage
/// Compatible with Tracking and Pierce
/// </summary>
[CreateAssetMenu(fileName = "TheSplitShot", menuName = "Tarot/The Split Shot ")]
public class SplitShotTarotCard : TarotCard
{
    public override string CardName
    {
        get
        {
            Debug.Log("The Split Shot");
            return "The Split Shot";
        }
    }

    public override string CardDescription
    {
        get
        {
            Debug.Log("Every third projectile splits into 3 smaller projectiles on firing with the 2 sides dealing 50% of normal projectile damage.");
            return "Every third projectile splits into 3 smaller projectiles on firing with the 2 sides dealing 50% of normal projectile damage.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            return CardRarity.Rare;
        }
    }

    /// <summary>
    /// An abstract method that each tarot card will implement for their special abilities.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        Debug.Log("Tarot Activated!");
    }

    /// <summary>
    /// An abstract method that each tarot card will implement to remove their special abilites when a run ends.
    /// </summary>
    public override void RemoveTarotCard()
    {
        Debug.Log("Tarot removed!");
    }
}
