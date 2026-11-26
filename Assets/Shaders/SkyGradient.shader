// Lighthouse sky: a simple vertical gradient (horizon → zenith) with a sun disk and glow.
// The horizon colour is kept EQUAL to the fog colour (TimeOfDay does this), so the far sea melts into the
// sky with no visible seam, and the ocean shader reflects the same two colours.
Shader "Lighthouse/SkyGradient"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.239, 0.486, 0.788, 1)
        _Horizon ("Horizon (= fog colour)", Color) = (0.788, 0.863, 0.922, 1)
        _SunColor ("Sun", Color) = (1, 0.945, 0.84, 1)
        _SunSize ("Sun Size (cos of angular radius)", Range(0.99, 0.99999)) = 0.9993
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.45
        _HorizonFalloff ("Horizon Falloff", Range(0.1, 4)) = 0.6
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVert
            #pragma fragment SkyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _SunColor;
                float _SunSize;
                half _SunGlow;
                half _HorizonFalloff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings SkyVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.direction = input.positionOS.xyz;   // skybox mesh: object position = view direction
                return o;
            }

            half4 SkyFrag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float up = saturate(d.y);
                float3 color = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, _HorizonFalloff));
                if (d.y < 0) color = _Horizon.rgb;   // below the horizon: haze, same as the fog

                // _MainLightPosition.xyz = direction TOWARD the main (sun / moon) light.
                float cosAngle = dot(d, normalize(_MainLightPosition.xyz));
                float disk = smoothstep(_SunSize, _SunSize + 0.0002, cosAngle);
                float glow = pow(saturate(cosAngle), 48.0) * _SunGlow;
                color += _SunColor.rgb * (disk * 6.0 + glow);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
