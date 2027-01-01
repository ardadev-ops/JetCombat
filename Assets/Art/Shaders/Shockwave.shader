// Pressure wave: a thin shell of dense air that bends the picture behind it, with a rim of white
// mist. URP's opaque texture holds landscape and clouds but no smoke; smoke is drawn later and
// pushed aside by its own shader, so nothing disappears inside the ring.
Shader "JetWars/Shockwave"
{
    Properties { _Strength ("Strength", Range(0, 0.1)) = 0.05 _Mist ("White mist", Range(0, 2)) = 0.9 }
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

            float3 _JwSunColor;
            float3 _JwHorizon;

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Mist;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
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
                mist = saturate((mist * mist + 0.06 * smoothstep(0.3, 0.9, radius)) * input.color.a * _Mist);
                float3 white = _JwSunColor * 0.30 + _JwHorizon * 0.55;
                float3 color = lerp(SampleSceneColor(bent) * (1.0 + 0.4 * amount), white, mist);
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float soft = saturate((scene - input.positionCS.w) / 12.0);
                return half4(color, saturate(max(amount * 3.0, mist)) * soft);
            }
            ENDHLSL
        }
    }
}
