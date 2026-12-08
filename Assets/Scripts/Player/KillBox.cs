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
            playerHealth.Damage(playerHealth.GetCurrentHealth());
        }
    }
}