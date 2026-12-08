using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Listens for its room being cleared and unlocks the doors that lead to another room. Doors on
/// sides with no neighbor stay locked. Goes on the root of a room prefab. FloorBuilder sets this
/// up with Init before the room spawns its enemies
/// </summary>
public class RoomDoors : MonoBehaviour
{
    private RoomSpawner spawner;
    private List<Direction> connectedDirections = new List<Direction>();
    private Door[] doors = new Door[0];

    /// <summary>
    /// Remembers which sides lead somewhere, finds this room's doors, and subscribes to the room's
    /// cleared event. Must be called before spawner.Spawn(), because a room with no enemies is
    /// cleared during Spawn and the event would be missed
    /// </summary>
    /// <param name="roomSpawner">The spawner for this room</param>
    /// <param name="connected">The sides of this room that have a neighboring room</param>
    public void Init(RoomSpawner roomSpawner, List<Direction> connected)
    {
        if (roomSpawner == null)
        {
            Debug.LogWarning($"{name}: RoomDoors was given no RoomSpawner.", this);
            return;
        }

        // Stop listening to an old spawner if Init is called again
        if (spawner != null)
        {
            spawner.OnRoomCleared -= HandleRoomCleared;
        }

        spawner = roomSpawner;
        connectedDirections = connected;
        doors = GetComponentsInChildren<Door>(true);

        spawner.OnRoomCleared += HandleRoomCleared;
    }

    /// <summary>
    /// Gets the spawner for this room
    /// </summary>
    /// <returns>
    /// (RoomSpawner) the spawner given to Init, or null before Init runs
    /// </returns>
    public RoomSpawner GetSpawner()
    {
        return spawner;
    }

    /// <summary>
    /// Gets every door in this room
    /// </summary>
    /// <returns>
    /// (Door[]) the doors found by Init, or an empty array before Init runs
    /// </returns>
    public Door[] GetDoors()
    {
        return doors;
    }

    /// <summary>
    /// Finds the door in this room that faces a side
    /// </summary>
    /// <param name="side">The side to look for</param>
    /// <returns>
    /// (Door) the first door facing that side, or null if this room has none
    /// </returns>
    public Door GetDoor(Direction side)
    {
        foreach (Door door in doors)
        {
            if (door.GetSide() == side)
            {
                return door;
            }
        }

        return null;
    }

    /// <summary>
    /// Runs when every enemy in the room is dead. If the room was fought through, the doors stay
    /// locked until the player picks (or skips) a tarot card. Rooms that spawned empty, or scenes
    /// with no reward screen, unlock right away
    /// </summary>
    private void HandleRoomCleared()
    {
        if (spawner.HadEnemies && GameManager.RequestRoomReward(UnlockConnectedDoors))
        {
            return;
        }

        UnlockConnectedDoors();
    }

    /// <summary>
    /// Unlocks each door that faces a connected side. Each door also unlocks its partner in the
    /// neighboring room. Plays the unlock sound if the room was fought through and a door actually
    /// opened (a room that spawns empty unlocks silently the moment it's entered). Does nothing if
    /// this room was destroyed while a reward was pending
    /// </summary>
    private void UnlockConnectedDoors()
    {
        if (this == null)
        {
            return;
        }

        bool unlockedAny = false;
        foreach (Door door in doors)
        {
            if (connectedDirections.Contains(door.GetSide()))
            {
                unlockedAny |= door.IsLocked();
                door.Unlock();
            }
        }

        if (unlockedAny && spawner.HadEnemies)
        {
            AudioManager.Instance?.PlayRoomUnlock();
        }
    }

    /// <summary>
    /// Stops listening to the spawner when this room is destroyed
    /// </summary>
    void OnDestroy()
    {
        if (spawner != null)
        {
            spawner.OnRoomCleared -= HandleRoomCleared;
        }
    }

    /// <summary>
    /// Locks every door in this room, unless the room is already cleared. The spawner owns the
    /// cleared state, so a room that is despawned and respawned locks again. Plays the lock sound
    /// once, and only if at least one door was open
    /// </summary>
    public void LockAll()
    {
        if (spawner != null && spawner.IsCleared)
        {
            return;
        }

        bool lockedAny = false;
        foreach (Door door in doors)
        {
            if (!door.IsLocked())
            {
                door.Lock();
                lockedAny = true;
            }
        }

        if (lockedAny)
        {
            AudioManager.Instance?.PlayRoomLock();
        }
    }
}
