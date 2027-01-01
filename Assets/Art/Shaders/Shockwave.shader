// Pressure wave: a thin shell of dense air that bends the picture behind it. Moist air shows a few
// shreds of white mist at its rim for an instant, never an even ring. URP's opaque texture holds landscape and clouds but no smoke; smoke is drawn later and
// pushed aside by its own shader, so nothing disappears inside the ring.
Shader "JetWars/Shockwave"
{
    Properties { _Strength ("Strength", Range(0, 0.1)) = 0.05 _Mist ("White mist", Range(0, 2)) = 0.35 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-40" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_JwNoise);
            float3 _JwSunColor;
            float3 _JwHorizon;

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Mist;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.color = input.color;
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv);
                // Sharp outer edge, softer behind it.
                float shell = smoothstep(0.62, 0.93, radius) * (1.0 - smoothstep(0.94, 1.0, radius));
                float amount = shell * input.color.a;
                clip(input.color.a * (1.0 - radius) - 0.0005);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                // Screen direction away from the centre, whatever way the sprite is turned.
                float2 away = float2(ddx(radius), ddy(radius));
                away /= max(length(away), 0.00001);
                float2 bent = uv - away * _Strength * amount * float2(_ScreenParams.y / _ScreenParams.x, 1.0);
                if (LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams) < input.positionCS.w) bent = uv;
                // Seen edge-on the thin skin of mist is thickest at the rim.
                float mist = smoothstep(0.80, 0.965, radius) * (1.0 - smoothstep(0.965, 1.0, radius));
                // Noise of the place decides where the air is moist enough. Gone long before the wave is.
                float moist = SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, input.world / 310.0, 0).r * 0.6
                    + SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, input.world / 90.0, 0).g * 0.4;
                float left = input.color.a * input.color.a * input.color.a;
                mist = saturate(mist * mist * smoothstep(0.42, 0.75, moist) * left * _Mist);
                float3 white = _JwSunColor * 0.30 + _JwHorizon * 0.55;
                float3 color = lerp(SampleSceneColor(bent) * (1.0 + 0.1 * amount), white, mist);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float soft = saturate((scene - input.positionCS.w) / 12.0);
                return half4(color, saturate(max(amount * 3.0, mist)) * soft);
            }
            ENDHLSL
        }
    }
}
