// Trees: cut-out pictures lit like round crowns, which explosions bend, break and burn (Foliage.hlsl).
Shader "JetWars/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Tree pictures", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_JwDamageGrid);
        #define JW_DAMAGE_CELL(c) LOAD_TEXTURE2D_LOD(_JwDamageGrid, (c), 0)
        #include "Damage.hlsl"
        #include "Foliage.hlsl"

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 uv : TEXCOORD2; // picture, charred, glowing
        };

        Varyings Place(Attributes input)
        {
            Varyings output;
            float3 world = TransformObjectToWorld(input.positionOS.xyz);
            // Trees are only turned and moved, so the length of the normal survives.
            float3 n = mul((float3x3)UNITY_MATRIX_M, input.normalOS);
            float2 state;
            output.positionWS = JwMoveTree(world, JwFindTree(world, n, input.uv), state);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = n / max(length(n), 0.0001);
            output.uv = float4(input.uv, state);
            return output;
        }

        Varyings Vert(Attributes input)
        {
            return Place(input);
        }

        half4 Picture(Varyings input, out float3 glow)
        {
            half4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy) * _BaseColor;
            float3 albedo = picture.rgb;
            float alpha = picture.a;
            glow = 0.0;
            if (input.uv.z > 0.01) JwBurnTree(saturate(input.uv.zw), input.uv.xy, _JwDamageClock, albedo, alpha, glow);
            return half4(albedo, alpha);
        }
        ENDHLSL

        Pass
        {
            Name "Foliage"
            Tags { "LightMode" = "UniversalForwardOnly" }
            AlphaToMask On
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 glow;
                half4 picture = Picture(input, glow);
                // Sharp edge one pixel wide, which MSAA turns into a smooth one.
                float alpha = saturate((picture.a - _Cutoff) / max(fwidth(picture.a), 0.0001) + 0.5);
                clip(alpha - 0.0001);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = picture.rgb;
                surface.alpha = 1.0;
                surface.occlusion = 1.0;
                surface.smoothness = 0.05;
                surface.normalTS = half3(0, 0, 1);

                InputData data;
                ZERO_INITIALIZE(InputData, data);
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(input.normalWS);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.bakedGI = SampleSH(data.normalWS);
                data.shadowMask = half4(1, 1, 1, 1);
                float3 color = UniversalFragmentPBR(data, surface).rgb + glow + surface.albedo * JwFireLight(input.positionWS, data.normalWS);
                return half4(color, alpha);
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
            #pragma vertex ShadowVert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            Varyings ShadowVert(Attributes input)
            {
                Varyings output = Place(input);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, _LightDirection)));
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 glow;
                clip(Picture(input, glow).a - _Cutoff);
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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float3 glow;
                clip(Picture(input, glow).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 Frag(Varyings input) : SV_Target
            {
                float3 glow;
                clip(Picture(input, glow).a - _Cutoff);
                return half4(PackNormalWSToTexture(half3(normalize(input.normalWS))), 0);
            }
            ENDHLSL
        }
    }
}
