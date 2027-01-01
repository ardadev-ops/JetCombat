using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Turns a profile into particles. Knows nothing about when or why something explodes.</summary>
    public sealed class ExplosionFx
    {
        // The pictures in the flipbooks do not fill their frames.
        private const float FireAScale = 1.55f, FireBScale = 1.35f, BillowScale = 1.15f;
        private static readonly Color Hot = new Color(1f, 0.9f, 0.72f, 1f), Ember = new Color(1f, 0.55f, 0.2f, 1f);

        private readonly FxLayers _layers;

        public ExplosionFx(FxLayers layers)
        {
            _layers = layers;
        }

        /// <summary>Everything of the first instant. Fires that follow a moment later come through <see cref="Fireball"/>.</summary>
        public void Burst(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity)
        {
            bool surface = normal != Vector3.zero;
            _layers.Emit(FxLayer.Flash, position, velocity, p.flashSize, 0.09f, Color.white);
            _layers.Emit(FxLayer.Flash, position, velocity, p.flashSize * 0.55f, 0.22f, new Color(1f, 0.72f, 0.4f, 0.8f));
            if (p.shockSize > 0f) _layers.Emit(FxLayer.Shock, position, Vector3.zero, p.shockSize, 0.42f, Color.white);

            for (int i = 0; i < p.sparks; i++)
            {
                Vector3 dir = Direction(normal, surface, 0.9f);
                _layers.Emit(FxLayer.Sparks, position + dir * (p.fireballSize * 0.15f), velocity * 0.5f + dir * (p.fragmentSpeed * Random.Range(0.6f, 2.4f)),
                    Random.Range(0.3f, 0.8f), Random.Range(0.4f, 1.3f), Hot);
            }
            Drops(p, position, normal, velocity, surface);
            Debris(p, position, normal, velocity, surface);
            Dust(p, position, normal);
            Smoke(p, position, normal, velocity, surface);
        }

        /// <summary>One of the several fires of an explosion; the first is the largest.</summary>
        public void Fireball(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, bool first)
        {
            bool surface = normal != Vector3.zero;
            Vector3 offset = first ? Vector3.zero : Random.insideUnitSphere * p.spread;
            if (surface) offset += normal * Mathf.Max(0f, -Vector3.Dot(offset, normal)) + normal * (p.fireballSize * 0.22f);
            float size = p.fireballSize * (first ? 1f : Random.Range(0.45f, 0.85f));
            bool a = Random.value < 0.5f;
            Vector3 drift = velocity * 0.45f + (offset.normalized + normal * 0.6f) * (size * Random.Range(0.3f, 0.7f));
            _layers.Emit(a ? FxLayer.FireA : FxLayer.FireB, position + offset, drift, size * (a ? FireAScale : FireBScale),
                p.fireballLife * Random.Range(0.85f, 1.3f), new Color(0.11f, 0.1f, 0.095f, 1f));
        }

        private void Drops(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, bool surface)
        {
            // Clumps, not an even ball: each cluster shares a direction.
            Vector3 cluster = Vector3.up;
            for (int i = 0; i < p.drops; i++)
            {
                if (i % 7 == 0) cluster = Direction(normal, surface, 0.8f);
                Vector3 dir = (cluster + Random.insideUnitSphere * 0.55f).normalized;
                dir.y += 0.25f;
                _layers.Emit(FxLayer.Drops, position + dir * (p.fireballSize * 0.12f), velocity * 0.7f + dir * (p.fragmentSpeed * Random.Range(0.25f, 1f)),
                    Random.Range(0.35f, 1.05f), Random.Range(1.5f, 3.6f), Color.Lerp(Ember, Hot, Random.value * 0.6f));
            }
        }

        private void Debris(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, bool surface)
        {
            for (int i = 0; i < p.debris; i++)
            {
                Vector3 dir = Direction(normal, surface, 0.7f);
                // Most pieces are small, a few are large.
                float size = Mathf.Lerp(0.6f, 3.4f, Mathf.Pow(Random.value, 3f));
                _layers.Emit(FxLayer.Debris, position + dir * (p.fireballSize * 0.15f), velocity * 0.7f + dir * (p.fragmentSpeed * Random.Range(0.4f, 1.3f)),
                    size, Random.Range(2f, 4f), Color.white);
            }
        }

        /// <summary>Earth goes straight up in a narrow fountain and spreads in a low ring.</summary>
        private void Dust(ExplosionProfile p, Vector3 position, Vector3 normal)
        {
            for (int i = 0; i < p.dust; i++)
            {
                bool ring = i % 3 == 0;
                Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, normal).normalized;
                Vector3 dir = ring ? side + normal * 0.12f : normal + side * Random.Range(0.05f, 0.5f);
                float speed = p.dustSpeed * (ring ? Random.Range(0.35f, 0.7f) : Random.Range(0.3f, 1.25f));
                _layers.Emit(FxLayer.Dust, position + dir * 1.5f, dir * speed, p.dustSize * Random.Range(0.5f, 1.3f) * BillowScale,
                    Random.Range(2.6f, 5.5f), Shade(p.dustColor, 0.25f));
            }
        }

        /// <summary>
        /// The cloud that stays: large puffs in the middle hold it together, smaller ones sit close
        /// on top of them and give it a lumpy outline.
        /// </summary>
        private void Smoke(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity, bool surface)
        {
            for (int i = 0; i < p.smokePuffs; i++)
            {
                bool core = i % 3 == 0;
                Vector3 dir = Direction(normal, surface, 1f);
                float size = p.smokeSize * (core ? Random.Range(0.8f, 1.1f) : Random.Range(0.35f, 0.7f));
                float reach = core ? Random.Range(0.05f, 0.3f) : Random.Range(0.3f, 0.62f);
                _layers.Emit(FxLayer.Smoke, position + dir * (p.smokeSize * reach * 0.35f), velocity * 0.3f + dir * (p.smokeSize * reach),
                    size * BillowScale, p.smokeLife * Random.Range(0.7f, 1f), Shade(p.smokeColor, 0.3f));
            }
        }

        // ------------------------------------------------------------------ continuous effects

        /// <summary>Fire and thick black smoke behind a falling wreck.</summary>
        public void WreckFire(Vector3 position, Vector3 velocity, float size)
        {
            _layers.Emit(FxLayer.Flames, position + Random.insideUnitSphere * (size * 0.3f), velocity * 0.8f, size * Random.Range(1.5f, 2.3f), Random.Range(0.25f, 0.5f), Color.white);
            _layers.Emit(FxLayer.Column, position, velocity * 0.15f + Random.insideUnitSphere * 2f, size * Random.Range(3.2f, 4.8f), Random.Range(8f, 12f), new Color(0.05f, 0.045f, 0.042f, 0.85f));
            if (Random.value < 0.5f)
            {
                _layers.Emit(FxLayer.Drops, position, velocity * 0.6f + Random.insideUnitSphere * 9f, Random.Range(0.3f, 0.7f), Random.Range(0.9f, 2f), Ember);
            }
        }

        public void GroundFlame(Vector3 position, float size, float strength)
        {
            Vector3 offset = Random.insideUnitSphere * size;
            offset.y = Mathf.Abs(offset.y) * 0.2f + size * 0.3f;
            _layers.Emit(FxLayer.Flames, position + offset, Vector3.up * (size * 0.5f), size * Random.Range(0.9f, 1.9f) * Mathf.Lerp(0.5f, 1f, strength), Random.Range(0.5f, 0.95f), Color.white);
        }

        /// <summary>One puff of a smoke column; a row of them climbs a few hundred metres.</summary>
        public void ColumnPuff(Vector3 position, float size, float strength)
        {
            _layers.Emit(FxLayer.Column, position + Vector3.up * (size * 0.7f) + Random.insideUnitSphere * (size * 0.4f), Vector3.up * Random.Range(4f, 7f) + Random.insideUnitSphere * 1.2f,
                size * Random.Range(4.6f, 6.6f), Random.Range(24f, 32f), new Color(0.045f, 0.041f, 0.038f, 0.9f * strength));
        }

        /// <summary>Rocket smoke along the path, evenly spaced at every speed and frame rate.</summary>
        public void MissileTrail(Vector3 from, Vector3 to, ref float carry)
        {
            const float spacing = 4.5f;
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.001f) return;
            Vector3 direction = path / length;
            float at = spacing - carry;
            for (; at <= length; at += spacing)
            {
                float white = Random.Range(0.82f, 0.95f);
                _layers.Emit(FxLayer.Trail, from + direction * at + Random.insideUnitSphere * 0.5f, direction * -6f + Random.insideUnitSphere * 2f,
                    Random.Range(18f, 26f), Random.Range(12f, 16f), new Color(white, white, white, 0.92f));
            }
            carry = length - (at - spacing);
        }

        /// <summary>The motor lights: a flash and a burst of smoke thrown backwards.</summary>
        public void MissileIgnition(Vector3 position, Vector3 forward, Vector3 velocity)
        {
            _layers.Emit(FxLayer.Flash, position - forward * 2f, velocity, 15f, 0.12f, Color.white);
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = (Random.insideUnitSphere * 0.5f - forward).normalized;
                _layers.Emit(FxLayer.Sparks, position, velocity + dir * Random.Range(20f, 70f), Random.Range(0.12f, 0.3f), Random.Range(0.2f, 0.45f), Hot);
            }
            for (int i = 0; i < 7; i++)
            {
                _layers.Emit(FxLayer.Trail, position - forward * (i * 1.5f), velocity * 0.55f - forward * Random.Range(5f, 30f) + Random.insideUnitSphere * 6f,
                    Random.Range(7f, 12f), Random.Range(2.5f, 5f), new Color(0.9f, 0.9f, 0.9f, 0.8f));
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>In the air all round; off a surface a cone away from it, tighter for small values of width.</summary>
        private static Vector3 Direction(Vector3 normal, bool surface, float width)
        {
            Vector3 dir = Random.onUnitSphere;
            return surface ? (normal + dir * width).normalized : dir;
        }

        private static Color Shade(Color color, float range)
        {
            float factor = 1f + Random.Range(-range, range);
            return new Color(color.r * factor, color.g * factor, color.b * factor, color.a);
        }
    }
}
