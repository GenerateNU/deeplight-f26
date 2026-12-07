using UnityEngine;

/// <summary>
/// Applies the brightness and colorblind filter on the Built-In Render Pipeline.
///
/// The Built-In pipeline has no renderer features, so the filter has to run as an image effect
/// on the camera itself. Put this on every camera that renders the game - the gameplay camera
/// and the main menu camera. It needs no configuring beyond the shader reference: ScreenFilter
/// pushes the values as global shader properties, so this just blits.
///
/// On URP, delete this and use the Full Screen Pass Renderer Feature with ScreenFilter.shader
/// instead; OnRenderImage is never called under a scriptable render pipeline.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ScreenFilterBlit : MonoBehaviour
{
    [Tooltip("ScreenFilterBuiltIn.shader. Left empty, it is looked up by name.")]
    [SerializeField] private Shader filterShader;

    private Material material;

    private void Awake()
    {
        if (filterShader == null)
        { filterShader = Shader.Find("Hidden/ScreenFilterBuiltIn"); }

        if (filterShader == null)
        {
            Debug.LogError("[ScreenFilterBlit] ScreenFilterBuiltIn.shader not found. Assign it, " +
                           "and make sure it is included in the build via Always Included Shaders " +
                           "or a material that references it.", this);
            enabled = false;
            return;
        }

        // Created at runtime and not saved, so it never ends up dirtying an asset.
        material = new Material(filterShader) { hideFlags = HideFlags.HideAndDontSave };
    }

    private void OnDestroy()
    {
        if (material != null)
        { Destroy(material); }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        // Brightness 1 and strength 0 leave the image untouched, so skip the blit entirely
        // rather than paying for a full-screen pass that changes nothing.
        if (material == null || ScreenFilter.IsIdentity)
        {
            Graphics.Blit(source, destination);
            return;
        }

        Graphics.Blit(source, destination, material);
    }
}
