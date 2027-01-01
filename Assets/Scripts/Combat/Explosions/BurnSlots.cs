namespace JetWars.Combat
{
    /// <summary>
    /// Fixed number of fires. A new one always gets a place: a free slot, or the slot of the oldest
    /// fire. To avoid sudden gaps the oldest fires are faded out early, before all slots are taken.
    /// </summary>
    public sealed class BurnSlots
    {
        public const float FadeSeconds = 4f;

        private readonly float[] _age, _life;

        public BurnSlots(int capacity)
        {
            _age = new float[capacity];
            _life = new float[capacity];
        }

        public int Capacity => _age.Length;
        public bool IsBurning(int slot) => _age[slot] < _life[slot];
        public float Age(int slot) => _age[slot];

        public int Burning
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _age.Length; i++) if (IsBurning(i)) count++;
                return count;
            }
        }

        /// <summary>Strength 0..1: catches within a second, dies down over the last seconds.</summary>
        public float Strength(int slot)
        {
            if (!IsBurning(slot)) return 0f;
            float rise = _age[slot] + 0.25f, fall = (_life[slot] - _age[slot]) / FadeSeconds;
            float strength = rise < fall ? rise : fall;
            return strength > 1f ? 1f : strength;
        }

        public int Ignite(float seconds)
        {
            int slot = -1;
            for (int i = 0; i < _age.Length && slot < 0; i++) if (!IsBurning(i)) slot = i;
            if (slot < 0) slot = Oldest();
            _age[slot] = 0f;
            _life[slot] = seconds;
            // Keep one slot free for the next hit.
            if (Burning >= _age.Length)
            {
                int oldest = Oldest();
                float end = _age[oldest] + FadeSeconds;
                if (oldest != slot && _life[oldest] > end) _life[oldest] = end;
            }
            return slot;
        }

        public void Step(float dt)
        {
            for (int i = 0; i < _age.Length; i++) if (IsBurning(i)) _age[i] += dt;
        }

        private int Oldest()
        {
            int oldest = 0;
            for (int i = 1; i < _age.Length; i++) if (_age[i] > _age[oldest]) oldest = i;
            return oldest;
        }
    }
}
