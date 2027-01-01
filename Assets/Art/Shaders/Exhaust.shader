// Exhaust plume of the jet: a faint shimmer in dry thrust, a hot core with shock diamonds
// in afterburner. Expects the plume mesh along local -Z from 0 to -1.
Shader "JetWars/Exhaust"
{
    Properties
    {
        [HDR] _TintColor ("Flame colour", Color) = (1, 0.5, 0.2, 1)
        _Burn ("Afterburner", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                float _Burn;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float along : TEXCOORD2;
                float metres : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.along = -input.positionOS.z;
                output.metres = output.along * length(TransformObjectToWorldDir(float3(0, 0, 1), false));
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Seen face-on the plume is deep and bright, at its outline it is thin.
                float depth = saturate(abs(dot(SafeNormalize(input.normalWS), view)));
                // With MSAA the values of edge pixels are extrapolated past the corners of the triangle, so at
                // the tip "along" goes beyond 1. pow() of a negative number is NaN, and bloom turns a
                // single NaN pixel into a huge white ball.
                float v = saturate(input.along);
                float left = 1.0 - v;
                float t = _Time.y;
                float flicker = 0.88 + 0.12 * sin(t * 61.0 + v * 9.0) * sin(t * 37.0 - v * 23.0);

                float sheath = pow(depth, 1.6) * pow(left, 1.7);
                // Shock diamonds: evenly spaced bright knots that fade along the plume.
                float knot = pow(saturate(0.5 + 0.5 * cos(input.metres * 7.4 - 0.9)), 5.0);
                float diamonds = pow(depth, 5.0) * knot * pow(left, 1.3) * _Burn;
                float core = pow(depth, 4.0) * exp(-v * 7.0);

                float3 outer = _TintColor.rgb * sheath * lerp(0.9, 2.6, _Burn);
                float3 blue = float3(0.25, 0.42, 1.0) * sheath * exp(-v * 3.0) * _Burn * 1.8;
                float3 hot = float3(1.0, 0.86, 0.66) * (core * lerp(0.6, 5.0, _Burn) + diamonds * 6.0);
                return half4((outer + blue + hot) * flicker, 0.0);
            }
            ENDHLSL
        }
    }
}
