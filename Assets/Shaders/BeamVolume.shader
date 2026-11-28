// Lighthouse beam (M7): the "light in the rain" cone, now with soft sides, drifting mist and rain streaks.
// Replaces the plain URP/Unlit additive material from M1 on the same BeamCone mesh (BeamConeMesh still builds the
// mesh and the length-fade texture, and sets _BaseMap / _BaseColor exactly as before).
//
// Additive (Blend One One): light only ever adds, like real light scattering in rain. ZWrite Off and both faces drawn:
// we see the near AND far wall of the cone, so the middle (more air to scatter in) is naturally brighter.
// No fog on purpose: the beam IS the light in the fog, so fogging it would make it vanish where it matters most.
Shader "Lighthouse/BeamVolume"
{
    Properties
    {
        _BaseMap ("Length fade (set by BeamConeMesh)", 2D) = "white" {}
        [HDR] _BaseColor ("Colour (set by BeamConeMesh)", Color) = (1.6, 1.42, 1.04, 1)
        _EdgeSoftness ("Edge softness (higher = softer sides)", Range(0.5, 6)) = 2.2
        _CoreBoost ("Bright core", Range(0, 3)) = 0.8
        _MistScale ("Mist size (1/units)", Range(0.05, 3)) = 0.45
        _MistStrength ("Mist strength", Range(0, 1)) = 0.5
        _RainStreaks ("Rain streaks", Range(0, 2)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BeamVolume"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex BeamVert
            #pragma fragment BeamFrag
            #pragma multi_compile _ LIGHTHOUSE_LOW_QUALITY      // M8 Graphics: Low skips the noise (mist + streaks)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _EdgeSoftness;
                half _CoreBoost;
                float _MistScale;
                half _MistStrength;
                half _RainStreaks;
            CBUFFER_END

            // Set globally by StormDirector (M7). Unset globals read as 0: no wind, no rain (e.g. in Level 1 by day).
            float4 _StormWind;   // xyz = wind velocity (m/s)
            float _StormRain;    // 0 … 1 rain intensity

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            // Formula 8b: value noise. A pseudo-random number at every integer lattice point (hash), blended smoothly
            // between the 8 corners of the cell (trilinear with a smoothstep fade). Cheap, no textures, WebGL-safe.
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                float x00 = lerp(n000, n100, f.x), x10 = lerp(n010, n110, f.x);
                float x01 = lerp(n001, n101, f.x), x11 = lerp(n011, n111, f.x);
                return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
            }

            Varyings BeamVert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);   // handles the flattened (non-uniform) scale
                o.uv = input.uv;
                return o;
            }

            half4 BeamFrag(Varyings i) : SV_Target
            {
                // 1) Along the beam: the M1 fade texture (soft start at the glass, dies out towards the far end).
                half along = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;

                // 2) Across the beam (formula 8a): |N·V| is 1 where we look straight through the cone's wall and
                //    0 where we graze its silhouette. Raising it to a power turns the hard mesh edge into a soft glow.
                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = abs(dot(N, V));
                half edge = pow(facing, _EdgeSoftness);
                half core = 1.0h + _CoreBoost * pow(facing, 8.0h);

                #if defined(LIGHTHOUSE_LOW_QUALITY)
                return half4(_BaseColor.rgb * along * edge * core, 1.0h);
                #else

                // 3) Mist: slow 3D noise drifting with the wind, so the beam looks like light in moving air.
                float t = _Time.y;
                float3 p = i.positionWS * _MistScale - _StormWind.xyz * (t * _MistScale) + float3(0, t * 0.05, 0);
                half mist = lerp(1.0h, 0.35h + 1.3h * ValueNoise(p), _MistStrength);

                // 4) Rain: the same noise squashed tall and thin and scrolled downwards = falling streaks that
                //    only show where the beam lights them. Scaled by the storm's rain intensity.
                float3 q = float3(i.positionWS.x * 7.0, i.positionWS.y * 0.35 + t * 9.0, i.positionWS.z * 7.0)
                         - _StormWind.xyz * (t * 7.0);
                half streak = smoothstep(0.72h, 0.95h, ValueNoise(q)) * _RainStreaks * _StormRain;

                half3 color = _BaseColor.rgb * along * edge * (core * mist + streak * 2.5h);
                return half4(color, 1.0h);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
