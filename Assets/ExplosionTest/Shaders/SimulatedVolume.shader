// Fire and smoke with real depth: looks through a simulation that is stored as a volume, several times a second.
// Fine volume: R = root of the smoke density, G = heat. Light A/B: how much light arrives from the right, above, behind /
// from the left, below, the front. Velocity: moves both pictures to the same moment before they mix.
// The box is drawn from behind, so it still works while the camera is inside. Values come from SimulatedVolumes.
Shader "JetWars/SimulatedVolume"
{
    Properties
    {
        _Albedo ("Colour of the smoke", Color) = (0.075, 0.069, 0.064, 1)
        _Fire ("Brightness of the fire", Float) = 9
        _Cells ("Size of the small puffs (metres), bite into the smoke, into the heat", Vector) = (36, 0.55, 0.22, 0)
        _Step ("Finest step (metres)", Float) = 0.5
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
            #pragma target 4.5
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
                float4 _Albedo;
                float4 _Cells;
                float _Fire;
                float _Step;
                float4 _Place;   // foot, scale
                float4 _Turn;    // cosine and sine of the turn around the vertical axis, seconds (for the small puffs), growth per second
                float4 _BoxSize; // half width and height of this picture, of the next one (metres)
                float4 _Play;    // this picture, next picture, blend, seconds between them
                float4 _Look;    // cover, tearing apart 0..1, strength of the fire, fade at the top 0..1
                float4 _Tint;    // multiplies the smoke colour
                float4 _Sheet;   // columns, rows, density per metre at full value, fastest velocity
                float4 _FineSize;   // voxels of one picture
                float4 _CoarseSize; // the same; w = where the blast sits in the box: 0 at the bottom, 0.5 in the middle
            CBUFFER_END
            TEXTURE3D(_Fine);
            TEXTURE3D(_VolumeA);
            TEXTURE3D(_VolumeB);
            TEXTURE3D(_Velocity);
            TEXTURE3D(_Detail);
            #define JW_VOLUME(t, p) SAMPLE_TEXTURE3D_LOD(t, sampler_LinearClamp, (p), 0)
            float _JwVolumeCoarse; // 0 = full quality, 1 = steps twice as long. Set by GameExplosions when the frame rate drops
            float4 _JwFireGlow[4]; // position, strength: fires that light up smoke near them

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            /// Into the space of the simulation (without moving), and back.
            float3 ToLocal(float3 v) { return float3(_Turn.x * v.x - _Turn.y * v.z, v.y, _Turn.y * v.x + _Turn.x * v.z); }
            float3 ToWorld(float3 v) { return float3(_Turn.x * v.x + _Turn.y * v.z, v.y, _Turn.x * v.z - _Turn.y * v.x); }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 size = max(_BoxSize.xy, _BoxSize.zw);
                float3 local = float3(input.positionOS.x * 2.0 * size.x, (input.positionOS.y + 0.5 - _CoarseSize.w) * size.y, input.positionOS.z * 2.0 * size.x);
                output.world = _Place.xyz + ToWorld(local) * _Place.w;
                output.positionCS = TransformWorldToHClip(output.world);
                return output;
            }

            /// Place in a volume that holds all pictures side by side. Half a voxel stays free at the edges.
            float3 Cell(float3 p, float2 box, float frame, float3 voxels)
            {
                float3 uvw = float3(p.x / (2.0 * box.x) + 0.5, p.y / box.y + _CoarseSize.w, p.z / (2.0 * box.x) + 0.5);
                float3 free = 0.5 / voxels;
                uvw = clamp(uvw, free, 1.0 - free);
                float row = floor(frame / _Sheet.x + 0.001);
                return float3((frame - row * _Sheet.x + uvw.x) / _Sheet.x, (row + uvw.y) / _Sheet.y, uvw.z);
            }

            /// Colour of glowing soot: dark red, orange, yellow, nearly white.
            float3 Glow(float heat)
            {
                float h = max(heat, 0.0);
                float h2 = h * h, h4 = h2 * h2, h11 = h4 * h4 * h2 * h;
                return float3(1.0, 0.15, 0.004) * (h4 * h4 * 0.55) + float3(1.0, 0.42, 0.02) * (h11 * h2 * 1.35) + float3(1.0, 0.85, 0.38) * (h11 * h11 * h4 * 0.45);
            }

            /// Smoke and heat at one place, both pictures moved to the same moment. Returns density per metre, heat.
            float2 Smoke(float3 p, float3 velocity)
            {
                float3 was = p - velocity * (_Play.w * _Play.z), will = p + velocity * (_Play.w * (1.0 - _Play.z));
                float2 a = JW_VOLUME(_Fine, Cell(was, _BoxSize.xy, _Play.x, _FineSize.xyz)).rg;
                float2 b = JW_VOLUME(_Fine, Cell(will, _BoxSize.zw, _Play.y, _FineSize.xyz)).rg;
                float2 weight = float2(a.r * a.r * (1.0 - _Play.z), b.r * b.r * _Play.z);
                float sum = weight.x + weight.y;
                return float2(sqrt(sum), (a.g * weight.x + b.g * weight.y) / max(sum, 0.00001));
            }

            /// Small puffs that travel with the smoke. Two layers take turns, so they never get stretched far.
            float Puffs(float3 p, float3 velocity)
            {
                float2 phase = frac(float2(_Turn.z, _Turn.z + 0.5));
                float2 turn = floor(float2(_Turn.z, _Turn.z + 0.5));
                float3 drift = velocity - p * _Turn.w;
                float scale = 1.0 / _Cells.x;
                float one = SAMPLE_TEXTURE3D_LOD(_Detail, sampler_LinearRepeat, (p - drift * ((phase.x - 0.5) * 0.35)) * scale + turn.x * float3(0.37, 0.71, 0.13), 0).r;
                float two = SAMPLE_TEXTURE3D_LOD(_Detail, sampler_LinearRepeat, (p - drift * ((phase.y - 0.5) * 0.35)) * scale + turn.y * float3(0.37, 0.71, 0.13) + 0.5, 0).r;
                float2 share = 1.0 - abs(phase * 2.0 - 1.0);
                // Mixing two layers flattens them, the root brings the contrast back.
                return 0.5 + ((one - 0.5) * share.x + (two - 0.5) * share.y) / sqrt(dot(share, share));
            }

            float NotZero(float x) { return abs(x) > 0.00001 ? x : 0.00001; }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.world - _WorldSpaceCameraPos);
                float3 origin = ToLocal(_WorldSpaceCameraPos - _Place.xyz) / _Place.w, dir = ToLocal(ray);
                float2 size = max(_BoxSize.xy, _BoxSize.zw);
                float3 safe = float3(NotZero(dir.x), NotZero(dir.y), NotZero(dir.z));
                float3 low = (float3(-size.x, -_CoarseSize.w * size.y, -size.x) - origin) / safe, high = (float3(size.x, (1.0 - _CoarseSize.w) * size.y, size.x) - origin) / safe;
                float3 enter = min(low, high), leave = max(low, high);
                float at = max(max(enter.x, enter.y), max(enter.z, 0.5 / _Place.w)), end = min(leave.x, min(leave.y, leave.z));
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                end = min(end, scene / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.01) / _Place.w);
                clip(end - at);

                float jitter = frac(52.9829189 * frac(dot(floor(input.positionCS.xy), float2(0.06711056, 0.00583715))));
                float3 sun = ToLocal(_JwSunDir);
                float3 sunPart = sun * sun;
                float fine = max(_Step, at * 0.0011) * (1.0 + _JwVolumeCoarse), coarse = fine * 5.0, pace = coarse;
                at += coarse * jitter;
                float last = at;
                bool inside = false;
                float clear = 1.0, seen = 0.0;
                float3 color = 0.0;
                [loop] for (int i = 0; i < 128; i++)
                {
                    if (at >= end || clear < 0.015) break;
                    float3 p = origin + dir * at;
                    float3 velocity = (JW_VOLUME(_Velocity, Cell(p, _BoxSize.xy, _Play.x, _CoarseSize.xyz)).rgb * 2.0 - 1.0) * _Sheet.w;
                    float2 smoke = Smoke(p, velocity);
                    if (smoke.r < 0.02)
                    {
                        last = at;
                        inside = false;
                        pace = min(pace * 1.5, coarse);
                        at += pace;
                        continue;
                    }
                    if (!inside && pace > fine * 1.6)
                    {
                        // Smoke ahead: find its surface between the last empty place and here, then on in small steps.
                        // Every pixel starts exactly on the surface, so neither dots nor rings show.
                        float empty = max(last, at - coarse);
                        for (int k = 0; k < 4; k++)
                        {
                            float middle = (empty + at) * 0.5;
                            if (Smoke(origin + dir * middle, velocity).r < 0.02) empty = middle;
                            else at = middle;
                        }
                        pace = fine;
                        inside = true;
                        last = at;
                        continue;
                    }
                    float puff = Puffs(p, velocity);
                    // The creases between the puffs cut into the rim, and more and more while the cloud tears apart.
                    float bite = (1.0 - puff) * _Cells.y * saturate(1.15 - smoke.r) + _Look.y * (1.1 - 0.5 * puff);
                    float root = saturate((smoke.r - bite) / max(1.0 - bite, 0.05));
                    float density = root * root * _Sheet.z * _Look.x * _Place.w;
                    // Nothing may end at a flat wall of the box.
                    float2 wall = 1.0 - abs(p.xz) / size.x;
                    float height = p.y / size.y + _CoarseSize.w;
                    density *= smoothstep(0.0, lerp(0.07, 0.35, _Look.w), min(wall.x, wall.y)) * (1.0 - smoothstep(lerp(0.94, 0.55, _Look.w), 0.99, height));
                    if (_CoarseSize.w > 0.0) density *= smoothstep(0.01, 0.06, height);
                    if (density > 0.0005)
                    {
                        float covers = 1.0 - exp(-density * pace);
                        float3 cellA = Cell(p, _BoxSize.xy, _Play.x, _CoarseSize.xyz), cellB = Cell(p, _BoxSize.zw, _Play.y, _CoarseSize.xyz);
                        float3 lightA = lerp(JW_VOLUME(_VolumeA, cellA).rgb, JW_VOLUME(_VolumeA, cellB).rgb, _Play.z);
                        float3 lightB = lerp(JW_VOLUME(_VolumeB, cellA).rgb, JW_VOLUME(_VolumeB, cellB).rgb, _Play.z);
                        // The side of a puff that faces the sun is brighter.
                        float ahead = Smoke(p + sun * 1.5, velocity).r;
                        float relief = saturate(0.75 + (smoke.r - ahead) * 1.6) * lerp(0.55, 1.12, puff);
                        float direct = dot(sunPart, float3(sun.x > 0.0 ? lightA.x : lightB.x, sun.y > 0.0 ? lightA.y : lightB.y, sun.z > 0.0 ? lightA.z : lightB.z)) * relief;
                        float around = (lightA.x + lightA.z + lightB.x + lightB.z) * 0.25, hollow = lerp(0.6, 1.1, puff);
                        float3 light = _JwSunColor * direct + (_JwZenith * (lightA.y * 1.1) + _JwHorizon * (around * 0.5)) * hollow
                            + (_JwSunColor * 0.05 + _JwHorizon * 0.06) * lightB.y;
                        float3 to = ToLocal(_JwFireGlow[0].xyz - _Place.xyz) / _Place.w - p;
                        float away = max(length(to), 0.01);
                        to /= away;
                        light += float3(1.0, 0.36, 0.08) * (_JwFireGlow[0].w / (1.0 + away * away * 0.004))
                            * (dot(max(to, 0.0), lightA) + dot(max(-to, 0.0), lightB));
                        // The skin of every puff has cooled to soot, the heat shows in the creases.
                        float heat = smoke.g * (1.0 + _Cells.z * (0.55 - puff) * 2.0);
                        float cold = 1.0 - 0.8 * smoothstep(0.30, 0.65, heat) * saturate(_Look.z);
                        float3 glow = _Albedo.rgb * _Tint.rgb * light * cold + Glow(heat * 1.2) * (_Fire * _Look.z);
                        color += glow * (covers * clear);
                        seen += at * covers * clear;
                        clear *= 1.0 - covers;
                    }
                    last = at;
                    inside = true;
                    pace = fine * (1.0 + 0.03 * i); // deeper in, nobody sees the single puff any more
                    at += pace;
                }
                float cover = 1.0 - clear;
                clip(cover - 0.003);
                float metres = seen / max(cover, 0.001) * _Place.w;
                float3 air = JwTransmittance(_WorldSpaceCameraPos.y, ray, metres);
                color = color * air + JwInscatter(ray) * (1.0 - air) * cover;
                // Opens up in front of the lens.
                float open = smoothstep(1.0, 9.0, metres);
                return half4(color * open, cover * open);
            }
            ENDHLSL
        }
    }
}
