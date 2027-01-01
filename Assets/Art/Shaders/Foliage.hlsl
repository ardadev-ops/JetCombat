#ifndef JETWARS_FOLIAGE_INCLUDED
#define JETWARS_FOLIAGE_INCLUDED

// Trees that react: they bend under a pressure wave, break and fall away from an explosion, burn, or
// vanish in its core. A tree is three flat pictures (StructureMeshFactory.Tree). Its mesh stores no
// foot; the length of the normal is the height of the tree, and that is enough to find it again.
// Needs Damage.hlsl. Kept free of Unity functions.

float4 _JwWaves[4];    // centre of a pressure wave, distance it has travelled
float4 _JwWavePush[4]; // reach, metres of displacement

struct JwTree
{
    float3 foot;
    float height; // 0 = unknown
    float chance; // the same for all corners of a tree
};

/// p = corner in the world, n = its normal with the height as length, uv = place in the atlas.
JwTree JwFindTree(float3 p, float3 n, float2 uv)
{
    JwTree tree;
    tree.height = length(n);
    tree.chance = frac(tree.height * 7.31);
    tree.foot = p;
    if (tree.height < 2.0)
    {
        tree.height = 0.0;
        return tree;
    }
    float2 outward = n.xz / max(length(n.xz), 0.0001);
    float conifer = step(0.5, uv.x), crown = step(0.5, uv.y), top = step(0.5, frac(uv.y * 2.0));
    float side = lerp(lerp(0.52, 0.55, conifer), lerp(0.50, 0.36, conifer) * 1.41421, crown);
    float up = lerp(top, lerp(0.62, 0.28, conifer), crown);
    tree.foot.xz = p.xz - outward * (side * tree.height);
    tree.foot.y = p.y - up * tree.height;
    return tree;
}

float3 JwTilt(float3 offset, float2 away, float angle)
{
    float3 axis = float3(away.y, 0.0, -away.x);
    float s = sin(angle), c = cos(angle);
    return offset * c + cross(axis, offset) * s + axis * (dot(axis, offset) * (1.0 - c));
}

/// Moves a corner. state: x = charred 0..1, y = glowing 0..1.
float3 JwMoveTree(float3 p, JwTree tree, out float2 state)
{
    state = float2(0.0, 0.0);
    float3 offset = p - tree.foot;
    if (tree.height <= 0.0) return p;
    for (int i = 0; i < 4; i++)
    {
        float3 off = tree.foot - _JwWaves[i].xyz;
        float far = length(off), reach = _JwWavePush[i].x * 1.7;
        float passed = _JwWaves[i].w - far;
        if (_JwWavePush[i].y <= 0.0 || far > reach || passed < 0.0) continue;
        // Pressed down at once, then swinging back.
        float press = (1.0 - far / reach) * saturate(passed / 20.0) * exp(-passed / 420.0) * cos(passed / 150.0);
        offset = JwTilt(offset, off.xz / max(length(off.xz), 0.01), press * 1.15);
    }
    JwDamage damage = JwDamageAt(tree.foot, 0.0);
    if (damage.reach > 2.0 || damage.since <= 0.0) return tree.foot + offset;
    float other = frac(tree.chance * 13.7 + 0.31);
    state.x = (1.0 - smoothstep(0.85, 1.40, damage.reach + (tree.chance - 0.5) * 0.35)) * saturate(damage.since * 1.5);
    state.y = damage.embers;
    if (damage.reach < 0.16 + 0.22 * tree.chance) return tree.foot; // nothing left of it
    if (damage.reach < 0.80 + 0.25 * other)
    {
        float fall = saturate(damage.since / (0.9 + 0.7 * other));
        float turn = (tree.chance - 0.5) * 1.1;
        float2 away = float2(damage.away.x * cos(turn) - damage.away.y * sin(turn), damage.away.x * sin(turn) + damage.away.y * cos(turn));
        offset = JwTilt(offset * lerp(1.0, 0.85, fall), away, fall * fall * (1.22 + 0.25 * other));
    }
    return tree.foot + offset;
}

/// Burns the picture: leaves go, the trunk turns to charcoal, sparks sit in what is left.
void JwBurnTree(float2 state, float2 uv, float clock, inout float3 albedo, inout float alpha, out float3 glow)
{
    float2 q = uv * 190.0;
    float speck = frac(sin(dot(floor(q), float2(12.9898, 78.233))) * 43758.5453);
    alpha *= 1.0 - state.x * 0.75 * step(speck, state.x * 0.42);
    float3 brown = albedo * float3(1.1, 0.55, 0.30);
    albedo = lerp(lerp(albedo, brown, saturate(state.x * 2.5)), float3(0.022, 0.017, 0.014), smoothstep(0.25, 0.75, state.x));
    float pulse = 0.6 + 0.4 * sin(clock * 6.0 + speck * 40.0);
    glow = float3(5.0, 1.1, 0.10) * (state.y * state.x * step(0.80, speck) * pulse);
}

#endif
