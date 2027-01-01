// Pass 0 renders the clouds at reduced resolution, pass 1 lays haze and clouds over the picture.
// Passes 2 to 4 find out which part of the air the sun reaches: map of cloud shadows, march, smoothing.
// Driven by AtmosphereFeature.
Shader "Hidden/JetWars/AtmospherePass"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        TEXTURE3D(_JwNoise);
        TEXTURE2D(_JwWeather);
        #define JW_NOISE3(p) SAMPLE_TEXTURE3D_LOD(_JwNoise, sampler_LinearRepeat, (p), 0)
        #define JW_WEATHER(p) SAMPLE_TEXTURE2D_LOD(_JwWeather, sampler_LinearRepeat, (p), 0)
        #include "Atmosphere.hlsl"

        float4 _JwCloudSize; // width, height, 1 / width, 1 / height

        struct Ray
        {
            float3 dir;
            float distance;
            bool sky;
        };

        Ray SceneRay(float2 uv)
        {
            float depth = SampleSceneDepth(uv);
            Ray ray;
            ray.sky = depth == UNITY_RAW_FAR_CLIP_VALUE;
            float3 offset = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
            ray.distance = max(length(offset), 0.001);
            ray.dir = offset / ray.distance;
            return ray;
        }

        float EyeDepth(float2 uv)
        {
            return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
        }
        ENDHLSL

        Pass
        {
            Name "Clouds"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                Ray ray = SceneRay(input.texcoord);
                // Uneven starting points turn visible slices into fine grain; pass 1 smooths it.
                float jitter = frac(52.9829189 * frac(dot(floor(input.positionCS.xy), float2(0.06711056, 0.00583715))));
                return JwClouds(_WorldSpaceCameraPos, ray.dir, ray.sky ? 1000000.0 : ray.distance, jitter);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Compose"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            TEXTURE2D_X(_JwShaftTex);
            float4 _JwShaftSize; // width, height, 1 / width, 1 / height

            /// Share of sunlit air along the ray, enlarged without crossing outlines.
            float SunlitAir(float2 uv)
            {
                float2 at = uv * _JwShaftSize.xy - 0.5;
                float2 cell = floor(at), part = at - cell;
                float here = EyeDepth(uv), sum = 0.0, total = 0.0;
                for (int i = 0; i < 4; i++)
                {
                    float2 corner = float2(i & 1, i >> 1);
                    float2 tap = clamp((cell + corner + 0.5) * _JwShaftSize.zw, _JwShaftSize.zw * 0.5, 1.0 - _JwShaftSize.zw * 0.5);
                    float2 found = SAMPLE_TEXTURE2D_X_LOD(_JwShaftTex, sampler_PointClamp, tap, 0).rg;
                    float2 near = lerp(1.0 - part, part, corner);
                    float weight = near.x * near.y * exp(-abs(log2(max(found.g, 0.01) / here)) * 6.0) + 0.00001;
                    sum += found.r * weight;
                    total += weight;
                }
                return sum / total;
            }

            float4 _JwBlasts[6]; // position, strength; set by BlastLights

            /// Air, dust and mist around an explosion glow with it: light of a point scattered along the ray.
            float3 BlastGlow(float3 dir, float distance)
            {
                float glow = 0.0;
                for (int i = 0; i < 6; i++)
                {
                    if (_JwBlasts[i].w <= 0.0) continue;
                    float3 to = _WorldSpaceCameraPos - _JwBlasts[i].xyz;
                    float along = dot(dir, to);
                    float beside = 1.0 / sqrt(max(dot(to, to) - along * along, 400.0));
                    glow += _JwBlasts[i].w * beside * (atan((distance + along) * beside) - atan(along * beside));
                }
                return float3(1.0, 0.42, 0.12) * min(glow * 0.55, 3.0);
            }

            /// Smooths the clouds, but never across the outline of the jet or a mountain.
            float4 SmoothClouds(float2 uv)
            {
                float2 cell = floor(uv * _JwCloudSize.xy);
                float here = EyeDepth(uv);
                float4 sum = 0.0;
                float total = 0.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 tap = (cell + float2(x, y) + 0.5) * _JwCloudSize.zw;
                        tap = clamp(tap, _JwCloudSize.zw * 0.5, 1.0 - _JwCloudSize.zw * 0.5);
                        float2 offset = (uv - tap) * _JwCloudSize.xy;
                        float weight = exp(-dot(offset, offset) * 0.9) * exp(-abs(log2(EyeDepth(tap) / here)) * 5.0) + 0.00001;
                        sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0) * weight;
                        total += weight;
                    }
                }
                return sum / total;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 clouds = SmoothClouds(input.texcoord);
                Ray ray = SceneRay(input.texcoord);
                float3 clear = ray.sky ? float3(1.0, 1.0, 1.0) : JwTransmittance(_WorldSpaceCameraPos.y, ray.dir, ray.distance);
                float3 haze = ray.sky ? float3(0.0, 0.0, 0.0) : JwInscatter(ray.dir) * (1.0 - clear);
                float3 beams = 0.0;
                // Fades out below the clouds: above them the march would suddenly reach through the whole sky.
                float2 shafts = _JwShafts.xy * saturate((_JwCloud.x - _WorldSpaceCameraPos.y) / 300.0);
                if (shafts.x > 0.0)
                {
                    float sunlit = SunlitAir(input.texcoord);
                    float reach = JwShaftLength(_WorldSpaceCameraPos, ray.dir, ray.sky ? 1000000.0 : ray.distance);
                    float scattered = 1.0 - JwTransmittance(_WorldSpaceCameraPos.y, ray.dir, reach).g;
                    // Air scatters mostly forwards: beams glow towards the sun, elsewhere only the shade shows.
                    float phase = min(JwPhase(dot(ray.dir, _JwSunDir), 0.6) * 4.0 * JW_PI, 6.0);
                    beams = _JwSunColor * phase * scattered * sunlit * shafts.x;
                    haze *= 1.0 - shafts.y * (1.0 - sunlit);
                }
                float3 blast = BlastGlow(ray.dir, ray.sky ? 20000.0 : ray.distance);
                return float4(haze * clouds.a + clouds.rgb + beams + blast, dot(clear, float3(0.3333, 0.3334, 0.3333)) * clouds.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Cloud Shadows"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float Frag(Varyings input) : SV_Target
            {
                return JwSheetLight(JwSheetCentre(_WorldSpaceCameraPos) + (input.positionCS.xy / JW_SHEET_PIXELS - 0.5) * JW_SHEET_SIZE);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Sunbeams"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float _JwShaftSteps;

            /// 1 = the sun reaches this point of the air.
            float Sunlit(float3 p, float2 centre)
            {
                // Clouds, read from the map. Above the sheet their shade runs out.
                float2 at = (JwSheetPoint(p) - centre) / JW_SHEET_SIZE;
                float2 edge = saturate((0.5 - abs(at)) * 12.0);
                float light = lerp(0.5, SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, at + 0.5, 0).r, edge.x * edge.y);
                float above = saturate((p.y - JwSheetHeight()) / (_JwCloud.y - JwSheetHeight()));
                light = lerp(light, 1.0, above);
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                // Mountains and towers, one plain tap: the march itself blurs enough.
                float4 coord = TransformWorldToShadowCoord(p);
                if (coord.z > 0.0 && coord.z < 1.0)
                {
                    float solid = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, coord.xyz);
                    light *= lerp(solid, 1.0, GetMainLightShadowFade(p));
                }
                #endif
                return light;
            }

            float2 Frag(Varyings input) : SV_Target
            {
                Ray ray = SceneRay(input.texcoord);
                float3 origin = _WorldSpaceCameraPos;
                float reach = JwShaftLength(origin, ray.dir, ray.sky ? 1000000.0 : ray.distance);
                float2 centre = JwSheetCentre(origin);
                // Ordered 4 x 4 offsets: the smoothing pass averages exactly one such block.
                uint2 cell = uint2(input.positionCS.xy) & 3;
                float jitter = (((cell.x ^ cell.y) & 1) * 8 + (cell.y & 1) * 4 + (((cell.x ^ cell.y) >> 1) & 1) * 2 + (cell.y >> 1) + 0.5) / 16.0;
                float lit = 0.0, total = 0.0, passed = 1.0;
                for (int i = 0; i < int(_JwShaftSteps); i++)
                {
                    // Short steps close by. Each counts as much as its stretch of air scatters.
                    float from = i / _JwShaftSteps, to = (i + 1.0) / _JwShaftSteps, mid = (i + jitter) / _JwShaftSteps;
                    float after = JwTransmittance(origin.y, ray.dir, reach * pow(to, 1.5)).g;
                    float weight = max(passed - after, 0.0) + 0.000001;
                    lit += Sunlit(origin + ray.dir * (reach * pow(mid, 1.5)), centre) * weight;
                    total += weight;
                    passed = after;
                }
                return float2(lit / total, EyeDepth(input.texcoord));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth Sunbeams"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _JwShaftSize;

            float2 Frag(Varyings input) : SV_Target
            {
                float here = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0).g;
                float sum = 0.0, total = 0.0;
                for (int y = -2; y <= 1; y++)
                {
                    for (int x = -2; x <= 1; x++)
                    {
                        float2 tap = clamp(input.texcoord + float2(x, y) * _JwShaftSize.zw, _JwShaftSize.zw * 0.5, 1.0 - _JwShaftSize.zw * 0.5);
                        float2 found = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0).rg;
                        float weight = exp(-abs(log2(max(found.g, 0.01) / max(here, 0.01))) * 4.0) + 0.00001;
                        sum += found.r * weight;
                        total += weight;
                    }
                }
                return float2(sum / total, here);
            }
            ENDHLSL
        }

        Pass
        {
            // Haze of the mirror image in the water, seen from below. The air in front of the surface is added with the water.
            Name "Mirror Haze"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                Ray ray = SceneRay(input.texcoord);
                if (ray.sky) return float4(0.0, 0.0, 0.0, 1.0);
                float below = max(-_WorldSpaceCameraPos.y, 0.0) / max(ray.dir.y, 0.0001);
                float3 clear = JwTransmittance(0.0, ray.dir, max(ray.distance - below, 0.0));
                // Summits hide in the clouds, which this picture leaves out.
                float veil = smoothstep(_JwCloud.x, _JwCloud.x + 500.0, _WorldSpaceCameraPos.y + ray.dir.y * ray.distance) * saturate(_JwCloud.z * 1.6);
                float3 haze = lerp(JwInscatter(ray.dir) * (1.0 - clear), _JwHorizon * 0.8 + _JwSunColor * 0.12, veil);
                return float4(haze, dot(clear, float3(0.3333, 0.3334, 0.3333)) * (1.0 - veil));
            }
            ENDHLSL
        }
    }
}
