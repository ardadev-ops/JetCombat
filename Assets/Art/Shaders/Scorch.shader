// Crater with scorched earth, or a burnt hole in a wall: a box that paints onto whatever solid surface lies inside it, found through the depth
// texture. Costs nothing while nothing has burnt, unlike URP's decal feature.
Shader "JetWars/Scorch"
{
    Properties { _Amount ("Amount", Range(0, 1)) = 1 _Heat ("Glow", Range(0, 1)) = 0 _Hole ("Hole in a wall", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_JwNoise);
            TEXTURE2D(_JwWeather);
            #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
            #define JW_WEATHER(p) SAMPLE_TEXTURE2D_LOD(_JwWeather, sampler_LinearRepeat, (p), 0)
            #include "Atmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Amount;
                float _Heat;
                float _Hole;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float3 world = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                float3 local = TransformWorldToObject(world);
                clip(0.5 - abs(local));

                float radius = length(local.xz) * 2.0;
                // Spikes thrown outwards, not a round stain.
                float2 dir = local.xz / max(length(local.xz), 0.0001);
                float3 seed = unity_ObjectToWorld._m03_m13_m23 * 0.013;
                float rays = SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, float3(dir * 0.55, 0.0) + seed, 0).r;
                float grain = SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, float3(local.xz * 1.7, 0.3) + seed, 0).g;
                float torn = (0.5 - rays) * 0.9 + (0.5 - grain) * 0.35;

                // Ground: spikes of soot around a bowl with a raised rim of fresh earth.
                float edge = radius + torn;
                float soot = (1.0 - smoothstep(0.35, 0.95, edge)) * (1.0 - smoothstep(0.85, 1.0, radius));
                float bowl = radius + (0.5 - grain) * 0.14;
                float rim = smoothstep(0.24, 0.31, bowl) * (1.0 - smoothstep(0.31, 0.42, bowl));
                float pit = 1.0 - smoothstep(0.10, 0.27, bowl);
                float3 axis = mul((float3x3)unity_ObjectToWorld, float3(dir.x, 0.0, dir.y));
                float lit = saturate(0.5 + 0.9 * dot(normalize(axis + 0.0001), _JwSunDir) * (bowl < 0.27 ? -1.0 : 1.0));
                float3 earth = lerp(float3(0.018, 0.015, 0.013), float3(0.15, 0.10, 0.06) * lit, max(rim, pit * 0.25 * lit));
                // Wall: a jagged black opening, soot licking upwards from it.
                float2 wall = local.xz * 2.0;
                float up = max(wall.y, 0.0);
                float licks = length(float2(wall.x * (1.0 + up * 0.4), wall.y * (wall.y > 0.0 ? 0.62 : 1.5))) + (0.5 - grain) * 0.45;
                float opening = radius * 1.9 + (0.5 - grain) * 0.75 + (0.5 - rays) * 0.5;
                float inside = 1.0 - smoothstep(0.50, 0.54, opening);

                float burnt = lerp(max(soot * 1.15, rim), max(inside, (1.0 - smoothstep(0.35, 0.95, licks)) * 0.9), _Hole);
                burnt *= smoothstep(0.5, 0.35, abs(local.y));
                float alpha = saturate(burnt) * 0.95 * _Amount;
                clip(alpha - 0.004);
                float3 ground = lerp(earth, float3(0.014, 0.012, 0.011) * (1.0 - inside * 0.85), _Hole);
                float embers = lerp(pow(saturate(1.0 - edge * 1.6), 2.0) * saturate(grain * 2.2 - 0.9),
                    saturate(1.0 - abs(opening - 0.56) * 9.0) * 0.8 + inside * saturate(grain * 2.4 - 1.2) * 0.9, _Hole) * _Heat;

                float3 ray = world - _WorldSpaceCameraPos;
                float distance = max(length(ray), 0.001);
                float3 clear = JwTransmittance(_WorldSpaceCameraPos.y, ray / distance, distance);
                float3 color = ground * (_JwSunColor + _JwZenith) + float3(5.0, 1.1, 0.15) * embers;
                return half4(color * clear + JwInscatter(ray / distance) * (1.0 - clear), alpha);
            }
            ENDHLSL
        }
    }
}
