using UnityEngine;

/// <summary>
/// Tells the GameManager when the player dies, by listening to the player's HealthComponent.
/// Put this on the player only!!!
/// </summary>
[RequireComponent(typeof(HealthComponent))]
public class PlayerDeathNotifier : MonoBehaviour
{
    private HealthComponent playerHealth;

    private void Awake()
    {
        playerHealth = GetComponent<HealthComponent>();
    }

    private void OnEnable()
    {
        playerHealth.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        playerHealth.OnDeath -= HandleDeath;
    }

    /// <summary>
    /// Reports the player's death to the GameManager when health reaches zero.
    /// </summary>
    private void HandleDeath()
    {
        if (GameManager.Instance != null)
        { GameManager.Instance.PlayerDied(); }
    }
}
