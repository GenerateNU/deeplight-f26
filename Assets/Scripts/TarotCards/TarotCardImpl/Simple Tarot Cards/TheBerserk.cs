using UnityEngine;

/// <summary>
/// The Bersek Tarot Card in the Attack category.
/// When equipped, this Tarot Card does the following behavior:
/// - When the player gets a kill, they gain a 1.5x damage boost for 3 seconds, with a 5 second cooldown.
/// The goal of this tarot card is to have increase the player's damage to enemies during specific time periods.
/// </summary>
[CreateAssetMenu(fileName = "TheBerserk", menuName = "Tarot/The Berserk")]
public class TheBerserk : TarotCard
{
    public override string CardName
    {
        get
        {
            Debug.Log("The Berserk");
            return "The Berserk";
        }
    }

    public override string CardDescription
    {
        get
        {
            Debug.Log("When health dips below 10 hp, player attacks deal 2.5x damage.");
            return "When health dips below 10 hp, player attacks deal 2.5x damage.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            Debug.Log(CardRarity.Rare);
            return CardRarity.Rare;
        }
    }

    // Multiply modifiers are applied as (1 + value), so 1.5 = 2.5x damage.
    [SerializeField] private float _damageBoostPercent = 1.5f;
    [SerializeField] private float _healthThreshold = 10f;
    private TarotContext _context;
    private HealthComponent _health;
    private bool _boostActive;

    /// <summary>
    /// An abstract method that each tarot card will implement for their special abilities.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        _context = context;
        _boostActive = false;
        _health = context.Player.GetComponent<HealthComponent>();

        if (_health == null)
        {
            Debug.LogWarning("The Berserk: player has no HealthComponent.");
            return;
        }

        _health.OnHealthChanged -= HandleHealthChange;
        _health.OnHealthChanged += HandleHealthChange;

        // in case the player is already below the threshold
        HandleHealthChange(_health.GetCurrentHealth(), _health.GetMaxHealth());
    }

    /// <summary>
    /// An abstract method that each tarot card will implement to remove their special abilites when a run ends.
    /// </summary>
    public override void RemoveTarotCard()
    {
        if (_health != null)
        { _health.OnHealthChanged -= HandleHealthChange; }

        if (_context != null)
        { _context.StatsHandler.RemoveModifier(this); }

        _boostActive = false;
    }

    /// <summary>
    /// Called whenever player health changes. Adds the damage modifier when health is below the
    /// threshold and removes it when health recovers.
    /// </summary>
    private void HandleHealthChange(int currentHealth, int maxHealth)
    {
        bool shouldBoost = currentHealth < _healthThreshold;

        if (shouldBoost == _boostActive)
        { return; }

        _boostActive = shouldBoost;

        if (shouldBoost)
        { _context.StatsHandler.AddModifier(Stat.AttackDamage, Operation.Multiply, _damageBoostPercent, this); }
        else
        { _context.StatsHandler.RemoveModifier(this); }
    }
}