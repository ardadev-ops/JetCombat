// Flashes, sparks, glowing drops and thin smoke lines. Additive or blended, with haze and soft edges.
Shader "JetWars/FxGlow"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Lit ("Lit by sun and sky", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination blend", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_JwNoise);
            TEXTURE2D(_JwWeather);
            #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
            #define JW_WEATHER(p) SAMPLE_TEXTURE2D_LOD(_JwWeather, sampler_LinearRepeat, (p), 0)
            #include "Atmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _Lit;
                float _Dst;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0; // uv, near fade
                float3 clear : TEXCOORD1;
                float3 haze : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.color = input.color;
                output.uv = float3(input.uv, saturate((output.positionCS.w - 1.5) / 5.0));
                float3 ray = world - _WorldSpaceCameraPos;
                float distance = max(length(ray), 0.001);
                output.clear = JwTransmittance(_WorldSpaceCameraPos.y, ray / distance, distance);
                output.haze = JwInscatter(ray / distance) * (1.0 - output.clear);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy);
                float alpha = saturate(shape.a * input.color.a) * input.uv.z;
                float3 light = lerp(1.0, _JwSunColor * 0.35 + _JwZenith * 0.7 + _JwHorizon * 0.4, _Lit);
                float3 color = shape.rgb * input.color.rgb * _Tint.rgb * light * input.clear + input.haze * _Lit;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
