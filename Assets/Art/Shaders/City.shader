// Houses, streets, vehicles and rubble: URP Lit that also shows what explosions have done to the
// place (Damage.hlsl): soot, dead windows, fire behind some of them, and the light of nearby fires.
Shader "JetWars/City"
{
    Properties
    {
        [MainTexture] _BaseMap ("Surface", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Relief strength", Float) = 1
        _MetallicGlossMap ("Metallic (R), smoothness (A)", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _Metallic ("Metallic", Range(0, 1)) = 0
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
            #pragma fragment CityFragment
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
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            TEXTURE2D(_JwDamageGrid);
            TEXTURE3D(_JwNoise);
            #define JW_DAMAGE_CELL(c) LOAD_TEXTURE2D_LOD(_JwDamageGrid, (c), 0)
            #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
            #include "Damage.hlsl"

            void Devastate(float3 p, float3 n, inout SurfaceData surface)
            {
                if (_JwDamageWorld.z < 0.5) return;
                float4 blotch = JW_NOISE3(p / float3(95.0, 150.0, 95.0));
                float4 fine = JW_NOISE3(p / 23.0);
                JwDamage damage = JwDamageAt(p, (0.5 - blotch.r) * 0.55 + (0.5 - fine.g) * 0.25 - 0.06);
                if (damage.burn < 0.004) return;
                // Windows are the smooth parts of a facade. Broken ones are black holes, and behind some it burns.
                float wall = 1.0 - smoothstep(0.35, 0.75, abs(n.y));
                float pane = smoothstep(0.55, 0.80, surface.smoothness) * wall;
                float3 room = floor(p / float3(5.0, 3.6, 5.0) + 0.01);
                float chance = frac(sin(dot(room, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float broken = pane * step(chance, damage.burn * 1.5);
                float soot = saturate(damage.burn * (0.72 + fine.b * 0.5));
                surface.albedo = half3(lerp(surface.albedo, float3(0.013, 0.012, 0.011) * (0.6 + fine.a), soot * 0.95));
                surface.albedo = half3(lerp(surface.albedo, float3(0.004, 0.004, 0.005), broken));
                surface.smoothness = half(lerp(surface.smoothness, 0.08, max(soot, broken)));
                surface.metallic *= half(1.0 - max(soot, broken));
                float fire = broken * step(frac(chance * 17.0), 0.45) * (0.55 + 0.45 * sin(_JwDamageClock * (5.0 + chance * 9.0) + chance * 40.0));
                surface.emission += half3(float3(4.2, 0.95, 0.10) * (fire * damage.embers * (0.3 + fine.g)));
            }

            void CityFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                clip(JwStreetOverCrater(input.positionWS) ? -1.0 : 1.0);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
                Devastate(input.positionWS, input.normalWS, surface);

                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                InitializeBakedGIData(input, data);
                float3 color = UniversalFragmentPBR(data, surface).rgb + surface.albedo * JwFireLight(input.positionWS, data.normalWS);
                outColor = half4(color, 1.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"

        // Own depth passes, so a street leaves no invisible lid over a crater.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CityDepthVertex
            #pragma fragment CityDepth
            #pragma multi_compile_instancing
            #include "CityDepth.hlsl"
            half4 CityDepth(CityDepthVaryings input) : SV_Target
            {
                clip(JwStreetOverCrater(input.positionWS) ? -1.0 : 1.0);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CityDepthVertex
            #pragma fragment CityDepthNormals
            #pragma multi_compile_instancing
            #include "CityDepth.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 CityDepthNormals(CityDepthVaryings input) : SV_Target
            {
                clip(JwStreetOverCrater(input.positionWS) ? -1.0 : 1.0);
                return half4(PackNormalWSToTexture(half3(normalize(input.normalWS))), 0);
            }
            ENDHLSL
        }
    }
}
