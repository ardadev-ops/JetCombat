// Smoke and vapour lit by the sun of the current weather, with soft edges against solid things.
Shader "JetWars/Smoke"
{
    Properties
    {
        _MainTex ("Puff", 2D) = "white" {}
        _TintColor ("Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _SoftDistance ("Soft distance (m)", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _TintColor;
                float _SoftDistance;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float3 _JwSunDir, _JwSunColor, _JwZenith, _JwHorizon;

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionVS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionVS = TransformWorldToView(world);
                output.positionCS = TransformWorldToHClip(world);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 puff = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color * _TintColor * 2.0;

                // Treat the flat sprite as a ball. Its turning is undone by comparing how the
                // texture and the position change from pixel to pixel.
                float2 c = input.uv * 2.0 - 1.0;
                float2 du = ddx(c), dv = ddy(c), px = ddx(input.positionVS.xy), py = ddy(input.positionVS.xy);
                float det = du.x * dv.y - du.y * dv.x;
                float2 side = abs(det) > 1e-9 ? (px * (c.x * dv.y - c.y * dv.x) + py * (du.x * c.y - du.y * c.x)) / det : 0.0;
                float r2 = saturate(dot(c, c));
                side = side / max(length(side), 1e-5) * sqrt(r2);
                float3 normal = mul((float3x3)UNITY_MATRIX_I_V, float3(side, sqrt(1.0 - r2)));

                float wrap = saturate(dot(normal, _JwSunDir) * 0.6 + 0.4);
                float3 light = _JwSunColor * wrap * wrap * 0.55 + _JwZenith * (0.6 + 0.4 * normal.y) + _JwHorizon * 0.4;

                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                float soft = saturate((scene - input.positionCS.w) / max(0.01, _SoftDistance));
                // Dissolve right in front of the lens instead of filling the screen.
                float near = saturate((input.positionCS.w - 1.5) / 6.0);
                return half4(puff.rgb * light, saturate(puff.a) * soft * near);
            }
            ENDHLSL
        }
    }
}
