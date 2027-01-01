// Hot air behind the engines: bends the picture behind it. Needs URP's opaque texture.
Shader "JetWars/HeatHaze"
{
    Properties { _Strength ("Strength", Range(0, 0.03)) = 0.006 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END
            TEXTURE3D(_JwNoise);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float metres : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.metres = input.positionOS.z * length(TransformObjectToWorldDir(float3(0, 0, 1), false));
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = saturate(dot(SafeNormalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                float v = saturate(-input.positionOS.z); // extrapolated past the tip with MSAA
                float amount = smoothstep(0.0, 0.7, depth) * (1.0 - v) * saturate(v * 12.0);

                float3 p = float3(input.positionOS.xy * 0.6, input.metres * 0.11 + _Time.y * 1.7);
                float2 wobble = SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, p, 0).gb - 0.4;
                // The shimmer keeps its size on the jet when the camera moves away.
                float2 bent = uv + wobble * _Strength * amount * saturate(14.0 / input.positionCS.w);
                // Never smear the jet itself into the air behind it.
                if (LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams) < input.positionCS.w) bent = uv;
                return half4(SampleSceneColor(bent), amount);
            }
            ENDHLSL
        }
    }
}
