using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Turns a profile into particles. Knows nothing about when or why something explodes.</summary>
    public sealed class ExplosionFx
    {
        /// <summary>Base colour of flames. With a light one the sun turns them into white smoke.</summary>
        private static readonly Color Soot = new Color(0.2f, 0.17f, 0.15f, 1f);
        // The pictures in the flipbooks do not fill their frames.
        private const float FireAScale = 1.55f, FireBScale = 1.35f, BillowScale = 1.15f;
        private static readonly Color Hot = new Color(1f, 0.9f, 0.72f, 1f), Ember = new Color(1f, 0.55f, 0.2f, 1f);

        private readonly FxLayers _layers;
        private readonly FireVolumes _volumes;

        public ExplosionFx(FxLayers layers, FireVolumes volumes)
        {
            _layers = layers;
            _volumes = volumes;
        }

        /// <summary>Everything of the first instant except the fires, see <see cref="Fireballs"/>.</summary>
        public void Burst(ExplosionProfile p, Vector3 position, Vector3 normal, Vector3 velocity)
        {
            bool surface = normal != Vector3.zero;
            _layers.Emit(FxLayer.Flash, position, velocity, p.flashSize, 0.09f, Color.white);
            _layers.Emit(FxLayer.Flash, position, velocity, p.flashSize * 0.55f, 0.22f, new Color(1f, 0.72f, 0.4f, 0.8f));
            Shock(position, p.shockSize);

            for (int i = 0; i < p.sparks; i++)
            {
                Vector3 dir = Direction(normal, surface, 0.9f);
                _layers.Emit(FxLayer.Sparks, position + dir * (p.fireballSize * 0.3f), velocity * 0.5f + dir * (p.fragmentSpeed * Random.Range(0.8f, 3f)),
                    Random.Range(0.5f, 1.3f), Random.Range(0.5f, 1.7f), Hot);
            }
            Drops(p, position, normal, velocity, surface);
            Debris(p, position, normal, velocity, surface);
            Dust(p, position, normal);
            Ring(p, position, normal);
            Smoke(p, position, normal, velocity, surface);
        }

        public void Shock(Vector3 position, float size)
        {
            if (size > 0f) _layers.Emit(FxLayer.Shock, position, Vector3.zero, size, 0.3f + size * 0.0006f, Color.white);
        }

        /// <summary>
        /// Several fires of different size that melt into one. In the air they sit around the first
        /// one, off the ground they stand on top of each other down to the crater.
        /// </summary>
        public void Fireballs(ExplosionProfile p, in ExplosionVariant variant, Vector3 position, Vector3 normal, Vector3 velocity)
        {
            bool surface = normal != Vector3.zero;
            Vector3 drift = velocity * 0.45f, axis = Random.onUnitSphere;
            if (surface) axis = Vector3.ProjectOnPlane(axis, normal).normalized;
            float main = p.fireballSize * variant.Main;
            Vector3 centre = position + normal * (main * 0.38f);
            int blaze = _volumes.Begin(main);
            _volumes.Light(blaze, centre, drift + normal * (main * 0.22f), main, p.fireballLife, 0f);

            int others = Mathf.Max(0, p.fireballs - 1 + variant.Extra);
            if (_volumes.Burning > FireVolumes.Crowded) others = Mathf.Min(others, 2);
            for (int i = 0; i < others; i++)
            {
                Vector3 offset = Random.onUnitSphere * (p.spread * Random.Range(0.75f, 1.2f));
                offset += axis * (Vector3.Dot(offset, axis) * (variant.Wide - 1f));
                offset.y *= variant.Tall;
                // Every second one on the ground is part of the burning stem.
                if (surface) offset = i % 2 == 0 ? offset * 0.55f + normal * (Mathf.Abs(Vector3.Dot(offset, normal)) + main * 0.1f) : offset + normal * (Mathf.Abs(Vector3.Dot(offset, normal)) + main * 0.35f);
                float size = p.fireballSize * variant.Others * Random.Range(0.34f, 0.68f);
                float wait = i == 0 ? 0f : i * variant.Stagger * Random.Range(0.7f, 1.3f);
                _volumes.Light(blaze, position + offset + drift * wait, drift + offset * 0.5f, size, p.fireballLife * Random.Range(0.55f, 0.95f), wait);
            }
            // Flat flames around the edge break up the round outline and carry the fire over into smoke.
            // An atomic blast has its own cloud; its flames would fly off as single balls.
            for (int i = 0; i < 3 && p.fireballSize < 200f; i++)
            {
                bool a = i % 2 == 0;
                Vector3 dir = Direction(normal, surface, 1f);
                float size = p.fireballSize * Random.Range(0.3f, 0.5f);
                _layers.Emit(a ? FxLayer.FireA : FxLayer.FireB, position + dir * (main * 0.36f), drift + dir * (main * 0.35f), size * (a ? FireAScale : FireBScale),
                    p.fireballLife * Random.Range(1f, 1.3f), new Color(0.2f, 0.185f, 0.17f, 1f));
            }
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
                float size = Mathf.Lerp(0.9f, p.debrisSize, Mathf.Pow(Random.value, 2f)), life = Random.Range(2.2f, 4.2f);
                Vector3 start = position + dir * (p.fireballSize * 0.3f), speed = velocity * 0.7f + dir * (p.fragmentSpeed * Random.Range(0.5f, 1.5f));
                _layers.Emit(FxLayer.Debris, start, speed, size, life, Color.white);
                _layers.Emit(FxLayer.Brands, start, speed, size * 0.7f, life * 0.9f, Color.Lerp(Ember, Hot, Random.value));
            }
        }

        /// <summary>The pressure wave sweeps dust or spray outwards in a ring.</summary>
        private void Ring(ExplosionProfile p, Vector3 position, Vector3 normal)
        {
            if (p.dustRing == 0) return;
            // Starts under the fireball and keeps up with the pressure wave above it.
            float start = p.fireballSize * 0.3f, reach = Mathf.Max(1f, p.shockSize * 0.55f - start), speed = Mathf.Sqrt(2f * FxLayerSpec.RingDrag * reach), turn = Random.Range(0f, 360f);
            Vector3 first = Vector3.ProjectOnPlane(Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up, normal).normalized;
            for (int i = 0; i < p.dustRing; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(turn + (i + Random.Range(-0.3f, 0.3f)) * 360f / p.dustRing, normal) * first;
                Color color = Shade(p.dustColor, 0.2f);
                color.a *= 0.95f;
                _layers.Emit(FxLayer.Ring, position + dir * start + normal * 3f, dir * (speed * Random.Range(0.78f, 1.02f)),
                    p.shockSize * Random.Range(0.20f, 0.34f), Random.Range(3f, 5.5f), color);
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
                _layers.Emit(FxLayer.Smoke, position + velocity * 0.2f + dir * (p.smokeSize * reach * 0.95f), dir * (p.smokeSize * reach * 0.04f),
                    size * BillowScale, p.smokeLife * Random.Range(0.7f, 1f), Shade(p.smokeColor, 0.3f));
            }
        }

        public void PieceImpact(Vector3 position, Vector3 normal, float size, bool water)
        {
            Color color = water ? new Color(0.86f, 0.9f, 0.92f, 0.8f) : new Color(0.4f, 0.32f, 0.22f, 0.9f);
            for (int i = 0; i < 7; i++)
            {
                Vector3 dir = Direction(normal, true, 0.6f);
                _layers.Emit(FxLayer.Dust, position + dir, dir * Random.Range(12f, 34f), size * Random.Range(1.6f, 3.2f), Random.Range(1.6f, 3.2f), Shade(color, 0.2f));
                if (!water) _layers.Emit(FxLayer.Drops, position + dir, dir * Random.Range(14f, 38f), Random.Range(0.3f, 0.8f), Random.Range(0.7f, 1.8f), Ember);
            }
        }

        /// <summary>A lump of earth hits the ground.</summary>
        public void DustPuff(Vector3 position, float size)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = Direction(Vector3.up, true, 0.4f);
                _layers.Emit(FxLayer.Dust, position, dir * Random.Range(4f, 11f), size * Random.Range(1.8f, 3.4f), Random.Range(1.1f, 2.2f), Shade(new Color(0.4f, 0.32f, 0.22f, 0.7f), 0.2f));
            }
        }

        /// <summary>One puff of a climbing smoke tower. "glow" keeps the young ones burning inside.</summary>
        public void TowerPuff(Vector3 position, float size, float life, Color color, float glow)
        {
            Vector3 offset = Random.insideUnitSphere * (size * 0.45f);
            // Puffs in the middle are large and hold the tower together, those at the edge are small.
            float middle = 1f - Mathf.Clamp01(offset.magnitude / (size * 0.45f));
            _layers.Emit(FxLayer.Smoke, position + offset, Vector3.up * (size * 0.05f) + offset * 0.05f + Random.insideUnitSphere * 1.5f,
                size * Mathf.Lerp(0.55f, 1f, middle) * Random.Range(0.8f, 1.2f) * BillowScale, life * Random.Range(0.75f, 1f), Shade(color, 0.25f));
            if (glow > 0.55f && Random.value < 0.3f)
            {
                _layers.Emit(FxLayer.Flames, position + offset, Vector3.up * size * 0.2f, size * Random.Range(0.6f, 0.9f), Random.Range(0.5f, 0.9f), Soot);
            }
        }

        /// <summary>One puff of an atomic cloud. With "glow" it is hot inside.</summary>
        public void CloudPuff(Vector3 position, Vector3 velocity, float size, float life, Color color, float glow)
        {
            color.a = 0.95f;
            // Young smoke glows inside. A cloud that has cooled takes the layer without that glow.
            _layers.Emit(glow > 0.05f ? FxLayer.Smoke : FxLayer.Cloud, position, velocity, size * BillowScale, life, Shade(color, 0.2f));
        }

        /// <summary>Sparks and splinters hanging in the air in front of the jet, so it races through them.</summary>
        public void SparksAhead(Vector3 position, Vector3 forward, Vector3 away, float amount)
        {
            int count = Mathf.RoundToInt(22f * amount);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = position + forward * Random.Range(40f, 190f) + Random.insideUnitSphere * 22f;
                _layers.Emit(FxLayer.Sparks, at, away * Random.Range(10f, 40f) + Random.insideUnitSphere * 14f, Random.Range(0.12f, 0.35f), Random.Range(0.4f, 1f), Hot);
                if (i % 4 == 0) _layers.Emit(FxLayer.Debris, at + Random.insideUnitSphere * 12f, away * 20f, Random.Range(0.15f, 0.6f), Random.Range(0.6f, 1.2f), Color.white);
            }
        }

        // ------------------------------------------------------------------ continuous effects

        /// <summary>Fire and thick black smoke behind a falling piece. Small pieces leave a thinner, shorter line.</summary>
        public void WreckFire(Vector3 position, Vector3 velocity, float size)
        {
            bool big = size > 3.5f;
            _layers.Emit(FxLayer.Flames, position + Random.insideUnitSphere * (size * 0.3f), velocity * 0.8f, size * Random.Range(1.8f, 2.8f), Random.Range(0.25f, 0.5f), Soot);
            _layers.Emit(FxLayer.Column, position, velocity * 0.15f + Random.insideUnitSphere * 2f, size * Random.Range(3.2f, 4.8f), big ? Random.Range(9f, 13f) : Random.Range(4f, 6f), new Color(0.19f, 0.175f, 0.16f, 0.85f));
            if (Random.value < 0.5f)
            {
                _layers.Emit(FxLayer.Drops, position, velocity * 0.6f + Random.insideUnitSphere * 9f, Random.Range(0.4f, 0.9f), Random.Range(0.9f, 2f), Ember);
            }
        }

        public void GroundFlame(Vector3 position, float size, float strength)
        {
            Vector3 offset = Random.insideUnitSphere * (size * 1.3f);
            offset.y = Mathf.Abs(offset.y) * 0.5f + size * 0.3f;
            _layers.Emit(FxLayer.Flames, position + offset, Vector3.up * (size * 0.5f), size * Mathf.Lerp(1.4f, 4.2f, Random.value * Random.value) * Mathf.Lerp(0.5f, 1f, strength), Random.Range(0.5f, 0.95f), Soot);
        }

        /// <summary>One puff of a smoke column; a row of them climbs a few hundred metres.</summary>
        public void ColumnPuff(Vector3 position, float size, float strength, float life)
        {
            _layers.Emit(FxLayer.Column, position + Vector3.up * (size * 0.7f) + Random.insideUnitSphere * (size * 0.4f), Vector3.up * Random.Range(4f, 7f) + Random.insideUnitSphere * 1.2f,
                size * Random.Range(2.9f, 4.4f), life * Random.Range(0.85f, 1.15f), new Color(0.19f, 0.175f, 0.16f, 0.92f * strength));
        }

        /// <summary>Rocket smoke along the path, evenly spaced at every speed and frame rate.</summary>
        public void MissileTrail(Vector3 from, Vector3 to, ref float carry)
        {
            // Puffs are 18 m and wider. With many missiles in the air they sit further apart, so none loses its trail.
            float spacing = Mathf.Lerp(3.5f, 8f, Mathf.InverseLerp(1200f, 3600f, _layers.Count(FxLayer.Trail)));
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.001f) return;
            Vector3 direction = path / length;
            float at = Mathf.Max(0f, spacing - carry);
            for (; at <= length; at += spacing)
            {
                float white = Random.Range(0.82f, 0.95f);
                _layers.Emit(FxLayer.Trail, from + direction * at + Random.insideUnitSphere * 0.5f, Random.insideUnitSphere * 0.6f,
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
                _layers.Emit(FxLayer.Trail, position - forward * (i * 1.5f), forward * Random.Range(-8f, 2f) + Random.insideUnitSphere * 3f,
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
