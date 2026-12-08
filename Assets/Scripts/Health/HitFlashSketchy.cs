using System.Collections;
using UnityEngine;

/// <summary>
/// Tints every renderer on this object (and its children) red briefly when the
/// HealthComponent takes damage, then fades back to the original colors.
/// Uses MaterialPropertyBlocks, so materials are never instanced or modified.
/// </summary>
[RequireComponent(typeof(HealthComponent))]
public class HitFlashSketchy : MonoBehaviour
{
    [Header("Flash")]
    [SerializeField] private Color flashColor = Color.red;
    [Tooltip("How far the color moves toward the flash color. 1 = fully red.")]
    [SerializeField, Range(0f, 1f)] private float flashStrength = 0.5f;
    [Tooltip("Seconds it takes to fade back to the normal color.")]
    [SerializeField] private float flashDuration = 0.15f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    private class Target
    {
        public Renderer renderer;
        public int propertyId;
        public Color originalColor;
    }

    private HealthComponent health;
    private MaterialPropertyBlock block;
    private readonly System.Collections.Generic.List<Target> targets =
        new System.Collections.Generic.List<Target>();

    private int lastHealth;
    private bool initialized;
    private Coroutine flashRoutine;

    private void Awake()
    {
        health = GetComponent<HealthComponent>();
        block = new MaterialPropertyBlock();
        CacheRenderers();
    }

    private void OnEnable()
    {
        health.OnHealthChanged += HandleHealthChanged;
    }

    private void OnDisable()
    {
        health.OnHealthChanged -= HandleHealthChanged;
        ClearFlash();
    }

    /// <summary>
    /// Finds all mesh renderers and remembers each one's original color.
    /// </summary>
    private void CacheRenderers()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
            {
                continue;
            }

            Material mat = r.sharedMaterial;
            if (mat == null)
            {
                continue;
            }

            int id;
            if (mat.HasProperty(BaseColorId))
            {
                id = BaseColorId;
            }
            else if (mat.HasProperty(ColorId))
            {
                id = ColorId;
            }
            else
            {
                continue;
            }

            targets.Add(new Target
            {
                renderer = r,
                propertyId = id,
                originalColor = mat.GetColor(id)
            });
        }
    }

    /// <summary>
    /// Flashes only when health went down. The first event (fired by HealthComponent.Start)
    /// just records the starting health, and heals / max health changes are ignored.
    /// </summary>
    private void HandleHealthChanged(int current, int max)
    {
        if (initialized && current < lastHealth)
        {
            Flash();
        }

        lastHealth = current;
        initialized = true;
    }

    private void Flash()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        float elapsed = 0f;

        while (elapsed < flashDuration)
        {
            // t goes 1 -> 0, so it starts fully tinted and fades back to normal
            float t = 1f - (elapsed / flashDuration);
            ApplyTint(t * flashStrength);

            elapsed += Time.deltaTime;
            yield return null;
        }

        ClearFlash();
        flashRoutine = null;
    }

    private void ApplyTint(float amount)
    {
        foreach (Target target in targets)
        {
            if (target.renderer == null)
            {
                continue;
            }

            target.renderer.GetPropertyBlock(block);
            block.SetColor(target.propertyId, Color.Lerp(target.originalColor, flashColor, amount));
            target.renderer.SetPropertyBlock(block);
        }
    }

    /// <summary>
    /// Removes the override so renderers go back to their material's normal color.
    /// </summary>
    private void ClearFlash()
    {
        foreach (Target target in targets)
        {
            if (target.renderer != null)
            {
                target.renderer.SetPropertyBlock(null);
            }
        }
    }
}
