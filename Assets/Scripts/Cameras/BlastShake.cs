using UnityEngine;

namespace JetWars.Cameras
{
    /// <summary>
    /// Shaking after an explosion. Shocks add up to at most 1 and die away quickly; the movement
    /// follows their square, so small ones are barely felt and big ones hit hard. Only position and
    /// roll are moved, never the direction of view: the aim stays put.
    /// </summary>
    public sealed class BlastShake
    {
        public const float MaxOffset = 1.3f, MaxRoll = 3.5f;
        private const float Decay = 1.7f, Frequency = 21f;

        private Vector3 _push;
        private float _time;

        /// <summary>Current shock 0..1.</summary>
        public float Shock { get; private set; }
        public Vector3 Offset { get; private set; }
        /// <summary>Degrees around the direction of view.</summary>
        public float Roll { get; private set; }

        public void Add(float shock, Vector3 away)
        {
            if (shock <= 0f) return;
            Shock = Mathf.Min(1f, Shock + shock);
            _push = away;
        }

        public void Clear()
        {
            Shock = 0f;
            Offset = Vector3.zero;
            Roll = 0f;
        }

        public void Step(float dt)
        {
            if (Shock <= 0f)
            {
                Clear();
                return;
            }
            _time += dt * Frequency;
            float power = Shock * Shock;
            Vector3 jitter = new Vector3(Wave(0.3f), Wave(5.1f), Wave(9.7f) * 0.5f);
            Offset = Limit(jitter * 0.75f + _push * 0.55f) * (power * MaxOffset);
            Roll = Wave(14.2f) * power * MaxRoll;
            Shock = Mathf.Max(0f, Shock - Decay * dt);
        }

        private float Wave(float row)
        {
            return Mathf.Clamp(Mathf.PerlinNoise(_time, row) * 2f - 1f, -1f, 1f);
        }

        private static Vector3 Limit(Vector3 v)
        {
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
    }
}
