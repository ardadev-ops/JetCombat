// Pressure wave: a thin shell of dense air that bends the picture behind it. Needs URP's opaque texture.
Shader "JetWars/Shockwave"
{
    Properties { _Strength ("Strength", Range(0, 0.1)) = 0.035 }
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

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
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
                clip(amount - 0.004);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                // Screen direction away from the centre, whatever way the sprite is turned.
                float2 away = float2(ddx(radius), ddy(radius));
                away /= max(length(away), 0.00001);
                float2 bent = uv - away * _Strength * amount * float2(_ScreenParams.y / _ScreenParams.x, 1.0);
                if (LinearEyeDepth(SampleSceneDepth(bent), _ZBufferParams) < input.positionCS.w) bent = uv;
                return half4(SampleSceneColor(bent) * (1.0 + 0.5 * amount), saturate(amount * 3.0));
            }
            ENDHLSL
        }
    }
}
