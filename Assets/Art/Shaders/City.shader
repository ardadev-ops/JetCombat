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
        // Unused by this shader otherwise: 0 marks rubble, which an atomic hit does not press down again.
        [HideInInspector] _Cutoff ("Collapses", Float) = 0.5
        // Borrowed from URP Lit's clear coat, which is unused here: an own name outside of Lit's list
        // would switch off the SRP Batcher. Both are 0 in Lit.
        [HideInInspector] _ClearCoatMask ("Storeys per texture", Float) = 0
        [HideInInspector] _ClearCoatSmoothness ("Tinted glass", Float) = 0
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
            #pragma vertex CityVertex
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

            struct CityAttributes
            {
                Attributes lit;
                half4 color : COLOR; // see StreetShade.cs; white without houses around
            };

            struct CityVaryings
            {
                Varyings lit;
                float4 house : TEXCOORD11; // roofs around: height above this place, distance; tone and warmth of the house
            };

            CityVaryings CityVertex(CityAttributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input.lit);
                float3 place = TransformObjectToWorld(input.lit.positionOS.xyz);
                CityVaryings output;
                output.house = float4((1.0 - input.color.r) * 434.0 - place.y, input.color.g * 255.0, input.color.ba);
                if (_Cutoff > 0.1) input.lit.positionOS.xyz = TransformWorldToObject(JwCollapse(place));
                output.lit = LitPassVertex(input.lit);
                return output;
            }

            /// How many pixels of the finished picture one texture height covers. With a lower render scale the
            /// upscaler gathers several frames, so windows may be finer than a rendered pixel.
            float PixelsPerTexture(float v)
            {
                return _ScreenParams.y / _ScaledScreenParams.y / max(length(float2(ddx(v), ddy(v))), 1e-5);
            }

            /// Colour, relief and gloss. Once a storey is only a few pixels high, rows of windows beat against
            /// the pixel grid; they give way to their average, which the smallest mip levels hold.
            void CitySurface(float2 uv, out SurfaceData surface)
            {
                float bias = 0.0, calm = 0.0;
                if (_ClearCoatMask > 0.5)
                {
                    float pixels = PixelsPerTexture(uv.y) / _ClearCoatMask;
                    bias = 2.0 * saturate((4.5 - pixels) / 2.5);
                    calm = 2.5 * _ClearCoatSmoothness * saturate((16.0 - pixels) / 8.0); // uneven panes read as stone from afar
                }
                surface = (SurfaceData)0;
                surface.alpha = 1.0;
                surface.occlusion = 1.0;
                surface.albedo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, uv, max(bias, calm)).rgb * _BaseColor.rgb;
            #ifdef _METALLICSPECGLOSSMAP
                half4 mask = SAMPLE_TEXTURE2D_BIAS(_MetallicGlossMap, sampler_MetallicGlossMap, uv, bias);
                surface.metallic = mask.r;
                surface.smoothness = mask.a * _Smoothness;
            #else
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
            #endif
            #ifdef _NORMALMAP
                surface.normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D_BIAS(_BumpMap, sampler_BumpMap, uv, bias), _BumpScale);
            #else
                surface.normalTS = half3(0.0, 0.0, 1.0);
            #endif
            }

            /// No two houses alike, stains wider than any texture, and less sky deep between the houses.
            void Weather(float3 p, float2 uv, float4 house, inout SurfaceData surface)
            {
                float2 noise = JW_NOISE3(p / float3(83.0, 140.0, 83.0)).rb - 0.5;
                float stain = noise.x, fine = noise.y;
                float clean = 1.0 - 0.8 * _ClearCoatSmoothness; // glass is washed
                float tone = 1.0 + (stain * 0.26 + fine * 0.16) * clean;
                // Service floors and cornices keep a far facade from turning into a bare block.
                if (_ClearCoatMask > 0.5)
                {
                    float pixels = PixelsPerTexture(uv.y);
                    float band = 0.5 + 0.5 * cos(uv.y * 6.2831853); // soft, a hard edge would crawl in flight
                    band *= band * band;
                    tone *= 1.0 - 0.20 * lerp(0.31, band, saturate(pixels / 6.0 - 1.0)) * saturate((36.0 - pixels) / 16.0);
                }
                float3 tint = 1.0;
                if (house.z < 0.99)
                {
                    tone *= lerp(0.80, 1.14, house.z);
                    // Glass is grey, green or bronze; stone only a little warmer or cooler.
                    float3 glass = house.w < 0.4 ? float3(0.90, 0.98, 1.05) : house.w < 0.72 ? float3(0.88, 1.01, 0.96) : float3(1.05, 0.98, 0.92);
                    tint = lerp(lerp(float3(0.95, 1.0, 1.04), float3(1.04, 1.0, 0.94), house.w), glass, _ClearCoatSmoothness);
                }
                surface.albedo = half3(surface.albedo * tint * tone);
                surface.smoothness = half(saturate(surface.smoothness * (1.0 - (stain * 0.3 + fine * 0.25) * clean)));
                float rise = max(house.x, 0.0);
                float sky = 1.0 - rise / sqrt(rise * rise + house.y * house.y + 0.01);
                surface.occlusion = half(lerp(0.12, 1.0, sky)); // walls across the street throw some light back
            }

            void Devastate(float3 p, float3 n, float2 uv, float2 uvX, float2 uvY, inout SurfaceData surface)
            {
                if (_JwDamageWorld.z < 0.5) return;
                float4 blotch = JW_NOISE3(p / float3(95.0, 150.0, 95.0));
                float4 fine = JW_NOISE3(p / 23.0);
                JwDamage damage = JwDamageAt(p, (0.5 - blotch.r) * 0.55 + (0.5 - fine.g) * 0.25 - 0.06);
                if (damage.burn < 0.004) return;
                float gloss = surface.smoothness;
            #ifdef _METALLICSPECGLOSSMAP
                gloss = SAMPLE_TEXTURE2D_GRAD(_MetallicGlossMap, sampler_MetallicGlossMap, uv, uvX, uvY).a; // not the average of far windows
            #endif
                // Windows are the smooth parts of a facade. Broken ones are black holes, and behind some it burns.
                float wall = 1.0 - smoothstep(0.35, 0.75, abs(n.y));
                float pane = smoothstep(0.55, 0.80, gloss) * wall;
                float3 room = floor(p / float3(5.0, 3.6, 5.0) + 0.01);
                float chance = frac(sin(dot(room, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float broken = pane * step(chance, damage.burn * 1.5);
                float soot = saturate(damage.burn * (0.72 + fine.b * 0.5));
                surface.albedo = half3(lerp(surface.albedo, float3(0.013, 0.012, 0.011) * (0.6 + fine.a), soot * 0.95));
                surface.albedo = half3(lerp(surface.albedo, float3(0.004, 0.004, 0.005), broken));
                surface.smoothness = half(lerp(surface.smoothness, 0.08, max(soot, broken)));
                surface.metallic *= half(1.0 - max(soot, broken));
                surface.occlusion = half(lerp(surface.occlusion, 1.0, damage.burn * 0.7)); // the houses around are gone as well
                float fire = broken * step(frac(chance * 17.0), 0.45) * (0.55 + 0.45 * sin(_JwDamageClock * (5.0 + chance * 9.0) + chance * 40.0));
                surface.emission += half3(float3(4.2, 0.95, 0.10) * (fire * damage.embers * (0.3 + fine.g)));
            }

            void CityFragment(CityVaryings city, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                Varyings input = city.lit;
                UNITY_SETUP_INSTANCE_ID(input);
                float2 uvX = ddx(input.uv), uvY = ddy(input.uv);
                clip(JwStreetOverCrater(input.positionWS) ? -1.0 : 1.0);
                SurfaceData surface;
                CitySurface(input.uv, surface);
                Weather(input.positionWS, input.uv, city.house, surface);
                Devastate(input.positionWS, input.normalWS, input.uv, uvX, uvY, surface);

                InputData data;
                InitializeInputData(input, surface.normalTS, data);
                // Round towers turn a lot within one pixel: a wider highlight instead of a sparkling one.
                surface.smoothness = half(GeometricNormalFiltering(surface.smoothness, input.normalWS, 0.25, 0.3));
                InitializeBakedGIData(input, data);
                float3 color = UniversalFragmentPBR(data, surface).rgb + surface.albedo * JwFireLight(input.positionWS, data.normalWS);
                outColor = half4(color, 1.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CityShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            TEXTURE2D(_JwDamageGrid);
            #define JW_DAMAGE_CELL(c) LOAD_TEXTURE2D_LOD(_JwDamageGrid, (c), 0)
            #include "Damage.hlsl"
            Varyings CityShadowVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Cutoff > 0.1) input.positionOS.xyz = TransformWorldToObject(JwCollapse(TransformObjectToWorld(input.positionOS.xyz)));
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }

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
