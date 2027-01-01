#ifndef JETWARS_DETILE_INCLUDED
#define JETWARS_DETILE_INCLUDED

// HLSL port of the texture detiling of Terrain3D (MIT, Copyright 2023-2026 Cory Petkovsek, Roope Palmroos and
// Contributors, https://github.com/TokisanGames/Terrain3D, src/shaders/main.glsl: accumulate_material, rotate_vec2,
// random). Each patch of ground turns and shifts its piece of the texture; where patches meet, the brighter
// stones of both win (height blend). Terrain3D takes the height from the alpha channel, here brightness stands in.

float2 DetileRotate(float2 v, float2 cs)
{
    return float2(cs.x * v.x + cs.y * v.y, cs.x * v.y - cs.y * v.x);
}

float DetileRandom(float2 cell)
{
    // Wrapped to small whole numbers: the sine of large ones differs between graphics cards.
    return frac(sin(dot(fmod(cell, 289.0), float2(12.9898, 78.233))) * 43758.5453);
}

/// Colour and slope (the xy of a normal map) without a visible tile. "uv" counts in tiles, a patch is half a tile
/// wide. Costs eight lookups, none where "need" is 0.
void Detile(TEXTURE2D_PARAM(colours, smp), TEXTURE2D(normals), float2 uv, float need, out float3 colour, out float2 slope)
{
    float2 dx = ddx(uv), dy = ddy(uv);
    float2 grid = uv * 2.0, corner = floor(grid), inside = smoothstep(0.0, 1.0, grid - corner);
    float4 weights = float4((1.0 - inside.x) * (1.0 - inside.y), inside.x * (1.0 - inside.y), (1.0 - inside.x) * inside.y, inside.x * inside.y);
    const float sharpness = 14.0;
    float total = 0.0;
    colour = float3(0.0, 0.0, 0.0);
    slope = float2(0.0, 0.0);
    [branch]
    if (need < 0.004) return;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        float weight = weights[i];
        float2 cell = corner + float2(i & 1, i >> 1), centre = cell * 0.5;
        float turn = (DetileRandom(cell) * 2.0 - 1.0) * 6.2831853;
        float2 cs = float2(cos(turn), sin(turn));
        float2 place = DetileRotate(uv - centre, cs) + centre + turn - 0.5;
        // The derivatives turn along, so distant ground stays sharp.
        float2 tx = DetileRotate(dx, cs), ty = DetileRotate(dy, cs);
        float3 c = SAMPLE_TEXTURE2D_GRAD(colours, smp, place, tx, ty).rgb;
        float2 n = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(normals, smp, place, tx, ty)).xy;
        float height = saturate(dot(c, float3(0.9, 1.8, 0.3)));
        float share = exp2(sharpness * log2(max(weight + height, 0.0001))) * weight;
        colour += c * share;
        // Turned back the other way, or the light would come from a different side in each patch.
        slope += DetileRotate(n, float2(cs.x, -cs.y)) * share;
        total += share;
    }
    total = max(total, 1e-6);
    colour /= total;
    slope /= total;
}

#endif
