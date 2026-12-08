using UnityEngine;

/// <summary>
/// The Heal on Parry card
/// When equipped, this Tarot Card does the following behavior:
/// - When the player successfully parries a projectile, 5hp of their health is restored with a 4 second cooldown.
/// </summary>
[CreateAssetMenu(fileName = "HealOnParry", menuName = "Tarot/The Heal On Parry")]
public class HealOnParry : TarotCard
{
    public override string CardName
    {
        get
        {
            Debug.Log("The Heal On Parry");
            return "The Heal On Parry";
        }
    }

    public override string CardDescription
    {
        get
        {
            Debug.Log("When the player successfully parries a projectile, 5hp of their health is restored with a 4 second cooldown.");
            return "When the player successfully parries a projectile, 5hp of their health is restored with a 4 second cooldown.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            Debug.Log(CardRarity.Common);
            return CardRarity.Common;
        }
    }

    [SerializeField] private int _healthIncreaseAmount = 50;
    [SerializeField] private float _cooldownDuration = 4f;

    private TarotContext _context;
    private float _cooldownEndTime;

    /// <summary>
    /// An abstract method that each tarot card will implement for their special abilities.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        _context = context;
        _cooldownEndTime = 0f;

        ThirdPersonController.OnParrySuccess -= OnParry;
        ThirdPersonController.OnParrySuccess += OnParry;
    }

    /// <summary>
    /// An abstract method that each tarot card will implement to remove their special abilites when a run ends.
    /// </summary>
    public override void RemoveTarotCard()
    {
        ThirdPersonController.OnParrySuccess -= OnParry;
    }

    /// <summary>
    /// Called when a parry is Successful, restores 5 HP to the player with a
    /// Cooldown for 4 seconds
    /// </summary>
    private void OnParry()
    {
        if (Time.time < _cooldownEndTime)
        {
            return;
        }

        _context.Player.GetComponent<HealthComponent>().Heal(_healthIncreaseAmount);
        _cooldownEndTime = Time.time + _cooldownDuration;
    }
}
