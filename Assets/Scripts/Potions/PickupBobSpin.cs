using UnityEngine;

/// <summary>
/// Makes a pickup hover above where it spawned, spinning and bobbing up and down.
/// Used by potion pickups and health vials.
/// </summary>
public class PickupBobSpin : MonoBehaviour
{
    [Tooltip("How far above its spawn point the pickup hovers.")]
    [SerializeField] private float hoverHeight = 0.6f;

    [Tooltip("Degrees per second around the world up axis.")]
    [SerializeField] private float spinSpeed = 90f;

    [Tooltip("How far up and down the pickup bobs from its hover height.")]
    [SerializeField] private float bobHeight = 0.15f;

    [Tooltip("Bobs per second.")]
    [SerializeField] private float bobFrequency = 0.6f;

    private Vector3 startPosition;
    private float phase;

    /// <summary>
    /// Records the spawn position, and starts each pickup at a different point in its bob so
    /// pickups in the same room don't move in sync
    /// </summary>
    private void Start()
    {
        startPosition = transform.localPosition;
        phase = Random.value * Mathf.PI * 2f;
    }

    /// <summary>
    /// Spins and bobs every frame
    /// </summary>
    private void Update()
    {
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        float bob = Mathf.Sin(Time.time * bobFrequency * Mathf.PI * 2f + phase) * bobHeight;
        transform.localPosition = startPosition + Vector3.up * (hoverHeight + bob);
    }
}
