#ifndef JETWARS_FIREBALL_INCLUDED
#define JETWARS_FIREBALL_INCLUDED

// One fireball as a real shape: a ball whose surface is pushed out by round cells, so bulges stand
// next to tight creases like on a cauliflower. Lengths are in radii of the ball, its centre is 0.
// Kept free of Unity functions: the noise comes in through JW_NOISE3 (G, B, A = cells of falling size).

struct JwFire
{
    float3 seed;    // where in the noise this ball lives
    float age;      // 0..1
    float seconds;  // since it lit
    float heat;     // 1 = white hot, 0 = black soot
};

/// The noise holds cones; squaring turns them into round heads with sharp creases between them.
float3 JwFireHeads(float3 cells)
{
    float3 from = 1.0 - cells;
    return 1.0 - from * from * 1.25;
}

/// Height of the surface at a point, and how much of a bulge it is there (0 = crease, 1 = top).
float2 JwFireSurface(float3 p, JwFire fire)
{
    // The whole neighbourhood counts, not only the direction: so heads overhang instead of forming
    // petals. The surface wells up with time.
    float3 q = p * (0.60 - 0.08 * fire.age) - float3(0.0, fire.seconds * 0.06, 0.0) + fire.seed;
    float3 coarse = JwFireHeads(JW_NOISE3(q * 0.62).gba);
    float3 fine = JwFireHeads(JW_NOISE3(q * 1.7 + coarse * 0.03).gba);
    float bulge = saturate(coarse.x * 0.44 + coarse.y * 0.34 + fine.x * 0.22 - 0.10);
    float grain = fine.y * 0.6 + fine.z * 0.4;
    // With age the creases cut deeper, until the ball falls apart into lumps.
    float depth = lerp(0.42, 0.75, fire.age);
    float torn = saturate((fire.age - 0.6) / 0.4);
    float height = 1.0 - depth * (1.0 - bulge) - torn * torn * (0.25 + 0.9 * (1.0 - bulge));
    return float2(height + (grain - 0.6) * 0.07, bulge * 0.68 + grain * 0.32);
}

/// Colour of glowing soot: dark red, orange, yellow, nearly white.
float3 JwFireColor(float heat)
{
    float h = saturate(heat);
    return float3(0.50, 0.028, 0.0) * smoothstep(0.03, 0.42, h)
        + float3(2.6, 0.46, 0.0) * smoothstep(0.30, 0.74, h)
        + float3(4.6, 1.9, 0.0) * smoothstep(0.66, 1.05, heat)
        + float3(7.0, 7.0, 4.5) * smoothstep(1.08, 1.6, heat);
}

struct JwFireHit
{
    float cover;    // 0..1
    float at;       // distance along the ray
    float3 normal;
    float2 surface;
};

/// Walks along the ray to the surface. "blur" is the width of a pixel out there, for smooth edges.
JwFireHit JwFireTrace(float3 origin, float3 dir, float jitter, float blur, JwFire fire)
{
    JwFireHit hit;
    hit.cover = 0.0;
    hit.at = 0.0;
    hit.normal = -dir;
    hit.surface = float2(0.0, 0.0);
    float b = dot(origin, dir), c = dot(origin, origin) - 1.1;
    float root = b * b - c;
    if (root <= 0.0) return hit;
    root = sqrt(root);
    float t = max(-b - root, 0.0), leave = -b + root;
    t += jitter * 0.03;
    float nearest = 1.0, nearestAt = t;
    float2 nearestSurface = float2(0.0, 0.0);
    for (int i = 0; i < 26; i++)
    {
        float3 p = origin + dir * t;
        float2 surface = JwFireSurface(p, fire);
        float gap = length(p) - surface.x;
        if (gap < nearest)
        {
            nearest = gap;
            nearestAt = t;
            nearestSurface = surface;
        }
        if (gap < 0.004 || t > leave) break;
        t += max(gap * 0.55, 0.014);
    }
    hit.cover = 1.0 - smoothstep(0.004, 0.014 + blur, nearest);
    hit.at = nearestAt;
    hit.surface = nearestSurface;
    return hit;
}

/// Glow of the surface. Bulges come from inside and are hot, creases have cooled to soot.
float JwFireHeat(float2 surface, float edge, JwFire fire)
{
    return fire.heat + (surface.y - 0.62) * 2.1 - edge * 0.25;
}

/// How much sun gets to a point of the soot: one look at the surface a little further towards it.
float JwFireSun(float3 p, float3 sun, JwFire fire)
{
    float3 dir = normalize(p);
    float3 ahead = p + sun * 0.16;
    float shade = saturate(1.0 - (JwFireSurface(ahead, fire).x - length(ahead)) * 5.0);
    return saturate(dot(dir, sun) * 0.6 + 0.4) * (0.25 + 0.75 * shade);
}

#endif
