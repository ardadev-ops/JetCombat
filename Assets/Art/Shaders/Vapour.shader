// Water vapour in the low pressure over the wings and in the cone near the speed of sound.
// Torn threads that run with the air, lit by the sun of the current weather.
Shader "JetWars/Vapour"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0
        _Opacity ("Opacity per layer", Range(0, 1)) = 0.34
        _Flow ("Speed of the threads (m/s)", Float) = 24
        _Cone ("Cone instead of wing", Range(0, 1)) = 0
        _Tail ("Length behind the wing", Float) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength, _Opacity, _Flow, _Cone, _Tail;
            CBUFFER_END
            float3 _JwSunDir, _JwSunColor, _JwZenith, _JwHorizon;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 layer : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 layer : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.layer = input.layer;
                return output;
            }

            // --- vapour (also used by the offline preview) ---
            float VapourHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float VapourNoise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(VapourHash(i), VapourHash(i + float3(1.0, 0.0, 0.0)), f.x), lerp(VapourHash(i + float3(0.0, 1.0, 0.0)), VapourHash(i + float3(1.0, 1.0, 0.0)), f.x), f.y),
                            lerp(lerp(VapourHash(i + float3(0.0, 0.0, 1.0)), VapourHash(i + float3(1.0, 0.0, 1.0)), f.x), lerp(VapourHash(i + float3(0.0, 1.0, 1.0)), VapourHash(i + float3(1.0, 1.0, 1.0)), f.x), f.y), f.z);
            }

            /// p in metres on the jet, uv and layer as written by VapourMeshFactory.
            float VapourAmount(float3 p, float2 uv, float2 layer, float time)
            {
                // Threads are long in flow direction and thin across it.
                float3 q = float3(p.x, p.y, p.z + time * _Flow);
                float coarse = VapourNoise(q * float3(0.9, 1.6, 0.42) + 5.0);
                float threads = VapourNoise(q * float3(4.2, 5.0, 0.75) + float3(0.0, 0.0, coarse * 2.0));
                float fine = VapourNoise(q * float3(10.0, 11.0, 1.9) + 19.0);
                float noise = coarse * 0.42 + threads * 0.38 + fine * 0.20;

                // Wing: appears just behind the leading edge, thickest over the middle, in rags behind the wing.
                float behind = saturate((uv.y - 0.9) / (_Tail + 0.1));
                float wing = smoothstep(0.02, 0.22, uv.y) * (1.0 - behind) * smoothstep(0.0, 0.06, uv.x) * (1.0 - smoothstep(0.88, 1.0, uv.x));
                // Cone: builds up slowly and ends at once.
                float rim = uv.y + (threads - 0.5) * 0.16;
                float cone = smoothstep(0.05, 0.8, uv.y) * (1.0 - smoothstep(0.86, 0.99, rim)) * (1.0 - smoothstep(0.96, 1.0, uv.y));
                float body = lerp(wing * (1.0 - layer.x * 0.45), cone * (1.0 - layer.x * 0.3), _Cone) * layer.y;

                // Less vapour does not get paler everywhere, it tears open.
                float cover = body * (0.35 + 0.65 * _Strength) * saturate(_Strength * 4.0);
                float threshold = lerp(0.80, 0.24, cover);
                return smoothstep(threshold, threshold + 0.20, noise) * saturate(cover * 3.0);
            }
            // --- end of vapour ---

            half4 Frag(Varyings input) : SV_Target
            {
                float amount = VapourAmount(input.positionOS, input.uv, input.layer, _Time.y);
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                float grazing = 1.0 - abs(dot(normalize(input.normalWS), view));
                // The cone is thin where one looks straight through it and dense at its rim.
                float alpha = amount * _Opacity * lerp(1.0, 0.25 + 0.75 * grazing * grazing, _Cone);

                float side = 0.55 + 0.45 * input.layer.x; // lower layers lie in the shade of the upper ones
                float3 light = _JwSunColor * (0.42 * side * saturate(_JwSunDir.y * 1.5 + 0.3)) + _JwZenith * 0.75 + _JwHorizon * 0.45;
                float near = saturate((input.positionCS.w - 1.5) / 6.0);
                return half4(light, saturate(alpha) * near);
            }
            ENDHLSL
        }
    }
}
