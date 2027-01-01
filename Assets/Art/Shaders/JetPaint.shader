// Military paint: URP Lit plus wear that depends on the place on the aircraft, which a repeating
// texture cannot do: soot at the nozzles and the gun, streaks along the airflow, rubbed leading
// edges, lighter belly. Object space is the jet model: +z = nose, origin in the middle.
Shader "JetWars/JetPaint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Paint", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Panels and rivets", 2D) = "bump" {}
        _BumpScale ("Relief", Float) = 1
        _MetallicGlossMap ("Metallic (R), smoothness (A)", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Soot ("Soot at nozzles and gun", Range(0, 1)) = 0.85
        _Streaks ("Streaks along the airflow", Range(0, 1)) = 0.6
        _Wear ("Rubbed leading edges", Range(0, 1)) = 0.55
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Surface ("Surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment PaintFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half _Soot;
            half _Streaks;
            half _Wear;

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            /// p and n in the space of the jet model; pixel = metres covered by one pixel.
            void Weather(float3 p, float3 n, float pixel, inout SurfaceData surface)
            {
                float fine = saturate(1.0 - pixel * 5.0); // no flicker on distant jets
                float streak = lerp(0.5, Noise(float3(p.x * 8.0, p.y * 8.0, p.z * 0.45) + 31.0), fine);
                float blotch = Noise(p * 1.4 + 17.0);

                float3 color = surface.albedo;
                // The belly is painted lighter, the top is bleached by the sun.
                color = lerp(color, color * 1.22 + 0.015, smoothstep(0.1, 0.7, -n.y) * 0.7);
                color *= 1.0 + (streak - 0.5) * 0.34 * _Streaks;
                float smoothness = surface.smoothness + (blotch - 0.5) * 0.16 - (streak - 0.5) * 0.14 * _Streaks;

                float edge = smoothstep(0.50, 0.85, n.z) * smoothstep(0.9, 1.4, abs(p.x)) * lerp(0.25, 1.0, Noise(p * 11.0)) * _Wear;
                color = lerp(color, float3(0.40, 0.40, 0.385), edge * 0.7);
                smoothness += edge * 0.10;

                float nozzle = (1.0 - smoothstep(-5.7, -3.3, p.z + (streak - 0.5) * 1.6))
                             * (1.0 - smoothstep(1.0, 1.9, abs(p.x))) * (1.0 - smoothstep(0.6, 1.1, abs(p.y)));
                float gun = smoothstep(1.3, 3.3, p.z) * (1.0 - smoothstep(3.5, 3.75, p.z)) * smoothstep(0.4, 0.6, abs(p.x))
                          * (1.0 - smoothstep(0.08, 0.30, abs(p.y + 0.15 + (streak - 0.5) * 0.12)));
                float soot = saturate(max(nozzle * lerp(0.6, 1.0, blotch), gun * 0.75)) * _Soot;
                color = lerp(color, float3(0.020, 0.018, 0.016), soot * 0.95);
                smoothness = lerp(smoothness, 0.16, soot);

                surface.albedo = half3(saturate(color));
                surface.smoothness = half(clamp(smoothness, 0.05, 0.75));
                surface.metallic *= half(1.0 - soot);
            }

            void PaintFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                float3 p = TransformWorldToObject(input.positionWS);
                Weather(p, normalize(TransformWorldToObjectDir(input.normalWS)), length(fwidth(p)), surface);

                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                outColor = half4(UniversalFragmentPBR(data, surface).rgb, 1.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
        // Without its own motion the jet counts as part of the landscape: STP and motion blur then
        // smear it along the ground rushing past, although it stands almost still in the picture.
        UsePass "Universal Render Pipeline/Lit/MOTIONVECTORS"
    }
}
