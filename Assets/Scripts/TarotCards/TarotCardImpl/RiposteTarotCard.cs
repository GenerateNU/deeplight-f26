using UnityEngine;

/// <summary>
/// The Riposte card
/// When equipped, this Tarot Card does the following behavior:
/// - Successful parry makes the next attack deals 2x damage, with cooldown
/// of 5 seconds.
/// </summary>
[CreateAssetMenu(fileName = "Riposte", menuName = "Tarot/The Riposte")]
public class RiposteTarotCard : TarotCard
{
    public override string CardName
    {
        get
        {
            return "The Riposte";
        }
    }

    public override string CardDescription
    {
        get
        {
            return "When the player successfully parries a projectile, the next attack deals 2x damage, with cooldown of 5 seconds.";
        }
    }

    public override CardRarity Rarity
    {
        get
        {
            return CardRarity.Common;
        }
    }

    // Multiply modifiers are applied as (1 + value), so 1 = 2x damage.
    [SerializeField] private float _damageBoostPercent = 1f;
    [SerializeField] private float _cooldownDuration = 5f;

    private TarotContext _context;
    private float _cooldownEndTime;
    private bool _boostActive;

    /// <summary>
    /// An abstract method that each tarot card will implement for their special abilities.
    /// It takes in TarotContext which holds objects needed for each tarot card to apply their changes.
    /// </summary>
    /// <param name="context">A class that holds objects needed for tarot cards.</param>
    public override void ApplyTarotCard(TarotContext context)
    {
        // If this card was already applied, clear a pending boost first. Otherwise _boostActive
        // resets to false, AfterFire never removes the old modifier, and the 2x becomes permanent.
        context.StatsHandler.RemoveModifier(this);

        _context = context;
        _cooldownEndTime = 0f;
        _boostActive = false;

        ThirdPersonController.OnParrySuccess -= OnParry;
        ThirdPersonController.OnParrySuccess += OnParry;
        BaseProjectileBehavior.OnPlayerProjectileFired -= AfterFire;
        BaseProjectileBehavior.OnPlayerProjectileFired += AfterFire;
    }

    /// <summary>
    /// An abstract method that each tarot card will implement to remove their special abilites when a run ends.
    /// </summary>
    public override void RemoveTarotCard()
    {
        if (_context != null)
        {
            _context.StatsHandler.RemoveModifier(this);
        }

        _boostActive = false;
        ThirdPersonController.OnParrySuccess -= OnParry;
        BaseProjectileBehavior.OnPlayerProjectileFired -= AfterFire;
    }

    /// <summary>
    /// Called when a parry is successful, makes next attack deals 2x damage with
    /// a cooldown of 5 seconds
    /// </summary>
    private void OnParry()
    {
        if (_boostActive || Time.time < _cooldownEndTime)
        {
            return;
        }

        _context.StatsHandler.AddModifier(Stat.AttackDamage, Operation.Multiply, _damageBoostPercent, this);
        _boostActive = true;
    }

    private void AfterFire()
    {
        if (!_boostActive)
        {
            return;
        }
        _context.StatsHandler.RemoveModifier(this);
        _boostActive = false;
        _cooldownEndTime = Time.time + _cooldownDuration;
    }
}
