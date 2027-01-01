using JetWars.Ports.Effekseer;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Air that moves by itself: eddies that tear smoke and flames apart, and the ring that rolls up
    /// inside the cloud of a large blast and makes it a mushroom. Uses Effekseer's force fields.
    /// </summary>
    public sealed class SmokeSwirl
    {
        private const int Most = 6;
        private const float RingLife = 7f;

        private struct Ring
        {
            public Vector3 Centre;
            public float Radius, Climb, Spin, Age;
        }

        private readonly LightCurlNoise _large = new LightCurlNoise(1949, 1f / (8f * 26f), 2), _small = new LightCurlNoise(511, 1f / (8f * 8f), 2);
        private readonly Ring[] _rings = new Ring[Most];
        private int _next;
        private float _time;

        public SmokeSwirl()
        {
            for (int i = 0; i < Most; i++) _rings[i].Age = RingLife;
        }

        public void Roll(Vector3 position, float fireSize)
        {
            if (fireSize < 12f) return;
            _rings[_next] = new Ring { Centre = position + Vector3.up * (fireSize * 0.35f), Radius = fireSize * 0.42f, Climb = fireSize * 0.3f, Spin = fireSize * 0.34f };
            _next = (_next + 1) % Most;
        }

        public void Step(float dt)
        {
            _time += dt;
            for (int i = 0; i < Most; i++)
            {
                ref Ring ring = ref _rings[i];
                if (ring.Age >= RingLife) continue;
                ring.Age += dt;
                float slow = Mathf.Exp(-ring.Age * 0.55f);
                ring.Centre += Vector3.up * (ring.Climb * slow * dt);
                ring.Radius += ring.Climb * 0.25f * slow * dt;
            }
        }

        /// <summary>Speed of the air at a place (m/s).</summary>
        public Vector3 At(Vector3 position)
        {
            // The eddies drift on, so smoke that stands still keeps boiling.
            Vector3 speed = ForceFields.Turbulence(_large, position - new Vector3(3f, 5f, 1.2f) * _time, 2.6f)
                + ForceFields.Turbulence(_small, position - new Vector3(2f, 7f, 0.8f) * _time, 0.9f);
            for (int i = 0; i < Most; i++)
            {
                if (_rings[i].Age < RingLife) speed += Rolling(_rings[i], position);
            }
            return speed;
        }

        /// <summary>Up through the middle, outwards on top, down again outside.</summary>
        private static Vector3 Rolling(in Ring ring, Vector3 position)
        {
            Vector3 flat = position - ring.Centre;
            if (flat.sqrMagnitude > ring.Radius * ring.Radius * 9f) return Vector3.zero;
            flat.y = 0f;
            Vector3 outward = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.right;
            Vector3 core = ring.Centre + outward * ring.Radius;
            float falloff = ForceFields.SphereFalloff(Vector3.Distance(position, core) / ring.Radius, 0f, 1.6f, 1.5f);
            if (falloff <= 0f) return Vector3.zero;
            // Effekseer counts per frame, hence the small step and its inverse.
            const float frame = 1f / 60f;
            float fade = 1f - ring.Age / RingLife;
            return ForceFields.Vortex(position, core, Vector3.Cross(Vector3.up, outward), ring.Spin * frame) * (falloff * fade / frame);
        }
    }
}
