// A fireball with a real surface, drawn inside a box (see Fireball.hlsl). Values come per ball from
// FireVolumes. The box is drawn from behind, so it still works while the camera is inside.
Shader "JetWars/Fireball"
{
    Properties
    {
        _Glow ("Brightness of the fire", Float) = 1.35
        _Soot ("Colour of the soot", Color) = (0.03, 0.026, 0.023, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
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
            #include "Fireball.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                float4 _Soot;
                float4 _Ball;   // centre, radius
                float4 _Seed;   // place in the noise, age 0..1
                float4 _State;  // seconds since it lit, heat
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = input.world - _WorldSpaceCameraPos;
                float3 dir = normalize(ray);
                float radius = max(_Ball.w, 0.01);
                float3 origin = (_WorldSpaceCameraPos - _Ball.xyz) / radius;
                // Flying into the fire: it opens up in front of the lens instead of filling the picture.
                float open = smoothstep(1.05, 1.9, length(origin));
                clip(open - 0.01);

                JwFire fire;
                fire.seed = _Seed.xyz;
                fire.age = _Seed.w;
                fire.seconds = _State.x;
                fire.heat = _State.y;
                float jitter = frac(52.9829189 * frac(dot(floor(input.positionCS.xy), float2(0.06711056, 0.00583715))));
                float pixel = length(origin) * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                JwFireHit hit = JwFireTrace(origin, dir, jitter, pixel * 1.5, fire);
                clip(hit.cover - 0.004);

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float metres = hit.at * radius;
                float eye = metres * dot(dir, -UNITY_MATRIX_V[2].xyz);
                float alpha = hit.cover * open * saturate((scene - eye) / (radius * 0.08 + 0.3));
                clip(alpha - 0.004);

                float3 p = origin + dir * hit.at;
                float3 up = normalize(p);
                float2 heat = JwFireHeat(p, hit.surface, 1.0 - abs(dot(up, dir)), fire);
                float3 light = _JwSunColor * JwFireSun(p, _JwSunDir, fire) + _JwZenith * (0.6 + 0.4 * up.y) + _JwHorizon * 0.2;
                float3 color = _Soot.rgb * light * JwFireSoot(hit.surface, heat.y) + JwFireColor(heat.x) * _Glow;
                float3 clear = JwTransmittance(_WorldSpaceCameraPos.y, dir, metres);
                color = color * clear + JwInscatter(dir) * (1.0 - clear);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
