using UnityEngine;

[RequireComponent(typeof(HealthComponent))]
public class DeathEffect : MonoBehaviour
{
    [SerializeField] private GameObject deathEffectPrefab;
    [SerializeField] private float effectLifetime = 3f;

    private HealthComponent health;

    private void Awake()
    {
        health = GetComponent<HealthComponent>();
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (deathEffectPrefab == null)
            return;

        GameObject fx = Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);
        float lifetime = effectLifetime;

        // Finds an AudioSource on the prefab root or any of its children
        AudioSource audio = fx.GetComponentInChildren<AudioSource>();
        if (audio != null)
        {
            if (!audio.isPlaying)
            {
                audio.Play();
            }

            // Don't destroy the effect before the sound has finished
            if (audio.clip != null)
            {
                lifetime = Mathf.Max(lifetime, audio.clip.length);
            }
        }

        Destroy(fx, lifetime);
    }
}
