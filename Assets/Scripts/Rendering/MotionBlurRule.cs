namespace JetWars.Rendering
{
    /// <summary>When and how strongly motion may blur. Kept free of Unity types so it can be tested.</summary>
    public static class MotionBlurRule
    {
        public static float Strength(bool switchedOn, bool aiming, float intensity)
        {
            if (!switchedOn || aiming || intensity <= 0f) return 0f;
            return intensity < 1f ? intensity : 1f;
        }
    }
}
