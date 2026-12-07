// Fullscreen brightness + colorblind correction for the Built-In Render Pipeline.
//
// Used by ScreenFilterBlit, which sits on a Camera and blits through this shader. The three
// values are set as GLOBAL shader properties by ScreenFilter.cs, so the material needs no
// configuring - it reads whatever the settings menu last pushed.
//
// For URP use ScreenFilter.shader instead; this one uses _MainTex and the legacy image-effect
// vertex program, which URP does not provide.
Shader "Hidden/ScreenFilterBuiltIn"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "ScreenFilterPass"

            CGPROGRAM
            // vert_img and v2f_img are the standard image-effect vertex program and struct.
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            float4x4 _ColorblindMatrix;
            float _ColorblindStrength;
            float _ScreenBrightness;

            fixed4 frag(v2f_img input) : SV_Target
            {
                fixed4 source = tex2D(_MainTex, input.uv);

                float3 colour = source.rgb * _ScreenBrightness;

                // Daltonization. The matrix is built on the CPU in ScreenFilter.cs.
                float3 corrected = mul((float3x3)_ColorblindMatrix, colour);
                colour = lerp(colour, corrected, _ColorblindStrength);

                return fixed4(saturate(colour), source.a);
            }
            ENDCG
        }
    }

    Fallback Off
}
