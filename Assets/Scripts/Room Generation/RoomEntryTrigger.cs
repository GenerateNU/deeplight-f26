using UnityEngine;

/// <summary>
/// Locks the room's doors when the player walks into the room, and tells the GameManager
/// the first time the player enters it
/// </summary>
public class RoomEntryTrigger : MonoBehaviour
{
    [SerializeField] private RoomDoors roomDoors;

    // Only the first entry counts as entering a new room, so walking back into a room
    // doesn't re-trigger per-room effects (e.g. Last Resort Defence)
    private bool hasEntered;

    /// <summary>
    /// Runs when something enters this trigger. Only the player locks the doors
    /// </summary>
    /// <param name="other">The collider that entered</param>
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            roomDoors.LockAll();

            if (!hasEntered)
            {
                hasEntered = true;
                GameManager.NotifyRoomEntered();
            }
        }
    }
}
