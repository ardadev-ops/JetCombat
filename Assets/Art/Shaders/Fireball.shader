// The fireballs of one explosion, drawn inside one box (see Fireball.hlsl). Values come per blaze from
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
                float4 _Blaze;  // middle of the box, radius of the largest ball (m)
                float4 _Seed;   // place in the noise, seconds since it lit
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
                float3 dir = normalize(input.world - _WorldSpaceCameraPos);
                float scale = max(_Blaze.w, 0.01);
                float3 origin = (_WorldSpaceCameraPos - _Blaze.xyz) / scale;
                // Flying into the fire: it opens up in front of the lens instead of filling the picture.
                float open = smoothstep(0.05, 0.9, JwFireUnion(origin).gap);
                clip(open - 0.01);

                // Where the ray runs through the box. A direction of exactly 0 must not divide.
                float3 half3 = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22)) * (0.5 / scale);
                float3 safe = (dir < 0.0 ? -1.0 : 1.0) * max(abs(dir), 0.00001);
                float3 first = (-half3 - origin) / safe, second = (half3 - origin) / safe;
                float3 nearer = min(first, second), further = max(first, second);
                float from = max(max(max(nearer.x, nearer.y), nearer.z), 0.0), to = min(min(further.x, further.y), further.z);

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) / max(dot(dir, -UNITY_MATRIX_V[2].xyz), 0.01) / scale;
                to = min(to, scene);
                clip(to - from);

                JwFireLight light;
                light.sunDir = _JwSunDir;
                light.sun = _JwSunColor;
                light.sky = _JwZenith;
                light.ground = _JwHorizon * 0.2;
                light.soot = _Soot.rgb;
                light.glow = _Glow;
                float jitter = frac(52.9829189 * frac(dot(floor(input.positionCS.xy), float2(0.06711056, 0.00583715))));
                float at;
                float4 fire = JwFireTrace(origin, dir, from, to, jitter, _Seed, light, at);
                clip(fire.a - 0.004);

                float3 clear = JwTransmittance(_WorldSpaceCameraPos.y, dir, at * scale);
                float3 color = fire.rgb * clear + JwInscatter(dir) * (1.0 - clear) * fire.a;
                return half4(color * open, fire.a * open);
            }
            ENDHLSL
        }
    }
}
