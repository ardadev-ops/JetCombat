// Rivers and harbour: waves from a wind spectrum (OceanSurface) or, without it, three sheets of a normal map, sky reflection by viewing angle and sun glitter.
// Opaque on purpose, so the atmosphere pass puts haze and clouds over it like over the ground.
Shader "JetWars/Water"
{
    Properties
    {
        _WaveMap ("Waves (normal map)", 2D) = "bump" {}
        _Deep ("Deep water", Color) = (0.11, 0.22, 0.25, 1)
        _Shallow ("Silty water", Color) = (0.25, 0.32, 0.29, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _WaveMap_ST;
            half4 _Deep;
            half4 _Shallow;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_WaveMap);
            TEXTURE2D(_JwOcean);     // slope x and z, folding (foam), height in metres
            SAMPLER(sampler_JwOcean);
            float4 _JwOceanInfo;     // patches per metre, height factor, foam, 1 = there is a spectrum
            SAMPLER(sampler_WaveMap);
            TEXTURE3D(_JwNoise);
            TEXTURE2D(_JwWeather);
            #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
            #define JW_WEATHER(p) SAMPLE_TEXTURE2D_LOD(_JwWeather, sampler_LinearRepeat, (p), 0)
            #include "Atmosphere.hlsl"

            TEXTURE2D(_JwMirror);      // the world seen from below the water (WaterMirror), empty where the sky is
            SAMPLER(sampler_JwMirror);
            float4x4 _JwMirrorMatrix;
            float4 _JwMirrorInfo;      // strength, height of the water, height of the picture in pixels

            /// Light of the mirrored world in this direction; a = share that hides the sky.
            float4 Mirrored(float3 position, float3 dir, float mip)
            {
                // Waves bend the ray. How far that moves the picture depends on the distance of what is mirrored: a skyline away.
                float4 clip = mul(_JwMirrorMatrix, float4(position + dir * 700.0, 1.0));
                if (clip.w <= 0.0) return 0.0;
                float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                float2 inside = saturate((0.5 - abs(uv - 0.5)) * 25.0);
                return SAMPLE_TEXTURE2D_LOD(_JwMirror, sampler_JwMirror, uv, mip) * (inside.x * inside.y);
            }

            float2 Slope(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv)).xy;
            }

            float4 Waves(float2 p, float2 turn, float size)
            {
                float2 uv = float2(p.x * turn.x - p.y * turn.y, p.x * turn.y + p.y * turn.x) * _JwOceanInfo.x / size;
                float4 w = SAMPLE_TEXTURE2D(_JwOcean, sampler_JwOcean, uv);
                // The slope turns back with the picture.
                w.xy = float2(w.x * turn.x + w.y * turn.y, -w.x * turn.y + w.y * turn.x);
                return w;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float3 toWater = input.positionWS - _WorldSpaceCameraPos;
                float distance = length(toWater);
                float3 dir = toWater / distance;

                float time = _Time.y;
                float2 slope = Slope(p / 23.0 + time * float2(0.045, 0.021)) * 0.8
                             + Slope(p.yx / 61.0 + time * float2(-0.018, 0.026)) * 1.0
                             + Slope(p / 310.0 + time * float2(0.006, -0.004)) * 1.2;
                // Gusts ruffle some areas and leave others glassy.
                float gust = JW_WEATHER(p / 2600.0 + time * 0.0006).g;
                float rough = lerp(0.08, 0.24, gust);
                // Waves too small to see still spread the reflection.
                float flatten = 1.0 / (1.0 + distance / 1800.0);
                float3 normal = normalize(float3(-slope.x * rough * flatten, 1.0, -slope.y * rough * flatten));
                float foam = 0.0;
                if (_JwOceanInfo.w > 0.5)
                {
                    // Three sizes of the same spectrum at different angles; together nothing repeats.
                    float4 big = Waves(p, float2(1.0, 0.0), 1.0), middle = Waves(p, float2(0.829, 0.559), 0.37), small = Waves(p, float2(0.454, -0.891), 0.11);
                    float gusty = lerp(0.55, 1.25, gust) * _JwOceanInfo.y;
                    float2 lean = (big.xy + middle.xy * 0.75 + small.xy * 0.5 * saturate(1.0 - distance / 1500.0)) * gusty * lerp(0.35, 1.0, flatten);
                    normal = normalize(float3(-lean.x, 1.0, -lean.y));
                    // Where the surface folds over itself the crest breaks.
                    float fold = saturate(big.z * 1.1 + middle.z * 0.5 - 0.55) * _JwOceanInfo.z;
                    foam = saturate(fold * fold * 2.2 * (0.35 + small.z)) * flatten;
                }

                float facing = saturate(dot(normal, -dir));
                float fresnel = 0.02 + 0.98 * pow(1.0 - facing, 5.0) * lerp(0.75, 1.0, flatten);
                float3 mirrored = reflect(dir, normal);
                mirrored.y = max(abs(mirrored.y), 0.03);
                mirrored = normalize(mirrored);

                half shadow = 1.0;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS));
                #endif

                float murk = JW_WEATHER(p / 5200.0).r * 0.6 + JW_WEATHER(p / 900.0).b * 0.4;
                float3 light = _JwSunColor * saturate(_JwSunDir.y + 0.1) * lerp(0.35, 1.0, shadow) + _JwZenith + _JwHorizon * 0.4;
                float3 body = lerp(_Deep.rgb, _Shallow.rgb, murk) * light;

                float3 reflection = JwSky(mirrored);
                // A few bright patches stand for clouds in the reflection.
                float cloud = JwRemap(JW_WEATHER((p + mirrored.xz / mirrored.y * 1600.0 + _JwWind.xy) / 21000.0).r + (_JwCloud.z - 0.5) * 1.6, 0.55, 1.0);
                reflection = lerp(reflection, _JwHorizon * 0.8 + _JwSunColor * 0.12, cloud * 0.5);

                // Mountains, city, bridges and the jet hide the sky. Fountains lie at other heights and keep the plain sky.
                float hidden = 0.0;
                if (_JwMirrorInfo.x > 0.0 && abs(input.positionWS.y - _JwMirrorInfo.y) < 0.5)
                {
                    float3 calm = normalize(float3(normal.x * 0.4, normal.y, normal.z * 0.4));
                    float3 bent = reflect(dir, calm);
                    bent.y = max(bent.y, 0.002);
                    // Waves too small to see pull the picture apart, mostly upwards.
                    float spread = lerp(0.03, 0.01, flatten) + 0.2 * abs(calm.y - normal.y);
                    float4 found = 0.0;
                    for (int i = 0; i < 4; i++) found += Mirrored(input.positionWS, normalize(bent + float3(0.0, spread * i, 0.0)), 1.0) * 0.25;
                    found *= _JwMirrorInfo.x;
                    hidden = found.a;
                    // Dims fire and sun glints as a whole. Cutting each channel would turn orange into yellow-green.
                    found.rgb *= min(1.0, 1.4 / max(max(found.r, found.g), max(found.b, 0.001)));
                    reflection = found.rgb + reflection * (1.0 - hidden);
                }

                float sharpness = lerp(90.0, 900.0, flatten);
                float glitter = pow(saturate(dot(mirrored, _JwSunDir)), sharpness) * sharpness * 0.012;
                float3 color = lerp(body, reflection, fresnel) + _JwSunColor * glitter * shadow * (0.15 + fresnel) * (1.0 - hidden);
                color = lerp(color, light * 0.62, foam);
                return half4(color, 1.0);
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
            half4 Frag(Varyings input) : SV_Target { return input.positionCS.z; }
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
            half4 Frag(Varyings input) : SV_Target { return half4(PackNormalWSToTexture(half3(0, 1, 0)), 0); }
            ENDHLSL
        }
    }
}
