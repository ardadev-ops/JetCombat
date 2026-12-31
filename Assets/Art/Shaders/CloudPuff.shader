// Camera-facing cloud puffs from one static mesh (see WorldMeshFactory.CreateCloudMesh).
// POSITION = puff centre, uv0 = corner (0..1), uv1 = (size in metres, rotation in radians).
Shader "JetWars/CloudPuff"
{
    Properties
    {
        _MainTex ("Puff", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _FadeNear ("Invisible closer than (m)", Float) = 30
        _FadeFar ("Fully visible beyond (m)", Float) = 350
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "CloudPuff"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _FadeNear;
                float _FadeFar;
            CBUFFER_END

            struct Attributes
            {
                float3 center : POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0;
                float2 sizeRotation : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 offset : TEXCOORD1;  // position inside the puff, -1..1
                float3 facing : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 center = TransformObjectToWorld(input.center);
                float3 toCamera = GetCameraPositionWS() - center;
                float distanceToCamera = max(length(toCamera), 0.01);
                float3 facing = toCamera / distanceToCamera;

                // Built from world up, not camera up, so puffs do not spin when the camera rolls.
                float3 reference = abs(facing.y) > 0.98 ? float3(0, 0, 1) : float3(0, 1, 0);
                float3 right = normalize(cross(reference, facing));
                float3 up = cross(facing, right);

                float s, c;
                sincos(input.sizeRotation.y, s, c);
                float2 offset = (input.corner - 0.5) * input.sizeRotation.x;
                offset = float2(offset.x * c - offset.y * s, offset.x * s + offset.y * c);

                output.positionCS = TransformWorldToHClip(center + right * offset.x + up * offset.y);
                output.uv = input.corner;
                output.offset = (right * offset.x + up * offset.y) * 2.0 / max(input.sizeRotation.x, 0.01);
                output.facing = facing;
                output.color = input.color * _Color;
                // Dissolve puffs right in front of the camera instead of popping through them.
                output.color.a *= saturate((distanceToCamera - _FadeNear) / max(_FadeFar - _FadeNear, 1.0));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                // Light each puff like a soft ball, so clouds get a sunny and a shaded side.
                float bulge = sqrt(saturate(1.0 - dot(input.offset, input.offset)));
                float3 normal = normalize(input.offset + input.facing * (bulge + 0.35));
                half3 sun = _MainLightPosition.xyz;
                half lit = saturate(dot(normal, sun) * 0.55 + 0.5);
                half3 shade = lerp(half3(0.60, 0.67, 0.78), half3(1.18, 1.11, 1.0), lit);
                // Thin edges glow when the sun stands behind them.
                half behind = pow(saturate(dot(-normalize(input.facing), sun)), 10.0);
                color.rgb = color.rgb * shade + half3(1.0, 0.86, 0.66) * behind * (1.0 - color.a) * 0.8;
                color.rgb = BlendDistanceFog(color.rgb, input.positionCS);
                return color;
            }
            ENDHLSL
        }
    }
}
