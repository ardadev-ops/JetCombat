using System;

namespace JetWars.Combat
{
    /// <summary>
    /// The course of one kill: the hit, a short pause, three to six further explosions, then the
    /// wreck breaks apart. Different every time, and always long enough to be an event.
    /// </summary>
    public sealed class KillSequence
    {
        public const int MaxBlasts = 6;
        private const float Pause = 0.3f;

        private readonly float[] _blasts = new float[MaxBlasts];
        private int _next;
        private bool _broken;

        public int Count { get; private set; }
        /// <summary>Seconds after the hit at which the wreck breaks apart.</summary>
        public float BreakUp { get; private set; }
        public float BlastTime(int index) => _blasts[index];

        public void Start(Random random)
        {
            Count = 3 + random.Next(MaxBlasts - 2);
            float time = Pause;
            for (int i = 0; i < Count; i++)
            {
                time += 0.06f + 0.24f * (float)random.NextDouble();
                _blasts[i] = time;
            }
            BreakUp = time + 0.15f + 0.3f * (float)random.NextDouble();
            _next = 0;
            _broken = false;
        }

        /// <summary>True when another explosion is due; call until it returns false.</summary>
        public bool TakeBlast(float age)
        {
            if (_next >= Count || age < _blasts[_next]) return false;
            _next++;
            return true;
        }

        public bool TakeBreakUp(float age)
        {
            if (_broken || age < BreakUp) return false;
            _broken = true;
            return true;
        }
    }
}
