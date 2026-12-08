using UnityEngine;
using System.Collections;

/// <summary>
/// Makes a pickup hover above where it spawned, spinning and bobbing up and down. When it spawns,
/// dust gathers where it will be (the same effect as a door locking) and then the pickup pops in.
/// Used by potion pickups and health vials.
/// </summary>
public class PickupBobSpin : MonoBehaviour
{
    [Header("Hover")]
    [Tooltip("How far above its spawn point the pickup hovers.")]
    [SerializeField] private float hoverHeight = 0.6f;

    [Tooltip("Degrees per second around the world up axis.")]
    [SerializeField] private float spinSpeed = 90f;

    [Tooltip("How far up and down the pickup bobs from its hover height.")]
    [SerializeField] private float bobHeight = 0.15f;

    [Tooltip("Bobs per second.")]
    [SerializeField] private float bobFrequency = 0.6f;

    [Header("Appear")]
    [Tooltip("Gather dust and pop the pickup in when it spawns. Off = it is just there.")]
    [SerializeField] private bool appearWithDust = true;

    [Tooltip("World size of the space the dust gathers into.")]
    [SerializeField] private Vector3 dustSize = new Vector3(0.8f, 1f, 0.8f);

    [Tooltip("Seconds the pickup takes to grow to full size once the dust has gathered.")]
    [SerializeField, Min(0.01f)] private float popDuration = 0.25f;

    private Vector3 startPosition;
    private float phase;

    /// <summary>
    /// Records the spawn position, starts each pickup at a different point in its bob so pickups
    /// in the same room don't move in sync, and plays the appear effect
    /// </summary>
    private void Start()
    {
        startPosition = transform.localPosition;
        phase = Random.value * Mathf.PI * 2f;
        UpdateHover();

        if (appearWithDust)
        {
            StartCoroutine(Appear());
        }
    }

    /// <summary>
    /// Spins and bobs every frame
    /// </summary>
    private void Update()
    {
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        UpdateHover();
    }

    /// <summary>
    /// Moves the pickup to its hover height plus its current bob
    /// </summary>
    private void UpdateHover()
    {
        float bob = Mathf.Sin(Time.time * bobFrequency * Mathf.PI * 2f + phase) * bobHeight;
        transform.localPosition = startPosition + Vector3.up * (hoverHeight + bob);
    }

    /// <summary>
    /// Hides the pickup while dust gathers where it will be, then pops it in. Its colliders and
    /// lights stay off until then, so it can't be picked up or glow while invisible
    /// </summary>
    private IEnumerator Appear()
    {
        Vector3 fullScale = transform.localScale;
        Collider[] colliders = GetComponentsInChildren<Collider>();
        Light[] lights = GetComponentsInChildren<Light>();

        SetEnabled(colliders, lights, false);
        // Not exactly zero: a zero-scale collider/transform can cause physics and math warnings
        transform.localScale = fullScale * 0.001f;

        float gatherTime = DoorPoofEffect.PlayGather(new Bounds(transform.position, dustSize));
        if (gatherTime > 0f)
        {
            yield return new WaitForSeconds(gatherTime);
        }

        for (float t = 0f; t < popDuration; t += Time.deltaTime)
        {
            transform.localScale = fullScale * EaseOutBack(t / popDuration);
            yield return null;
        }

        transform.localScale = fullScale;
        SetEnabled(colliders, lights, true);
    }

    /// <summary>
    /// Turns a set of colliders and lights on or off, skipping any that were destroyed
    /// </summary>
    private static void SetEnabled(Collider[] colliders, Light[] lights, bool enabled)
    {
        foreach (Collider col in colliders)
        {
            if (col != null)
                col.enabled = enabled;
        }

        foreach (Light glow in lights)
        {
            if (glow != null)
                glow.enabled = enabled;
        }
    }

    /// <summary>
    /// 0 to 1 with a small overshoot at the end, so the pickup "pops" into place
    /// </summary>
    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.70158f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + t * t * ((overshoot + 1f) * t + overshoot);
    }
}
