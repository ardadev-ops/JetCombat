#ifndef JETWARS_DAMAGE_INCLUDED
#define JETWARS_DAMAGE_INCLUDED

// What explosions have done to a place, and the light fires throw on it. Shared by ground, houses and
// trees. Filled by Devastation (damage) and FireShine (light). While nothing has happened, a place
// costs one comparison; an intact place next to damage costs one texture lookup.
// Kept free of Unity functions: the grid comes in through JW_DAMAGE_CELL.

float4 _JwDamagePlaces[128]; // place, radius
float4 _JwDamageHits[128];   // strength, time of the hit, time it last caught fire, first radius
float4 _JwDamageWorld;       // half size of the world, cells per metre, number of cells (0 = all is well)
float _JwDamageClock;
float4 _JwCraters[128];      // one per entry: centre x and z, radius, order (0 = no crater)
float4 _JwFires[14];         // place, brightness
float _JwFireCount;

float4 _JwCollapses[8];      // atomic hits: ground and radius (0 = none)
float4 _JwCollapseTimes[8];  // when it happened

/// Presses houses around an atomic hit into heaps of rubble once the pressure wave has come past.
/// Smooth over the place, so the corners of a house stay together.
float3 JwCollapse(float3 p)
{
    for (int i = 0; i < 8; i++)
    {
        float4 hit = _JwCollapses[i];
        if (hit.w <= 0.0) break;
        float2 off = p.xz - hit.xz;
        float far = length(off), tall = p.y - hit.y - 0.7;
        if (far >= hit.w || tall <= 0.0) continue;
        float fallen = saturate((_JwDamageClock - _JwCollapseTimes[i].x - far / 480.0) / 2.6);
        float stays = smoothstep(0.45, 1.0, far / hit.w + 0.09 * sin(p.x * 0.041) * sin(p.z * 0.053));
        float left = lerp(1.0, lerp(0.05, 1.0, stays), fallen * fallen);
        // What comes down spreads away from the blast.
        p.xz += off / max(far, 1.0) * min(tall * (1.0 - left) * 0.2, 14.0);
        p.y = hit.y + 0.7 + tall * left;
    }
    return p;
}

struct JwDamage
{
    float burn;    // 0..1, charred
    float core;    // 0..1, torn open
    float embers;  // 0..1, still glowing
    float reach;   // distance from the centre in radii of the strongest hit, 9 = none
    float since;   // seconds since the pressure wave of that hit came past
    float2 away;   // from its centre, horizontal
};

void JwAddDamage(inout JwDamage sum, int entry, float3 p, float ragged)
{
    float4 place = _JwDamagePlaces[entry], hit = _JwDamageHits[entry];
    float3 off = p - place.xyz;
    float far = length(off), clean = far / max(place.w, 1.0);
    if (clean > 1.5) return;
    float since = _JwDamageClock - hit.y - far / 480.0;
    float here = hit.x * saturate(since * 4.0);
    float t = clean + ragged;
    float burn = here * max(1.0 - smoothstep(0.78, 1.12, t), 0.5 * (1.0 - smoothstep(1.0, 1.45, t)));
    sum.burn = max(sum.burn, burn);
    sum.core = max(sum.core, here * (1.0 - smoothstep(0.22, 0.58, t)));
    sum.embers = max(sum.embers, here * (1.0 - smoothstep(0.35, 0.95, t)) * exp(-max(_JwDamageClock - hit.z, 0.0) / 40.0));
    if (clean < sum.reach)
    {
        sum.reach = clean;
        sum.since = since;
        sum.away = off.xz / max(length(off.xz), 0.01);
    }
}

/// "ragged" shifts the edge by a noise around 0, so the burnt patch is no circle.
JwDamage JwDamageAt(float3 p, float ragged)
{
    JwDamage sum;
    sum.burn = 0.0;
    sum.core = 0.0;
    sum.embers = 0.0;
    sum.reach = 9.0;
    sum.since = -1.0;
    sum.away = float2(1.0, 0.0);
    float2 cell = floor((p.xz + _JwDamageWorld.x) * _JwDamageWorld.y);
    if (_JwDamageWorld.z < 0.5 || min(cell.x, cell.y) < 0.0 || max(cell.x, cell.y) >= _JwDamageWorld.z) return sum;
    for (int block = 0; block < 2; block++)
    {
        float4 entries = floor(JW_DAMAGE_CELL(int2(int(cell.x) * 2 + block, int(cell.y))) * 255.0 + 0.5);
        for (int i = 0; i < 4; i++)
        {
            if (entries[i] < 0.5) return sum;
            JwAddDamage(sum, int(entries[i]) - 1, p, ragged);
        }
    }
    return sum;
}

/// True where a crater has taken the ground away. "own" is the entry + 1 of the crater that is being
/// drawn itself, 0 for everything else: only younger craters cut into it.
bool JwInCrater(float3 p, float own)
{
    if (_JwDamageWorld.z < 0.5) return false;
    float order = 0.0;
    if (own > 0.5)
    {
        float4 mine = _JwCraters[int(own + 0.5) - 1];
        // The mesh is square, the hole round; a little overlap closes the seam.
        if (length(p.xz - mine.xy) > mine.z + 0.25) return true;
        order = mine.w;
    }
    float2 cell = floor((p.xz + _JwDamageWorld.x) * _JwDamageWorld.y);
    if (min(cell.x, cell.y) < 0.0 || max(cell.x, cell.y) >= _JwDamageWorld.z) return false;
    for (int block = 0; block < 2; block++)
    {
        float4 entries = floor(JW_DAMAGE_CELL(int2(int(cell.x) * 2 + block, int(cell.y))) * 255.0 + 0.5);
        for (int i = 0; i < 4; i++)
        {
            if (entries[i] < 0.5) return false;
            float4 other = _JwCraters[int(entries[i]) - 1];
            if (other.w > order + 0.5 && length(p.xz - other.xy) < other.z) return true;
        }
    }
    return false;
}

/// The same for streets and squares, which are thin sheets just above the ground.
bool JwStreetOverCrater(float3 p)
{
    if (_JwDamageWorld.z < 0.5) return false;
    float2 cell = floor((p.xz + _JwDamageWorld.x) * _JwDamageWorld.y);
    if (min(cell.x, cell.y) < 0.0 || max(cell.x, cell.y) >= _JwDamageWorld.z) return false;
    for (int block = 0; block < 2; block++)
    {
        float4 entries = floor(JW_DAMAGE_CELL(int2(int(cell.x) * 2 + block, int(cell.y))) * 255.0 + 0.5);
        for (int i = 0; i < 4; i++)
        {
            if (entries[i] < 0.5) return false;
            int entry = int(entries[i]) - 1;
            float4 hole = _JwCraters[entry];
            if (hole.w > 0.5 && length(p.xz - hole.xy) < hole.z * 0.92 && abs(p.y - _JwDamagePlaces[entry].y - 0.6) < 1.1) return true;
        }
    }
    return false;
}

/// Orange light of fireballs and fires. Falls off more gently than real light, as the eye sees it:
/// the true falloff would leave everything beyond 100 m dark. No shadows.
float3 JwFireLight(float3 p, float3 n)
{
    float sum = 0.0;
    int count = int(_JwFireCount);
    for (int i = 0; i < count; i++)
    {
        float3 to = _JwFires[i].xyz - p;
        float square = dot(to, to);
        float facing = saturate(dot(n, to) / sqrt(square + 1.0) * 0.65 + 0.35);
        float fade = saturate(1.0 - square / 250000.0); // nothing beyond 500 m
        sum += _JwFires[i].w * facing * fade * fade / (1.0 + square * 0.00016);
    }
    return float3(1.0, 0.40, 0.10) * sum;
}

#endif
