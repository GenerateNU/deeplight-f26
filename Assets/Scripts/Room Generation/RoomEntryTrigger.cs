using UnityEngine;

/// <summary>
/// Locks the room's doors when the player walks into the room
/// </summary>
public class RoomEntryTrigger : MonoBehaviour
{
    [SerializeField] private RoomDoors roomDoors;

    /// <summary>
    /// Runs when something enters this trigger. Only the player locks the doors
    /// </summary>
    /// <param name="other">The collider that entered</param>
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            roomDoors.LockAll();
        }
    }
}
