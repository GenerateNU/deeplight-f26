using UnityEngine;

/// <summary>
/// One door on a room, facing one side. A locked door is red and blocks the player. An unlocked
/// door is green and lets the player through. Each door can be linked to a partner, which is the
/// door facing it in the neighboring room. Locking or unlocking one door does the same to its
/// partner, so both halves of a corridor always match
/// </summary>
public class Door : MonoBehaviour
{
    [Header("Socket")]
    [Tooltip("The side of the room this door faces. North is world +Z, East is world +X")]
    [SerializeField] private Direction side;

    [Header("Blocking")]
    [Tooltip("A non-trigger collider that stops the player while the door is locked")]
    [SerializeField] private Collider blocker;

    [Header("Visuals")]
    [SerializeField] private Renderer doorRenderer;
    [SerializeField] private Color lockedColor = Color.red;
    [SerializeField] private Color unlockedColor = Color.green;
        
    private bool isLocked;
    private Door partner;
    
    
    /// <summary>
    /// Starts every door locked, so no door is open before its room is cleared
    /// </summary>
    void Awake()
    {
        isLocked = true;
        ApplyLockState();
    }

    /// <summary>
    /// Gets the side of the room this door faces
    /// </summary>
    /// <returns>
    /// (Direction) the side set in the Inspector
    /// </returns>
    public Direction GetSide()
    {
        return side;
    }

    /// <summary>
    /// Checks whether the door is locked
    /// </summary>
    /// <returns>
    /// (bool) true if the door is locked and blocking the player
    /// </returns>
    public bool IsLocked()
    {
        return isLocked;
    }

    /// <summary>
    /// Gets the door facing this one in the neighboring room
    /// </summary>
    /// <returns>
    /// (Door) the partner door, or null if this door has none
    /// </returns>
    public Door GetPartner()
    {
        return partner;
    }

    /// <summary>
    /// Links two doors that face each other across a corridor, so each one is the other's partner.
    /// Called by FloorBuilder once per connection
    /// </summary>
    /// <param name="a">One of the two doors</param>
    /// <param name="b">The door facing it in the neighboring room</param>
    public static void LinkPartners(Door a, Door b)
    {
        if (a == null || b == null)
        {
            Debug.LogWarning("LinkPartners was given a null door.");
            return;
        }

        a.partner = b;
        b.partner = a;
    }

    /// <summary>
    /// Locks this door and its partner: turns them red and blocks the player
    /// </summary>
    public void Lock()
    {
        // Already locked, so stop here. Without this, the two partners would keep calling each other
        if (isLocked)
        {
            return;
        }

        isLocked = true;
        ApplyLockState();

        if (partner != null)
        {
            partner.Lock();
        }
    }

    /// <summary>
    /// Unlocks this door and its partner: turns them green and lets the player through.
    /// Does not check whether a room is on the other side. Only call this on connected doors
    /// </summary>
    public void Unlock()
    {
        // Already unlocked, so stop here. Without this, the two partners would keep calling each other
        if (!isLocked)
        {
            return;
        }

        isLocked = false;
        ApplyLockState();

        if (partner != null)
        {
            partner.Unlock();
        }
    }

    /// <summary>
    /// Makes the collider and color match isLocked
    /// </summary>
    private void ApplyLockState()
    {
        if (blocker != null)
        {
            blocker.enabled = isLocked;
        }

        if (doorRenderer != null)
        {
            Color color;
            if (isLocked)
            {
                color = lockedColor;
            }
            else
            {
                color = unlockedColor;
            }

            // URP shaders name their main color _BaseColor. Use .material, not .sharedMaterial,
            // so only this door changes color and not every door that shares the material
            doorRenderer.material.SetColor("_BaseColor", color);
        }
    }
}