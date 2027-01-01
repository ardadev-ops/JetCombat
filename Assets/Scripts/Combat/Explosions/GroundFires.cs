using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Burning impact points: flames, a black column of smoke and a flickering light.
    /// The number is fixed; the oldest fire dies down when a new one needs its place.
    /// </summary>
    public sealed class GroundFires
    {
        private const float FlameInterval = 0.11f, SmokeInterval = 0.42f;

        private sealed class Fire
        {
            public Vector3 Position;
            public float Size, NextFlame, NextSmoke;
            public Light Light;
        }

        private readonly ExplosionFx _fx;
        private readonly Fire[] _fires;
        private readonly bool _small;
        private readonly FireShine _shine;
        private float _clock;

        public BurnSlots Slots { get; }

        /// <summary>Small fires are burning bits of debris: no light of their own, little smoke.</summary>
        public GroundFires(Transform parent, ExplosionFx fx, int capacity, bool small, FireShine shine)
        {
            _shine = shine;
            _fx = fx;
            _small = small;
            Slots = new BurnSlots(capacity);
            _fires = new Fire[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _fires[i] = new Fire();
                if (small) continue;
                GameObject go = new GameObject("GroundFire_" + i);
                go.transform.SetParent(parent, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.5f, 0.18f);
                light.shadows = LightShadows.None;
                light.enabled = false;
                _fires[i].Light = light;
            }
        }

        public void Ignite(Vector3 position, Vector3 normal, float seconds, float size)
        {
            Fire fire = _fires[Slots.Ignite(seconds)];
            fire.Position = position;
            fire.Size = size;
            fire.NextFlame = 0f;
            fire.NextSmoke = 0.5f;
            if (_small) return;
            fire.Light.transform.position = position + normal * (size * 0.8f);
            fire.Light.range = size * 11f;
        }

        /// <summary>Fires inside a new crater burn on its floor.</summary>
        public void Settle(Craters craters)
        {
            for (int i = 0; i < _fires.Length; i++)
            {
                Vector3 up = Vector3.up;
                if (Slots.Strength(i) > 0f && craters.Settle(ref _fires[i].Position, ref up) && !_small) _fires[i].Light.transform.position = _fires[i].Position + up * (_fires[i].Size * 0.8f);
            }
        }

        public void Step(float dt)
        {
            _clock += dt;
            Slots.Step(dt);
            for (int i = 0; i < _fires.Length; i++)
            {
                float strength = Slots.Strength(i);
                if (strength > 0f) Burn(_fires[i], i, strength, dt);
                if (!_small) _fires[i].Light.enabled = strength > 0f;
            }
        }

        private void Burn(Fire fire, int i, float strength, float dt)
        {
            fire.NextFlame -= dt;
            fire.NextSmoke -= dt;
            if (fire.NextFlame <= 0f)
            {
                fire.NextFlame = (_small ? 3f : 1f) * FlameInterval * Random.Range(0.6f, 1.4f);
                _fx.GroundFlame(fire.Position, fire.Size, strength);
            }
            if (fire.NextSmoke <= 0f)
            {
                fire.NextSmoke = (_small ? 1.3f : 1f) * SmokeInterval * Random.Range(0.8f, 1.2f);
                // Thin smoke of small fires would end up as single balls high in the sky.
                _fx.ColumnPuff(fire.Position, fire.Size, _small ? strength * 0.7f : strength, _small ? 5f : 28f);
            }
            if (_small) return;
            float flicker = FireShine.Flicker(_clock, i + 20);
            fire.Light.intensity = fire.Size * fire.Size * 3.5f * strength * flicker;
            _shine.Add(fire.Position + Vector3.up * (fire.Size * 1.2f), fire.Size * 0.16f * strength * flicker);
        }
    }
}
