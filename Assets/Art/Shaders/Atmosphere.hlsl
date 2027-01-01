#ifndef JETWARS_ATMOSPHERE_INCLUDED
#define JETWARS_ATMOSPHERE_INCLUDED

// Sky, haze and clouds from one set of rules, so they always match. Shared by the skybox, the
// atmosphere pass and the water. All values are set by the SkyWeather component.
// Kept free of Unity functions: textures come in through JW_NOISE3 and JW_WEATHER.

float3 _JwSunDir;       // towards the sun
float3 _JwSunColor;
float3 _JwZenith;
float3 _JwHorizon;
float3 _JwGlow;         // colour of the haze around the sun
float3 _JwCloudShade;   // light that reaches the underside of clouds
float4 _JwHaze;         // density per metre, height falloff in metres, strength of the sun glow, cirrus
float4 _JwCloud;        // bottom, top, coverage 0..1, density
float4 _JwWind;         // offset in metres (x, z), unused, unused
float _JwAir;           // strength of the blue scattering of clean air, 1 = Earth
float4 _JwShafts;       // strength of the sunbeams, how much shaded air darkens, how dense clouds count, unused
float4 _JwCloudQuality; // steps, step size factor, farthest distance (m), detail distance (m)

#define JW_PI 3.14159265

// ------------------------------------------------------------------ sky

float3 JwSky(float3 dir)
{
    float up = max(dir.y, 0.0);
    // Rounding can push this just below 0 opposite the sun, and pow() would return NaN.
    float toSun = saturate(dot(dir, _JwSunDir) * 0.5 + 0.5);
    // Bright band at the horizon, quickly deepening towards the zenith.
    float band = exp(-up * 5.5);
    float3 color = lerp(_JwZenith, _JwHorizon, band * 0.85 + 0.15 * exp(-up * 1.6));
    // The side of the sun is warmer and brighter, the opposite side stays cool.
    float glow = pow(toSun, 9.0) * 0.55 + pow(toSun, 60.0) * 0.8 + pow(toSun, 900.0) * 2.0;
    color += _JwGlow * glow * _JwHaze.z * (0.35 + 0.65 * band);
    return color;
}

/// Light scattered into the view along a ray that ends on something solid.
float3 JwInscatter(float3 dir)
{
    return JwSky(normalize(float3(dir.x, max(dir.y, 0.015), dir.z)));
}

/// Metres of sea-level air along a ray, for a layer that thins out with height (closed form).
float JwAirMass(float cameraHeight, float rise, float distance, float falloff)
{
    float slope = rise * distance / falloff;
    float along = abs(slope) > 0.001 ? (1.0 - exp(-clamp(slope, -30.0, 30.0))) / slope : 1.0;
    return exp(-max(cameraHeight, 0.0) / falloff) * along * distance;
}

/// Share of light per channel that survives the air over the distance. Two layers, as in nature:
/// low grey haze from dust and moisture, and clean air up to great heights that scatters blue.
float3 JwTransmittance(float cameraHeight, float3 dir, float distance)
{
    // Clear close by, dense far off: 3 km count as 1.5 km, 20 km as 17 km.
    float far = distance * distance / (distance + 3000.0);
    float haze = _JwHaze.x * JwAirMass(cameraHeight, dir.y, far, _JwHaze.y);
    float air = JwAirMass(cameraHeight, dir.y, far, 8000.0);
    float3 depth = haze * float3(0.92, 1.0, 1.10) + air * _JwAir * float3(5.8, 13.5, 33.1) / 1000000.0;
    return exp(-min(depth, 20.0));
}

// ------------------------------------------------------------------ clouds

float JwRemap(float v, float a, float b)
{
    return saturate((v - a) / max(b - a, 0.0001));
}

/// 0 = clear air, 1 = dense cloud.
float JwCloudDensity(float3 p, bool detailed)
{
    float h = (p.y - _JwCloud.x) / (_JwCloud.y - _JwCloud.x);
    if (h <= 0.0 || h >= 1.0) return 0.0;
    p.xz += _JwWind.xy;

    // Where clouds stand and how high they grow.
    float4 weather = JW_WEATHER(p.xz / 21000.0);
    float cover = saturate(weather.r + (_JwCloud.z - 0.5) * 1.6);
    if (cover <= 0.02) return 0.0;
    float top = lerp(0.28, 1.0, saturate(cover * 0.75 + weather.g * 0.45 - 0.1));
    // Flat base, rounded crown.
    float profile = JwRemap(h, 0.0, 0.07) * (1.0 - JwRemap(h, top * 0.35, top));
    if (profile <= 0.0) return 0.0;

    float4 shape = JW_NOISE3(p / float3(3700.0, 2900.0, 3700.0));
    float billow = shape.g * 0.625 + shape.b * 0.25 + shape.a * 0.125;
    float body = JwRemap(shape.r, billow * 0.55 - 0.25, 1.0);
    float density = JwRemap(body * profile, 1.0 - cover * 0.86, 1.0);
    if (density <= 0.0) return 0.0;

    if (detailed)
    {
        float4 fine = JW_NOISE3(p / 610.0 + shape.gbr * 0.10);
        float4 finest = JW_NOISE3(p / 173.0);
        float erosion = fine.g * 0.42 + fine.b * 0.26 + finest.g * 0.20 + finest.b * 0.12;
        // Wispy below, cauliflower on top.
        erosion = lerp(1.0 - erosion, erosion, saturate(h * 5.0));
        density = JwRemap(density, erosion * 0.62 * (1.0 - density * 0.55), 1.0);
    }
    return saturate(density * 2.6);
}

float JwPhase(float cosine, float g)
{
    float g2 = g * g;
    return (1.0 - g2) / (4.0 * JW_PI * pow(abs(1.0 + g2 - 2.0 * g * cosine), 1.5));
}

/// Sunlight left after passing the cloud between p and the sun.
float JwSunThrough(float3 p)
{
    float depth = 0.0, stride = 40.0, at = 20.0;
    for (int i = 0; i < 5; i++)
    {
        depth += JwCloudDensity(p + _JwSunDir * at, false) * stride;
        at += stride;
        stride *= 1.75;
    }
    depth *= _JwCloud.w;
    // Second term: light bouncing around inside keeps thick clouds from turning black.
    return max(exp(-depth), 0.24 * exp(-depth * 0.16));
}

/// rgb = light from the clouds, a = share of the background that shines through.
float4 JwClouds(float3 origin, float3 dir, float sceneDistance, float jitter)
{
    float farthest = _JwCloudQuality.z;
    float bottom = _JwCloud.x, top = _JwCloud.y;
    float enter = 0.0, leave = farthest;
    if (abs(dir.y) > 0.0001)
    {
        float a = (bottom - origin.y) / dir.y, b = (top - origin.y) / dir.y;
        enter = max(min(a, b), 0.0);
        leave = min(max(a, b), farthest);
    }
    else if (origin.y < bottom || origin.y > top) return float4(0.0, 0.0, 0.0, 1.0);
    leave = min(leave, sceneDistance);
    if (leave <= enter) return float4(0.0, 0.0, 0.0, 1.0);

    float cosine = dot(dir, _JwSunDir);
    // Silver lining towards the sun, soft glow everywhere else.
    float phase = lerp(JwPhase(cosine, 0.72), JwPhase(cosine, -0.18), 0.55) * 4.0 * JW_PI;
    phase = min(phase, 5.0);

    float3 light = float3(0.0, 0.0, 0.0);
    float through = 1.0, weighted = 0.0, weight = 0.0;
    float grow = 0.022 * _JwCloudQuality.y, first = 45.0 * _JwCloudQuality.y;
    float t = enter + max(first, enter * grow) * jitter;
    int steps = int(_JwCloudQuality.x);
    bool inside = false;
    for (int i = 0; i < steps; i++)
    {
        if (t >= leave || through < 0.02) break;
        float stride = max(first, t * grow);
        float3 p = origin + dir * t;
        float density = JwCloudDensity(p, t < _JwCloudQuality.w);
        if (density > 0.0)
        {
            if (!inside)
            {
                // Came in with a long stride: step back once to catch the edge.
                inside = true;
                t -= stride * 0.8;
                continue;
            }
            float extinction = density * _JwCloud.w;
            float passed = exp(-extinction * stride);
            float h = saturate((p.y - bottom) / (top - bottom));
            float3 sun = _JwSunColor * JwSunThrough(p) * phase * 1.45;
            // Edges facing the viewer scatter less light, which draws out the billows.
            sun *= 1.0 - 0.55 * exp(-density * 6.0);
            float3 ambient = lerp(_JwCloudShade, _JwZenith * 0.5 + _JwHorizon * 0.32, h) * (0.55 + 0.45 * exp(-density * 1.2));
            float gain = through * (1.0 - passed);
            light += (sun + ambient) * gain;
            weighted += t * gain;
            weight += gain;
            through *= passed;
            t += stride;
        }
        else
        {
            inside = false;
            t += stride * 1.8;
        }
    }
    if (weight <= 0.0001) return float4(0.0, 0.0, 0.0, 1.0);

    // Distant clouds sink into the haze like everything else.
    float distance = weighted / weight;
    float3 clear = JwTransmittance(origin.y, dir, distance);
    clear *= 1.0 - JwRemap(distance, farthest * 0.62, farthest);
    light = light * clear + JwInscatter(dir) * (1.0 - clear) * (1.0 - through);
    return float4(light, through);
}

// ------------------------------------------------------------------ sunbeams

#define JW_SHEET_SIZE 48000.0   // metres covered by the map of cloud shadows
#define JW_SHEET_PIXELS 512.0
#define JW_SHAFT_REACH 16000.0  // farther away single beams can no longer be told apart

/// Height at which the clouds are treated as one thin sheet with holes. Beams then always point at the sun.
float JwSheetHeight()
{
    return lerp(_JwCloud.x, _JwCloud.y, 0.15);
}

/// Where the sunlight that reaches p came through the cloud sheet.
float2 JwSheetPoint(float3 p)
{
    return p.xz + _JwSunDir.xz / max(_JwSunDir.y, 0.05) * max(JwSheetHeight() - p.y, 0.0);
}

/// Middle of the map. Moves in whole pixels, otherwise the beams would crawl in flight.
float2 JwSheetCentre(float3 camera)
{
    float pixel = JW_SHEET_SIZE / JW_SHEET_PIXELS;
    return floor(JwSheetPoint(camera) / pixel) * pixel;
}

/// Sunlight that gets through the clouds above one point of the sheet (0..1).
float JwSheetLight(float2 at)
{
    float height = _JwCloud.y - _JwCloud.x, depth = 0.0;
    for (int i = 0; i < 6; i++)
        depth += JwCloudDensity(float3(at.x, _JwCloud.x + height * (i + 0.5) / 6.0, at.y), false);
    return exp(-depth * height / 6.0 * _JwCloud.w * _JwShafts.z);
}

/// Metres of a view ray in which beams are searched: up to the ground or the underside of the clouds.
float JwShaftLength(float3 origin, float3 dir, float distance)
{
    float far = min(distance, JW_SHAFT_REACH);
    if (origin.y < _JwCloud.x && dir.y > 0.0001) far = min(far, (_JwCloud.x - origin.y) / dir.y);
    return far;
}

/// Thin ice clouds far above everything (0..1).
float JwCirrus(float3 dir)
{
    if (dir.y < 0.02) return 0.0;
    float2 p = dir.xz / (dir.y + 0.12) * 0.42 + _JwWind.xy * 0.000004;
    float2 bend = JW_WEATHER(p * 0.35).gr - 0.5;
    float2 q = float2(p.x * 0.30 + p.y * 0.12, p.y * 1.5 - p.x * 0.5) + bend * 0.10;
    float strands = JW_WEATHER(q * float2(0.35, 0.8)).b * 0.55 + JW_WEATHER(q * float2(0.6, 2.3) + 0.37).b * 0.45;
    float patches = JwRemap(JW_WEATHER(p * 0.22 + 0.61).r, 0.35, 0.75);
    return JwRemap(strands, 0.30, 1.05) * 0.5 * patches * JwRemap(dir.y, 0.02, 0.22) * _JwHaze.w;
}

#endif
