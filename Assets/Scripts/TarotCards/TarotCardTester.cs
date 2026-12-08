using UnityEngine;

/// <summary>
/// TEMPORARY: test class for tarot cards.
/// Drag in only the card(s) you want to test; empty slots are skipped.
/// K = simulate an enemy kill (On Kill), L = log current stats,
/// H = player takes 5 damage, J = player heals 5 (Berserk).
/// </summary>
public class TarotCardTester : MonoBehaviour
{
    [Header("Cards to test (leave empty to skip)")]
    [SerializeField] private OnKillTarotCard _onKillCard;
    [SerializeField] private PierceEffectTarotCard _pierceCard;
    [SerializeField] private DecoyDashTarotCard _decoyDashCard;
    [SerializeField] private TheBerserk _berserkCard;
    [SerializeField] private LifestealShotTarotCard _lifestealShotTarotCard;
    [SerializeField] private HealOnDashTarotCard _healOnDashTarotCard;
    [SerializeField] private LastResortDefenceTarotCard _lastResortDefenceTarotCard;
    [SerializeField] private HomingProjectilesTarotCard _homingProjectilesCard;
    [SerializeField] private RiposteTarotCard _riposteCard;
    [SerializeField] private HealOnParry _healOnParryCard;

    [SerializeField] private ExplodingProjectilesTarotCard _explodingProjectilesCard;

    [Header("References")]
    [SerializeField] private StatHandler _statHandler;  // drag the Stat Handler object here
    [SerializeField] private GameObject _player;
    [SerializeField] private GameObject _playerProjectilePrefab;
    [SerializeField] private GameObject _playerHomingProjectilePrefab;

    private TarotContext _context;
    private HealthComponent _playerHealth;

    void Start()
    {
        _context = new TarotContext { Player = _player, StatsHandler = _statHandler, PlayerProjectilePrefab = _playerProjectilePrefab, PlayerHomingProjectilePrefab = _playerHomingProjectilePrefab };
        _playerHealth = _player.GetComponent<HealthComponent>();

        if (_onKillCard != null)
        {
            _onKillCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _onKillCard.CardName);
        }

        if (_pierceCard != null)
        {
            _pierceCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _pierceCard.CardName);
        }

        if (_decoyDashCard != null)
        {
            _decoyDashCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _decoyDashCard.CardName);
        }

        if (_berserkCard != null)
        {
            _berserkCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _berserkCard.CardName);
        }

        if (_lifestealShotTarotCard != null)
        {
            _lifestealShotTarotCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _lifestealShotTarotCard.CardName);
        }

        if (_healOnDashTarotCard != null)
        {
            _healOnDashTarotCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _healOnDashTarotCard.CardName);
        }

        if (_lastResortDefenceTarotCard != null)
        {
            _lastResortDefenceTarotCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _lastResortDefenceTarotCard.CardName);
        }

        if (_homingProjectilesCard != null)
        {
            _homingProjectilesCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _homingProjectilesCard.CardName);
        }

        if (_riposteCard != null)
        {
            _riposteCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _riposteCard.CardName);
        }

        if (_healOnParryCard != null)
        {
            _healOnParryCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _healOnParryCard.CardName);
        }

        if (_explodingProjectilesCard != null)
        {
            _explodingProjectilesCard.ApplyTarotCard(_context);
            Debug.Log("Applied " + _explodingProjectilesCard.CardName);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.K))
        {
            if (_onKillCard != null)
            {
                _onKillCard.HandleEnemyKilled();
                Debug.Log("Simulated kill");
            }
            else
            {
                Debug.Log("No On Kill card assigned, K does nothing.");
            }
        }

        if (Input.GetKeyDown(KeyCode.L))
        {
            Debug.Log($"AttackDamage = {_statHandler.GetStat(Stat.AttackDamage)}, " +
                      $"ProjectilePierce = {_statHandler.GetStat(Stat.ProjectilePierce)} at {Time.time:F1}s");

            Debug.Log($"AttackDamage = {_statHandler.GetStat(Stat.AttackDamage)}, " +
                      $"ProjectilePierce = {_statHandler.GetStat(Stat.ProjectilePierce)} at {Time.time:F1}s " +
                      $"PlayerHealth = {_player.GetComponent<HealthComponent>().GetCurrentHealth()}");
        }

        // Berserk testing: H = take 5 damage, J = heal 5 (must go through HealthComponent so the event fires)
        if (_playerHealth != null)
        {
            if (Input.GetKeyDown(KeyCode.H))
            { _playerHealth.Damage(5); }
            if (Input.GetKeyDown(KeyCode.J))
            { _playerHealth.Heal(5); }
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            Debug.Log("Player Dashed. Decoy should spawn.");
        }
    }

    void OnDestroy()
    {
        if (_onKillCard != null)
        {
            _onKillCard.RemoveTarotCard();
        }

        if (_pierceCard != null)
        {
            _pierceCard.RemoveTarotCard();
        }

        if (_decoyDashCard != null)
        {
            _decoyDashCard.RemoveTarotCard();
        }

        if (_berserkCard != null)
        {
            _berserkCard.RemoveTarotCard();
        }

        if (_lifestealShotTarotCard != null)
        {
            _lifestealShotTarotCard.RemoveTarotCard();
        }

        if (_healOnDashTarotCard != null)
        {
            _healOnDashTarotCard.RemoveTarotCard();
        }

        if (_lastResortDefenceTarotCard != null)
        {
            _lastResortDefenceTarotCard.RemoveTarotCard();
        }

        // Homing touches the player's components, which may already be destroyed when the scene unloads.
        if (_homingProjectilesCard != null && _player != null)
        {
            _homingProjectilesCard.RemoveTarotCard();
        }

        if (_riposteCard != null)
        {
            _riposteCard.RemoveTarotCard();
        }

        if (_healOnParryCard != null)
        {
            _healOnParryCard.RemoveTarotCard();
        }

        if (_homingProjectilesCard != null)
        {
            _homingProjectilesCard.RemoveTarotCard();
        }

        if (_riposteCard != null)
        {
            _riposteCard.RemoveTarotCard();
        }

        if (_healOnParryCard != null)
        {
            _healOnParryCard.RemoveTarotCard();
        }

        if (_explodingProjectilesCard != null)
        {
            _explodingProjectilesCard.RemoveTarotCard();
        }
    }
}
