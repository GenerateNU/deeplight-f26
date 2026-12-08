using UnityEngine;

/// <summary>
/// A script for a prefab that heals the player on collision
/// </summary>
/// <remarks>
/// If the player is at full health the vial stays where it is, so it can be picked up later.
/// The pickup sound comes from AudioManager, so it isn't cut off when the vial is destroyed.
/// </remarks>
public class HealthPickup : MonoBehaviour
{
    [SerializeField] private int healAmount = 20;

    private bool consumed;

    /// <summary>
    /// Heals the player if they touched the vial and are missing health, then removes the vial
    /// </summary>
    /// <param name="other"> collider that touched the vial </param>
    private void OnTriggerEnter(Collider other)
    {
        // Destroy waits until the end of the frame, so a second player collider could heal twice
        if (consumed || !other.CompareTag("Player"))
        {
            return;
        }

        HealthComponent hc = other.GetComponentInParent<HealthComponent>();
        if (hc != null && hc.Heal(healAmount) > 0)
        {
            consumed = true;
            AudioManager.Instance?.PlayHealthPickup();
            Destroy(gameObject);
        }
    }
}
