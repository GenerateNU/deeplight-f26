using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// Colours a potion pickup by the stat it changes, and makes it glow brighter the rarer it is.
/// Tints the liquid (base + emission colour), the point light, and any particle systems.
/// </summary>
/// <remarks>
/// Uses a MaterialPropertyBlock, so the shared liquid material asset is never changed.
/// </remarks>
public class PotionVisual : MonoBehaviour
{
    /// <summary>
    /// A colour for one stat
    /// </summary>
    [Serializable]
    public class StatColor
    {
        public Stat stat;
        public Color color = Color.white;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Parts")]
    [Tooltip("The liquid's renderer. If empty, found by Liquid Material, then by Liquid Child Name.")]
    [SerializeField] private Renderer liquidRenderer;
    [Tooltip("The material on the part that shows the potion's colour (RarityMat on the flask).")]
    [SerializeField] private Material liquidMaterial;
    [Tooltip("Backup lookup: the child to colour if no renderer uses Liquid Material.")]
    [SerializeField] private string liquidChildName = "Liquid";

    [Tooltip("The glow light. Found in children if left empty.")]
    [SerializeField] private Light glowLight;

    [Header("Colours")]
    [SerializeField]
    private List<StatColor> statColors = new List<StatColor>
    {
        new StatColor { stat = Stat.AttackDamage,       color = new Color(1f,    0.15f, 0.1f)  }, // red
        new StatColor { stat = Stat.HeadshotMultiplier, color = new Color(0.6f,  0.2f,  1f)    }, // purple
        new StatColor { stat = Stat.ProjectileSpeed,    color = new Color(1f,    0.85f, 0.1f)  }, // yellow
        new StatColor { stat = Stat.MovementSpeed,      color = new Color(0.2f,  1f,    0.3f)  }, // green
        new StatColor { stat = Stat.DashCooldown,       color = new Color(0.15f, 0.4f,  1f)    }, // blue
        new StatColor { stat = Stat.DamageTaken,        color = new Color(0.8f,  0.85f, 0.9f)  }, // silver
        new StatColor { stat = Stat.ParryWindow,        color = new Color(1f,    0.5f,  0.05f) }, // orange
        new StatColor { stat = Stat.MaxHealth,          color = new Color(1f,    0.4f,  0.65f) }, // pink
    };
    [SerializeField] private Color fallbackColor = Color.white;

    [Header("Rarity Glow (Common, Rare, UltraRare, Mythic)")]
    [SerializeField] private float[] emissionByRarity = { 0.6f, 1.2f, 2f, 3.5f };
    [SerializeField] private float[] lightIntensityByRarity = { 1f, 2f, 3.5f, 6f };

    private MaterialPropertyBlock block;

    /// <summary>
    /// Colours this potion for the given stat and rarity
    /// </summary>
    /// <param name="stat"> The stat the potion changes, picks the colour </param>
    /// <param name="rarity"> The potion's rarity, picks how bright it glows </param>
    public void Apply(Stat stat, Rarity rarity)
    {
        Color color = GetColor(stat);
        int rarityIndex = (int)rarity;

        FindParts();

        if (liquidRenderer != null)
        {
            block ??= new MaterialPropertyBlock();
            liquidRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetColor(EmissionColorId, color * Pick(emissionByRarity, rarityIndex, 1f));
            liquidRenderer.SetPropertyBlock(block);
        }

        if (glowLight != null)
        {
            glowLight.color = color;
            glowLight.intensity = Pick(lightIntensityByRarity, rarityIndex, 1f);
        }

        foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particles.main;
            main.startColor = color;
        }
    }

    /// <summary>
    /// Gets the colour for a stat, or the fallback colour if it has none
    /// </summary>
    public Color GetColor(Stat stat)
    {
        foreach (StatColor entry in statColors)
        {
            if (entry.stat == stat)
            {
                return entry.color;
            }
        }
        return fallbackColor;
    }

    /// <summary>
    /// Finds the liquid renderer and light if they weren't assigned in the Inspector
    /// </summary>
    private void FindParts()
    {
        if (liquidRenderer == null)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

            // By material first: whichever part wears the liquid material is the one that shows
            // the colour, whatever that part happens to be named in the model
            if (liquidMaterial != null)
            {
                liquidRenderer = Array.Find(renderers, r => r.sharedMaterial == liquidMaterial);
            }

            if (liquidRenderer == null)
            {
                liquidRenderer = Array.Find(renderers, r => r.gameObject.name == liquidChildName);
            }

            if (liquidRenderer == null)
            {
                Debug.LogWarning($"PotionVisual: no renderer uses '{(liquidMaterial != null ? liquidMaterial.name : "no material set")}' " +
                                 $"and no child is named '{liquidChildName}', so nothing is coloured.", this);
            }
        }

        if (glowLight == null)
        {
            glowLight = GetComponentInChildren<Light>(true);
        }
    }

    /// <summary>
    /// Safe array lookup by rarity index
    /// </summary>
    private static float Pick(float[] values, int index, float fallback)
    {
        return values != null && index >= 0 && index < values.Length ? values[index] : fallback;
    }
}
