// Additive glow for line-shaped light (M7: the lightning bolt). Draws a LineRenderer as a soft, bright core:
// across the line (uv.y from 0 to 1) the brightness is (1 − |2v − 1|)², so the middle burns and the sides fade.
// HDR colour (×6 or more) → bloom turns it into a glowing channel. No fog: lightning is seen through rain.
Shader "Lighthouse/Glow"
{
    Properties
    {
        [HDR] _BaseColor ("Colour (HDR)", Color) = (4, 4.3, 6, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex GlowVert
            #pragma fragment GlowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings GlowVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 GlowFrag(Varyings i) : SV_Target
            {
                half across = 1.0h - abs(i.uv.y * 2.0h - 1.0h);
                half glow = across * across;
                return half4(_BaseColor.rgb * i.color.rgb * i.color.a * glow, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
