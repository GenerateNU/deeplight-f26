using UnityEngine;

/// <summary>
/// Drives the fullscreen material that applies brightness and colorblind correction.
///
/// Setup (URP):
///  1. Create a material using ScreenFilter.shader.
///  2. On your Universal Renderer asset, Add Renderer Feature > Full Screen Pass Renderer
///     Feature, assign that material, injection point "After Rendering Post Processing".
///  3. Put this component on the bootstrap object and assign the same material below.
///
/// With no material assigned it falls back to setting global shader properties, so a custom
/// Shader Graph or a Built-In Render Pipeline image effect can read the same values:
///   _ColorblindMatrix (matrix), _ColorblindStrength (float), _ScreenBrightness (float).
///
/// Overlay canvases render after post-processing, so UI is not affected by either filter. If
/// the UI needs correcting too, use a Screen Space - Camera canvas instead.
/// </summary>
public class ScreenFilter : MonoBehaviour
{
    [Tooltip("Material using ScreenFilter.shader, the same one assigned to the Full Screen Pass Renderer Feature.")]
    [SerializeField] private Material filterMaterial;

    [Header("Correction strength per mode")]
    [Tooltip("Scales the protanope and deuteranope corrections. Both are red-green deficiencies, " +
             "so their corrections are nearly identical and heavy-handed at full strength.")]
    [SerializeField, Range(0f, 1f)] private float redGreenCorrectionScale = 1f;

    [Tooltip("Scales the tritanope correction. 1 is the full daltonize shift.")]
    [SerializeField, Range(0f, 1f)] private float blueYellowCorrectionScale = 1f;

    private static readonly int MatrixId = Shader.PropertyToID("_ColorblindMatrix");
    private static readonly int StrengthId = Shader.PropertyToID("_ColorblindStrength");
    private static readonly int BrightnessId = Shader.PropertyToID("_ScreenBrightness");

    /// <summary>
    /// True when the current settings would leave the image untouched. Lets the Built-In
    /// pipeline's ScreenFilterBlit skip a pointless full-screen blit.
    /// </summary>
    public static bool IsIdentity { get; private set; } = true;

    /// <summary>
    /// Pushes the current brightness and colorblind correction into the filter material.
    /// </summary>
    /// <param name="brightness">Screen gain. 1 leaves the image untouched.</param>
    /// <param name="mode">Which colorblind correction to apply.</param>
    /// <param name="strength01">Correction strength, 0 to 1. 0 disables the correction.</param>
    public void Apply(float brightness, ColorblindMode mode, float strength01)
    {
        Matrix4x4 correction = GetCorrectionMatrix(mode);

        IsIdentity = strength01 <= 0.001f && Mathf.Abs(brightness - 1f) <= 0.001f;

        // TODO: The URP Full Screen Pass still runs every frame when IsIdentity is true (an extra
        // full-screen copy + draw for nothing). Add a [SerializeField] ScriptableRendererFeature
        // pointing at PC_Renderer's FullScreenPassRendererFeature and call
        // filterFeature.SetActive(!IsIdentity) here. Caveat: in the editor this writes m_Active
        // into PC_Renderer.asset during Play mode, so discard that diff before committing.

        if (filterMaterial != null)
        {
            filterMaterial.SetMatrix(MatrixId, correction);
            filterMaterial.SetFloat(StrengthId, strength01);
            filterMaterial.SetFloat(BrightnessId, brightness);
        }

        // Set globally as well, so a Shader Graph or Built-In image effect can read the same
        // values without needing a reference to this component.
        Shader.SetGlobalMatrix(MatrixId, correction);
        Shader.SetGlobalFloat(StrengthId, strength01);
        Shader.SetGlobalFloat(BrightnessId, brightness);
    }

    /// <summary>
    /// Returns the colour correction matrix for a given type of colourblindness. These are
    /// corrections, not simulations - turning on Deuteranope mode makes confusable colours
    /// separable rather than showing what a deuteranope sees.
    ///
    /// The values are NOT the textbook daltonize shift. They were fitted to this game's actual
    /// palette by optimize_colorblind_matrices.py, maximising the separation of the pairs that
    /// matter - player projectile versus enemy projectile first, then enemy types against each
    /// other and against the scene. The generic daltonize matrices measurably made several of
    /// those pairs harder to tell apart, because they optimise for average colour and this
    /// palette is not average.
    ///
    /// Re-run that script and paste the output here whenever the palette changes meaningfully.
    ///
    /// Each row sums to 1, which keeps greys and whites neutral - the scene has both, and a
    /// matrix that tints them reads as broken however well it separates everything else.
    ///
    /// How much is applied is scaled per mode by redGreenCorrectionScale and
    /// blueYellowCorrectionScale, which multiply with the player's own strength slider.
    ///
    /// Returned as a Matrix4x4 only because that is what Unity's shader API takes; the shader
    /// uses the upper-left 3x3.
    /// </summary>
    private Matrix4x4 GetCorrectionMatrix(ColorblindMode mode)
    {
        if (mode == ColorblindMode.Off)
            return Matrix4x4.identity;

        // Row-major, fitted per mode. See the script named above.
        float[] correction = mode switch
        {
            ColorblindMode.Protanope => new[]
            {
                  0.4817f,   0.8408f,  -0.3224f,
                 -0.1119f,   1.2879f,  -0.1760f,
                 -0.2439f,   0.1095f,   1.1344f
            },
            ColorblindMode.Deuteranope => new[]
            {
                  0.4203f,   0.8845f,  -0.3049f,
                 -0.1643f,   1.3206f,  -0.1563f,
                 -0.2448f,   0.0445f,   1.2003f
            },
            ColorblindMode.Tritanope => new[]
            {
                  0.7584f,   0.5436f,  -0.3020f,
                 -0.3527f,   0.7836f,   0.5691f,
                 -0.2402f,   0.2033f,   1.0369f
            },
        };

        float scale = mode == ColorblindMode.Tritanope
            ? blueYellowCorrectionScale
            : redGreenCorrectionScale;

        // Lerp from identity toward the fitted matrix, so scale 0 is "off" and 1 is the full
        // fitted correction. Lerping keeps the rows summing to 1 at every scale.
        Matrix4x4 result = Matrix4x4.identity;

        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                float identity = row == col ? 1f : 0f;
                result[row, col] = identity + scale * (correction[row * 3 + col] - identity);
            }
        }

        return result;
    }
}
