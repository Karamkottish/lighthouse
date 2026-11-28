// Lighthouse ocean: 4 Gerstner waves displace a dense procedural mesh (OceanSurface.cs) on the GPU.
// Shading: Fresnel-weighted sky reflection, light scattering through crests, sun glint, the beam and harbor
// lights (URP additional lights, Forward and Forward+), crest and shore foam, URP fog.
// No textures at all: everything is procedural. Formulas: docs/ocean-and-daylight.md, section 5.
Shader "Lighthouse/Ocean"
{
    Properties
    {
        [Header(Water colours (set by TimeOfDay))]
        _DeepColor ("Deep", Color) = (0.043, 0.239, 0.361, 1)
        _ScatterColor ("Scatter (light through crests)", Color) = (0.122, 0.541, 0.62, 1)
        _FoamColor ("Foam", Color) = (0.957, 0.98, 0.988, 1)
        _AmbientColor ("Ambient", Color) = (0.557, 0.663, 0.769, 1)

        [Header(Sky reflection (set by TimeOfDay))]
        _SkyZenith ("Sky Zenith", Color) = (0.239, 0.486, 0.788, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.788, 0.863, 0.922, 1)
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.9

        [Header(Surface)]
        _SunSharpness ("Sun Glint Sharpness", Range(16, 2048)) = 700
        _SunGlint ("Sun Glint Strength", Range(0, 10)) = 3
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.35
        _ScatterStrength ("Crest Scatter", Range(0, 2)) = 0.9
        _FoamAmount ("Crest Foam", Range(0, 1)) = 0.45
        _ShoreFoam ("Shore Foam (centre x, centre z, radius, width)", Vector) = (0, 0, 4.6, 1.6)

        [Header(Waves (set by OceanSurface))]
        _WaveA ("Wave A (dir x, dir z, steepness, wavelength)", Vector) = (-0.342, -0.94, 0.12, 16)
        _WaveB ("Wave B", Vector) = (-0.819, -0.574, 0.10, 10)
        _WaveC ("Wave C", Vector) = (0.174, -0.985, 0.08, 6)
        _WaveD ("Wave D", Vector) = (-0.966, -0.259, 0.06, 3.5)
        _WaveScale ("Wave Scale", Float) = 1
        _AmplitudeSum ("Amplitude Sum", Float) = 0.574
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Everything per-material lives in UnityPerMaterial so the SRP Batcher stays happy.
        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _ScatterColor;
            half4 _FoamColor;
            half4 _AmbientColor;
            half4 _SkyZenith;
            half4 _SkyHorizon;
            half _ReflectionStrength;
            half _SunSharpness;
            half _SunGlint;
            half _RippleStrength;
            half _ScatterStrength;
            half _FoamAmount;
            float4 _ShoreFoam;
            float4 _WaveA;
            float4 _WaveB;
            float4 _WaveC;
            float4 _WaveD;
            float _WaveScale;
            float _AmplitudeSum;
        CBUFFER_END

        // Global, written by OceanSurface every frame: the CPU (ship bobbing) and the GPU use the same clock.
        float _OceanTime;

        // Formula 1 + 4: one Gerstner wave. wave = (dir x, dir z, steepness, wavelength).
        float3 GerstnerWave(float4 wave, float2 p, float t, inout float3 tangent, inout float3 binormal)
        {
            float steepness = wave.z * _WaveScale;
            float k = 6.28318530718 / max(wave.w, 0.01);
            float c = sqrt(9.81 / k);                 // formula 2: deep-water dispersion
            float2 d = wave.xy;
            float f = k * (dot(d, p) - c * t);
            float a = steepness / k;
            float s = sin(f);
            float co = cos(f);
            // Analytic derivatives of the displacement → exact surface tangent and binormal.
            tangent += float3(-d.x * d.x * steepness * s, d.x * steepness * co, -d.x * d.y * steepness * s);
            binormal += float3(-d.x * d.y * steepness * s, d.y * steepness * co, -d.y * d.y * steepness * s);
            return float3(d.x * a * co, a * s, d.y * a * co);
        }

        void OceanDisplace(float2 xz, out float3 offset, out float3 normalWS)
        {
            float3 tangent = float3(1, 0, 0);
            float3 binormal = float3(0, 0, 1);
            offset = GerstnerWave(_WaveA, xz, _OceanTime, tangent, binormal)
                   + GerstnerWave(_WaveB, xz, _OceanTime, tangent, binormal)
                   + GerstnerWave(_WaveC, xz, _OceanTime, tangent, binormal)
                   + GerstnerWave(_WaveD, xz, _OceanTime, tangent, binormal);
            normalWS = normalize(cross(binormal, tangent));
        }

        // Tiny waves that only bend the normal (too small for the mesh to show): sparkle and life up close.
        float3 RippleNormal(float2 p, float t)
        {
            const float2 d1 = float2(0.6, -0.8);
            const float2 d2 = float2(-0.894, -0.447);
            const float2 d3 = float2(0.196, 0.981);
            const float k1 = 6.28318 / 1.3;
            const float k2 = 6.28318 / 0.83;
            const float k3 = 6.28318 / 0.55;
            float s1 = cos(k1 * (dot(d1, p) - sqrt(9.81 / k1) * t));
            float s2 = cos(k2 * (dot(d2, p) - sqrt(9.81 / k2) * t));
            float s3 = cos(k3 * (dot(d3, p) - sqrt(9.81 / k3) * t));
            float2 slope = d1 * s1 + d2 * (s2 * 0.8) + d3 * (s3 * 0.6);
            return float3(-slope.x, 0, -slope.y) * (_RippleStrength * 0.25);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OceanVert
            #pragma fragment OceanFrag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            // M8 Graphics: Low. A global keyword (QualityApplier) selects a cheaper variant: normals from the vertex
            // shader instead of recomputing 4 waves + 3 ripples for every pixel.
            #pragma multi_compile _ LIGHTHOUSE_LOW_QUALITY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 baseXZ     : TEXCOORD1;   // where this point rests on a flat sea
                float  crest      : TEXCOORD2;   // 0 = trough, 1 = highest possible crest
                float  fogFactor  : TEXCOORD3;
                float3 normalWS   : TEXCOORD4;   // per-vertex wave normal (used by the Low quality variant)
            };

            Varyings OceanVert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, n;
                OceanDisplace(world.xz, offset, n);
                o.baseXZ = world.xz;
                world += offset;
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.crest = saturate(offset.y / max(_AmplitudeSum, 1e-3) * 0.5 + 0.5);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.normalWS = n;
                return o;
            }

            half4 OceanFrag(Varyings i) : SV_Target
            {
                // Per-pixel normal (recomputed from the same waves): crisp highlights without a denser mesh.
                #if defined(LIGHTHOUSE_LOW_QUALITY)
                float3 N = normalize(i.normalWS);
                #else
                float3 offset, N;
                OceanDisplace(i.baseXZ, offset, N);
                N = normalize(N + RippleNormal(i.baseXZ, _OceanTime));
                #endif

                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float NdotV = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);          // formula 5 (Schlick, F0 = 0.02)

                // Sky reflection: a gradient that matches the skybox (TimeOfDay sets both).
                float3 R = reflect(-V, N);
                float3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, sqrt(saturate(R.y)));

                Light sun = GetMainLight();
                float3 L = sun.direction;
                float3 sunColor = sun.color * sun.distanceAttenuation;

                // Water body: deep colour, turning turquoise where light shines through thin crests toward you.
                float scatter = i.crest * _ScatterStrength * (0.4 + 0.6 * saturate(dot(V, -L)));
                float3 body = lerp(_DeepColor.rgb, _ScatterColor.rgb, saturate(scatter));
                float3 diffuse = body * (_AmbientColor.rgb + sunColor * saturate(dot(N, L)) * 0.5);

                // Sun glint: a very sharp Blinn-Phong highlight sparkling on the wave facets.
                float3 H = normalize(L + V);
                float glint = pow(saturate(dot(N, H)), _SunSharpness) * _SunGlint;

                float3 color = lerp(diffuse, sky, fresnel * _ReflectionStrength) + sunColor * glint;

                // The beam and the harbor lights are URP "additional lights". The loop macro needs a variable
                // called inputData (Forward+ uses it to find the lights affecting this pixel).
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS);
                    float3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                    float3 h = normalize(light.direction + V);
                    float spec = pow(saturate(dot(N, h)), 200.0) * 2.0;
                    color += radiance * (body * saturate(dot(N, light.direction)) + spec);
                LIGHT_LOOP_END
                #endif

                // Foam: on the highest crests, and in pulsing rings where waves meet the island.
                float2 p = i.baseXZ;
                float breakup = 0.55 + 0.45 * sin(p.x * 1.9 + sin(p.y * 1.3 + _OceanTime * 0.6) * 2.0)
                                           * sin(p.y * 2.3 - _OceanTime * 0.4 + p.x * 0.7);
                float crestFoam = smoothstep(0.78, 1.0, i.crest) * _FoamAmount * breakup;
                float shoreDist = length(p - _ShoreFoam.xy) - _ShoreFoam.z;
                float shore = saturate(1.0 - shoreDist / max(_ShoreFoam.w, 0.01));
                shore *= 0.65 + 0.35 * sin(_OceanTime * 1.8 - shoreDist * 5.0);
                float foam = saturate(crestFoam + shore * 0.9 * breakup);
                float3 foamLit = _FoamColor.rgb * (_AmbientColor.rgb + sunColor * 0.8);
                color = lerp(color, foamLit, foam);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // Depth for the depth prepass / depth texture, with the same wave displacement.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            float4 DepthVert(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(positionOS.xyz);
                float3 offset, n;
                OceanDisplace(world.xz, offset, n);
                return TransformWorldToHClip(world + offset);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Depth + normals, used by SSAO on the PC renderer (the editor's default quality level).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 baseXZ     : TEXCOORD0;
            };

            DNVaryings DepthNormalsVert(float4 positionOS : POSITION)
            {
                DNVaryings o;
                float3 world = TransformObjectToWorld(positionOS.xyz);
                float3 offset, n;
                OceanDisplace(world.xz, offset, n);
                o.baseXZ = world.xz;
                o.positionCS = TransformWorldToHClip(world + offset);
                return o;
            }

            half4 DepthNormalsFrag(DNVaryings i) : SV_Target
            {
                float3 offset, N;
                OceanDisplace(i.baseXZ, offset, N);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormal = PackNormalOctQuadEncode(N);
                    float2 remapped = saturate(octNormal * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(NormalizeNormalPerPixel(N), 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
