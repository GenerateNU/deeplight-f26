using UnityEngine;
using System.Collections.Generic;
//using System.Runtime.CompilerServices;

/// <summary>
/// Kills the player when they collide with this
/// </summary>
public class KillBox : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && other.TryGetComponent(out HealthComponent playerHealth))
        {
            // Damage is scaled by the DamageTaken stat, so overshoot to guarantee a kill
            playerHealth.Damage(playerHealth.GetMaxHealth() * 100);
        }
    }
}
