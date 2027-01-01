using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Burning impact points: flames, a black column of smoke, a flickering light and a burn mark.
    /// The number is fixed; the oldest fire dies down when a new one needs its place.
    /// </summary>
    public sealed class GroundFires
    {
        private const float FlameInterval = 0.11f, SmokeInterval = 0.42f, ScorchFade = 12f;
        private static readonly int AmountId = Shader.PropertyToID("_Amount"), HeatId = Shader.PropertyToID("_Heat");

        private sealed class Fire
        {
            public Vector3 Position;
            public float Size, NextFlame, NextSmoke, Scorch;
            public Light Light;
            public Renderer Mark;
        }

        private readonly ExplosionFx _fx;
        private readonly Fire[] _fires;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public BurnSlots Slots { get; }

        public GroundFires(Transform parent, ExplosionFx fx, Mesh box, Material scorch, int capacity)
        {
            _fx = fx;
            Slots = new BurnSlots(capacity);
            _fires = new Fire[capacity];
            for (int i = 0; i < capacity; i++)
            {
                GameObject go = new GameObject("GroundFire_" + i);
                go.transform.SetParent(parent, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.5f, 0.18f);
                light.shadows = LightShadows.None;
                light.enabled = false;

                GameObject mark = new GameObject("Scorch_" + i);
                mark.transform.SetParent(parent, false);
                mark.AddComponent<MeshFilter>().sharedMesh = box;
                MeshRenderer renderer = mark.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = scorch;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                _fires[i] = new Fire { Light = light, Mark = renderer };
            }
        }

        public void Ignite(Vector3 position, Vector3 normal, float seconds, float size, float scorchSize)
        {
            int slot = Slots.Ignite(seconds);
            Fire fire = _fires[slot];
            fire.Position = position;
            fire.Size = size;
            fire.NextFlame = 0f;
            fire.NextSmoke = 0.5f;
            fire.Scorch = 1f;
            fire.Light.transform.position = position + normal * (size * 0.8f);
            fire.Light.range = size * 11f;
            fire.Mark.enabled = scorchSize > 0f;
            Transform mark = fire.Mark.transform;
            mark.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            // Deep enough to reach the ground on a slope.
            mark.localScale = new Vector3(scorchSize, Mathf.Max(4f, scorchSize * 0.5f), scorchSize);
        }

        public void Step(float dt)
        {
            Slots.Step(dt);
            for (int i = 0; i < _fires.Length; i++)
            {
                Fire fire = _fires[i];
                float strength = Slots.Strength(i);
                bool burning = strength > 0f;
                if (burning) Burn(fire, strength, dt);
                fire.Light.enabled = burning;
                if (!fire.Mark.enabled) continue;
                // The mark outlives the fire a little and then fades.
                if (!burning) fire.Scorch -= dt / ScorchFade;
                if (fire.Scorch <= 0f) fire.Mark.enabled = false;
                _block.SetFloat(AmountId, Mathf.Clamp01(fire.Scorch));
                _block.SetFloat(HeatId, strength);
                fire.Mark.SetPropertyBlock(_block);
            }
        }

        private void Burn(Fire fire, float strength, float dt)
        {
            fire.NextFlame -= dt;
            fire.NextSmoke -= dt;
            if (fire.NextFlame <= 0f)
            {
                fire.NextFlame = FlameInterval * Random.Range(0.6f, 1.4f);
                _fx.GroundFlame(fire.Position, fire.Size, strength);
            }
            if (fire.NextSmoke <= 0f)
            {
                fire.NextSmoke = SmokeInterval * Random.Range(0.8f, 1.2f);
                _fx.ColumnPuff(fire.Position, fire.Size, strength);
            }
            fire.Light.intensity = fire.Size * fire.Size * 3.5f * strength * Random.Range(0.75f, 1.1f);
        }
    }
}
