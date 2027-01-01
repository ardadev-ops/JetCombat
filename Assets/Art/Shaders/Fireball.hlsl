#ifndef JETWARS_FIREBALL_INCLUDED
#define JETWARS_FIREBALL_INCLUDED

// All fireballs of one explosion as one real shape: balls that melt into each other, with a surface
// pushed in between round cells, so bulges stand next to creases like on a cauliflower. Below the
// surface the ray runs through glowing, smoky gas, so the outline frays instead of being cut out.
// Lengths are in radii of the largest ball, the middle of the box is 0.
// Kept free of Unity functions: the noise comes in through JW_NOISE3 (G, B, A = cells of falling size).

#define JW_FIRE_BALLS 12
#define JW_FIRE_STEPS 44

float4 _FireBalls[JW_FIRE_BALLS];   // centre, radius
float4 _FireStates[JW_FIRE_BALLS];  // age 0..1, heat (1.5 = white hot, 0 = black soot)
float _FireCount;

struct JwFireShape
{
    float gap;      // distance to the smooth shape, negative inside
    float size;     // radius, age, heat of the balls around this point, blended
    float age;
    float heat;
    float3 off;     // from the middle of the ball
};

struct JwFireLight
{
    float3 sunDir;
    float3 sun;
    float3 sky;
    float3 ground;
    float3 soot;
    float glow;
};

/// The balls as one smooth shape. Polynomial smooth minimum after Inigo Quilez; its weight also
/// blends age and heat, so there is no seam where a young and an old ball meet.
JwFireShape JwFireUnion(float3 p)
{
    JwFireShape shape;
    shape.off = p - _FireBalls[0].xyz;
    shape.gap = length(shape.off) - _FireBalls[0].w;
    shape.size = _FireBalls[0].w;
    shape.age = _FireStates[0].x;
    shape.heat = _FireStates[0].y;
    int count = min((int)_FireCount, JW_FIRE_BALLS);
    for (int i = 1; i < count; i++)
    {
        float3 off = p - _FireBalls[i].xyz;
        float size = _FireBalls[i].w, gap = length(off) - size;
        float reach = max(min(size, shape.size) * 0.9, 0.001);
        float h = max(reach - abs(gap - shape.gap), 0.0) / reach;
        float mine = gap < shape.gap ? 1.0 - h * h * 0.5 : h * h * 0.5;
        shape.gap = min(gap, shape.gap) - h * h * reach * 0.25;
        shape.size = lerp(shape.size, size, mine);
        shape.age = lerp(shape.age, _FireStates[i].x, mine);
        shape.heat = lerp(shape.heat, _FireStates[i].y, mine);
        shape.off = lerp(shape.off, off, mine);
    }
    return shape;
}

/// The noise holds cones; squaring turns them into round heads with sharp creases between them.
float3 JwFireHeads(float3 cells)
{
    float3 from = 1.0 - cells;
    return 1.0 - from * from * 1.25;
}

/// How deep the surface lies below the smooth shape (x), and how much of a bulge it is (y: 0 = crease, 1 = top).
float2 JwFireHollow(float3 p, JwFireShape shape, float4 seed)
{
    // The whole neighbourhood counts, not only the direction: so heads overhang instead of forming
    // petals. The surface wells up with time.
    float3 q = (p + seed.xyz) * 0.62 - float3(0.0, seed.w * 0.06, 0.0);
    float3 coarse = JwFireHeads(JW_NOISE3(q * 0.72).gba);
    float3 fine = JwFireHeads(JW_NOISE3(q * 1.9 + coarse * 0.03).gba);
    float bulge = saturate(coarse.x * 0.40 + coarse.y * 0.34 + fine.x * 0.26 - 0.08);
    float grain = fine.y * 0.6 + fine.z * 0.4;
    // With age the creases cut deeper, until the ball falls apart into lumps.
    float torn = saturate((shape.age - 0.55) / 0.45);
    float depth = lerp(0.50, 0.74, shape.age) + torn * torn * 0.9;
    return float2((depth * (1.0 - bulge) + torn * torn * 0.25 - (grain - 0.6) * 0.09) * shape.size, bulge * 0.68 + grain * 0.32);
}

/// Colour of glowing soot: black, dark red, orange, yellow, white. The steps are narrow and far
/// apart, and the tone curve squeezes bright values together, so every colour needs its own room.
float3 JwFireColor(float heat)
{
    return float3(0.12, 0.012, 0.001) * smoothstep(0.02, 0.34, heat)
        + float3(0.75, 0.135, 0.008) * smoothstep(0.22, 0.66, heat)
        + float3(1.05, 0.38, 0.03) * smoothstep(0.52, 0.95, heat)
        + float3(2.1, 0.92, 0.14) * smoothstep(0.90, 1.35, heat)
        + float3(6.0, 5.2, 3.2) * smoothstep(1.35, 1.95, heat);
}

/// Heat of the gas at a point. At first everything burns and creases are only a darker orange.
/// Then the outside cools to soot while the fire deep in the creases goes on glowing.
float JwFireHeat(JwFireShape shape, float bulge, float cells)
{
    float front = smoothstep(0.20, 0.60, shape.age);
    float young = shape.heat + (bulge - 0.64) * 3.4 + (cells - 0.66) * 0.9;
    young = max(young, 0.62);
    float old = shape.heat + (cells - 0.66) * 0.7 + (0.50 - bulge) * 2.8;
    return lerp(young, old, front);
}

/// Walks along the ray through the fire. Returns colour times cover, and cover; "at" is the distance.
float4 JwFireTrace(float3 origin, float3 dir, float from, float to, float jitter, float4 seed, JwFireLight light, out float at)
{
    float3 color = 0.0;
    float through = 1.0, t = from + jitter * 0.045, sun = -1.0;
    at = to;
    for (int i = 0; i < JW_FIRE_STEPS; i++)
    {
        if (t > to || through < 0.03) break;
        float3 p = origin + dir * t;
        JwFireShape shape = JwFireUnion(p);
        if (shape.gap > 0.03)
        {
            t += max(shape.gap * 0.9, 0.03);
            continue;
        }
        float2 hollow = JwFireHollow(p, shape, seed);
        float3 tiny = JwFireHeads(JW_NOISE3((p + seed.xyz) * 2.6 - float3(0.0, seed.w * 0.07, 0.0)).gba);
        float cells = tiny.x * 0.55 + tiny.y * 0.30 + tiny.z * 0.15;
        // Width of the smoky edge; the finest cells tear it up.
        float soft = shape.size * lerp(0.08, 0.34, shape.age) + 0.01;
        float gap = shape.gap + hollow.x + (1.0 - cells) * soft * 1.3;
        if (gap > 0.0)
        {
            t += max(gap * 0.55, 0.028);
            continue;
        }
        float stride = lerp(0.035, 0.06, shape.age);
        float thin = saturate((1.0 - shape.age) * 2.4);
        float cover = 1.0 - exp(-saturate(-gap / soft) * thin * stride * 34.0);
        if (sun < 0.0 && cover > 0.05)
        {
            // One look at the shape a little further towards the sun: bulges shade what lies behind them.
            at = t;
            float3 ahead = p + light.sunDir * 0.16;
            JwFireShape next = JwFireUnion(ahead);
            float buried = next.gap + JwFireHollow(ahead, next, seed).x;
            float facing = saturate(dot(shape.off, light.sunDir) / max(length(shape.off), 0.001) * 0.6 + 0.4);
            sun = facing * (0.25 + 0.75 * saturate(1.0 + buried * 5.0));
        }
        float up = shape.off.y / max(length(shape.off), 0.001);
        float3 lit = light.sun * max(sun, 0.0) + light.sky * (0.6 + 0.4 * up) + light.ground
            // The fire below lights its own smoke.
            + float3(1.6, 0.52, 0.12) * saturate(shape.heat + 0.25);
        float3 gas = light.soot * lit * (0.25 + 1.5 * hollow.y * cells) + JwFireColor(JwFireHeat(shape, hollow.y, cells)) * light.glow;
        color += gas * (cover * through);
        through *= 1.0 - cover;
        t += stride;
    }
    float alpha = saturate((1.0 - through) / 0.97);
    return float4(color / 0.97, alpha);
}

#endif
