using UnityEngine;

/// <summary>
/// Locks the room's doors when the player walks into the room. The first time the player enters,
/// it also spawns the room's contents and tells the GameManager
/// </summary>
public class RoomEntryTrigger : MonoBehaviour
{
    [SerializeField] private RoomDoors roomDoors;

    // Only the first entry counts as entering a new room, so walking back into a room
    // doesn't re-trigger per-room effects (e.g. Last Resort Defence)
    private bool hasEntered;

    // ----------------------------------- UNITY DEFAULTS ---------------------------------------//

    /// <summary>
    /// Falls back to the RoomDoors on the room root if none was assigned in the prefab
    /// </summary>
    void Awake()
    {
        if (roomDoors == null)
        {
            roomDoors = GetComponentInParent<RoomDoors>();
        }

        if (roomDoors == null)
        {
            Debug.LogWarning($"{name}: RoomEntryTrigger has no RoomDoors, so entering this room " +
                             "will not lock doors or spawn enemies.", this);
        }
    }

    /// <summary>
    /// Runs when something enters this trigger. Only the player counts. Locks the doors first,
    /// then spawns, so a room that spawns no enemies is cleared and unlocks again right away
    /// </summary>
    /// <param name="other">The collider that entered</param>
    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || roomDoors == null)
        {
            return;
        }

        roomDoors.LockAll();

        if (hasEntered)
        {
            return;
        }

        hasEntered = true;
        SpawnRoom();
        GameManager.NotifyRoomEntered();
    }

    // ---------------------------------------- SPAWNING ----------------------------------------//

    /// <summary>
    /// Spawns the room's contents. Uses the spawner FloorBuilder gave RoomDoors, or the room's own
    /// spawner in a hand-placed room. Spawn does nothing if the room has already spawned (e.g. a
    /// hand-placed room that spawned on Start)
    /// </summary>
    private void SpawnRoom()
    {
        RoomSpawner spawner = roomDoors.GetSpawner();
        if (spawner == null)
        {
            spawner = roomDoors.GetComponentInChildren<RoomSpawner>();
        }

        if (spawner == null)
        {
            Debug.LogWarning($"{name}: no RoomSpawner found for this room.", this);
            return;
        }

        spawner.Spawn();
    }
}
