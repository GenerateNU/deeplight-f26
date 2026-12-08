using System.Collections;
using UnityEngine;

/// <summary>
/// Player's health bar UI reactions:
/// - Shakes the health bar when they take damage
/// - Pulses the health bar when they gain health
/// </summary>
public class HealthBarReaction : MonoBehaviour
{
    [SerializeField] private HealthComponent playerHealth;
    [SerializeField] private int currentHealth;
    [SerializeField] private RectTransform target;

    /// PULSE VARIABLES
    [SerializeField] private float restScale = 1f;
    [SerializeField] private float pulseBump = .15f;
    [SerializeField] private float maxScale = 2f;
    [SerializeField] private float returnSpeed = 3f;
    private float currentScale;
    private Vector3 baseScale;

    /// SHAKE VARIABLES
    [SerializeField] private float shakeMagnitude = 12f;  // pixels at the start of the shake
    [SerializeField] private float shakeDecay = 40f;      // pixels/sec it loses (12 / 40 ≈ 0.3s)
    private float currentShake;
    private Vector2 basePosition;

    private void Awake()
    {
        if (!target)
        {
            Debug.LogError("HealthBarReaction is missing a target RectTransform", this);
            return;
        }

        baseScale = target.localScale;
        basePosition = target.anchoredPosition;
    }

    private void OnEnable()
    {
        if (!playerHealth)
        {
            Debug.LogError("HealthBarReaction is missing a playerHealth HealthComponent", this);
            return;
        }

        playerHealth.OnHealthChanged += TriggerFeedback;
        currentHealth = playerHealth.GetCurrentHealth();
        currentScale = restScale;
    }

    private void OnDisable()
    {
        if (playerHealth)
        {
            playerHealth.OnHealthChanged -= TriggerFeedback;
        }

        if (target)
        {
            target.localScale = baseScale;
            target.anchoredPosition = basePosition;
        }
    }

    /// <summary>
    /// Called when the player's health updates & applies health bar UI feedback
    /// </summary>
    /// <param name="newCurrentHealth"> New current health of the player </param>
    /// <param name="maxHealth"> Max health the player can have </param>
    private void TriggerFeedback(int newCurrentHealth, int maxHealth)
    {
        if (newCurrentHealth < currentHealth)
        {
            ShakeHealthBar();
        }
        else if (newCurrentHealth > currentHealth)
        {
            PulseHealthBar();
        }
        currentHealth = newCurrentHealth;
    }

    /// <summary>
    /// Makes player health bar shake
    /// </summary>
    private void ShakeHealthBar()
    {
        currentShake = shakeMagnitude;
    }

    /// <summary>
    /// Makes player health bar pulse
    /// </summary>
    private void PulseHealthBar()
    {
        currentScale = Mathf.Min(currentScale + pulseBump, maxScale);
    }

    /// <summary>
    /// eases the healthbar back to its restScale and settles the shake back to its rest position.
    /// </summary>
    void Update()
    {
        if (!target)
        {
            return;
        }

        if (currentScale != restScale)
        {
            currentScale = Mathf.MoveTowards(currentScale, restScale, returnSpeed * Time.deltaTime);
            target.localScale = baseScale * currentScale;
        }

        if (currentShake > 0f)
        {
            currentShake = Mathf.MoveTowards(currentShake, 0f, shakeDecay * Time.deltaTime);
            target.anchoredPosition = basePosition + Random.insideUnitCircle * currentShake;
        }
    }
}
