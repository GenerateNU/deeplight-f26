using System.Collections;
using UnityEngine;

/// <summary>
/// One door on a room, facing one side. A locked door is black and blocks the player. An unlocked
/// door poofs into dust and is gone, leaving an open doorway. Locking it again gathers the dust
/// back into the door. Each door can be linked to a partner, which is the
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
    [SerializeField] private Color lockedColor = Color.black;

    private bool isLocked;
    private Door partner;

    // Where the door was when it last poofed. A hidden renderer's bounds can't be trusted, so the
    // gather effect uses these to know where to rebuild the door
    private Bounds lastBounds;
    private bool hasBounds;
    private Coroutine revealRoutine;

    /// <summary>
    /// Starts every door locked, so no door is open before its room is cleared. No effect plays,
    /// so doors don't all poof when the floor loads
    /// </summary>
    void Awake()
    {
        isLocked = true;
        ApplyLockState(false);
    }

    /// <summary>
    /// If the door is turned off while its dust is still gathering, shows it right away so a
    /// locked door is never left invisible
    /// </summary>
    void OnDisable()
    {
        if (revealRoutine != null)
        {
            revealRoutine = null;
            if (isLocked && doorRenderer != null)
            {
                doorRenderer.enabled = true;
            }
        }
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
    /// Locks this door and its partner: dust gathers back into each door, and they block the player
    /// </summary>
    public void Lock()
    {
        // Already locked, so stop here. Without this, the two partners would keep calling each other
        if (isLocked)
        {
            return;
        }

        isLocked = true;
        ApplyLockState(true);

        if (partner != null)
        {
            partner.Lock();
        }
    }

    /// <summary>
    /// Unlocks this door and its partner: both poof into dust and let the player through.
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
        ApplyLockState(true);

        if (partner != null)
        {
            partner.Unlock();
        }
    }

    /// <summary>
    /// Makes the collider and the door's visibility match isLocked. The collider changes at once,
    /// so a locked door blocks the player even while its dust is still gathering
    /// </summary>
    /// <param name="playEffect">True to poof or gather the door; false to just snap to the state</param>
    private void ApplyLockState(bool playEffect)
    {
        if (blocker != null)
        {
            blocker.enabled = isLocked;
        }

        if (doorRenderer == null)
        {
            return;
        }

        if (revealRoutine != null)
        {
            StopCoroutine(revealRoutine);
            revealRoutine = null;
        }

        if (isLocked)
        {
            // URP shaders name their main color _BaseColor. Use .material, not .sharedMaterial,
            // so only this door changes color and not every door that shares the material
            doorRenderer.material.SetColor("_BaseColor", lockedColor);

            float delay = 0f;
            if (playEffect && hasBounds && !doorRenderer.enabled)
            {
                delay = DoorPoofEffect.PlayGather(lastBounds);
            }

            if (delay > 0f && isActiveAndEnabled)
            {
                revealRoutine = StartCoroutine(RevealAfter(delay));
            }
            else
            {
                doorRenderer.enabled = true;
            }
        }
        else
        {
            if (doorRenderer.enabled)
            {
                lastBounds = doorRenderer.bounds;
                hasBounds = true;

                if (playEffect)
                {
                    DoorPoofEffect.PlayPoof(lastBounds);
                }
            }

            doorRenderer.enabled = false;
        }
    }

    /// <summary>
    /// Shows the door once its dust has finished gathering
    /// </summary>
    /// <param name="delay">Seconds to wait</param>
    private IEnumerator RevealAfter(float delay)
    {
        yield return new WaitForSeconds(delay);

        revealRoutine = null;
        if (isLocked && doorRenderer != null)
        {
            doorRenderer.enabled = true;
        }
    }
}
