using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// The pressure wave of a close explosion in the mix: everything else drops away, hearing goes dull
    /// for a moment and comes back. Starts when the sound arrives, not when the flash is seen.
    /// </summary>
    public sealed class BlastDuck
    {
        private const int MaxPending = 16;
        private const float HoldSeconds = 0.4f;
        // The crack itself must get through before the ears close.
        private const float CrackSeconds = 0.05f;
        // In a long fight the ears must not stay shut.
        private const float MaxDullSeconds = 1.3f;

        private readonly float[] _waits = new float[MaxPending], _strengths = new float[MaxPending];
        private int _pending;
        private float _level, _hold, _sinceHit = 10f, _dullTime;

        /// <summary>Volume of engine, wind and drones.</summary>
        public float Background { get; private set; } = 1f;
        /// <summary>Volume of the own cannon, which steps back less.</summary>
        public float Weapons { get; private set; } = 1f;
        /// <summary>0 normal hearing, 1 fully dull.</summary>
        public float Dull { get; private set; }

        public void Add(float strength, float delay)
        {
            if (strength <= 0.02f || _pending == MaxPending) return;
            _waits[_pending] = delay;
            _strengths[_pending++] = Mathf.Clamp01(strength);
        }

        public void Step(bool cannonFiring, float dt)
        {
            _sinceHit += dt;
            for (int i = _pending - 1; i >= 0; i--)
            {
                _waits[i] -= dt;
                if (_waits[i] > 0f) continue;
                _level = Mathf.Max(_level, _strengths[i]);
                _hold = Mathf.Max(_hold, HoldSeconds * _strengths[i]);
                _sinceHit = 0f;
                _pending--;
                _waits[i] = _waits[_pending];
                _strengths[i] = _strengths[_pending];
            }

            if (_hold > 0f) _hold -= dt;
            else _level = Mathf.MoveTowards(_level, 0f, dt * 1.5f);

            Background = Approach(Background, (cannonFiring ? 0.4f : 1f) * (1f - 0.85f * _level), 14f, 1.2f, dt);
            Weapons = Approach(Weapons, 1f - 0.4f * _level, 14f, 2f, dt);

            _dullTime = Mathf.Max(0f, _dullTime + (Dull > 0.15f ? dt : -0.5f * dt));
            float dull = _dullTime < MaxDullSeconds ? _level * _level : 0f;
            if (_sinceHit >= CrackSeconds || dull < Dull) Dull = Approach(Dull, dull, 1.8f, 12f, dt);
        }

        private static float Approach(float value, float target, float down, float up, float dt)
        {
            return Mathf.MoveTowards(value, target, dt * (target < value ? down : up));
        }
    }
}
