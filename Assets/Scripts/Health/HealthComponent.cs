using UnityEngine;
using System;

/// <summary>
/// Health API for any game object.
/// Contains a max health and current health, and an event for when either variable changes.
/// Also an event for when the game object dies, or the health <=0.
///
/// Any component that needs to update based on changes to health or when the game object dies,
/// should contain listeners to the events.
///
/// Any component that should deal damage or heal the game object can call the Damage or Heal
/// methods.
/// </summary>
public class HealthComponent : MonoBehaviour
{
    [Header("Health Stats")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth = 100;

    private StatHandler _statHandler;
    private GameManager _gameManager;

    // maxHealth before the MaxHealth stat is applied, so potions scale from the original value
    private int _baseMaxHealth;
    /* needed for the last resort defence card which deals with reducing damage percentage wise
     When the damage is reduced or increased by 50%, the old version of Damage() always adds 
     0 damage because Mathf.RoundToInt() rounds to the nearest even int 
     ex: 1 x 0.5 = 0.5 which rounds to 0. 
     */
    private float _damageRemainder;

    /// <summary>
    /// Event that fires when theres any changes to currentHealth or maxHealth.
    /// </summary>
    public event Action<int, int> OnHealthChanged;

    /// <summary>
    /// Event that fires when health reaches 0.
    /// </summary>
    public event Action OnDeath;

    /// <summary>
    /// Runs on start
    /// </summary>
    private void Start()
    {
        _baseMaxHealth = maxHealth;

        if (CompareTag("Player"))
        {
            _statHandler = FindAnyObjectByType<StatHandler>();
            _gameManager = FindAnyObjectByType<GameManager>();
            if (_statHandler != null)
            {
                _statHandler.OnStatChanged += HandleStatChanged;
                maxHealth = Mathf.Max(1, Mathf.RoundToInt(_baseMaxHealth * _statHandler.GetStat(Stat.MaxHealth)));
            }
        }

        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (_gameManager != null)
        {
            OnDeath += _gameManager.PlayerDied;
        }
    }

    /// <summary>
    /// Unsubscribes from the stat handler
    /// </summary>
    private void OnDestroy()
    {
        if (_statHandler != null)
        {
            _statHandler.OnStatChanged -= HandleStatChanged;
        }
    }

    /// <summary>
    /// When the MaxHealth stat changes, rescales max health from its base value. Any max health
    /// gained is also healed, so a max health potion fills the new space instead of leaving it empty
    /// </summary>
    /// <param name="stat"> The stat that changed </param>
    /// <param name="value"> The stat's new value (a multiplier on the base max health) </param>
    private void HandleStatChanged(Stat stat, float value)
    {
        if (stat != Stat.MaxHealth)
        {
            return;
        }

        int newMaxHealth = Mathf.Max(1, Mathf.RoundToInt(_baseMaxHealth * value));
        int gained = newMaxHealth - maxHealth;

        SetMaxHealth(newMaxHealth);
        if (gained > 0)
        {
            Heal(gained);
        }
    }

    /// <summary>
    /// for accessing the current health
    /// </summary>
    /// <returns> current health of game object </returns>
    public int GetCurrentHealth()
    {
        return currentHealth;
    }

    /// <summary>
    /// for accessing the max health
    /// </summary>
    /// <returns> the max health of game object </returns>
    public int GetMaxHealth()
    {
        return maxHealth;
    }

    /// <summary>
    /// Sets a new max health.
    /// In the case that the new max health is lower than the current health,
    /// the current health is set to the max health.
    /// </summary>
    /// <param name="newMaxHealth"> The new max health value </param>
    public void SetMaxHealth(int newMaxHealth)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>
    /// Subtracts damage value from the current health.
    /// Changes state to dead if health goes below 0.
    /// </summary>
    /// <param name="damageVal">
    /// Damage value based on game object
    /// </param>
    public void Damage(int damageVal)
    {
        if (_statHandler != null)
        {
            float scaled = damageVal * _statHandler.GetStat(Stat.DamageTaken) + _damageRemainder;
            damageVal = Mathf.FloorToInt(scaled);
            _damageRemainder = scaled - damageVal;
        }

        if (currentHealth > 0 && damageVal > 0)
        {
            int newHealth = currentHealth - damageVal;

            bool isPlayer = CompareTag("Player");

            if (newHealth > 0)
            {
                currentHealth = newHealth;
                if (isPlayer)
                {
                    AudioManager.Instance?.PlayPlayerHurt();
                }
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
            }
            else
            {
                currentHealth = 0;
                if (isPlayer)
                {
                    AudioManager.Instance?.PlayGameOver();
                }
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
                OnDeath?.Invoke();
                if (_gameManager != null)
                {
                    OnDeath -= _gameManager.PlayerDied;
                }
            }
        }
    }

    /// <summary>
    /// Adds the Heal value to the current health.
    /// caps health at max health.
    /// </summary>
    /// <param name="healVal"> Amount to heal game object </param>
    /// <returns> The amount of health actually restored, 0 if none </returns>
    public int Heal(int healVal)
    {
        if (currentHealth < maxHealth && currentHealth > 0 && healVal > 0)
        {
            int healed = Mathf.Min(healVal, maxHealth - currentHealth);
            currentHealth += healed;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            return healed;
        }
        return 0;
    }

}
