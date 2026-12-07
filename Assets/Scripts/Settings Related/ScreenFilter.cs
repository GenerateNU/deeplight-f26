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
    /// Builds a daltonization matrix: simulate what the given type of colorblindness loses,
    /// take the difference against the original colour, and push that error into the channels
    /// the player can still distinguish. The result is a correction, not a simulation - turning
    /// on Deuteranope mode makes reds and greens separable rather than showing what a
    /// deuteranope sees.
    ///
    /// Returned as a Matrix4x4 only because that is what Unity's shader API takes; the shader
    /// uses the upper-left 3x3.
    /// </summary>
    private static Matrix4x4 GetCorrectionMatrix(ColorblindMode mode)
    {
        if (mode == ColorblindMode.Off)
            return Matrix4x4.identity;

        // Vienot-style simulation matrices, row-major.
        float[] sim = mode switch
        {
            ColorblindMode.Protanope => new[]
            {
                0.567f, 0.433f, 0.000f,
                0.558f, 0.442f, 0.000f,
                0.000f, 0.242f, 0.758f
            },
            ColorblindMode.Deuteranope => new[]
            {
                0.625f, 0.375f, 0.000f,
                0.700f, 0.300f, 0.000f,
                0.000f, 0.300f, 0.700f
            },
            _ => new[] // Tritanope
            {
                0.950f, 0.050f, 0.000f,
                0.000f, 0.433f, 0.567f,
                0.000f, 0.475f, 0.525f
            }
        };

        // Where the simulated colour lost information, redistribute the error into the channels
        // that still carry signal. This is the standard daltonize shift.
        float[] shift =
        {
            0.0f, 0.0f, 0.0f,
            0.7f, 1.0f, 0.0f,
            0.7f, 0.0f, 1.0f
        };

        // correction = I + shift * (I - sim)
        Matrix4x4 result = Matrix4x4.identity;

        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                float identity = row == col ? 1f : 0f;
                float shiftTimesError = 0f;

                for (int k = 0; k < 3; k++)
                {
                    float errorKC = (k == col ? 1f : 0f) - sim[k * 3 + col];
                    shiftTimesError += shift[row * 3 + k] * errorKC;
                }

                result[row, col] = identity + shiftTimesError;
            }
        }

        return result;
    }
}
