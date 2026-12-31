namespace JetWars.Core
{
    /// <summary>
    /// Hit points of anything that can be destroyed. Plain C# without Unity, so the rules live in one
    /// place and can be tested on their own. What a death looks like is up to the owner.
    /// </summary>
    public sealed class HealthPool
    {
        public HealthPool(float max)
        {
            Max = max > 1f ? max : 1f;
            Current = Max;
        }

        public float Max { get; }
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public float Fraction => Current / Max;

        /// <summary>Returns true only for the hit that destroys the owner.</summary>
        public bool Damage(float amount)
        {
            if (!IsAlive || amount <= 0f) return false;
            Current = amount >= Current ? 0f : Current - amount;
            return !IsAlive;
        }

        /// <summary>Heals up to the maximum. The dead stay dead until <see cref="Refill"/>.</summary>
        public void Repair(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            Current = Current + amount > Max ? Max : Current + amount;
        }

        public void Kill()
        {
            Current = 0f;
        }

        public void Refill()
        {
            Current = Max;
        }
    }
}
