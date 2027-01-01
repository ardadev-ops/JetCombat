// C# port of PerlinNoise, LightCurlNoise, the vortex, turbulence and sphere falloff of Effekseer's local force fields
// (MIT, Copyright 2011 Effekseer Project, https://github.com/effekseer/Effekseer, b570008, Noise/ and ForceField/).
using System;
using UnityEngine;

namespace JetWars.Ports.Effekseer
{
    public sealed class PerlinNoise
    {
        private readonly byte[] _p = new byte[512];
        private uint _seed;

        public PerlinNoise(uint seed)
        {
            _seed = seed;
            for (int i = 0; i < 256; i++) _p[i] = (byte)i;
            for (int i = 0; i < 256; i++)
            {
                int target = (int)(Next() * 255f);
                (_p[i], _p[target]) = (_p[target], _p[i]);
            }
            Array.Copy(_p, 0, _p, 256, 256);
        }

        private float Next()
        {
            _seed = unchecked(_seed * 1103515245u + 12345u) & 2147483647u;
            return _seed % 0x7fff / (float)(0x7fff - 1);
        }

        public float Octaves(int octaves, Vector3 position)
        {
            float value = 0f, strength = 1f;
            for (int i = 0; i < octaves; i++)
            {
                value += Noise(position) * strength;
                position *= 2f;
                strength *= 0.5f;
            }
            return value * 0.5f + 0.5f;
        }

        private float Noise(Vector3 q)
        {
            int fx = Mathf.FloorToInt(q.x), fy = Mathf.FloorToInt(q.y), fz = Mathf.FloorToInt(q.z);
            float x = q.x - fx, y = q.y - fy, z = q.z - fz, u = Fade(x), v = Fade(y), w = Fade(z);
            int xi = fx & 255, yi = fy & 255, zi = fz & 255;
            int a = _p[xi] + yi, a1 = _p[a] + zi, a2 = _p[a + 1] + zi, b = _p[xi + 1] + yi, b1 = _p[b] + zi, b2 = _p[b + 1] + zi;
            float near = Lerp(v, Lerp(u, Grad(_p[a1], x, y, z), Grad(_p[b1], x - 1f, y, z)), Lerp(u, Grad(_p[a2], x, y - 1f, z), Grad(_p[b2], x - 1f, y - 1f, z)));
            float far = Lerp(v, Lerp(u, Grad(_p[a1 + 1], x, y, z - 1f), Grad(_p[b1 + 1], x - 1f, y, z - 1f)),
                Lerp(u, Grad(_p[a2 + 1], x, y - 1f, z - 1f), Grad(_p[b2 + 1], x - 1f, y - 1f, z - 1f)));
            return Lerp(w, near, far);
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float t, float a, float b) => a + t * (b - a);

        private static float Grad(int hash, float x, float y, float z)
        {
            hash &= 15;
            float u = hash < 8 ? x : y, v = hash < 4 ? y : hash == 12 || hash == 14 ? x : z;
            return ((hash & 1) == 0 ? u : -u) + ((hash & 2) == 0 ? v : -v);
        }
    }

    /// <summary>Random directions on an 8 x 8 x 8 grid that repeats; cheap enough for thousands of particles.</summary>
    public sealed class LightCurlNoise
    {
        private const int Grid = 8;
        private readonly Vector3[] _field = new Vector3[Grid * Grid * Grid];
        private readonly float _scale;

        public LightCurlNoise(int seed, float scale, int octaves)
        {
            _scale = scale;
            PerlinNoise nx = new PerlinNoise((uint)seed), ny = new PerlinNoise((uint)(seed * (seed % 1949 + 5))), nz = new PerlinNoise((uint)(seed * (seed % 3541 + 10)));
            for (int z = 0; z < Grid; z++)
            {
                for (int y = 0; y < Grid; y++)
                {
                    for (int x = 0; x < Grid; x++)
                    {
                        Vector3 at = new Vector3(x, y, z) / Grid;
                        Vector3 v = new Vector3(nx.Octaves(octaves, at) - 0.5f, ny.Octaves(octaves, at) - 0.5f, nz.Octaves(octaves, at) - 0.5f) * 2f;
                        // The noise is 0 at the origin; the original draws this direction from a generator with a fixed seed.
                        if (v.magnitude < 0.00001f) v = new Vector3(-0.1412f, -0.0157f, 0.4784f);
                        v = v.normalized * 0.5f;
                        // The original stores one byte per axis.
                        _field[(z * Grid + y) * Grid + x] = new Vector3(Pack(v.x), Pack(v.y), Pack(v.z));
                    }
                }
            }
        }

        private static float Pack(float v) => Mathf.Clamp((int)((v + 1f) * 0.5f * 255f), 0, 255) * (2f / 255f) - 1f;

        public Vector3 Get(Vector3 position)
        {
            position *= _scale * Grid;
            int x = Mathf.FloorToInt(position.x), y = Mathf.FloorToInt(position.y), z = Mathf.FloorToInt(position.z);
            float fx = position.x - x, fy = position.y - y, fz = position.z - z;
            int x1 = x & 7, x2 = x + 1 & 7, y1 = (y & 7) * 8, y2 = (y + 1 & 7) * 8, z1 = (z & 7) * 64, z2 = (z + 1 & 7) * 64;
            Vector3 low = Mix(Mix(_field[z1 + y1 + x1], _field[z1 + y1 + x2], fx), Mix(_field[z1 + y2 + x1], _field[z1 + y2 + x2], fx), fy);
            Vector3 high = Mix(Mix(_field[z2 + y1 + x1], _field[z2 + y1 + x2], fx), Mix(_field[z2 + y2 + x1], _field[z2 + y2 + x2], fx), fy);
            return Mix(low, high, fz);
        }

        private static Vector3 Mix(in Vector3 a, in Vector3 b, float t)
        {
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
    }

    /// <summary>
    /// The fields that prescribe a speed. Effekseer adds "field speed - last field speed" to a particle each
    /// frame, which comes to this: the field's own speed on top of whatever else moves the particle.
    /// </summary>
    public static class ForceFields
    {
        /// <summary>ForceFieldTurbulenceParameter of type Simple.</summary>
        public static Vector3 Turbulence(LightCurlNoise noise, Vector3 position, float power) => noise.Get(position) * (power * 4f);

        /// <summary>ForceFieldVortexParameter of type ConstantSpeed: around "axis" through "centre".</summary>
        public static Vector3 Vortex(Vector3 position, Vector3 centre, Vector3 axis, float power)
        {
            Vector3 arm = Vector3.ProjectOnPlane(position - centre, axis);
            float distance = arm.magnitude;
            if (distance < 1e-5f || Mathf.Abs(power) < 1e-5f) return Vector3.zero;
            arm /= distance;
            // The path bends inwards as far as a circle does in one step.
            float inwards = Mathf.Clamp(power / distance * (power / 2f), -Mathf.Abs(power), Mathf.Abs(power));
            float forward = Mathf.Sqrt(Mathf.Max(0f, power * power - inwards * inwards));
            return (Vector3.Cross(axis, arm) * forward - arm * inwards) * (power < 0f ? -1f : 1f);
        }

        /// <summary>ForceFieldFalloffSphereParameter: 1 up to "near", falling to nothing at "far".</summary>
        public static float SphereFalloff(float distance, float near, float far, float power)
        {
            if (distance > far || distance < near) return 0f;
            return 1f / Mathf.Pow(distance - near + 1f, power);
        }
    }
}
