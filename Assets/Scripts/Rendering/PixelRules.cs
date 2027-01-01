namespace JetWars.Rendering
{
    /// <summary>Finds colours that cannot exist: NaN, infinite or negative. Bloom spreads them over the picture.</summary>
    public static class PixelRules
    {
        public static bool IsInvalid(float r, float g, float b)
        {
            return !IsValid(r) || !IsValid(g) || !IsValid(b);
        }

        private static bool IsValid(float value)
        {
            // Every comparison with NaN is false, so NaN fails here too. The margin is for rounding.
            return value >= -0.001f && value <= 60000f;
        }
    }
}
