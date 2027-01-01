namespace JetWars.Combat
{
    /// <summary>
    /// Protects light-sensitive players: at most three flashes of the whole picture within any
    /// second (Xbox Accessibility Guideline 118). Further blasts are still seen, only without it.
    /// </summary>
    public sealed class FlashLimiter
    {
        public const int PerSecond = 3;
        private readonly float[] _times = { -10f, -10f, -10f };
        private int _oldest;

        public bool Allow(float time)
        {
            if (time - _times[_oldest] <= 1.02f) return false;
            _times[_oldest] = time;
            _oldest = (_oldest + 1) % PerSecond;
            return true;
        }
    }
}
