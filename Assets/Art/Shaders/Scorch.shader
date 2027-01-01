// Burn mark: a box that paints onto whatever solid surface lies inside it, found through the depth
// texture. Costs nothing while nothing has burnt, unlike URP's decal feature.
Shader "JetWars/Scorch"
{
    Properties { _Amount ("Amount", Range(0, 1)) = 1 _Heat ("Glow", Range(0, 1)) = 0 }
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
                float edge = radius + (0.5 - rays) * 0.9 + (0.5 - grain) * 0.35;
                float burnt = (1.0 - smoothstep(0.35, 0.95, edge)) * smoothstep(0.5, 0.35, abs(local.y));
                float alpha = saturate(burnt * 1.25) * 0.92 * _Amount * (1.0 - smoothstep(0.85, 1.0, radius));
                clip(alpha - 0.004);

                float3 ray = world - _WorldSpaceCameraPos;
                float distance = max(length(ray), 0.001);
                float3 clear = JwTransmittance(_WorldSpaceCameraPos.y, ray / distance, distance);
                float embers = pow(saturate(1.0 - edge * 1.6), 2.0) * saturate(grain * 2.2 - 0.9) * _Heat;
                float3 color = float3(0.012, 0.010, 0.009) * (_JwSunColor + _JwZenith) + float3(5.0, 1.1, 0.15) * embers;
                return half4(color * clear + JwInscatter(ray / distance) * (1.0 - clear), alpha);
            }
            ENDHLSL
        }
    }
}
