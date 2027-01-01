using UnityEngine;

namespace JetWars.Rendering
{
    public enum CloudLevel { Low, Medium, High }

    /// <summary>How much work the GPU puts into the clouds.</summary>
    public readonly struct CloudSettings
    {
        /// <summary>Most samples along one view ray.</summary>
        public readonly int Steps;
        /// <summary>Size of one step compared to the finest quality.</summary>
        public readonly float StepFactor;
        /// <summary>Clouds end here (metres).</summary>
        public readonly float Farthest;
        /// <summary>Fine billows are only computed up to here (metres).</summary>
        public readonly float DetailDistance;
        /// <summary>The clouds are rendered at one over this fraction of the screen size.</summary>
        public readonly int Downsample;
        /// <summary>Samples along one view ray when looking for sunbeams. 0 = no sunbeams.</summary>
        public readonly int ShaftSteps;

        public CloudSettings(int steps, float stepFactor, float farthest, float detailDistance, int downsample, int shaftSteps = 0)
        {
            Steps = steps;
            StepFactor = stepFactor;
            Farthest = farthest;
            DetailDistance = detailDistance;
            Downsample = downsample;
            ShaftSteps = shaftSteps;
        }

        public Vector4 ToShader()
        {
            return new Vector4(Steps, StepFactor, Farthest, DetailDistance);
        }
    }

    /// <summary>The current cloud quality, read by AtmosphereFeature.</summary>
    public static class CloudQuality
    {
        public const CloudLevel Default = CloudLevel.High;

        public static CloudLevel Level { get; set; } = Default;
        /// <summary>Replaces the level, e.g. to compare other ways of drawing clouds. Null = use the level.</summary>
        public static CloudSettings? Override { get; set; }
        public static CloudSettings Current => Override ?? For(Level);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Level = Default;
            Override = null;
        }

        public static CloudSettings For(CloudLevel level)
        {
            switch (level)
            {
                case CloudLevel.Low: return new CloudSettings(56, 1.8f, 24000f, 5000f, 3, 12);
                case CloudLevel.Medium: return new CloudSettings(80, 1.35f, 28000f, 9000f, 2, 18);
                default: return new CloudSettings(110, 1f, 32000f, 14000f, 2, 24);
            }
        }

        public static CloudLevel Next(CloudLevel level)
        {
            return level == CloudLevel.High ? CloudLevel.Low : level + 1;
        }
    }
}
