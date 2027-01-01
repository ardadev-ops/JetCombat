// Skybox: gradient, glow, sun disc and high ice clouds. The colours come from SkyWeather.
Shader "JetWars/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_JwNoise);
            TEXTURE2D(_JwWeather);
            #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
            #define JW_WEATHER(p) SAMPLE_TEXTURE2D_LOD(_JwWeather, sampler_LinearRepeat, (p), 0)
            #include "Atmosphere.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float3 color = JwSky(dir);
                color = lerp(color, _JwSunColor * 0.4 + _JwHorizon * 0.5, JwCirrus(dir));
                color += _JwSunColor * smoothstep(0.99985, 0.99995, dot(dir, _JwSunDir)) * 40.0 * _JwHaze.z;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
