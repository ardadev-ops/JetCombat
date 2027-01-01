// Ground and mountains. The painted map (_BaseMap) decides the colour, so fields, woods, rock and snow
// stay where they are; photographs add the structure: grass on the flat, boulders on slopes,
// bare rock projected from three sides on cliffs. Photo sources: Assets/Art/Textures/Terrain/CREDITS.md
Shader "JetWars/Terrain"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painted colours", 2D) = "white" {}
        _GrassMap ("Grass (flat)", 2D) = "gray" {}
        [Normal] _GrassNormal ("Grass normals", 2D) = "bump" {}
        _HillMap ("Boulders (slopes)", 2D) = "gray" {}
        [Normal] _HillNormal ("Boulder normals", 2D) = "bump" {}
        _CliffMap ("Rock (cliffs)", 2D) = "gray" {}
        [Normal] _CliffNormal ("Rock normals", 2D) = "bump" {}
        _RockColor ("Bare rock", Color) = (0.42, 0.40, 0.37, 1)
        _Structure ("Structure strength", Range(0, 1)) = 0.8
        _Relief ("Relief strength", Range(0, 2)) = 1
        _Scale ("Texture size factor", Float) = 1
        [HideInInspector] _CraterEntry ("Crater (set by Craters)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _RockColor;
            half _Structure;
            half _Relief;
            float _Scale;
            float _CraterEntry;
        CBUFFER_END
        TEXTURE2D(_JwDamageGrid);
        #define JW_DAMAGE_CELL(c) LOAD_TEXTURE2D_LOD(_JwDamageGrid, (c), 0)
        #include "Damage.hlsl"
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
        };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Terrain"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_GrassMap);    SAMPLER(sampler_GrassMap);
            TEXTURE2D(_GrassNormal); TEXTURE2D(_HillMap); TEXTURE2D(_HillNormal);
            TEXTURE2D(_CliffMap);    TEXTURE2D(_CliffNormal);
            #include "Assets/ThirdParty/Ports/Terrain3D/Detile.hlsl"
            #define JW_LUMA float3(1.9, 2.7, 1.0)

            /// Ash, torn earth and embers where something blew up.
            void Devastate(float3 p, inout float3 albedo, inout float3 bumped, inout float smoothness, out float3 glow)
            {
                glow = float3(0.0, 0.0, 0.0);
                if (_JwDamageWorld.z < 0.5) return;
                float coarse = dot(SAMPLE_TEXTURE2D_LOD(_GrassMap, sampler_GrassMap, p.xz / 420.0, 3.0).rgb, JW_LUMA) - 0.68;
                float middle = dot(SAMPLE_TEXTURE2D_LOD(_HillMap, sampler_GrassMap, p.xz / 130.0, 2.0).rgb, JW_LUMA) - 0.54;
                JwDamage damage = JwDamageAt(p, clamp(coarse * 0.9 + middle * 0.5, -0.30, 0.30));
                if (damage.burn < 0.004) return;
                float lump = dot(SAMPLE_TEXTURE2D_LOD(_HillMap, sampler_GrassMap, p.xz / 52.0, saturate(length(p - _WorldSpaceCameraPos) / 900.0) * 4.0).rgb, JW_LUMA);
                // Ash with paler streaks; towards the centre fresh earth lies on top, in the middle a black pit.
                float3 ash = float3(0.014, 0.012, 0.011) * (0.5 + lump * 1.3);
                float3 earth = float3(0.105, 0.066, 0.038) * (0.25 + lump * 1.3);
                float fresh = damage.core * smoothstep(0.38, 0.62, lump + middle * 0.8) * smoothstep(0.07, 0.16, damage.reach);
                albedo = lerp(albedo, lerp(ash, earth, fresh * 0.75), damage.burn * 0.97);
                float2 relief = UnpackNormal(SAMPLE_TEXTURE2D_LOD(_HillNormal, sampler_GrassMap, p.xz / 52.0, saturate(length(p - _WorldSpaceCameraPos) / 900.0) * 4.0)).xy;
                bumped.xz += relief * (1.1 * damage.burn + 1.4 * damage.core);
                smoothness = lerp(smoothness, 0.05, damage.burn);
                float seam = saturate(1.0 - abs(lump - 0.52) * 7.0);
                glow = float3(2.6, 0.42, 0.03) * (damage.embers * damage.embers * seam * seam * (0.35 + 0.65 * saturate(middle * 4.0 + 0.5)));
            }

            // Average colours of the photographs (linear); dividing by them leaves only the structure.
            static const float3 GrassMean = float3(0.1717, 0.1240, 0.0296);
            static const float3 HillMean = float3(0.1373, 0.0912, 0.0321);
            static const float3 CliffMean = float3(0.2334, 0.1462, 0.0843);

            float3 Structure(float3 photo, float3 mean)
            {
                const float3 luma = float3(0.3, 0.6, 0.1);
                float light = dot(photo, luma) / dot(mean, luma);
                // Mostly light and dark; only a hint of the photo's own colours.
                return lerp(light.xxx, photo / mean, 0.25);
            }

            float2 Turn(float2 p)
            {
                return float2(p.x * 0.829 - p.y * 0.559, p.x * 0.559 + p.y * 0.829) + 37.3;
            }

            /// Two sizes at different angles, swapped patch by patch: the eye finds no repeating tile.
            float3 Broken(TEXTURE2D_PARAM(map, smp), float2 p, float size, float patch)
            {
                float3 a = SAMPLE_TEXTURE2D(map, smp, p / size).rgb;
                float3 b = SAMPLE_TEXTURE2D(map, smp, Turn(p) / (size * 2.7)).rgb;
                return lerp(a, b, patch);
            }

            float2 Bump(TEXTURE2D_PARAM(map, smp), float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(map, smp, uv)).xy;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                clip(JwInCrater(input.positionWS, _CraterEntry) ? -1.0 : 1.0);
                float3 n = normalize(input.normalWS);
                float3 painted = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;

                // Broad random patches from the photo itself, hundreds of metres across.
                float wide = dot(SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, p.xz / (1700.0 * _Scale)).rgb, float3(1.9, 2.7, 1.0));
                float patch = smoothstep(0.35, 0.95, wide);

                float steep = 1.0 - n.y + (wide - 0.68) * 0.06;
                float hill = smoothstep(0.05, 0.17, steep);
                float cliff = smoothstep(0.20, 0.34, steep);

                float3 detail = 0.0;
                float stone = 0.0;
                float3 bumped = n;
                if (cliff < 0.99)
                {
                    float grassSize = 46.0 * _Scale, hillSize = 95.0 * _Scale;
                    float3 grassPhoto = Broken(TEXTURE2D_ARGS(_GrassMap, sampler_GrassMap), p.xz, grassSize, patch);
                    float3 hillPhoto = Broken(TEXTURE2D_ARGS(_HillMap, sampler_GrassMap), p.xz, hillSize, patch);
                    float2 grassSlope = Bump(TEXTURE2D_ARGS(_GrassNormal, sampler_GrassMap), p.xz / grassSize);
                    float2 hillSlope = Bump(TEXTURE2D_ARGS(_HillNormal, sampler_GrassMap), p.xz / hillSize);
                    // Close by, every patch of ground turns its own way, so low flight shows no tiles either.
                    float near = 1.0 - smoothstep(700.0, 1300.0, length(p - _WorldSpaceCameraPos) / _Scale);
                    float3 photo;
                    float2 photoSlope;
                    Detile(TEXTURE2D_ARGS(_GrassMap, sampler_GrassMap), _GrassNormal, p.xz / grassSize, near * (1.0 - hill), photo, photoSlope);
                    grassPhoto = lerp(grassPhoto, photo, near);
                    grassSlope = lerp(grassSlope, photoSlope, near);
                    Detile(TEXTURE2D_ARGS(_HillMap, sampler_GrassMap), _HillNormal, p.xz / hillSize, near * hill, photo, photoSlope);
                    hillPhoto = lerp(hillPhoto, photo, near);
                    hillSlope = lerp(hillSlope, photoSlope, near);
                    float3 grass = Structure(grassPhoto, GrassMean);
                    float3 stones = Structure(hillPhoto, HillMean);
                    // Stones in the photo are grey, plants are not: only the plants take the painted green.
                    stone = saturate((hillPhoto.b / max(hillPhoto.g, 0.001) - 0.42) * 3.0) * hill * (1.0 - cliff);
                    detail = lerp(grass, stones, hill);
                    float2 slope = lerp(grassSlope * 0.5, hillSlope, hill);
                    bumped.xz += slope * _Relief;
                }
                if (cliff > 0.01)
                {
                    float3 side = pow(abs(n), 4.0);
                    side /= side.x + side.y + side.z;
                    float size = 60.0 * _Scale;
                    float3 rock = Broken(TEXTURE2D_ARGS(_CliffMap, sampler_GrassMap), p.zy, size, patch) * side.x
                                + Broken(TEXTURE2D_ARGS(_CliffMap, sampler_GrassMap), p.xz, size, patch) * side.y
                                + Broken(TEXTURE2D_ARGS(_CliffMap, sampler_GrassMap), p.xy, size, patch) * side.z;
                    float2 bx = Bump(TEXTURE2D_ARGS(_CliffNormal, sampler_GrassMap), p.zy / size);
                    float2 bz = Bump(TEXTURE2D_ARGS(_CliffNormal, sampler_GrassMap), p.xy / size);
                    float3 bump = float3(0.0, bx.y, bx.x) * side.x + float3(bz.x, bz.y, 0.0) * side.z;
                    // Faint horizontal layers, as in sedimentary rock.
                    float layers = 1.0 + 0.10 * sin(p.y * 0.55 / _Scale + wide * 9.0);
                    detail = lerp(detail, Structure(rock, CliffMean) * layers, cliff);
                    bumped = lerp(bumped, n + bump * 1.4 * _Relief, cliff);
                }

                // Snow covers what lies below; so does water-side sand to a lesser degree.
                float snow = smoothstep(0.50, 0.70, dot(painted, float3(0.3, 0.6, 0.1)));
                // The photographs are strongest close up and never vanish entirely in the distance.
                float distance = length(p - _WorldSpaceCameraPos);
                float strength = _Structure * lerp(1.0, 0.65, saturate(distance / (6000.0 * _Scale))) * (1.0 - snow * 0.75);

                float3 albedo = lerp(painted, _RockColor.rgb, max(cliff * 0.85, stone * 0.8) * (1.0 - snow));
                albedo *= lerp(1.0, clamp(detail, 0.25, 2.4), strength);

                // Banks: wet, dark soil just above the water (-1.2 m), silt below it.
                float wet = (1.0 - smoothstep(-0.95, -0.12, p.y + (detail.g - 1.0) * 0.18)) * step(_Scale, 2.0) * step(_CraterEntry, 0.5);
                albedo = lerp(albedo, float3(0.085, 0.070, 0.048) * clamp(detail, 0.5, 1.6), wet * 0.85);

                float smoothness = lerp(lerp(0.06, 0.22, max(cliff * 0.6, snow)), 0.55, wet);
                float3 glow;
                bumped = lerp(n, bumped, 1.0 - snow * 0.5);
                Devastate(p, albedo, bumped, smoothness, glow);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(albedo);
                surface.alpha = 1.0;
                surface.occlusion = 1.0;
                surface.smoothness = smoothness;
                surface.normalTS = half3(0, 0, 1);

                InputData data;
                ZERO_INITIALIZE(InputData, data);
                data.positionWS = p;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(bumped);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                data.shadowCoord = TransformWorldToShadowCoord(p);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.bakedGI = SampleSH(data.normalWS);
                data.shadowMask = half4(1, 1, 1, 1);
                float3 color = UniversalFragmentPBR(data, surface).rgb + glow + surface.albedo * JwFireLight(p, data.normalWS);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct ShadowVaryings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            ShadowVaryings ShadowVert(Attributes input)
            {
                ShadowVaryings output;
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = position;
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
                return output;
            }
            half4 Frag(ShadowVaryings input) : SV_Target
            {
                clip(JwInCrater(input.positionWS, _CraterEntry) ? -1.0 : 1.0);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                clip(JwInCrater(input.positionWS, _CraterEntry) ? -1.0 : 1.0);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 Frag(Varyings input) : SV_Target
            {
                clip(JwInCrater(input.positionWS, _CraterEntry) ? -1.0 : 1.0);
                return half4(PackNormalWSToTexture(half3(normalize(input.normalWS))), 0);
            }
            ENDHLSL
        }
    }
}
