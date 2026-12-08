using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What each colour in the palette is used for. The fitter weights pairs by role, because
/// telling your own projectile from an incoming one matters more than telling two bits of
/// scenery apart.
/// </summary>
public enum ColorRole
{
    PlayerProjectile,
    EnemyProjectile,
    Enemy,
    Scene
}

[Serializable]
public class PaletteEntry
{
    [Tooltip("Label, used only in the fit report.")]
    public string name = "colour";

    [Tooltip("Pick with the eyedropper straight off a material or a screenshot.")]
    public Color color = Color.white;

    public ColorRole role = ColorRole.Scene;
}

/// <summary>
/// The set of colours the colourblind correction matrices are fitted against, plus the knobs
/// that steer the fit. Create one via Assets > Create > Config > Colorblind Palette, fill it
/// in, then run Tools > Colorblind > Fit Correction Matrices.
///
/// Editor-only: this exists to generate the numbers that get pasted into ScreenFilter, and is
/// not referenced by anything at runtime.
/// </summary>
[CreateAssetMenu(fileName = "ColorblindPalette", menuName = "Config/Colorblind Palette")]
public class ColorblindPalette : ScriptableObject
{
    [Tooltip("Every colour that carries meaning. Aim for the ones a player has to tell apart " +
             "during play, not every colour in the game.")]
    public List<PaletteEntry> entries = new List<PaletteEntry>();

    [Header("How much each kind of distinction matters")]
    [Tooltip("Player projectile vs enemy projectile. The one that gets people killed.")]
    public float playerShotVsEnemyShot = 6f;
    public float enemyShotVsEnemyShot = 3f;
    public float projectileVsScene = 2f;
    public float enemyVsEnemy = 1.5f;
    public float enemyVsScene = 1f;
    [Tooltip("Everything else, e.g. two bits of scenery.")]
    public float otherPairs = 0.5f;

    [Header("Fit tuning")]
    [Tooltip("How sharply the fit concentrates on the worst pairs. A plain average is useless " +
             "here - most pairs are already fine, so fixing the few that are not barely moves it.")]
    public float focus = 18f;

    [Tooltip("How far the matrix may stray from doing nothing. Higher means gentler, more " +
             "faithful colours and less separation.")]
    [Range(0f, 1f)] public float fidelityWeight = 0.04f;

    [Tooltip("How hard to punish corrected colours that leave the 0-1 range and get clipped.")]
    public float gamutWeight = 1.5f;

    [Tooltip("Random restarts. More is slower but less likely to settle in a poor local optimum.")]
    [Range(1, 200)] public int restarts = 40;

    /// <summary>Fills in a starting palette so the asset is not empty on creation.</summary>
    private void Reset()
    {
        entries = new List<PaletteEntry>
        {
            new PaletteEntry { name = "player shot",  color = new Color(0.00f, 0.80f, 1.00f), role = ColorRole.PlayerProjectile },
            new PaletteEntry { name = "enemy purple", color = new Color(0.35f, 0.10f, 0.55f), role = ColorRole.EnemyProjectile },
            new PaletteEntry { name = "enemy lime",   color = new Color(0.60f, 0.90f, 0.10f), role = ColorRole.EnemyProjectile },
            new PaletteEntry { name = "enemy orange", color = new Color(0.65f, 0.35f, 0.10f), role = ColorRole.EnemyProjectile },
            new PaletteEntry { name = "foe green",    color = new Color(0.20f, 0.60f, 0.20f), role = ColorRole.Enemy },
            new PaletteEntry { name = "foe lemon",    color = new Color(0.95f, 0.90f, 0.30f), role = ColorRole.Enemy },
            new PaletteEntry { name = "foe crimson",  color = new Color(0.75f, 0.08f, 0.15f), role = ColorRole.Enemy },
            new PaletteEntry { name = "foe black",    color = new Color(0.05f, 0.05f, 0.05f), role = ColorRole.Enemy },
            new PaletteEntry { name = "foe brown",    color = new Color(0.40f, 0.25f, 0.12f), role = ColorRole.Enemy },
            new PaletteEntry { name = "foe gold",     color = new Color(0.85f, 0.65f, 0.20f), role = ColorRole.Enemy },
            new PaletteEntry { name = "scene orange", color = new Color(1.00f, 0.50f, 0.10f), role = ColorRole.Scene },
            new PaletteEntry { name = "scene pink",   color = new Color(1.00f, 0.45f, 0.70f), role = ColorRole.Scene },
            new PaletteEntry { name = "light blue",   color = new Color(0.60f, 0.85f, 1.00f), role = ColorRole.Scene },
            new PaletteEntry { name = "white",        color = new Color(0.95f, 0.95f, 0.95f), role = ColorRole.Scene },
            new PaletteEntry { name = "grey",         color = new Color(0.50f, 0.50f, 0.50f), role = ColorRole.Scene },
        };
    }

    /// <summary>The weight for a pair of entries, from their roles.</summary>
    public float WeightFor(ColorRole a, ColorRole b)
    {
        bool PairIs(ColorRole x, ColorRole y) => (a == x && b == y) || (a == y && b == x);

        if (PairIs(ColorRole.PlayerProjectile, ColorRole.EnemyProjectile))
            return playerShotVsEnemyShot;

        if (a == ColorRole.EnemyProjectile && b == ColorRole.EnemyProjectile)
            return enemyShotVsEnemyShot;

        bool aShot = a == ColorRole.PlayerProjectile || a == ColorRole.EnemyProjectile;
        bool bShot = b == ColorRole.PlayerProjectile || b == ColorRole.EnemyProjectile;

        if ((aShot && b == ColorRole.Scene) || (bShot && a == ColorRole.Scene))
            return projectileVsScene;

        if (a == ColorRole.Enemy && b == ColorRole.Enemy)
            return enemyVsEnemy;

        if (PairIs(ColorRole.Enemy, ColorRole.Scene))
            return enemyVsScene;

        return otherPairs;
    }
}
