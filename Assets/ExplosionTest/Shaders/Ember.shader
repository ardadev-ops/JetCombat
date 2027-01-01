// Embers that cool down to ash. Red of the particle colour = heat, alpha = cover.
Shader "JetWars/Ember"
{
    Properties
    {
        _Fire ("Brightness while it glows", Float) = 14
        _Ash ("Colour of the ash", Color) = (0.05, 0.047, 0.045, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Fire;
                float4 _Ash;
            CBUFFER_END
            float3 _JwSunColor;
            float3 _JwZenith;

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz));
                output.color = input.color;
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // A ragged flake, not a round dot.
                float edge = abs(input.uv.x) * 0.9 + abs(input.uv.y) * 0.75 + 0.25 * input.uv.x * input.uv.y;
                float alpha = saturate((1.0 - edge) * 3.0) * input.color.a;
                clip(alpha - 0.01);
                float heat = input.color.r;
                float3 color = _Ash.rgb * (_JwSunColor * 0.6 + _JwZenith) + float3(1.0, 0.30, 0.05) * (heat * heat * _Fire);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
