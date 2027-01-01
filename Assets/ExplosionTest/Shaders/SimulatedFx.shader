// Plays back baked smoke and fire simulations on a card that turns to the camera.
// Light map A = light from the right, from above, from behind, cover.
// Light map B = light from the left, from below, from the front, heat.
// Motion = how far every pixel travels until the next picture, so few pictures play back smoothly.
// Values come per card from SimulatedCard.
Shader "JetWars/SimulatedFx"
{
    Properties
    {
        [NoScaleOffset] _LightA ("Right, top, back, cover", 2D) = "black" {}
        [NoScaleOffset] _LightB ("Left, bottom, front, heat", 2D) = "black" {}
        [NoScaleOffset] _Motion ("Motion to the next picture", 2D) = "gray" {}
        _Grid ("Columns, rows, largest motion (share of a picture)", Vector) = (8, 8, 0.1, 0)
        _Albedo ("Colour of the smoke", Color) = (0.30, 0.285, 0.27, 1)
        _Fire ("Brightness of the fire", Float) = 9
        _Contrast ("Depth of the shadows in the smoke", Range(0.5, 2)) = 1.15
        _Soft ("Soft edge at the ground (share of the width)", Range(0, 0.3)) = 0.05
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
            #include "Assets/Art/Shaders/Atmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Grid;
                float4 _Albedo;
                float _Fire;
                float _Contrast;
                float _Soft;
                float4 _Place;  // foot of the card, width in metres
                float4 _Size;   // height in metres, mirrored (1 or -1), lean to the camera, part of the height below the foot
                float4 _Play;   // this picture, next picture, blend, motion of the next picture relative to this one
                float4 _Look;   // cover, tearing apart 0..1, strength of the fire, fade at the top 0..1
                float4 _Tint;   // multiplies the smoke colour
            CBUFFER_END
            TEXTURE2D(_LightA); SAMPLER(sampler_LightA);
            TEXTURE2D(_LightB); SAMPLER(sampler_LightB);
            TEXTURE2D(_Motion); SAMPLER(sampler_Motion);
            float4 _JwFireGlow[4]; // position, strength: fires that light up smoke near them

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 sun : TEXCOORD1;   // towards the sun, seen from the card
                float3 glowA : TEXCOORD2; // firelight from the right, above, behind
                float3 glowB : TEXCOORD3; // from the left, below, the front
                float3 clear : TEXCOORD4;
                float3 haze : TEXCOORD5;
                float close : TEXCOORD6;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float width = max(_Place.w, 0.01), height = max(_Size.x, 0.01);
                float3 middle = _Place.xyz + float3(0.0, height * 0.4, 0.0);
                float3 toEye = _WorldSpaceCameraPos - middle;
                // Smoke stands upright. From above it leans back a little, so it never turns into a thin line.
                float3 level = float3(toEye.x, 0.0, toEye.z);
                level = dot(level, level) > 0.0001 ? normalize(level) : float3(0.0, 0.0, -1.0);
                float3 front = normalize(lerp(level, toEye / max(length(toEye), 0.01), _Size.z));
                float3 side = normalize(cross(front, float3(0.0, 1.0, 0.0)));
                float3 up = cross(side, front);

                float2 at = float2(input.uv.x - 0.5, input.uv.y - _Size.w);
                float3 world = _Place.xyz + side * (at.x * width) + up * (at.y * height);
                output.positionCS = TransformWorldToHClip(world);
                output.uv = float2(_Size.y > 0.0 ? input.uv.x : 1.0 - input.uv.x, input.uv.y);
                output.sun = float3(dot(_JwSunDir, side) * _Size.y, dot(_JwSunDir, up), dot(_JwSunDir, front));

                output.glowA = 0.0;
                output.glowB = 0.0;
                for (int i = 0; i < 4; i++)
                {
                    float3 to = _JwFireGlow[i].xyz - world;
                    float gap = max(length(to), 0.01);
                    float3 dir = float3(dot(to, side) * _Size.y, dot(to, up), dot(to, front)) / gap;
                    float power = _JwFireGlow[i].w / (1.0 + gap * gap * 0.004);
                    output.glowA += float3(max(dir.x, 0.0), max(dir.y, 0.0), max(-dir.z, 0.0)) * power;
                    output.glowB += float3(max(-dir.x, 0.0), max(-dir.y, 0.0), max(dir.z, 0.0)) * power;
                }

                float3 ray = world - _WorldSpaceCameraPos;
                float distance = max(length(ray), 0.001);
                output.clear = JwTransmittance(_WorldSpaceCameraPos.y, ray / distance, distance);
                output.haze = JwInscatter(ray / distance) * (1.0 - output.clear);
                output.close = saturate((output.positionCS.w - 2.0) / 8.0);
                return output;
            }

            /// Place in the sheet. The first picture is at the top left. Half a pixel stays free at the edges.
            float2 Cell(float2 uv, float frame)
            {
                float row = floor(frame / _Grid.x + 0.001);
                float column = frame - row * _Grid.x;
                uv = clamp(uv, 0.004, 0.996);
                return float2((column + uv.x) / _Grid.x, 1.0 - (row + 1.0 - uv.y) / _Grid.y);
            }

            /// Colour of glowing soot: dark red, orange, yellow, nearly white.
            float3 Glow(float heat)
            {
                float h = max(heat, 0.0);
                float h2 = h * h, h4 = h2 * h2, h11 = h4 * h4 * h2 * h;
                return float3(1.0, 0.15, 0.004) * (h4 * h4 * 0.55) + float3(1.0, 0.42, 0.02) * (h11 * h2 * 1.5) + float3(0.9, 1.0, 0.5) * (h11 * h11 * h4 * 1.6);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float blend = _Play.z;
                // Every picture is pushed along its own motion, so both show the same moment before they mix.
                float2 from = (SAMPLE_TEXTURE2D(_Motion, sampler_Motion, Cell(uv, _Play.x)).rg * 2.0 - 1.0) * _Grid.z;
                float2 to = (SAMPLE_TEXTURE2D(_Motion, sampler_Motion, Cell(uv, _Play.y)).rg * 2.0 - 1.0) * (_Grid.z * _Play.w);
                float2 uvA = Cell(uv - from * blend, _Play.x), uvB = Cell(uv + to * (1.0 - blend), _Play.y);
                float4 a0 = SAMPLE_TEXTURE2D(_LightA, sampler_LightA, uvA), a1 = SAMPLE_TEXTURE2D(_LightA, sampler_LightA, uvB);
                float4 b0 = SAMPLE_TEXTURE2D(_LightB, sampler_LightB, uvA), b1 = SAMPLE_TEXTURE2D(_LightB, sampler_LightB, uvB);
                float cover = lerp(a0.a, a1.a, blend);
                // The thicker picture decides the colour, so nothing dark bleeds in from empty pixels.
                float mixing = saturate(blend * a1.a / max(lerp(a0.a, a1.a, blend), 0.001));
                float3 lightA = lerp(a0.rgb, a1.rgb, mixing);
                float4 lightB = lerp(b0, b1, mixing);

                // Old smoke goes from its thin parts inwards instead of fading evenly.
                float torn = _Look.y;
                cover = saturate((cover - torn) / max(1.0 - torn * 0.35, 0.05)) * (1.0 - torn * torn);
                cover *= 1.0 - _Look.w * smoothstep(0.5, 0.97, uv.y);
                cover *= 1.0 - smoothstep(0.93, 0.985, uv.y); // the picture above in the sheet must not shine in from afar
                float alpha = cover * _Look.x * input.close;
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                alpha *= saturate((scene - input.positionCS.w) / (_Place.w * _Soft + 0.2));
                clip(alpha - 0.002);

                float3 sun = input.sun * input.sun;
                float direct = (input.sun.x > 0.0 ? lightA.r : lightB.r) * sun.x
                    + (input.sun.y > 0.0 ? lightA.g : lightB.g) * sun.y
                    + (input.sun.z > 0.0 ? lightB.b : lightA.b) * sun.z;
                direct = pow(saturate(direct), _Contrast);
                float around = (lightA.r + lightA.b + lightB.r + lightB.b) * 0.25;
                float3 light = _JwSunColor * direct + _JwZenith * (lightA.g * 1.1) + _JwHorizon * (around * 0.5)
                    + (_JwSunColor * 0.05 + _JwHorizon * 0.06) * lightB.g
                    + float3(1.0, 0.36, 0.08) * (dot(lightA, input.glowA) + dot(lightB.rgb, input.glowB));
                // Soot that still glows is black by itself; only cold smoke shows the daylight.
                float cold = 1.0 - 0.75 * smoothstep(0.30, 0.65, lightB.a) * saturate(_Look.z);
                float3 color = _Albedo.rgb * _Tint.rgb * light * cold + Glow(lightB.a * 1.2) * (_Fire * _Look.z);
                color = color * input.clear + input.haze;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
