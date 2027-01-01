// Fire and smoke from flipbooks: red = brightness of the smoke, green = heat, alpha = cover.
// The sun lights one side, the sky the top, nearby blasts glow from within, and distance fades it
// into the same haze as the landscape. Needs the vertex streams set up by FxLayers.
Shader "JetWars/FxPuff"
{
    Properties
    {
        _MainTex ("Flipbook", 2D) = "white" {}
        _Tiles ("Frames (x, y)", Vector) = (8, 8, 0, 0)
        _Fire ("Brightness of the fire", Float) = 9
        _Erode ("Tearing apart with age", Range(0, 1)) = 0.5
        _Ember ("Glow inside young smoke", Float) = 0
        _Grain ("Bulges per metre", Float) = 0.0085
        _MaxCover ("Largest share of the picture height", Float) = 1.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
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

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tiles;
                float _Fire;
                float _Erode;
                float _MaxCover;
                float _Ember;
                float _Grain;
            CBUFFER_END
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _JwBlasts[6]; // position, strength
            float4 _JwWaves[4];  // centre of a pressure wave, distance it has travelled
            float4 _JwWavePush[4]; // reach, metres of displacement

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;    // this frame, next frame
                float4 data : TEXCOORD1;  // blend, age, centre xy
                float2 more : TEXCOORD2;  // centre z, size
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 shape : TEXCOORD1;  // side in view space, blend, age
                float2 fade : TEXCOORD2;   // size, fade near the lens
                float3 glow : TEXCOORD3;
                float3 clear : TEXCOORD4;
                float3 haze : TEXCOORD5;
                float3 world : TEXCOORD6;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float3 centre = TransformObjectToWorld(float3(input.data.zw, input.more.x));
                float size = max(input.more.y, 0.01);

                // Pressure waves shove smoke aside as they pass. The cloud of the blast itself stays.
                float3 shove = 0.0;
                for (int w = 0; w < 4; w++)
                {
                    float3 off = centre - _JwWaves[w].xyz;
                    float far = length(off), reach = max(_JwWavePush[w].x, 0.01);
                    float passed = saturate((_JwWaves[w].w - far) / 25.0);
                    shove += off / max(far, 0.01) * (_JwWavePush[w].y * passed * smoothstep(0.2, 0.45, far / reach) * (1.0 - smoothstep(0.6, 1.0, far / reach)));
                }
                world += shove;
                centre += shove;
                output.positionCS = TransformWorldToHClip(world);
                output.color = input.color;
                output.uv = input.uv;

                float2 side = mul((float3x3)UNITY_MATRIX_V, world - centre).xy / size * 2.0;
                output.shape = float4(side, input.data.xy);

                // Something this large in the picture is right in front of the lens: let it dissolve.
                float depth = max(output.positionCS.w, 0.1);
                float cover = size * abs(UNITY_MATRIX_P._m11) * 0.5 / depth;
                output.fade.x = size;
                output.fade.y = (1.0 - smoothstep(_MaxCover * 0.55, _MaxCover * 1.5, cover)) * saturate((depth - 2.0) / 5.0);

                output.world = world;
                output.glow = 0.0;
                for (int i = 0; i < 6; i++)
                {
                    float3 to = _JwBlasts[i].xyz - world;
                    output.glow += float3(1.0, 0.42, 0.12) * (_JwBlasts[i].w / (1.0 + dot(to, to) * 0.0011));
                }

                float3 ray = world - _WorldSpaceCameraPos;
                float distance = max(length(ray), 0.001);
                float3 dir = ray / distance;
                output.clear = JwTransmittance(_WorldSpaceCameraPos.y, dir, distance);
                output.haze = JwInscatter(dir) * (1.0 - output.clear);
                return output;
            }

            // Glowing soot: white-hot over yellow and orange to dark red.
            float3 Glow(float heat)
            {
                return float3(1.0, 0.36, 0.07) * heat * heat * 0.6 + float3(1.0, 0.66, 0.28) * pow(heat, 9.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = input.shape.w;
                float4 puff = lerp(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy),
                    SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.zw), input.shape.z);
                // Old smoke tears into shreds from its thin parts instead of fading evenly.
                float torn = age * age * _Erode * 0.8;
                // Noise that belongs to the place, not to the puff: bulges run on across neighbouring puffs,
                // so they read as one cloud, and its thin parts open into gaps and shreds.
                float3 cells = lerp(JW_NOISE3(input.world * _Grain).gba, JW_NOISE3(input.world * _Grain * 2.7 + 0.37).gba, 0.5);
                float3 heads = 1.0 - (1.0 - cells) * (1.0 - cells) * 1.25;
                float bulge = saturate(heads.x * 0.5 + heads.y * 0.3 + heads.z * 0.2);
                float large = saturate(input.fade.x / 14.0 - 0.3); // trails and puffs of dust have nothing to gain
                float eat = (1.0 - bulge) * (1.5 + 0.9 * age) * large;
                float cover = saturate((puff.a - torn - eat * (1.25 - puff.a)) / (1.0 - torn));
                float alpha = cover * input.color.a * input.fade.y;
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                alpha *= saturate((scene - input.positionCS.w) / (input.fade.x * 0.18 + 0.5));
                clip(alpha - 0.003);

                float2 side = input.shape.xy * lerp(0.75, 0.45, large) + (cells.xy - cells.zx) * (0.8 * large); // flatter than a ball, so puffs merge into one cloud
                float3 normal = mul((float3x3)UNITY_MATRIX_I_V, float3(side, sqrt(max(0.05, 1.0 - dot(side, side)))));
                float facing = saturate(dot(normal, _JwSunDir) * 0.62 + 0.38);
                // One look towards the sun: much smoke in the way means shadow.
                // The sprite is turned at random, so bring the sun's direction into its own frame first.
                float2 across = ddx(input.uv.xy * _Tiles.xy), moved = ddx(input.shape.xy);
                float2 turn = float2(dot(across, moved), across.x * moved.y - across.y * moved.x);
                turn /= max(length(turn), 0.0000001);
                float2 sun = mul((float3x3)UNITY_MATRIX_V, _JwSunDir).xy;
                sun = float2(turn.x * sun.x + turn.y * sun.y, turn.x * sun.y - turn.y * sun.x);
                float between = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy + sun * 0.16 / _Tiles.xy).a;
                float through = exp(-between * 1.5) * 0.8 + 0.2;
                float detail = (0.45 + puff.r * 1.1) * lerp(1.0, 0.30 + bulge * 1.05, large);
                float3 light = _JwSunColor * (facing * facing * through * 1.15)
                    + _JwZenith * (0.65 + 0.45 * normal.y) + _JwHorizon * 0.35
                    + input.glow * (0.35 + 0.65 * (1.0 - facing));

                float3 color = input.color.rgb * light * detail + Glow(puff.g * lerp(1.0, 0.42 + 0.72 * bulge, large)) * _Fire;
                // Fire still burning inside young smoke shines through the dark creases.
                float young = saturate(1.0 - age * 5.0);
                float crease = saturate(1.5 - puff.r * 2.4) * young;
                color += float3(1.0, 0.16, 0.012) * crease * crease * _Ember * input.color.a;
                color = color * input.clear + input.haze;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
