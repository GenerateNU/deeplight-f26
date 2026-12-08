// Fullscreen brightness + colorblind correction pass for URP (tested shape for URP 14+ / Unity 6).
//
// Setup:
//  1. Create a material from this shader.
//  2. On EVERY Universal Renderer asset your quality levels use: Add Renderer Feature >
//     Full Screen Pass Renderer Feature. Set Pass Material to that material, Injection Point
//     to "After Rendering Post Processing", Requirements to "Color".
//  3. Assign the same material to the ScreenFilter component on the GameManager object.
//
// _ColorblindStrength of 0 and _ScreenBrightness of 1 leave the image untouched, so the pass is
// safe to leave enabled when the player has both settings off.
Shader "Hidden/ScreenFilter"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ScreenFilterPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // Blit.hlsl lives in the CORE package, not the universal one. It provides the Vert
            // vertex shader, the Varyings struct, and _BlitTexture.
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4x4 _ColorblindMatrix;
            float _ColorblindStrength;
            float _ScreenBrightness;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float3 colour = source.rgb * _ScreenBrightness;

                // Daltonization. The matrix is built on the CPU in ScreenFilter.cs.
                float3 corrected = mul((float3x3)_ColorblindMatrix, colour);
                colour = lerp(colour, corrected, _ColorblindStrength);

                return half4(saturate(colour), source.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
